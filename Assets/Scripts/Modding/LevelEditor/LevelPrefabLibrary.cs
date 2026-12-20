using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Resources/LevelPrefabs.asset: the item pickup prefabs (Assets/PrefabInstance/Pickup) by name, so a custom level can spawn them.
    /// Regenerate with Pepeyo > Level Editor > Rebuild Prefab Library.</summary>
    public class LevelPrefabLibrary : ScriptableObject
    {
        [Serializable] public class Entry { public string id; public GameObject prefab; }
        public List<Entry> entries = new List<Entry>();
        private static LevelPrefabLibrary cache;
        public static LevelPrefabLibrary Load() => cache != null ? cache : (cache = Resources.Load<LevelPrefabLibrary>("LevelPrefabs"));
        public GameObject Get(string id) { foreach (var e in entries) if (e != null && e.id == id) return e.prefab; return null; }
    }
}
