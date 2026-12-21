using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Builds the 3D level from a LevelData: a floor, ceiling and wall quad per cell, same sizes as the School
    /// (10x10 cells, walls 10 high), one combined mesh per material per 10x10 chunk. Used by the Level Editor (live, per chunk) and by play mode.
    /// </summary>
    public class LevelBuilder
    {
        public const int Chunk = 10;
        public const float Height = 10f;

        public readonly Transform Root;
        public bool Colliders, Ceilings = true;
        public System.Func<LInt2, bool> Skip;       // cells something else already draws
        private readonly LevelData d;
        private readonly LevelMaterialLibrary lib;
        private readonly Dictionary<int, GameObject> chunks = new Dictionary<int, GameObject>();
        private readonly HashSet<int> dirty = new HashSet<int>();
        private static Material fallback;
        private readonly Dictionary<int, string> edges = new Dictionary<int, string>();
        private bool edgesStale = true;
        public static int EdgeKey(int x, int z, int dir) => (x * 1000 + z) * 4 + dir;

        public LevelBuilder(LevelData data, Transform root, bool colliders)
        {
            d = data; Root = root; Colliders = colliders; lib = LevelMaterialLibrary.Load();
            if (lib == null) Debug.LogError("[LevelEditor] Resources/LevelMaterials.asset is missing.");
        }

        private int ChunksX => (d.sizeX + Chunk - 1) / Chunk;
        private int ChunksZ => (d.sizeZ + Chunk - 1) / Chunk;
        private int Key(int cx, int cz) => cx * 1000 + cz;

        /// <summary>Walls that are open (doors, exits) or replaced (windows, posters). Both cells that share an edge get the same entry.</summary>
        private void BuildEdges()
        {
            edges.Clear();
            void Both(LInt2 p, LDir dir, string v)
            {
                int k = (int)dir; if (k > 3) return;
                edges[EdgeKey(p.x, p.z, k)] = v;
                var n = p + LevelOps.DirVec[k]; edges[EdgeKey(n.x, n.z, (k + 2) % 4)] = v;
            }
            foreach (var po in d.posters) if ((int)po.direction <= 3 && !string.IsNullOrEmpty(po.prefab)) edges[EdgeKey(po.position.x, po.position.z, (int)po.direction)] = po.prefab;   // one side only
            foreach (var w in d.windows) Both(w.position, w.direction, "window");
            foreach (var o in d.doors) Both(o.position, o.direction, "open");
            foreach (var e in d.exits) { int k = (int)e.direction; if (k <= 3) edges[EdgeKey(e.position.x, e.position.z, k)] = "open"; }
        }

        public void BuildAll() { edgesStale = true; for (int cx = 0; cx < ChunksX; cx++) for (int cz = 0; cz < ChunksZ; cz++) Rebuild(cx, cz); }

        /// <summary>Mark the cell and its neighbours (their walls depend on it) for rebuilding.</summary>
        public void MarkDirty(LInt2 c)
        {
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
            {
                int x = c.x + dx, z = c.z + dz;
                if (x < 0 || z < 0 || x >= d.sizeX || z >= d.sizeZ) continue;
                dirty.Add(Key(x / Chunk, z / Chunk));
            }
        }
        public void MarkDirtyRect(LInt2 a, LInt2 b)
        {
            for (int x = Mathf.Min(a.x, b.x) - 1; x <= Mathf.Max(a.x, b.x) + 1; x += Chunk) for (int z = Mathf.Min(a.z, b.z) - 1; z <= Mathf.Max(a.z, b.z) + 1; z += Chunk) MarkDirty(new LInt2(x, z));
            MarkDirty(new LInt2(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z))); MarkDirty(new LInt2(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z)));
        }
        public void MarkAllDirty() { edgesStale = true; for (int cx = 0; cx < ChunksX; cx++) for (int cz = 0; cz < ChunksZ; cz++) dirty.Add(Key(cx, cz)); }

        public void Flush()
        {
            if (dirty.Count == 0) return;
            edgesStale = true;
            foreach (var k in new List<int>(dirty)) Rebuild(k / 1000, k % 1000);
            dirty.Clear();
        }

        public void SetCeilings(bool on) { Ceilings = on; MarkAllDirty(); Flush(); }

        public void Destroy()
        {
            foreach (var c in chunks.Values) if (c != null) Object.Destroy(c);
            chunks.Clear();
        }

        // ------------------------------------------------------------------ one chunk
        private class MeshData { public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public Material mat; public bool collide; }

        private void Rebuild(int cx, int cz)
        {
            int key = Key(cx, cz);
            if (chunks.TryGetValue(key, out var old) && old != null) Object.Destroy(old);
            var go = new GameObject("Chunk_" + cx + "_" + cz); go.transform.SetParent(Root, false); chunks[key] = go;

            var meshes = new Dictionary<string, MeshData>();
            if (edgesStale) { BuildEdges(); edgesStale = false; }
            int x0 = cx * Chunk, z0 = cz * Chunk;
            for (int x = x0; x < Mathf.Min(x0 + Chunk, d.sizeX); x++)
                for (int z = z0; z < Mathf.Min(z0 + Chunk, d.sizeZ); z++)
                {
                    var p = new LInt2(x, z); if (Skip != null && Skip(p)) continue; ushort rid = LevelOps.RoomAt(d, p); if (rid == 0) continue;
                    var room = LevelOps.Room(d, rid); if (room == null) continue;
                    float ox = x * LevelOps.CellSize, oz = z * LevelOps.CellSize, s = LevelOps.CellSize;

                    var f = Get(meshes, "floor", LevelCatalog.Resolve(room, "floor"), true);
                    Quad(f, new Vector3(ox, 0, oz), new Vector3(ox, 0, oz + s), new Vector3(ox + s, 0, oz + s), new Vector3(ox + s, 0, oz), Vector3.up);
                    if (Ceilings)
                    {
                        var c = Get(meshes, "ceiling", LevelCatalog.Resolve(room, "ceiling"), false);
                        Quad(c, new Vector3(ox, Height, oz), new Vector3(ox, Height, oz + s), new Vector3(ox + s, Height, oz + s), new Vector3(ox + s, Height, oz), Vector3.down);
                    }
                    var w = (LWall)d.walls[LevelOps.Index(d, x, z)];
                    if (w == LWall.None) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        if (((int)w & (1 << k)) == 0) continue;
                        edges.TryGetValue(EdgeKey(x, z, k), out var ov);
                        if (ov == "open") continue;                                   // a door or exit stands here
                        MeshData wm = ov == null ? Get(meshes, "wall", LevelCatalog.Resolve(room, "wall"), true)
                                                 : Get(meshes, ov.StartsWith("window") ? "wall" : "decor", ov.StartsWith("window") ? "Window" : ov, true);
                        switch (k)
                        {
                            case 0: Quad(wm, new Vector3(ox, 0, oz + s), new Vector3(ox, Height, oz + s), new Vector3(ox + s, Height, oz + s), new Vector3(ox + s, 0, oz + s), Vector3.back); break;
                            case 1: Quad(wm, new Vector3(ox + s, 0, oz), new Vector3(ox + s, Height, oz), new Vector3(ox + s, Height, oz + s), new Vector3(ox + s, 0, oz + s), Vector3.left); break;
                            case 2: Quad(wm, new Vector3(ox, 0, oz), new Vector3(ox, Height, oz), new Vector3(ox + s, Height, oz), new Vector3(ox + s, 0, oz), Vector3.forward); break;
                            default: Quad(wm, new Vector3(ox, 0, oz), new Vector3(ox, Height, oz), new Vector3(ox, Height, oz + s), new Vector3(ox, 0, oz + s), Vector3.right); break;
                        }
                    }
                }

            foreach (var kv in meshes)
            {
                var md = kv.Value; if (md.v.Count == 0) continue;
                var mesh = new Mesh { name = kv.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(md.v); mesh.SetNormals(md.n); mesh.SetUVs(0, md.uv); mesh.SetTriangles(md.t, 0); mesh.RecalculateBounds();
                var child = new GameObject(kv.Key); child.transform.SetParent(go.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                child.AddComponent<MeshRenderer>().sharedMaterial = md.mat;
                if (Colliders && md.collide) child.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        private MeshData Get(Dictionary<string, MeshData> meshes, string kind, string id, bool collide)
        {
            string key = kind + "/" + id;
            if (meshes.TryGetValue(key, out var md)) return md;
            var mat = lib != null ? lib.Get(kind, id) : null;
            if (mat == null) mat = Fallback();
            return meshes[key] = new MeshData { mat = mat, collide = collide };
        }

        private static Material Fallback()
        {
            if (fallback == null)
            {
                var sh = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                fallback = new Material(sh) { color = new Color(0.7f, 0.7f, 0.7f) };
            }
            return fallback;
        }

        /// <summary>Adds a quad (a,b,c,d in order around its edge); winding is fixed so the front face looks along "normal".</summary>
        private static void Quad(MeshData m, Vector3 a, Vector3 b, Vector3 c, Vector3 dd, Vector3 normal)
        {
            int i = m.v.Count;
            m.v.Add(a); m.v.Add(b); m.v.Add(c); m.v.Add(dd);
            for (int k = 0; k < 4; k++) m.n.Add(normal);
            m.uv.Add(new Vector2(0, 0)); m.uv.Add(new Vector2(0, 1)); m.uv.Add(new Vector2(1, 1)); m.uv.Add(new Vector2(1, 0));
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            if (!flip) { m.t.Add(i); m.t.Add(i + 1); m.t.Add(i + 2); m.t.Add(i); m.t.Add(i + 2); m.t.Add(i + 3); }
            else { m.t.Add(i); m.t.Add(i + 2); m.t.Add(i + 1); m.t.Add(i); m.t.Add(i + 3); m.t.Add(i + 2); }
        }
    }
}
