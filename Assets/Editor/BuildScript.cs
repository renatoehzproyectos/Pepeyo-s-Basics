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
        /// <summary>
        /// Mobile-browser friendly WebGL settings. ProjectSettings.asset is not tracked in this repo,
        /// so everything is applied from code. Optional/newer APIs are set via reflection so a missing
        /// property can never break the build.
        /// </summary>
        private static void ApplyMobileWebSettings()
        {
            Set(typeof(PlayerSettings.WebGL), "template", "PROJECT:PepeyoMobile");
            Set(typeof(PlayerSettings.WebGL), "nameFilesAsHashes", true);   // cache-busting with immutable caching
            Set(typeof(PlayerSettings.WebGL), "dataCaching", true);
            Set(typeof(PlayerSettings.WebGL), "decompressionFallback", false);
            Set(typeof(PlayerSettings.WebGL), "initialMemorySize", 256);    // MB; friendly to iOS Safari
            Set(typeof(PlayerSettings.WebGL), "maximumMemorySize", 1024);
            Set(typeof(PlayerSettings), "runInBackground", false);          // stop the game when the tab is hidden
        }

        private static void Set(System.Type type, string property, object value)
        {
            try
            {
                var p = type.GetProperty(property, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (p == null || !p.CanWrite) { Debug.LogWarning("[Pepeyo] PlayerSettings property not found: " + property); return; }
                p.SetValue(null, System.Convert.ChangeType(value, p.PropertyType), null);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Pepeyo] Could not set " + property + ": " + e.Message);
            }
        }

        [MenuItem("Pepeyo/Mobile/Simulate Touch UI in Editor")]
        private static void ToggleSimulate()
        {
            bool on = !EditorPrefs.GetBool("Pepeyo.SimulateMobile", false);
            EditorPrefs.SetBool("Pepeyo.SimulateMobile", on);
            Debug.Log("[Pepeyo] Touch UI simulation " + (on ? "ON" : "OFF") + " (applies on next Play; the mouse acts as one finger).");
        }

        [MenuItem("Pepeyo/Mobile/Simulate Touch UI in Editor", true)]
        private static bool ToggleSimulateCheck()
        {
            Menu.SetChecked("Pepeyo/Mobile/Simulate Touch UI in Editor", EditorPrefs.GetBool("Pepeyo.SimulateMobile", false));
            return true;
        }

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
            ApplyMobileWebSettings();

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
