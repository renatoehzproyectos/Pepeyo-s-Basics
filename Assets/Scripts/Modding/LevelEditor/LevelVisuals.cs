using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>What you see in the editor for everything that is not a room: doors, windows, exits, items, notebooks, characters, objects, the player start.
    /// Sprites come from the Asset Library when it has them; everything else is a coloured box. Rebuilt whenever the level changes.</summary>
    public class LevelVisuals
    {
        private readonly Transform root; private readonly List<Transform> billboards = new List<Transform>();
        private static Material mat;
        public LevelVisuals(Transform parent) { root = new GameObject("Content").transform; root.SetParent(parent, false); }

        private static Material Mat() => mat != null ? mat : (mat = new Material(Shader.Find("Sprites/Default")));

        public void Rebuild(LevelData d, System.Func<LInt2, bool> covered = null)
        {
            foreach (Transform t in root) Object.Destroy(t.gameObject);
            billboards.Clear();
            foreach (var o in d.doors) if (covered == null || !covered(o.position)) Edge(LevelContent.Get(o.prefab), o.position, o.direction);
            foreach (var o in d.windows) if (covered == null || !covered(o.position)) Edge(LevelContent.Get("window"), o.position, o.direction);
            foreach (var o in d.exits) if (covered == null || !covered(o.position)) Edge(LevelContent.Get("exit"), o.position, o.direction);
            foreach (var o in d.items) Icon(LevelContent.Get(o.item), new Vector3(o.position.x, 3f, o.position.y), 3.2f);
            foreach (var o in d.itemSpawns) Icon(LevelContent.Get("random"), new Vector3(o.position.x, 3f, o.position.y), 3.2f, true);
            foreach (var o in d.tileObjects) Icon(LevelContent.Get("notebook"), LevelOps.CellCenter(o.position) + Vector3.up * 4f, 4f);
            foreach (var o in d.npcs) Icon(LevelContent.Get(o.npc), LevelOps.CellCenter(o.position) + Vector3.up * 4f, 7f);
            foreach (var o in d.objects) if (covered == null || !covered(LevelOps.CellOf(o.position))) Box(LevelContent.Get(o.prefab), o.position, o.rotation);
            Spawn(d);
        }

        public void Face(Camera cam) { if (cam == null) return; var r = cam.transform.rotation; foreach (var t in billboards) if (t != null) t.rotation = r; }

        private GameObject Cube(Vector3 pos, Vector3 scale, Quaternion rot, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root, false); g.transform.position = pos; g.transform.rotation = rot; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Mat(); var pb = new MaterialPropertyBlock(); r.GetPropertyBlock(pb); pb.SetColor("_Color", c); r.SetPropertyBlock(pb);
            return g;
        }

        private void Edge(ContentDef c, LInt2 cell, LDir dir)
        {
            if (c == null) return;
            bool ns = dir == LDir.North || dir == LDir.South;
            var col = c.color; if (c.id == "window") col.a = 0.55f;
            Cube(LevelPlacement.Edge(cell, dir) + Vector3.up * c.size.y * 0.5f, new Vector3(c.size.x, c.size.y, 1.2f), Quaternion.Euler(0, ns ? 0 : 90, 0), col);
            if (c.id == "exit") Icon(c, LevelPlacement.Edge(cell, dir) + Vector3.up * 11f, 5f);
        }

        private void Box(ContentDef c, Vector3 pos, Quaternion rot)
        {
            if (c == null) return;
            Cube(new Vector3(pos.x, c.size.y * 0.5f, pos.z), c.size, rot, c.color);
        }

        private void Icon(ContentDef c, Vector3 pos, float height, bool tint = false)
        {
            if (c == null) return;
            var sp = LevelContent.SpriteOf(c);
            if (sp == null) { Cube(pos, Vector3.one * (height * 0.6f), Quaternion.identity, c.color); return; }
            var g = new GameObject(c.id); g.transform.SetParent(root, false); g.transform.position = pos;
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = sp; if (tint) sr.color = new Color(0.6f, 1f, 0.6f);
            float h = Mathf.Max(0.01f, sp.bounds.size.y); g.transform.localScale = Vector3.one * (height / h);
            billboards.Add(g.transform);
        }

        private void Spawn(LevelData d)
        {
            var c = LevelOps.CellOf(d.spawnPoint); if (!LevelOps.HasCell(d, c)) return;
            var p = LevelOps.CellCenter(c);
            Cube(p + Vector3.up * 3f, new Vector3(2.5f, 6f, 2.5f), Quaternion.identity, new Color(0.2f, 0.4f, 1f, 0.8f));
            var v = LevelOps.DirVec[(int)d.spawnDirection % 4];
            Cube(p + new Vector3(v.x, 0, v.z) * 2.5f + Vector3.up * 4.5f, new Vector3(1.2f, 1.2f, 1.2f), Quaternion.identity, Color.white);
        }
    }
}
