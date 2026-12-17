using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pepeyo.Editor
{
    /// <summary>
    /// WebGL build entry for CI (-buildMethod Pepeyo.Editor.BuildScript.BuildWebGL)
    /// and menu item Pepeyo / Build WebGL.
    /// Compatible with Unity 2018.3.
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("Pepeyo/Build WebGL")]
        public static void BuildWebGL()
        {
            string path = "build/WebGL/WebGL";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-customBuildPath")
                    path = args[i + 1];
            }

            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.enabled && !string.IsNullOrEmpty(s.path))
                    scenes.Add(s.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[Pepeyo] No scenes enabled in Build Settings.");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }

            // Ensure output directory exists
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            PlayerSettings.productName = "Pepeyo's Basics";
            // 2018 WebGL defaults are fine; avoid APIs that only exist in newer editors

            var report = BuildPipeline.BuildPlayer(
                scenes.ToArray(),
                path,
                BuildTarget.WebGL,
                BuildOptions.None
            );

#if UNITY_2018_1_OR_NEWER
            // BuildReport exists from 2018.1+
            Debug.Log("[Pepeyo] WebGL build finished -> " + path);
#else
            Debug.Log("[Pepeyo] WebGL build finished -> " + path);
#endif

            // In batch mode, non-zero exit on failure if we can detect it
            if (Application.isBatchMode)
            {
                // Older API: BuildPlayer returns empty string on success in very old versions;
                // in 2018 it returns a BuildReport. If the folder is missing, treat as failure.
                if (!Directory.Exists(path) && !File.Exists(path))
                {
                    Debug.LogError("[Pepeyo] Build output missing.");
                    EditorApplication.Exit(1);
                }
            }
        }
    }
}
