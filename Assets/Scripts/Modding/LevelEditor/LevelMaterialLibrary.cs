using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Resources/LevelMaterials.asset: the School's own floor / wall / ceiling / decor materials, by id (= the .mat file name).
    /// Holding the references keeps them in the build. Regenerate with Pepeyo > Level Editor > Rebuild Material Library.
    /// </summary>
    public class LevelMaterialLibrary : ScriptableObject
    {
        [Serializable] public class Entry { public string id; public string kind; public Material material; }   // kind: floor | wall | ceiling | decor | door
        public List<Entry> entries = new List<Entry>();

        private static LevelMaterialLibrary cache;
        private Dictionary<string, Material> map;

        public static LevelMaterialLibrary Load()
        {
            if (cache == null) cache = Resources.Load<LevelMaterialLibrary>("LevelMaterials");
            return cache;
        }

        public Material Get(string kind, string id)
        {
            if (map == null)
            {
                map = new Dictionary<string, Material>();
                foreach (var e in entries) if (e != null && e.material != null) map[e.kind + "|" + e.id] = e.material;
            }
            if (id != null && map.TryGetValue(kind + "|" + id, out var m)) return m;
            return null;
        }

        public IEnumerable<string> Ids(string kind) { foreach (var e in entries) if (e != null && e.kind == kind) yield return e.id; }
    }
}
