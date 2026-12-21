using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Pepeyo.Modding.UI;

namespace Pepeyo.Modding
{
    /// <summary>State for "PLAY" from the Level Editor: the School scene is loaded and LevelPlayRuntime swaps its building for the level.</summary>
    public static class LevelPlaySession
    {
        public static bool Active;
        public static LevelData Data;
        public static string ModId;

        public static void Begin(LevelData d, string modId)
        {
            Active = true; Data = d; ModId = modId;
            MapEditorSession.Active = false; MapEditorSession.ReopenStudio = true; MapEditorSession.ReopenTab = "Map"; MapEditorSession.ReopenRule = null;
            Time.timeScale = 1f; AudioListener.volume = 1f;
            SceneManager.LoadScene(MapEditorSession.MapScene);
        }
    }

    /// <summary>
    /// Plays a level with the real game: it keeps the School scene's player, HUD, controller and characters (so every rule, item and mod keeps working),
    /// throws away the old building, builds the level from LevelData, clones the School's own doors / notebooks / furniture / exits to fill it,
    /// bakes a NavMesh at runtime so the characters can walk it, and moves everything into place.
    /// </summary>
    public class LevelPlayRuntime : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode mode)
        {
            if (!LevelPlaySession.Active) return;
            if (s.name != MapEditorSession.MapScene) { if (s.name != MapEditorSession.EditorScene) LevelPlaySession.Active = false; return; }
            new GameObject("LevelPlayRuntime").AddComponent<LevelPlayRuntime>();
        }

        private LevelData d; private GameControllerScript gc; private Transform holder, levelRoot;
        private readonly System.Random rng = new System.Random();
        private readonly List<LInt2> hallCells = new List<LInt2>(), allCells = new List<LInt2>();

        private IEnumerator Start()
        {
            yield return null; yield return null;           // let the School's own Start() calls finish first
            try { Setup(); }
            catch (Exception e) { Debug.LogError("[LevelPlay] " + e); }
        }

        private void Update() { if (Input.GetKeyDown(KeyCode.F2)) BackToEditor(); }

        public static void BackToEditor()
        {
            if (!LevelPlaySession.Active) return;
            string id = LevelPlaySession.ModId; LevelPlaySession.Active = false;
            Time.timeScale = 1f; MapEditorSession.Begin(id);
        }

        // ================================================================== setup
        private void Setup()
        {
            d = LevelPlaySession.Data; gc = FindFirstObjectByType<GameControllerScript>();
            if (d == null || gc == null) { Debug.LogError("[LevelPlay] No level or no GameController."); return; }

            for (int x = 0; x < d.sizeX; x++) for (int z = 0; z < d.sizeZ; z++)
                {
                    var p = new LInt2(x, z); var r = LevelOps.RoomAt(d, p); if (r == 0) continue;
                    allCells.Add(p); if (r == 1) hallCells.Add(p);
                }
            if (hallCells.Count == 0) hallCells.AddRange(allCells);
            if (allCells.Count == 0) { Debug.LogError("[LevelPlay] The level is empty."); return; }

            holder = new GameObject("LevelTemplates").transform; holder.gameObject.SetActive(false);
            var tpl = CaptureTemplates();

            // old building out
            foreach (var n in new[] { "Environment" }) { var env = GameObject.Find(n); if (env != null) foreach (Transform ch in env.transform) { if (ch.name == "AIWanderPoints" || ch.name == "WarpPoints") continue; Destroy(ch.gameObject); } }
            var occ = GameObject.Find("OcclusionBlockers"); if (occ != null) Destroy(occ);
            if (Camera.main != null) Camera.main.useOcclusionCulling = false;      // the baked occlusion data belongs to the School

            // the level
            levelRoot = new GameObject("Level").transform;
            var geo = new GameObject("Geometry"); geo.transform.SetParent(levelRoot, false);
            var builder = new LevelBuilder(d, geo.transform, true) { Ceilings = true }; builder.BuildAll();
            var content = new GameObject("Content").transform; content.SetParent(levelRoot, false);

            BuildNavMesh(geo.transform);
            PlaceDoors(tpl, content); PlaceNotebooks(tpl, content); PlaceItems(content); PlaceObjects(tpl, content);
            PlaceExits(tpl, content); PlaceCharacters(); WireAI(); PlacePlayer();

            gc.requiredNotebooks = d.tileObjects.Count;
            gc.SendMessage("UpdateNotebookCount", SendMessageOptions.DontRequireReceiver);
            BuildOverlay();
            TweakRuntime.ApplyAll();         // mod tweaks for the objects this level just placed
        }

        // ------------------------------------------------------------------ templates from the School scene
        private class Templates { public Dictionary<string, GameObject> byName = new Dictionary<string, GameObject>(); public GameObject notebook, entrance; }

        private Templates CaptureTemplates()
        {
            var t = new Templates();
            var all = Resources.FindObjectsOfTypeAll<Transform>().Where(x => x.gameObject.scene.IsValid() && x.gameObject.scene.name == MapEditorSession.MapScene).ToList();
            GameObject Find(string name) { var f = all.FirstOrDefault(x => x.name == name); return f != null ? Copy(f.gameObject) : null; }
            foreach (var n in new[] { "Hall_2Wall_Door", "Hall_2Wall_FacultyDoor", "Hall_SwingDoor", "Locker", "Desk", "StudentDesk", "Chair", "LunchTable", "BSODAMachine", "ZestyMachine" })
            { var g = Find(n); if (g != null) t.byName[n] = g; }
            var books = all.FirstOrDefault(x => x.name == "Notebooks");
            if (books != null && books.childCount > 0) t.notebook = Copy(books.GetChild(0).gameObject);
            t.entrance = Find("EntranceSouth");
            return t;
        }

        private GameObject Copy(GameObject src)
        {
            var c = Instantiate(src, holder); c.name = src.name; StripIds(c); return c;
        }

        private static void StripIds(GameObject g) { foreach (var e in g.GetComponentsInChildren<EntityId>(true)) Destroy(e); }

        private GameObject Spawn(GameObject template, Transform parent, Vector3 pos, Quaternion rot)
        {
            if (template == null) return null;
            var g = Instantiate(template, pos, rot, parent); g.name = template.name; g.SetActive(true); return g;
        }

        // ------------------------------------------------------------------ navigation
        private void BuildNavMesh(Transform geometry)
        {
            NavMesh.RemoveAllNavMeshData();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(geometry, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var b = new Bounds(new Vector3(d.sizeX * 5f, 5f, d.sizeZ * 5f), new Vector3(d.sizeX * 10f + 40f, 40f, d.sizeZ * 10f + 40f));
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, b, Vector3.zero, Quaternion.identity);
            if (data != null) NavMesh.AddNavMeshData(data); else Debug.LogWarning("[LevelPlay] NavMesh build returned nothing.");
        }

        // ------------------------------------------------------------------ doors
        private static float TileDoorYaw(LDir dir) { switch (dir) { case LDir.South: return 0f; case LDir.West: return 90f; case LDir.North: return 180f; default: return 270f; } }
        private static float SwingYaw(LDir dir) { switch (dir) { case LDir.East: return 0f; case LDir.South: return 90f; case LDir.West: return 180f; default: return 270f; } }

        private void PlaceDoors(Templates t, Transform parent)
        {
            foreach (var door in d.doors)
            {
                string tplName = door.prefab == "facultydoor" ? "Hall_2Wall_FacultyDoor" : door.prefab == "swingdoor" ? "Hall_SwingDoor" : "Hall_2Wall_Door";
                if (!t.byName.TryGetValue(tplName, out var tpl)) { Debug.LogWarning("[LevelPlay] Missing door template " + tplName); continue; }
                bool swing = door.prefab == "swingdoor";
                var g = Spawn(tpl, parent, LevelOps.CellCenter(door.position), Quaternion.Euler(0, swing ? SwingYaw(door.direction) : TileDoorYaw(door.direction), 0));
                // keep only the door itself: the floor, ceiling and the wall opposite it come from the level's own geometry
                foreach (Transform ch in g.transform.Cast<Transform>().ToList())
                {
                    bool drop = ch.name == "Floor" || ch.name == "Ceiling" || (ch.name == "Wall" && (swing || ch.localPosition.z > 0f));
                    if (drop) Destroy(ch.gameObject);
                }
            }
        }

        // ------------------------------------------------------------------ notebooks / items / objects
        private void PlaceNotebooks(Templates t, Transform parent)
        {
            if (t.notebook == null) { Debug.LogWarning("[LevelPlay] No notebook template."); return; }
            float y = t.notebook.transform.position.y;
            foreach (var nb in d.tileObjects) { var c = LevelOps.CellCenter(nb.position); Spawn(t.notebook, parent, new Vector3(c.x, y, c.z), t.notebook.transform.rotation); }
        }

        private static readonly int[] RandomItems = { 1, 2, 3, 4, 6, 7, 8, 9, 10, 11 };

        private void PlaceItems(Transform parent)
        {
            var lib = LevelPrefabLibrary.Load(); if (lib == null) { Debug.LogWarning("[LevelPlay] Resources/LevelPrefabs.asset missing."); return; }
            void Item(string id, float x, float z)
            {
                var pf = lib.Get(id); if (pf == null) return;
                var g = Instantiate(pf, new Vector3(x, 4f, z), Quaternion.identity, parent); g.name = pf.name;
                var ps = g.GetComponent<PickupScript>(); if (ps != null) { ps.gc = gc; ps.player = gc.playerTransform; }
            }
            foreach (var it in d.items) Item(it.item, it.position.x, it.position.y);
            foreach (var sp in d.itemSpawns)
            {
                if (rng.Next(100) >= sp.weight) continue;
                var def = LevelContent.All.First(c => c.category == "items" && c.itemNumber == RandomItems[rng.Next(RandomItems.Length)]);
                Item(def.id, sp.position.x, sp.position.y);
            }
        }

        private void PlaceObjects(Templates t, Transform parent)
        {
            foreach (var o in d.objects)
            {
                if (!t.byName.TryGetValue(o.prefab, out var tpl)) continue;
                Spawn(tpl, parent, o.position, o.rotation);
            }
        }

        // ------------------------------------------------------------------ exits
        private void PlaceExits(Templates t, Transform parent)
        {
            if (t.entrance == null) { Debug.LogWarning("[LevelPlay] No exit template."); return; }
            var made = new List<EntranceScript>();
            foreach (var e in d.exits.Take(4))
            {
                var g = Spawn(t.entrance, parent, LevelOps.CellCenter(e.position), Quaternion.Euler(0, TileDoorYaw(e.direction), 0));
                made.Add(g.GetComponent<EntranceScript>());
            }
            while (made.Count < 4)      // the game raises / lowers exactly four: extra ones wait far below the level
            {
                var g = Spawn(t.entrance, parent, new Vector3(0, -600f - made.Count * 100f, 0), Quaternion.identity); made.Add(g.GetComponent<EntranceScript>());
            }
            gc.entrance_0 = made[0]; gc.entrance_1 = made[1]; gc.entrance_2 = made[2]; gc.entrance_3 = made[3];
        }

        // ------------------------------------------------------------------ characters
        private void PlaceCharacters()
        {
            if (gc.baldiTutor != null) gc.baldiTutor.SetActive(false);
            var spawn = LevelOps.CellOf(d.spawnPoint);
            // Baldi is mandatory: if the level has none, he starts in the hall cell furthest from the player
            if (!d.npcs.Exists(n => n.npc == "baldi"))
                d.npcs.Add(new LNpc { npc = "baldi", position = hallCells.OrderByDescending(c => (c.x - spawn.x) * (c.x - spawn.x) + (c.z - spawn.z) * (c.z - spawn.z)).First() });

            void Slot(string id, ref GameObject field)
            {
                var original = field; var npc = d.npcs.FirstOrDefault(n => n.npc == id);
                if (original == null) return;
                if (npc == null) { original.SetActive(false); original.transform.position = new Vector3(0, -800f, 0); field = new GameObject("Unused_" + id) { hideFlags = HideFlags.None }; field.SetActive(false); return; }
                var c = LevelOps.CellCenter(npc.position);
                original.transform.position = new Vector3(c.x, original.transform.position.y < -5f ? original.transform.position.y : original.transform.position.y, c.z);
                var agent = original.GetComponent<NavMeshAgent>();
                if (agent != null && original.activeInHierarchy) agent.Warp(original.transform.position);
            }
            Slot("baldi", ref gc.baldi); Slot("principal", ref gc.principal); Slot("playtime", ref gc.playtime); Slot("crafters", ref gc.crafters);
            Slot("sweep", ref gc.gottaSweep); Slot("firstprize", ref gc.firstPrize); Slot("bully", ref gc.bully);
        }

        private void WireAI()
        {
            var sel = gc.AILocationSelector;
            if (sel != null && sel.newLocation != null)
                for (int i = 0; i < sel.newLocation.Length; i++)
                {
                    if (sel.newLocation[i] == null) continue;
                    var pool = i < 16 ? hallCells : allCells; var c = LevelOps.CellCenter(pool[rng.Next(pool.Count)]);
                    sel.newLocation[i].position = new Vector3(c.x, sel.newLocation[i].position.y, c.z);
                }
            Transform Find(string n) { var g = GameObject.Find(n); return g != null ? g.transform : null; }
            var closet = Enumerable.Range(0, d.roomIds.Length).Where(i => d.roomIds[i] != 0 && LevelOps.Room(d, d.roomIds[i])?.roomType == "closet").Select(i => new LInt2(i / d.sizeZ, i % d.sizeZ)).ToList();
            void Warp(string n, List<LInt2> pool) { var tr = Find(n); if (tr == null) return; var c = LevelOps.CellCenter(pool[rng.Next(pool.Count)]); tr.position = new Vector3(c.x, tr.position.y, c.z); }
            Warp("Player_WarpPoint", hallCells); Warp("Baldi_WarpPoint", hallCells);
            Warp("Player_DetentionWarpPoint", closet.Count > 0 ? closet : hallCells); Warp("Principal_DetentionWarpPoint", closet.Count > 0 ? closet : hallCells);
        }

        private void PlacePlayer()
        {
            var p = gc.playerTransform != null ? gc.playerTransform : gc.player.transform;
            var cc = p.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            p.position = new Vector3(d.spawnPoint.x, 4f, d.spawnPoint.z);
            float yaw = d.spawnDirection == LDir.East ? 90f : d.spawnDirection == LDir.South ? 180f : d.spawnDirection == LDir.West ? 270f : 0f;
            p.rotation = Quaternion.Euler(0, yaw, 0);
            if (cc != null) cc.enabled = true;
        }

        // ------------------------------------------------------------------ "back to the editor" button (F2 on keyboard)
        private void BuildOverlay()
        {
            var go = new GameObject("LevelPlayOverlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 450;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1280, 720); sc.matchWidthOrHeight = 0.5f;
            var b = new GameObject("EditorButton", typeof(RectTransform), typeof(Image), typeof(Button)); b.transform.SetParent(go.transform, false);
            var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1); rt.anchoredPosition = new Vector2(-10, -10); rt.sizeDelta = new Vector2(130, 44);
            b.GetComponent<Image>().color = new Color(0.1f, 0.62f, 0.12f, 0.85f);
            var tx = new GameObject("Text", typeof(RectTransform), typeof(Text)); tx.transform.SetParent(b.transform, false);
            var tr = (RectTransform)tx.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            var t = tx.GetComponent<Text>(); t.text = "EDITOR (F2)"; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.fontSize = 20; t.raycastTarget = false;
            var skin = ModUISkin.Load(); t.font = skin != null && skin.font != null ? skin.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            b.GetComponent<Button>().onClick.AddListener(BackToEditor);
        }
    }
}
