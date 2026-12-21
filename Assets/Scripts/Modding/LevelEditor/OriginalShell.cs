using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>
    /// The real School building inside the editor. While a cell of the level is the same as in the original,
    /// you see the captured geometry; once you change a cell, its real pieces are hidden and LevelBuilder draws it.
    /// </summary>
    public class OriginalShell
    {
        private struct Piece { public Renderer R; public LInt2 Cell; public bool Ceiling, Shown; }
        private readonly List<Piece> pieces = new List<Piece>();
        private readonly List<Transform> sprites = new List<Transform>();
        private readonly Dictionary<LInt2, string> pristine;
        private readonly HashSet<LInt2> changed = new HashSet<LInt2>();
        private LevelData data;

        public static OriginalShell Create(Transform parent, LevelData d)
        {
            if (d == null || d.id != "original") return null;
            var prefab = Resources.Load<GameObject>("OriginalSchoolShell");
            if (prefab == null) { Debug.LogWarning("[LevelEditor] OriginalSchoolShell.prefab is missing: run the export-catalog workflow."); return null; }
            return new OriginalShell(Object.Instantiate(prefab, parent), d);
        }

        private OriginalShell(GameObject root, LevelData d)
        {
            pristine = Signatures(OriginalSchool.Load());
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                bool quad = mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Quad";
                var normal = quad ? -r.transform.forward : Vector3.zero;   // a quad faces into the cell it belongs to
                var centre = r.bounds.center;
                pieces.Add(new Piece { R = r, Cell = LevelOps.CellOf(centre + normal), Ceiling = quad && normal.y < -0.9f, Shown = r.enabled });
                if (r is SpriteRenderer) sprites.Add(r.transform);
            }
            Refresh(d, false);
        }

        /// <summary>True when the captured school should show this cell (so nothing else must draw it).</summary>
        public bool Covers(LInt2 c) => !changed.Contains(c);

        public void Refresh(LevelData d, bool ceilingsHidden)
        {
            data = d;
            var now = Signatures(d);
            changed.Clear();
            foreach (var kv in pristine) if (!now.TryGetValue(kv.Key, out var s) || s != kv.Value) changed.Add(kv.Key);
            foreach (var kv in now) if (!pristine.ContainsKey(kv.Key)) changed.Add(kv.Key);
            SetVisible(ceilingsHidden);
        }

        public void SetVisible(bool ceilingsHidden)
        {
            foreach (var p in pieces) if (p.R != null) p.R.enabled = p.Shown && !changed.Contains(p.Cell) && !(ceilingsHidden && p.Ceiling);
        }

        public void Face(Camera cam) { if (cam == null) return; foreach (var t in sprites) if (t != null) t.rotation = cam.transform.rotation; }

        /// <summary>A text fingerprint of everything structural in each cell.</summary>
        private static Dictionary<LInt2, string> Signatures(LevelData d)
        {
            var parts = new Dictionary<LInt2, List<string>>();
            void Add(LInt2 c, string s) { if (!parts.TryGetValue(c, out var l)) parts[c] = l = new List<string>(); l.Add(s); }
            void Edge(LInt2 c, LDir dir, string s) { Add(c, s + (int)dir); if ((int)dir < 4) Add(c + LevelOps.DirVec[(int)dir], s + "n" + (int)dir); }
            for (int x = 0; x < d.sizeX; x++)
                for (int z = 0; z < d.sizeZ; z++)
                {
                    var p = new LInt2(x, z); var id = LevelOps.RoomAt(d, p); if (id == 0) continue;
                    var room = LevelOps.Room(d, id); if (room == null) continue;
                    Add(p, "c" + d.walls[LevelOps.Index(d, x, z)] + room.roomType + LevelCatalog.Resolve(room, "floor") + LevelCatalog.Resolve(room, "wall") + LevelCatalog.Resolve(room, "ceiling"));
                }
            foreach (var o in d.doors) Edge(o.position, o.direction, "d" + o.prefab);
            foreach (var o in d.windows) Edge(o.position, o.direction, "w");
            foreach (var o in d.exits) Edge(o.position, o.direction, "e");
            foreach (var o in d.posters) Add(o.position, "p" + o.prefab + (int)o.direction);
            foreach (var o in d.objects) Add(LevelOps.CellOf(o.position), "o" + o.prefab + o.position.ToString("F1") + o.rotation.eulerAngles.ToString("F0"));
            var result = new Dictionary<LInt2, string>();
            foreach (var kv in parts) { kv.Value.Sort(System.StringComparer.Ordinal); var b = new StringBuilder(); foreach (var s in kv.Value) b.Append(s).Append('|'); result[kv.Key] = b.ToString(); }
            return result;
        }
    }
}
