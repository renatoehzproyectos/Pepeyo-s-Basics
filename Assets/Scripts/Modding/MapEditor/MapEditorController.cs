using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Map Editor: the real School scene with the game switched off (no AI, player, HUD or music) and a free camera.
    /// Tap/click picks a point (coordinates) or an object (inspect, move, rotate, hide, tune properties).
    /// Changes are previewed live and saved into the mod as map patches / property overrides.
    /// </summary>
    public class MapEditorController : MonoBehaviour
    {
        public static MapEditorController Instance { get; private set; }

        public Camera Cam { get; private set; }
        public Transform Selected { get; private set; }
        public Vector3? Point { get; private set; }
        public bool MoveMode { get; set; }
        public bool CeilingHidden { get; private set; } = true;
        public bool Dirty { get; private set; }
        public float Step = 0.5f;
        public string ModName { get; private set; } = "";
        public event Action Changed;

        private readonly Dictionary<string, MapPatch> patches = new Dictionary<string, MapPatch>();
        private readonly Dictionary<string, MapPatcher.Original> originals = new Dictionary<string, MapPatcher.Original>();
        private readonly Dictionary<string, PropertyOverride> propEdits = new Dictionary<string, PropertyOverride>();   // "entity|key"
        private readonly List<Renderer> ceilingRenderers = new List<Renderer>();
        private readonly List<Collider> ceilingColliders = new List<Collider>();
        private readonly List<Canvas> ownCanvases = new List<Canvas>();

        // camera rig
        private Vector3 pivot; private float yaw = 40f, pitch = 62f, dist = 120f, homeDist = 120f; private Vector3 homePivot;
        // input
        private Vector2 downPos, lastPos; private float downTime; private bool gestureOverUI, moved, dragMove; private int mode;
        private float lastPinch; private Vector2 lastMid;
        private readonly List<Collider> frozen = new List<Collider>(); private Vector3 grabOffset;
        // visuals
        private LineRenderer box; private GameObject marker; private float sweepUntil;
        private Scene scene;

        public IEnumerable<MapPatch> Patches => patches.Values;
        public IEnumerable<PropertyOverride> PropertyEdits => propEdits.Values;

        public static void Bootstrap(Scene s)
        {
            if (!MapEditorSession.Active || s.name != MapEditorSession.MapScene || Instance != null) return;
            var go = new GameObject("MapEditor");
            Instance = go.AddComponent<MapEditorController>();
            Instance.Setup(s);
            MapEditorUI.Create(Instance);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => Bootstrap(s);
            Bootstrap(SceneManager.GetActiveScene());
        }

        // ================================================================== setup
        private void Setup(Scene s)
        {
            scene = s;
            Time.timeScale = 1f; AudioListener.volume = 0f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            RenderSettings.fog = false;

            // 1) switch the game off: every game script except billboards, and everything that survives scenes (input, mobile controls)
            var gameAssembly = typeof(BaldiScript).Assembly;
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb == this) continue;
                var ty = mb.GetType();
                if (ty.Assembly != gameAssembly) continue;
                if (ty.Namespace != null && ty.Namespace.StartsWith("Pepeyo")) continue;
                if (ty == typeof(Billboard)) continue;
                if (mb.gameObject.scene.name == "DontDestroyOnLoad") continue;
                mb.enabled = false;
            }
            foreach (var agent in FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) agent.enabled = false;   // so objects can be moved freely

            // 2) show every character, even the ones that only appear mid-game (Baldi)
            var npcRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "NPC");
            if (npcRoot != null) foreach (Transform c in npcRoot.transform) c.gameObject.SetActive(true);
            var blockers = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "OcclusionBlockers"); if (blockers != null) blockers.SetActive(false);
            var music = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MusicPlayers"); if (music != null) music.SetActive(false);

            // 3) cameras, listeners, game UI
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { c.enabled = false; c.gameObject.tag = "Untagged"; }
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None)) l.enabled = false;
            var camGo = new GameObject("MapEditorCamera") { tag = "MainCamera" };
            Cam = camGo.AddComponent<Camera>(); Cam.nearClipPlane = 0.3f; Cam.farClipPlane = 3000f; Cam.fieldOfView = 55f; Cam.useOcclusionCulling = false;
            camGo.AddComponent<AudioListener>();
            SweepCanvases();
            sweepUntil = Time.unscaledTime + 3f;

            // 4) ceilings (hidden by default so the top view can see the rooms)
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "Ceiling" || t.gameObject.scene != scene) continue;
                ceilingRenderers.AddRange(t.GetComponents<Renderer>()); ceilingColliders.AddRange(t.GetComponents<Collider>());
            }
            ApplyCeiling();

            // 5) load what this mod already changed, so you see it and can keep editing
            var mod = ModStore.List().Find(m => m.Manifest.id == MapEditorSession.ModId);
            if (mod != null)
            {
                ModName = mod.Manifest.name;
                foreach (var p in mod.Manifest.mapPatches ?? new MapPatch[0]) if (p.scene == s.name) patches[p.path] = p;
                MapPatcher.Apply(patches.Values.ToList(), originals, false);
                foreach (var po in mod.Manifest.propertyOverrides ?? new PropertyOverride[0])
                {
                    propEdits[po.entity + "|" + po.key] = po;
                    var ent = EntityId.Find(po.entity); if (ent != null) ExposedProperties.TrySet(ent.gameObject, po.key, po.value);
                }
            }

            // 6) frame the whole school
            var b = new Bounds(); bool any = false;
            var env = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
            if (env != null) foreach (var r in env.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            homePivot = any ? b.center : Vector3.zero; homeDist = any ? Mathf.Max(40f, b.extents.magnitude * 1.5f) : 120f;
            ResetView();

            box = new GameObject("SelectionBox").AddComponent<LineRenderer>();
            box.transform.SetParent(transform); box.positionCount = 16; box.widthMultiplier = 0.12f; box.numCapVertices = 2; box.enabled = false;
            var mat = Resources.Load<Material>("MapEditorLine");
            if (mat == null) { var sh = Shader.Find("Sprites/Default"); if (sh != null) mat = new Material(sh); }
            if (mat != null) box.material = mat;
            box.startColor = box.endColor = new Color(1f, 0.55f, 0f);
            marker = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(transform); marker.GetComponent<Renderer>().material.color = Color.red; marker.SetActive(false);
        }

        private void SweepCanvases()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!ownCanvases.Contains(c) && c.enabled && c.GetComponentInParent<MapEditorUI>() == null) c.enabled = false;
        }

        public void RegisterCanvas(Canvas c) => ownCanvases.Add(c);

        private void OnDestroy() { if (Instance == this) Instance = null; AudioListener.volume = 1f; }

        // ================================================================== camera + input
        private void Update()
        {
            if (Time.unscaledTime < sweepUntil) SweepCanvases();
            HandleInput();
            ApplyCamera();
            UpdateVisuals();
        }

        private void ApplyCamera()
        {
            if (Cam == null) return;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Cam.transform.rotation = rot; Cam.transform.position = pivot - rot * Vector3.forward * dist;
        }

        public void ResetView() { pivot = homePivot; dist = homeDist; yaw = 40f; pitch = 62f; }
        public void TopView() { pitch = 89f; yaw = 0f; dist = homeDist; pivot = homePivot; }
        public void FocusSelected()
        {
            if (Selected == null) return;
            var bb = BoundsOf(Selected); pivot = bb.center; dist = Mathf.Clamp(bb.extents.magnitude * 4f, 6f, homeDist);
        }

        public void ToggleCeiling() { CeilingHidden = !CeilingHidden; ApplyCeiling(); Changed?.Invoke(); }
        private void ApplyCeiling()
        {
            foreach (var r in ceilingRenderers) if (r != null) r.enabled = !CeilingHidden;
            foreach (var c in ceilingColliders) if (c != null) c.enabled = !CeilingHidden;
        }

        private bool OverUI(int fingerId = -1)
        {
            var es = EventSystem.current; if (es == null) return false;
            return fingerId >= 0 ? es.IsPointerOverGameObject(fingerId) : es.IsPointerOverGameObject();
        }

        private void HandleInput()
        {
            if (Cam == null) return;
            if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0); var b = Input.GetTouch(1);
                if (OverUI(a.fingerId) && mode != 2) return;
                var mid = (a.position + b.position) * 0.5f; float pinch = Vector2.Distance(a.position, b.position);
                if (mode != 2) { mode = 2; lastPinch = pinch; lastMid = mid; EndMoveDrag(); }
                else
                {
                    if (lastPinch > 1f && pinch > 1f) dist = Mathf.Clamp(dist * (lastPinch / pinch), 2f, 600f);
                    Pan(mid - lastMid); lastPinch = pinch; lastMid = mid;
                }
                return;
            }
            if (mode == 2) { if (Input.touchCount == 0) mode = 0; return; }   // wait until both fingers are up

            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began) BeginGesture(t.position, OverUI(t.fingerId));
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) ContinueGesture(t.position, false);
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) EndGesture(t.position);
                return;
            }

            // mouse
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f && !OverUI()) dist = Mathf.Clamp(dist * (1f - scroll * 0.1f), 2f, 600f);
            Vector2 mp = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) BeginGesture(mp, OverUI());
            else if (Input.GetMouseButton(0) && mode == 1) ContinueGesture(mp, false);
            else if (Input.GetMouseButtonUp(0) && mode == 1) EndGesture(mp);
            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) { lastPos = mp; gestureOverUI = OverUI(); }
            if ((Input.GetMouseButton(1) || Input.GetMouseButton(2)) && !gestureOverUI)
            {
                var d = mp - lastPos; lastPos = mp;
                if (Input.GetMouseButton(2) || Input.GetKey(KeyCode.LeftShift)) Pan(d); else Orbit(d);
            }
        }

        private void BeginGesture(Vector2 pos, bool overUI)
        {
            mode = 1; gestureOverUI = overUI; downPos = lastPos = pos; downTime = Time.unscaledTime; moved = false; dragMove = false;
            if (!overUI && MoveMode && Selected != null) StartMoveDrag(pos);
        }

        private void ContinueGesture(Vector2 pos, bool _)
        {
            if (gestureOverUI) return;
            if (!moved && (pos - downPos).magnitude > 14f) moved = true;
            if (moved || dragMove)
            {
                if (dragMove) DoMoveDrag(pos); else if (moved) Orbit(pos - lastPos);
            }
            lastPos = pos;
        }

        private void EndGesture(Vector2 pos)
        {
            bool tap = !gestureOverUI && !moved && Time.unscaledTime - downTime < 0.45f;
            EndMoveDrag();
            mode = 0;
            if (tap) Pick(pos);
        }

        private void Orbit(Vector2 d) { yaw += d.x * 0.25f; pitch = Mathf.Clamp(pitch - d.y * 0.25f, 5f, 89f); }

        private void Pan(Vector2 d)
        {
            var right = Quaternion.Euler(0, yaw, 0) * Vector3.right; var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float k = dist * 0.0016f;
            pivot += (-right * d.x - fwd * d.y) * k;
        }

        // ================================================================== picking
        private void Pick(Vector2 screen)
        {
            var ray = Cam.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 3000f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            if (hits.Length == 0) hits = Physics.SphereCastAll(ray, Mathf.Max(0.2f, dist * 0.012f), 3000f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();   // big finger-friendly pick
            foreach (var h in hits)
            {
                if (h.collider == null || !h.collider.enabled || !h.collider.gameObject.activeInHierarchy) continue;
                Point = h.point == Vector3.zero ? h.collider.bounds.center : h.point;
                Selected = Resolve(h.collider.transform);
                Changed?.Invoke(); return;
            }
            Point = null; Selected = null; MoveMode = false; Changed?.Invoke();
        }

        /// <summary>A hit on Baldi's body selects Baldi; any other object selects the thing that was hit.</summary>
        private static Transform Resolve(Transform t)
        {
            for (var c = t; c != null; c = c.parent) if (c.GetComponent<EntityId>() != null) return c;
            return t;
        }

        public void SelectParent() { if (Selected != null && Selected.parent != null) { Selected = Selected.parent; Changed?.Invoke(); } }
        public void SelectPath(string path) { var t = MapPath.Find(path, scene); if (t != null) { Selected = t; Point = null; FocusSelected(); Changed?.Invoke(); } }
        public void ClearSelection() { Selected = null; Point = null; MoveMode = false; Changed?.Invoke(); }

        // ================================================================== editing
        private void StartMoveDrag(Vector2 pos)
        {
            frozen.Clear();
            foreach (var c in Selected.GetComponentsInChildren<Collider>(false)) if (c.enabled) { c.enabled = false; frozen.Add(c); }
            if (GroundHit(pos, out var hit)) { grabOffset = Selected.position - hit; dragMove = true; Remember(Selected); }
            else EndMoveDrag();
        }

        private void DoMoveDrag(Vector2 pos)
        {
            if (Selected == null || !GroundHit(pos, out var hit)) return;
            MapPatcher.SetPosition(Selected, hit + grabOffset);
            UpdatePatch(Selected, false);
        }

        private void EndMoveDrag()
        {
            foreach (var c in frozen) if (c != null) c.enabled = true;
            frozen.Clear();
            if (dragMove) { dragMove = false; Changed?.Invoke(); }
        }

        private bool GroundHit(Vector2 screen, out Vector3 point)
        {
            point = default;
            var ray = Cam.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 3000f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
            foreach (var h in hits) if (h.collider.enabled) { point = h.point; return true; }
            return false;
        }

        private void Remember(Transform t)
        {
            var path = MapPath.Of(t);
            if (!originals.ContainsKey(path)) originals[path] = new MapPatcher.Original { Position = t.position, Rotation = t.rotation, Active = t.gameObject.activeSelf };
        }

        private void UpdatePatch(Transform t, bool notify = true)
        {
            var path = MapPath.Of(t);
            if (!originals.TryGetValue(path, out var o)) return;
            patches.TryGetValue(path, out var p); if (p == null) p = new MapPatch { path = path, scene = MapEditorSession.MapScene };
            p.move = (t.position - o.Position).sqrMagnitude > 1e-6f; p.x = t.position.x; p.y = t.position.y; p.z = t.position.z;
            var e = t.eulerAngles; p.rotate = Quaternion.Angle(t.rotation, o.Rotation) > 0.01f; p.rx = e.x; p.ry = e.y; p.rz = e.z;
            p.active = t.gameObject.activeSelf != o.Active ? (t.gameObject.activeSelf ? 1 : 0) : -1;
            if (!p.move && !p.rotate && p.active < 0 && !p.blockAI) patches.Remove(path); else patches[path] = p;
            Dirty = true;
            if (notify) Changed?.Invoke();
        }

        public void Nudge(Vector3 delta) { if (Selected == null) return; Remember(Selected); MapPatcher.SetPosition(Selected, Selected.position + delta); UpdatePatch(Selected); }
        public void SetPosition(Vector3 p) { if (Selected == null) return; Remember(Selected); MapPatcher.SetPosition(Selected, p); UpdatePatch(Selected); }
        public void RotateY(float degrees) { if (Selected == null) return; Remember(Selected); Selected.Rotate(0, degrees, 0, Space.World); UpdatePatch(Selected); }
        public void ToggleActive() { if (Selected == null) return; Remember(Selected); Selected.gameObject.SetActive(!Selected.gameObject.activeSelf); UpdatePatch(Selected); }

        public bool BlocksAI => Selected != null && patches.TryGetValue(MapPath.Of(Selected), out var p) && p.blockAI;

        public void ToggleBlockAI()
        {
            if (Selected == null) return;
            Remember(Selected); UpdatePatch(Selected, false);
            var path = MapPath.Of(Selected);
            if (!patches.TryGetValue(path, out var p)) p = new MapPatch { path = path, scene = MapEditorSession.MapScene };
            p.blockAI = !p.blockAI;
            if (!p.move && !p.rotate && p.active < 0 && !p.blockAI) patches.Remove(path); else patches[path] = p;
            Dirty = true; Changed?.Invoke();
        }

        public void ResetSelected()
        {
            if (Selected == null) return;
            var path = MapPath.Of(Selected);
            if (originals.TryGetValue(path, out var o)) MapPatcher.Restore(Selected, o);
            patches.Remove(path); Dirty = true; Changed?.Invoke();
        }

        public void RevertPath(string path)
        {
            var t = MapPath.Find(path, scene);
            if (t != null && originals.TryGetValue(path, out var o)) MapPatcher.Restore(t, o);
            patches.Remove(path); Dirty = true; Changed?.Invoke();
        }

        /// <summary>Changes an exposed property of the selected entity now (preview) and remembers it for the mod.</summary>
        public bool SetEntityProperty(string key, string value)
        {
            var id = Selected != null ? Selected.GetComponent<EntityId>() : null; if (id == null) return false;
            if (!ExposedProperties.TrySet(id.gameObject, key, value)) return false;
            propEdits[id.Id + "|" + key] = new PropertyOverride { entity = id.Id, key = key, value = value };
            Dirty = true; Changed?.Invoke(); return true;
        }

        public void RemovePropertyEdit(string entity, string key) { propEdits.Remove(entity + "|" + key); Dirty = true; Changed?.Invoke(); }

        // ================================================================== saving / exit
        public ModResult Save()
        {
            var mod = ModStore.List().Find(m => m.Manifest.id == MapEditorSession.ModId);
            if (mod == null) return ModResult.Fail("Mod not found.");
            var m2 = mod.Manifest;
            m2.mapPatches = patches.Values.ToArray();
            m2.propertyOverrides = propEdits.Values.ToArray();
            var r = ModStore.Save(m2);
            if (r.Ok) Dirty = false;
            return r;
        }

        /// <summary>Writes the picked point into the action the Logic Creator asked about.</summary>
        public ModResult UsePointForRule()
        {
            if (!Point.HasValue || string.IsNullOrEmpty(MapEditorSession.PickRuleId)) return ModResult.Fail("Nothing to apply.");
            var save = Save(); if (!save.Ok) return save;
            var mod = ModStore.List().Find(m => m.Manifest.id == MapEditorSession.ModId); if (mod == null) return ModResult.Fail("Mod not found.");
            var rule = (mod.Manifest.logic ?? new LogicRule[0]).FirstOrDefault(r => r.id == MapEditorSession.PickRuleId);
            int i = MapEditorSession.PickActionIndex;
            if (rule == null || rule.actions == null || i < 0 || i >= rule.actions.Length) return ModResult.Fail("That action no longer exists.");
            var a = rule.actions[i]; var p = Point.Value;
            a.hasPosition = true; a.atEntity = ""; a.x = Round(p.x); a.y = Round(p.y); a.z = Round(p.z); a.offsetX = a.offsetY = a.offsetZ = 0;
            return ModStore.Save(mod.Manifest);
        }

        private static float Round(float f) => Mathf.Round(f * 100f) / 100f;
        public static string Fmt(Vector3 v) => v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.z.ToString("0.##", CultureInfo.InvariantCulture);

        public void Exit(bool applyPick)
        {
            string rule = MapEditorSession.PickRuleId;
            if (Dirty) Save();
            MapEditorSession.End(string.IsNullOrEmpty(rule) ? "Map" : "Logic", rule);
        }

        // ================================================================== visuals
        private static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            var cs = t.GetComponentsInChildren<Collider>(true);
            if (cs.Length > 0) { var b = cs[0].bounds; foreach (var c in cs) b.Encapsulate(c.bounds); return b; }
            return new Bounds(t.position, Vector3.one);
        }

        private void UpdateVisuals()
        {
            float s = Mathf.Max(0.25f, dist * 0.012f);
            if (marker != null)
            {
                marker.SetActive(Point.HasValue);
                if (Point.HasValue) { marker.transform.position = Point.Value; marker.transform.localScale = Vector3.one * s; }
            }
            if (box == null) return;
            box.enabled = Selected != null;
            if (Selected == null) return;
            var b = BoundsOf(Selected); var mn = b.min; var mx = b.max;
            var b0 = new Vector3(mn.x, mn.y, mn.z); var b1 = new Vector3(mx.x, mn.y, mn.z); var b2 = new Vector3(mx.x, mn.y, mx.z); var b3 = new Vector3(mn.x, mn.y, mx.z);
            var t0 = new Vector3(mn.x, mx.y, mn.z); var t1 = new Vector3(mx.x, mx.y, mn.z); var t2 = new Vector3(mx.x, mx.y, mx.z); var t3 = new Vector3(mn.x, mx.y, mx.z);
            box.widthMultiplier = Mathf.Max(0.05f, dist * 0.004f);
            box.SetPositions(new[] { b0, b1, b2, b3, b0, t0, t1, b1, t1, t2, b2, t2, t3, b3, t3, t0 });
        }
    }
}
