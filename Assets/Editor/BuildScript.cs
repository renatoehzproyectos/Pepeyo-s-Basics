using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pepeyo.Editor
{
    /// <summary>
    /// WebGL build entry for CI (-executeMethod Pepeyo.Editor.BuildScript.BuildWebGL)
    /// and menu item Pepeyo / Build WebGL.
    /// Works on Unity 2018+ and Unity 6.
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

            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            PlayerSettings.productName = "Pepeyo's Basics";

            // Disable Unity's built-in compression; deploy pipeline can compress later if needed.
#if UNITY_2020_1_OR_NEWER
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
#endif

            var report = BuildPipeline.BuildPlayer(
                scenes.ToArray(),
                path,
                BuildTarget.WebGL,
                BuildOptions.None
            );

            Debug.Log("[Pepeyo] WebGL build finished -> " + path);

            bool ok = Directory.Exists(path)
                || File.Exists(Path.Combine(path, "index.html"))
                || File.Exists(path + "/index.html")
                || Directory.Exists(Path.Combine(path, "Build"));

            if (Application.isBatchMode)
            {
#if UNITY_2018_1_OR_NEWER
                try
                {
                    var summary = report.summary;
                    Debug.Log("[Pepeyo] Build result: " + summary.result + ", size MB ~ " + (summary.totalSize / (1024 * 1024)));
                    if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    {
                        EditorApplication.Exit(1);
                        return;
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[Pepeyo] Could not read BuildReport: " + e.Message);
                    if (!ok)
                    {
                        EditorApplication.Exit(1);
                        return;
                    }
                }
#else
                if (!ok)
                {
                    EditorApplication.Exit(1);
                    return;
                }
#endif
                // Explicit success exit avoids Unity 6 Linux segfault on -quit after build.
                EditorApplication.Exit(0);
            }
        }
    }
}
