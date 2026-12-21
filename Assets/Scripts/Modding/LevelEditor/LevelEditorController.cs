using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Pepeyo.Modding
{
    public enum LTool { Room, Erase, Delete, Point, Place, Select }

    /// <summary>
    /// The Level Editor (port of LevelStudio's EditorController): a top-down 3D view of the level being built, a grid, and tools.
    /// Phase B: grid, room brush (hall, class, faculty, office, closet, cafeteria, library), eraser, delete room, undo/redo, save.
    /// </summary>
    public class LevelEditorController : MonoBehaviour
    {
        public static LevelEditorController Instance { get; private set; }

        public LevelData Data { get; private set; }
        public LTool Tool { get; private set; } = LTool.Room;
        public string RoomType { get; private set; } = "hall";
        public string Category { get; private set; } = "rooms";
        public ContentDef Content { get; private set; }
        public PlacedRef Selected { get; private set; }
        public ushort SelectedRoom { get; private set; }
        public float PlaceYaw { get; private set; }
        public LDir PlaceDir { get; private set; } = LDir.North;
        public Camera Cam { get; private set; }
        public bool Dirty { get; private set; }
        public bool CeilingHidden { get; private set; } = true;
        public LInt2? Hover { get; private set; }
        public Vector3? Point { get; private set; }
        public string ModName { get; private set; } = "";
        public readonly LevelSnapshots History = new LevelSnapshots();
        public event Action Changed;
        public event Action<string> Message;

        private LevelBuilder builder; private LevelVisuals visuals; private OriginalShell shell;
        private System.Func<LInt2, bool> Covered => shell == null ? (System.Func<LInt2, bool>)null : shell.Covers;
        private GameObject selRect; private PlacedRef dragRef; private bool dragPushed;
        private Transform levelRoot;
        private Scene scene;
        private readonly List<Canvas> ownCanvases = new List<Canvas>();

        // camera rig
        private Vector3 pivot; private float yaw, pitch = 70f, dist = 150f;
        // input
        private int mode;                // 0 idle, 1 stroke, 2 camera
        private bool overUI; private Vector2 lastPos; private float lastPinch; private Vector2 lastMid;
        private LInt2 strokeStart, strokeEnd; private bool stroking;
        private GameObject previewRect, markerGo, gridGo, boundsGo;
        private Material lineMat;

        // ================================================================== start
        public static void Open(Scene s)
        {
            if (Instance != null) return;
            var go = new GameObject("LevelEditor"); SceneManager.MoveGameObjectToScene(go, s);
            Instance = go.AddComponent<LevelEditorController>();
            Instance.Setup(s);
            LevelEditorUI.Create(Instance);
        }

        private void Setup(Scene s)
        {
            scene = s;
            Time.timeScale = 1f; AudioListener.volume = 0f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.95f, 0.95f, 0.95f);

            var camGo = new GameObject("LevelEditorCamera") { tag = "MainCamera" };
            SceneManager.MoveGameObjectToScene(camGo, s);
            Cam = camGo.AddComponent<Camera>(); Cam.nearClipPlane = 0.5f; Cam.farClipPlane = 5000f; Cam.fieldOfView = 55f;
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(0.1f, 0.74f, 1f);     // the sky-blue of LevelStudio's editor
            camGo.AddComponent<AudioListener>();
            var lightGo = new GameObject("EditorLight"); SceneManager.MoveGameObjectToScene(lightGo, s);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 0.35f; lightGo.transform.rotation = Quaternion.Euler(60, 30, 0);

            lineMat = Resources.Load<Material>("MapEditorLine");
            if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));

            var mod = ModStore.List().Find(m => m.Manifest.id == MapEditorSession.ModId);
            ModName = mod != null ? mod.Manifest.name : "";
            LevelData loaded = mod?.Manifest.levels != null && mod.Manifest.levels.Length > 0 ? mod.Manifest.levels[0] : null;
            Data = loaded != null && LevelOps.Validate(loaded) == null ? loaded : OriginalSchool.Load();      // a new mod starts from the original Baldi school
            Data.title = string.IsNullOrEmpty(ModName) ? Data.title : ModName;
            if (loaded == null) Dirty = true;
            StartLevel();

            previewRect = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(previewRect.GetComponent<Collider>());
            previewRect.GetComponent<Renderer>().material = new Material(lineMat); previewRect.SetActive(false);
            previewRect.transform.SetParent(transform);
            selRect = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(selRect.GetComponent<Collider>());
            selRect.GetComponent<Renderer>().material = new Material(lineMat); selRect.SetActive(false); selRect.transform.SetParent(transform);
            markerGo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(markerGo.GetComponent<Collider>());
            markerGo.GetComponent<Renderer>().material.color = Color.red; markerGo.SetActive(false); markerGo.transform.SetParent(transform);
        }

        /// <summary>(Re)creates the 3D level and the grid for the current Data.</summary>
        private void StartLevel()
        {
            if (levelRoot != null) Destroy(levelRoot.gameObject);
            if (gridGo != null) Destroy(gridGo); if (boundsGo != null) Destroy(boundsGo);
            var rootGo = new GameObject("Level"); levelRoot = rootGo.transform; levelRoot.SetParent(transform);
            builder = new LevelBuilder(Data, levelRoot, false) { Ceilings = !CeilingHidden };
            shell = OriginalShell.Create(levelRoot, Data);
            shell?.SetVisible(CeilingHidden);
            builder.Skip = Covered;
            builder.BuildAll();
            visuals = new LevelVisuals(levelRoot); visuals.Rebuild(Data, Covered);
            Selected = PlacedRef.None; SelectedRoom = 0;
            BuildGrid();
            pivot = new Vector3(Data.sizeX * LevelOps.CellSize * 0.5f, 0f, Data.sizeZ * LevelOps.CellSize * 0.5f);
            dist = Mathf.Clamp(Mathf.Max(Data.sizeX, Data.sizeZ) * LevelOps.CellSize * 0.9f, 60f, 1200f);
            Changed?.Invoke();
        }

        private void BuildGrid()
        {
            float s = LevelOps.CellSize; var verts = new List<Vector3>(); var cols = new List<Color>(); var idx = new List<int>();
            Color grid = new Color(0.12f, 0.35f, 0.55f, 0.55f), edge = new Color(1f, 0.55f, 0f, 1f);
            void Line(Vector3 a, Vector3 b, Color c) { idx.Add(verts.Count); idx.Add(verts.Count + 1); verts.Add(a); verts.Add(b); cols.Add(c); cols.Add(c); }
            for (int x = 0; x <= Data.sizeX; x++) Line(new Vector3(x * s, 0.05f, 0), new Vector3(x * s, 0.05f, Data.sizeZ * s), x == 0 || x == Data.sizeX ? edge : grid);
            for (int z = 0; z <= Data.sizeZ; z++) Line(new Vector3(0, 0.05f, z * s), new Vector3(Data.sizeX * s, 0.05f, z * s), z == 0 || z == Data.sizeZ ? edge : grid);
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetIndices(idx, MeshTopology.Lines, 0);
            gridGo = new GameObject("Grid"); gridGo.transform.SetParent(transform);
            gridGo.AddComponent<MeshFilter>().sharedMesh = mesh; gridGo.AddComponent<MeshRenderer>().sharedMaterial = lineMat;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; AudioListener.volume = 1f; }
        public void RegisterCanvas(Canvas c) => ownCanvases.Add(c);

        // ================================================================== tools
        public void SelectCategory(string cat)
        {
            Category = cat; CancelStroke(); Selected = PlacedRef.None;
            if (cat == "rooms") { Tool = LTool.Room; }
            else { var list = LevelContent.In(cat); if (Content == null || Content.category != cat) Content = list[0]; Tool = LTool.Place; }
            Changed?.Invoke();
        }
        public void SelectRoomTool(string roomType) { Category = "rooms"; Tool = LTool.Room; RoomType = roomType; CancelStroke(); Changed?.Invoke(); }
        public void SelectContent(ContentDef c) { Category = c.category; Content = c; Tool = LTool.Place; CancelStroke(); Changed?.Invoke(); }
        public void SelectTool(LTool t) { Tool = t; CancelStroke(); if (t != LTool.Select) { Selected = PlacedRef.None; SelectedRoom = 0; } Changed?.Invoke(); }
        public void Say(string s) => Message?.Invoke(s);

        public void ToggleCeiling() { CeilingHidden = !CeilingHidden; builder.SetCeilings(!CeilingHidden); shell?.SetVisible(CeilingHidden); Changed?.Invoke(); }
        public void TopView() { pitch = 89f; yaw = 0f; }
        public void ResetView() { pitch = 70f; yaw = 0f; pivot = new Vector3(Data.sizeX * 5f, 0, Data.sizeZ * 5f); }
        public void RotatePlacement()
        {
            if (Selected.Valid) { History.Push(Data); var e = LevelPlacement.Rotate(Data, Selected); if (e != null) { Say(e); return; } Dirty = true; Refresh(); return; }
            PlaceYaw = (PlaceYaw + 90f) % 360f; PlaceDir = (LDir)(((int)PlaceDir + 1) % 4); Changed?.Invoke(); Say("Rotation: " + PlaceYaw + " deg");
        }
        public void DeleteSelected()
        {
            if (!Selected.Valid) { Say("Select something first."); return; }
            History.Push(Data); var e = LevelPlacement.Delete(Data, Selected); if (e != null) { Say(e); return; }
            Selected = PlacedRef.None; Dirty = true; Refresh();
        }

        /// <summary>Everything that changed the level goes through here: rebuild the 3D level and the content, mark the level as modified.</summary>
        private void Refresh() { LevelOps.PruneEmptyRooms(Data); shell?.Refresh(Data, CeilingHidden); builder.MarkAllDirty(); builder.Flush(); visuals.Rebuild(Data, Covered); Dirty = true; Changed?.Invoke(); }

        private void Commit(Action edit)
        {
            History.Push(Data); edit(); Refresh();
        }

        public void ResizeLevel(int dx, int dz)
        {
            int nx = Mathf.Clamp(Data.sizeX + dx, LevelOps.MinSize, LevelOps.MaxSize), nz = Mathf.Clamp(Data.sizeZ + dz, LevelOps.MinSize, LevelOps.MaxSize);
            if (nx == Data.sizeX && nz == Data.sizeZ) return;
            History.Push(Data);
            LevelOps.Resize(Data, nx, nz);
            LevelOps.RemoveOrphans(Data);
            StartLevelKeepView(); Dirty = true;
        }

        public void CycleTexture(string kind, int step)
        {
            var room = LevelOps.Room(Data, SelectedRoom); var lib = LevelMaterialLibrary.Load(); if (room == null || lib == null) return;
            var ids = new List<string>(lib.Ids(kind)); if (ids.Count == 0) return;
            string cur = LevelCatalog.Resolve(room, kind); int i = Mathf.Max(0, ids.IndexOf(cur)); string next = ids[(i + step + ids.Count) % ids.Count];
            History.Push(Data);
            if (kind == "floor") room.textures.floor = next; else if (kind == "wall") room.textures.wall = next; else room.textures.ceiling = next;
            Refresh();
        }

        public string RoomTextureName(string kind) { var r = LevelOps.Room(Data, SelectedRoom); return r == null ? "" : LevelCatalog.Resolve(r, kind); }
        public string RoomName() { var r = LevelOps.Room(Data, SelectedRoom); return r == null ? "" : LevelCatalog.Room(r.roomType).name + " #" + SelectedRoom; }

        // ---- one tap / one stroke
        private void ApplyStroke(LInt2 a, LInt2 b, Vector3 wStart, Vector3 wEnd)
        {
            a = Clamp(a); b = Clamp(b);
            string err = null;
            switch (Tool)
            {
                case LTool.Room:
                    Commit(() =>
                    {
                        ushort id;
                        if (RoomType == "hall") { id = 1; Data.rooms[0].roomType = "hall"; }
                        else id = LevelOps.AddRoom(Data, new LRoom { roomType = RoomType });
                        if (id == 0) { err = "Too many rooms."; return; }
                        LevelOps.PaintRect(Data, a, b, id);
                    }); break;
                case LTool.Erase: Commit(() => LevelOps.EraseRect(Data, a, b)); break;
                case LTool.Delete:
                    {
                        var hit = LevelPlacement.Pick(Data, wEnd);
                        if (hit.Valid) { Commit(() => err = LevelPlacement.Delete(Data, hit)); break; }
                        ushort id = LevelOps.RoomAt(Data, a);
                        if (id == 0) err = "Nothing there.";
                        else if (id == 1) err = "The hall can't be deleted (use the eraser).";
                        else Commit(() => LevelOps.RemoveRoom(Data, id));
                        break;
                    }
                case LTool.Point: Point = LevelOps.CellCenter(a); Changed?.Invoke(); break;
                case LTool.Place:
                    if (Content == null) break;
                    Commit(() =>
                    {
                        switch (Content.kind)
                        {
                            case PlaceKind.Edge: LevelPlacement.EdgeAt(wEnd, out var ec, out var ed, out _); err = LevelPlacement.PlaceEdge(Data, Content, ec, ed); break;
                            case PlaceKind.Cell: err = LevelPlacement.PlaceCell(Data, Content, LevelOps.CellOf(wEnd)); break;
                            case PlaceKind.Free: err = LevelPlacement.PlaceFree(Data, Content, wEnd, PlaceYaw); break;
                            case PlaceKind.Spawn: err = LevelPlacement.PlaceSpawn(Data, LevelOps.CellOf(wEnd), PlaceDir); break;
                        }
                    });
                    if (err != null) History.DropLast();      // nothing was placed: drop the snapshot we just took
                    break;
            }
            if (err != null) Say(err);
        }

        private void SelectAt(Vector3 w)
        {
            Selected = LevelPlacement.Pick(Data, w); SelectedRoom = 0;
            if (!Selected.Valid) { var r = LevelOps.RoomAt(Data, LevelOps.CellOf(w)); SelectedRoom = r; }
            Changed?.Invoke();
        }

        // ---- play / load
        public void Play()
        {
            var err = LevelPlacement.PlayCheck(Data); if (err != null) { Say(err); return; }
            var r = Save(); if (!r.Ok) { Say(r.Message); return; }
            LevelPlaySession.Begin(Data, MapEditorSession.ModId);
        }

        /// <summary>Replaces the whole level (undoable): the original school, or an empty grid.</summary>
        public void ReplaceLevel(bool original)
        {
            History.Push(Data);
            Data = original ? OriginalSchool.Load() : LevelOps.New();
            Data.title = string.IsNullOrEmpty(ModName) ? Data.title : ModName;
            StartLevel(); Dirty = true; Say(original ? "Original school loaded." : "Blank level.");
        }

        public void Reload()
        {
            var mod = ModStore.List().Find(m => m.Manifest.id == MapEditorSession.ModId);
            LevelData loaded = mod?.Manifest.levels != null && mod.Manifest.levels.Length > 0 ? mod.Manifest.levels[0] : null;
            History.Push(Data);
            Data = loaded != null && LevelOps.Validate(loaded) == null ? loaded : OriginalSchool.Load();
            StartLevel(); Dirty = false; Say("Level loaded.");
        }

        public void Undo() { var d = History.Undo(Data); if (d != null) { Data = d; Dirty = true; StartLevelKeepView(); } }
        public void Redo() { var d = History.Redo(Data); if (d != null) { Data = d; Dirty = true; StartLevelKeepView(); } }
        private void StartLevelKeepView() { var p = pivot; var dd = dist; StartLevel(); pivot = p; dist = dd; }

        // ================================================================== camera + input
        private void Update()
        {
            HandleInput();
            if (Cam != null)
            {
                var rot = Quaternion.Euler(pitch, yaw, 0f);
                Cam.transform.rotation = rot; Cam.transform.position = pivot - rot * Vector3.forward * dist;
            }
            UpdateVisuals();
        }

        private bool OverUI(int finger = -1)
        {
            var es = EventSystem.current; if (es == null) return false;
            return finger >= 0 ? es.IsPointerOverGameObject(finger) : es.IsPointerOverGameObject();
        }

        private bool CellAt(Vector2 screen, out LInt2 cell)
        {
            cell = default; if (Cam == null) return false;
            var ray = Cam.ScreenPointToRay(screen); var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float t)) return false;
            cell = LevelOps.CellOf(ray.GetPoint(t)); return true;
        }

        private void HandleInput()
        {
            if (Cam == null) return;
            if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0); var b = Input.GetTouch(1);
                if (mode != 2 && (OverUI(a.fingerId))) return;
                var mid = (a.position + b.position) * 0.5f; float pinch = Vector2.Distance(a.position, b.position);
                if (mode != 2) { CancelStroke(); mode = 2; lastPinch = pinch; lastMid = mid; }
                else { if (lastPinch > 1f && pinch > 1f) dist = Mathf.Clamp(dist * (lastPinch / pinch), 10f, 1500f); Pan(mid - lastMid); lastPinch = pinch; lastMid = mid; }
                return;
            }
            if (mode == 2) { if (Input.touchCount == 0) mode = 0; return; }

            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began) Begin(t.position, OverUI(t.fingerId));
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) Continue(t.position);
                else if (t.phase == TouchPhase.Ended) End(t.position); else if (t.phase == TouchPhase.Canceled) CancelStroke();
                return;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f && !OverUI()) dist = Mathf.Clamp(dist * (1f - scroll * 0.1f), 10f, 1500f);
            Vector2 mp = Input.mousePosition;
            if (mode == 0 && CellAt(mp, out var hc) && !OverUI()) Hover = hc; else if (mode == 0) Hover = null;
            if (Input.GetMouseButtonDown(0)) Begin(mp, OverUI());
            else if (Input.GetMouseButton(0) && mode == 1) Continue(mp);
            else if (Input.GetMouseButtonUp(0) && mode == 1) End(mp);
            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) { lastPos = mp; overUI = OverUI(); }
            if ((Input.GetMouseButton(1) || Input.GetMouseButton(2)) && !overUI)
            {
                var d = mp - lastPos; lastPos = mp;
                if (Input.GetMouseButton(2) || Input.GetKey(KeyCode.LeftShift)) Pan(d); else { yaw += d.x * 0.25f; pitch = Mathf.Clamp(pitch - d.y * 0.25f, 15f, 89f); }
            }
            if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) { if (Input.GetKey(KeyCode.LeftShift)) Redo(); else Undo(); }
        }

        private void Pan(Vector2 d)
        {
            float k = dist * 0.0016f;
            var right = Quaternion.Euler(0, yaw, 0) * Vector3.right; var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pivot -= (right * d.x + fwd * d.y) * k;
            pivot.x = Mathf.Clamp(pivot.x, -50, Data.sizeX * LevelOps.CellSize + 50); pivot.z = Mathf.Clamp(pivot.z, -50, Data.sizeZ * LevelOps.CellSize + 50);
        }

        private bool Ground(Vector2 screen, out Vector3 w)
        {
            w = default; if (Cam == null) return false;
            var ray = Cam.ScreenPointToRay(screen); var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float t)) return false; w = ray.GetPoint(t); return true;
        }
        private Vector3 wStart, wEnd;

        private void Begin(Vector2 pos, bool ui)
        {
            overUI = ui; lastPos = pos; mode = ui ? 0 : 1;
            if (ui) return;
            if (CellAt(pos, out var c) && Ground(pos, out wStart)) { stroking = true; strokeStart = strokeEnd = c; wEnd = wStart; dragRef = PlacedRef.None; dragPushed = false; if (Tool == LTool.Select) { SelectAt(wStart); if (Selected.Valid) dragRef = Selected; } }
            else mode = 0;
        }
        private void Continue(Vector2 pos)
        {
            if (mode != 1 || !stroking) return;
            if (CellAt(pos, out var c)) strokeEnd = c;
            if (Ground(pos, out var w)) wEnd = w;
            if (Tool == LTool.Select && dragRef.Valid && (wEnd - wStart).sqrMagnitude > 4f)    // dragging the selected thing
            {
                if (!dragPushed) { History.Push(Data); dragPushed = true; }
                var r = dragRef; var e = LevelPlacement.Move(Data, ref r, wEnd);
                if (e == null) { dragRef = r; Selected = r; shell?.Refresh(Data, CeilingHidden); builder.MarkAllDirty(); builder.Flush(); visuals.Rebuild(Data, Covered); Dirty = true; }
            }
        }
        private void End(Vector2 pos)
        {
            if (mode == 1 && stroking)
            {
                Continue(pos);
                if (Tool == LTool.Select) { if (dragPushed) Changed?.Invoke(); }
                else ApplyStroke(strokeStart, strokeEnd, wStart, wEnd);
            }
            mode = 0; stroking = false; dragRef = PlacedRef.None;
        }
        private void CancelStroke() { mode = 0; stroking = false; }
        private LInt2 Clamp(LInt2 p) => new LInt2(Mathf.Clamp(p.x, 0, Data.sizeX - 1), Mathf.Clamp(p.z, 0, Data.sizeZ - 1));

        // ================================================================== visuals
        private void UpdateVisuals()
        {
            bool rectTool = Tool == LTool.Room || Tool == LTool.Erase;
            visuals?.Face(Cam);
            shell?.Face(Cam);
            UpdateSelection();
            LInt2 a, b; bool show;
            if (stroking) { a = strokeStart; b = strokeEnd; show = true; }
            else if (Hover.HasValue && Tool != LTool.Point) { a = b = Hover.Value; show = true; }
            else { a = b = default; show = false; }
            if (!rectTool && stroking) show = false;
            previewRect.SetActive(show && InBounds(a) );
            if (previewRect.activeSelf)
            {
                a = Clamp(a); b = Clamp(b);
                float s = LevelOps.CellSize; int x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), z0 = Mathf.Min(a.z, b.z), z1 = Mathf.Max(a.z, b.z);
                previewRect.transform.position = new Vector3((x0 + x1 + 1) * s * 0.5f, 0.1f, (z0 + z1 + 1) * s * 0.5f);
                previewRect.transform.rotation = Quaternion.Euler(90, 0, 0);
                previewRect.transform.localScale = new Vector3((x1 - x0 + 1) * s, (z1 - z0 + 1) * s, 1);
                var col = Tool == LTool.Erase || Tool == LTool.Delete ? new Color(1f, 0.1f, 0.1f, 0.45f) : new Color(1f, 0.9f, 0.1f, 0.45f);
                previewRect.GetComponent<Renderer>().material.color = col;
            }
            markerGo.SetActive(Point.HasValue);
            if (Point.HasValue) { markerGo.transform.position = Point.Value + Vector3.up * 2f; markerGo.transform.localScale = Vector3.one * 3f; }
        }
        private void UpdateSelection()
        {
            bool show = false; Vector3 pos = default; Vector3 size = default;
            if (Selected.Valid && LevelPlacement.Valid(Data, Selected)) { show = true; pos = LevelPlacement.PositionOf(Data, Selected); size = new Vector3(7, 7, 1); }
            else if (SelectedRoom != 0) { show = false; }
            selRect.SetActive(show);
            if (!show) return;
            selRect.transform.position = pos + Vector3.up * 0.3f; selRect.transform.rotation = Quaternion.Euler(90, 0, 0); selRect.transform.localScale = size;
            selRect.GetComponent<Renderer>().material.color = new Color(1f, 0.55f, 0f, 0.6f);
        }
        private bool InBounds(LInt2 p) => LevelOps.InBounds(Data, p) || stroking;

        // ================================================================== saving / exit
        public ModResult Save()
        {
            var mod = ModStore.List().Find(m => m.Manifest.id == MapEditorSession.ModId);
            if (mod == null) return ModResult.Fail("Mod not found.");
            var err = LevelOps.Validate(Data); if (err != null) return ModResult.Fail(err);
            var m2 = mod.Manifest;
            Data.id = "level1"; Data.title = string.IsNullOrEmpty(m2.name) ? Data.title : m2.name;
            m2.levels = new[] { Data };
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
            a.hasPosition = true; a.atEntity = ""; a.x = Mathf.Round(p.x * 100f) / 100f; a.y = 0f; a.z = Mathf.Round(p.z * 100f) / 100f; a.offsetX = a.offsetY = a.offsetZ = 0;
            return ModStore.Save(mod.Manifest);
        }

        public static string Fmt(Vector3 v) => v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.z.ToString("0.##", CultureInfo.InvariantCulture);

        public void Exit()
        {
            string rule = MapEditorSession.PickRuleId;
            if (Dirty) Save();
            MapEditorSession.End(string.IsNullOrEmpty(rule) ? "Map" : "Logic", rule);
        }
    }
}
