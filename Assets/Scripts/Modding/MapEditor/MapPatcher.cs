using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Pepeyo.Modding
{
    /// <summary>Stable names for scene objects: "Environment/Objects/Locker#3" (#n = index among same-name siblings).</summary>
    public static class MapPath
    {
        private static string Clean(string n) => n.Replace('/', '|').Replace('#', '~');

        private static string Segment(Transform t)
        {
            int same = 0, index = 0;
            if (t.parent != null)
            {
                var p = t.parent;
                for (int i = 0; i < p.childCount; i++)
                {
                    var c = p.GetChild(i);
                    if (c.name != t.name) continue;
                    if (c == t) index = same;
                    same++;
                }
            }
            else
            {
                foreach (var r in t.gameObject.scene.GetRootGameObjects())
                {
                    if (r.name != t.name) continue;
                    if (r.transform == t) index = same;
                    same++;
                }
            }
            return same > 1 ? Clean(t.name) + "#" + index : Clean(t.name);
        }

        public static string Of(Transform t)
        {
            var parts = new List<string>();
            for (var c = t; c != null; c = c.parent) parts.Add(Segment(c));
            parts.Reverse();
            return string.Join("/", parts);
        }

        public static Transform Find(string path, Scene scene)
        {
            if (string.IsNullOrEmpty(path)) return null;
            Transform current = null;
            foreach (var seg in path.Split('/'))
            {
                string name = seg; int idx = 0;
                int h = seg.LastIndexOf('#');
                if (h > 0 && int.TryParse(seg.Substring(h + 1), out var parsed)) { name = seg.Substring(0, h); idx = parsed; }
                Transform next = null; int count = 0;
                if (current == null)
                {
                    foreach (var r in scene.GetRootGameObjects())
                        if (Clean(r.name) == name && count++ == idx) { next = r.transform; break; }
                }
                else
                {
                    for (int i = 0; i < current.childCount; i++)
                    {
                        var c = current.GetChild(i);
                        if (Clean(c.name) == name && count++ == idx) { next = c; break; }
                    }
                }
                if (next == null) return null;
                current = next;
            }
            return current;
        }
    }

    /// <summary>Applies map patches to the loaded scene (game start) or to the Map Editor preview.</summary>
    public static class MapPatcher
    {
        public struct Original { public Vector3 Position; public Quaternion Rotation; public bool Active; }

        public static void Apply(IEnumerable<MapPatch> patches, Dictionary<string, Original> originals, bool addObstacles)
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var p in patches)
            {
                var t = MapPath.Find(p.path, scene);
                if (t == null) { Debug.LogWarning("[Mods] Map object not found: " + p.path); continue; }
                if (originals != null && !originals.ContainsKey(p.path))
                    originals[p.path] = new Original { Position = t.position, Rotation = t.rotation, Active = t.gameObject.activeSelf };
                ApplyOne(p, t, addObstacles);
            }
        }

        public static void ApplyOne(MapPatch p, Transform t, bool addObstacles)
        {
            if (p.move) SetPosition(t, new Vector3(p.x, p.y, p.z));
            if (p.rotate) t.rotation = Quaternion.Euler(p.rx, p.ry, p.rz);
            if (p.active >= 0) t.gameObject.SetActive(p.active == 1);
            if (p.blockAI && addObstacles) EnsureObstacle(t);
        }

        public static void SetPosition(Transform t, Vector3 pos)
        {
            var agent = t.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(pos); else t.position = pos;
        }

        private static void EnsureObstacle(Transform t)
        {
            if (t.GetComponent<NavMeshObstacle>() != null) return;
            var col = t.GetComponentInChildren<Collider>(true);
            var ob = t.gameObject.AddComponent<NavMeshObstacle>();
            ob.carving = true; ob.shape = NavMeshObstacleShape.Box;
            if (col != null)
            {
                var b = col.bounds; var s = t.lossyScale;
                ob.center = t.InverseTransformPoint(b.center);
                ob.size = new Vector3(b.size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)), b.size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)), b.size.z / Mathf.Max(0.0001f, Mathf.Abs(s.z)));
            }
            else ob.size = Vector3.one;
        }

        public static void Restore(Transform t, Original o)
        {
            SetPosition(t, o.Position); t.rotation = o.Rotation; t.gameObject.SetActive(o.Active);
        }
    }
}
