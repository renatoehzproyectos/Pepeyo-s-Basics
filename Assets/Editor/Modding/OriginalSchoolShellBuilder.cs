#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pepeyo.Modding.EditorTools
{
    /// <summary>
    /// Copies the School scene's building (meshes, sprites, materials, exact transforms) into
    /// Resources/OriginalSchoolShell.prefab, which the Level Editor shows for the original school.
    /// Runs from the export-catalog workflow and from Pepeyo > Level Editor > Capture Original School.
    /// </summary>
    public static class OriginalSchoolShellBuilder
    {
        private const string ScenePath = "Assets/Scene/School.unity";
        private const string PrefabPath = "Assets/Resources/OriginalSchoolShell.prefab";

        [MenuItem("Pepeyo/Level Editor/Capture Original School")]
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var env = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
            if (env == null) { Debug.LogError("[Shell] 'Environment' not found in " + ScenePath); return; }

            var copy = Object.Instantiate(env);
            copy.name = "OriginalSchoolShell";
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            // several passes: a component required by another one can only go after it
            for (int pass = 0; pass < 4; pass++)
                foreach (var c in copy.GetComponentsInChildren<Component>(true).Reverse())
                {
                    if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SpriteRenderer) continue;
                    if (pass == 0 && !(c is MonoBehaviour)) continue;
                    Object.DestroyImmediate(c);
                }

            PrefabUtility.SaveAsPrefabAsset(copy, PrefabPath, out bool ok);
            Object.DestroyImmediate(copy);
            if (ok) Debug.Log("[Shell] Saved " + PrefabPath); else Debug.LogError("[Shell] Could not save " + PrefabPath);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // discard anything touched above
        }
    }
}
#endif
