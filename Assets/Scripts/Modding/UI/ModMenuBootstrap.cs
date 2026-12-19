using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Adds the "Mod Manager" entry to the PlayMenu of the MainMenu scene at runtime (no scene edits needed).
    /// If the scene already has a placeholder button whose text contains "mod manager", it is re-skinned
    /// and reused instead of creating a second one.
    /// </summary>
    public static class ModMenuBootstrap
    {
        private const string MarkerName = "ModManagerEntry";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded += (s, m) => Attach(s);
            Attach(SceneManager.GetActiveScene());
        }

        private static void Attach(Scene scene)
        {
            if (scene.name != "MainMenu") return;
            var skin = ModUISkin.Load();
            if (skin == null) return;
            RectTransform playMenu = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<RectTransform>())
                if (t.name == "PlayMenu" && t.gameObject.scene == scene) { playMenu = t; break; }
            if (playMenu == null || playMenu.Find(MarkerName) != null) return;

            Button button = FindPlaceholder(playMenu);
            if (button == null)
            {
                var go = new GameObject(MarkerName, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(playMenu, false);
                var rt = (RectTransform)go.transform;
                // top-right slot, as in the mockup
                rt.anchorMin = new Vector2(0.52f, 0.52f); rt.anchorMax = new Vector2(0.93f, 0.84f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                button = go.GetComponent<Button>();
            }
            else
            {
                foreach (var t in button.GetComponentsInChildren<Text>(true)) t.gameObject.SetActive(false);
                foreach (var t in button.GetComponentsInChildren<TMP_Text>(true)) t.gameObject.SetActive(false);
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    button.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
                var marker = new GameObject(MarkerName, typeof(RectTransform)); marker.transform.SetParent(playMenu, false);
            }
            var img = button.GetComponent<Image>() ?? button.gameObject.AddComponent<Image>();
            img.color = Color.white; img.preserveAspect = true; img.raycastTarget = true;
            ModManagerUI.SetSprites(button, skin.modManager, skin.modManagerSel);
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => ModManagerUI.Open(playMenu));
            if (MapEditorSession.ReopenStudio)                    // coming back from the Map Editor: reopen the Studio where it was
            {
                MapEditorSession.ReopenStudio = false;
                ModCreatorUI.Open(playMenu, MapEditorSession.ModId, MapEditorSession.ReopenTab, MapEditorSession.ReopenRule);
            }
        }

        private static Button FindPlaceholder(RectTransform playMenu)
        {
            foreach (var b in playMenu.GetComponentsInChildren<Button>(true))
            {
                foreach (var t in b.GetComponentsInChildren<Text>(true)) if (Match(t.text)) return b;
                foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) if (Match(t.text)) return b;
            }
            return null;
        }

        private static bool Match(string s) => !string.IsNullOrEmpty(s) && s.ToLowerInvariant().Contains("mod manager");
    }
}
