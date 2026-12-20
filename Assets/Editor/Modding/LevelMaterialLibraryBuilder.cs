#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pepeyo.Modding.EditorTools
{
    /// <summary>Pepeyo > Level Editor > Rebuild Material Library: re-scans Material/SchoolhouseMaterials into Resources/LevelMaterials.asset.</summary>
    public static class LevelMaterialLibraryBuilder
    {
        private static readonly string[][] Sources =
        {
            new[] { "Assets/Material/SchoolhouseMaterials/FloorMaterials", "floor" },
            new[] { "Assets/Material/SchoolhouseMaterials/CeilingMaterials", "ceiling" },
            new[] { "Assets/Material/SchoolhouseMaterials/WallMaterials", "wall" },
            new[] { "Assets/Material/SchoolhouseMaterials/WallMaterials/Chalkboard", "decor" },
            new[] { "Assets/Material/SchoolhouseMaterials/WallMaterials/Posters", "decor" },
            new[] { "Assets/Material/SchoolhouseMaterials/DoorMaterials", "door" },
        };

        [MenuItem("Pepeyo/Level Editor/Rebuild Material Library")]
        public static void Rebuild()
        {
            const string path = "Assets/Resources/LevelMaterials.asset";
            var lib = AssetDatabase.LoadAssetAtPath<LevelMaterialLibrary>(path);
            if (lib == null) { lib = ScriptableObject.CreateInstance<LevelMaterialLibrary>(); AssetDatabase.CreateAsset(lib, path); }
            lib.entries.Clear();
            foreach (var s in Sources)
            {
                if (!Directory.Exists(s[0])) continue;
                foreach (var f in Directory.GetFiles(s[0], "*.mat", SearchOption.TopDirectoryOnly))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(f.Replace('\\', '/'));
                    if (m != null) lib.entries.Add(new LevelMaterialLibrary.Entry { id = m.name, kind = s[1], material = m });
                }
            }
            EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
            Debug.Log("[LevelEditor] Material library: " + lib.entries.Count + " materials.");
        }

        [MenuItem("Pepeyo/Level Editor/Rebuild Prefab Library")]
        public static void RebuildPrefabs()
        {
            const string path = "Assets/Resources/LevelPrefabs.asset";
            var lib = AssetDatabase.LoadAssetAtPath<LevelPrefabLibrary>(path);
            if (lib == null) { lib = ScriptableObject.CreateInstance<LevelPrefabLibrary>(); AssetDatabase.CreateAsset(lib, path); }
            lib.entries.Clear();
            foreach (var f in Directory.GetFiles("Assets/PrefabInstance/Pickup", "*.prefab"))
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/'));
                if (g != null) lib.entries.Add(new LevelPrefabLibrary.Entry { id = g.name, prefab = g });
            }
            EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
            Debug.Log("[LevelEditor] Prefab library: " + lib.entries.Count + " prefabs.");
        }
    }
}
#endif
