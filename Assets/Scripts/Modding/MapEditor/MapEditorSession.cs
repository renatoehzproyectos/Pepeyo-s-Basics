using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pepeyo.Modding
{
    /// <summary>
    /// State shared between the Studio (main menu) and the Level Editor. The Level Editor replaced the old patch-based Map Editor:
    /// the name stays so the Studio, the mobile controls and the mod runtime keep working unchanged.
    /// </summary>
    public static class MapEditorSession
    {
        public const string MapScene = "School";          // scene that map patches of old mods still target
        public const string EditorScene = "LevelEditor";   // created at runtime, no scene asset needed
        public static bool Active;
        public static string ModId;
        public static string PickRuleId; public static int PickActionIndex = -1;   // set when the Logic Creator asked for coordinates
        public static bool ReopenStudio;
        public static string ReopenTab = "Map", ReopenRule;

        public static void Begin(string modId, string pickRuleId = null, int pickActionIndex = -1)
        {
            Active = true; ModId = modId; PickRuleId = pickRuleId; PickActionIndex = pickActionIndex;
            ReopenStudio = false;
            var previous = SceneManager.GetActiveScene();
            var s = SceneManager.CreateScene(EditorScene);
            SceneManager.SetActiveScene(s);
            LevelEditorController.Open(s);
            if (previous.IsValid() && previous.isLoaded) SceneManager.UnloadSceneAsync(previous);
        }

        /// <summary>Back to the main menu, and reopen the Mod Creator where the person left it.</summary>
        public static void End(string tab = "Map", string rule = null)
        {
            Active = false; ReopenStudio = true; ReopenTab = tab; ReopenRule = rule;
            PickRuleId = null; PickActionIndex = -1;
            Time.timeScale = 1f; AudioListener.volume = 1f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            SceneManager.LoadScene("MainMenu");
        }
    }
}
