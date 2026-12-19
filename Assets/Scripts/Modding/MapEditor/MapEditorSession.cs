using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pepeyo.Modding
{
    /// <summary>State shared between the Studio (main menu) and the Map Editor (the School scene in editor mode).</summary>
    public static class MapEditorSession
    {
        public const string MapScene = "School";
        public static bool Active;
        public static string ModId;
        public static string PickRuleId; public static int PickActionIndex = -1;   // set when the Logic Creator asked for coordinates
        public static bool ReopenStudio;
        public static string ReopenTab = "Map", ReopenRule;

        public static void Begin(string modId, string pickRuleId = null, int pickActionIndex = -1)
        {
            Active = true; ModId = modId; PickRuleId = pickRuleId; PickActionIndex = pickActionIndex;
            ReopenStudio = false;
            SceneManager.LoadScene(MapScene);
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
