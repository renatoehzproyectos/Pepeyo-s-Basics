using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>Shared text entry: browser prompt on WebGL (works on phones), uGUI box elsewhere.</summary>
    public class TextPrompt : MonoBehaviour
    {
        private const string HostName = "PepeyoPrompt";
        private static TextPrompt inst;
        private Action<string> callback;
        private GameObject modal;

        public static void Ask(ModUISkin skin, Transform parent, string title, string def, Action<string> done)
        {
            if (inst == null)
            {
                var go = new GameObject(HostName); DontDestroyOnLoad(go); inst = go.AddComponent<TextPrompt>();
            }
            inst.callback = done;
            if (WebFileSystem.HasNativePrompt) { WebFileSystem.Prompt(HostName, nameof(OnPrompt), title, def ?? ""); return; }
            inst.ShowModal(skin, parent, title, def);
        }

        public void OnPrompt(string value) { var cb = callback; callback = null; cb?.Invoke(value ?? ""); }

        private void ShowModal(ModUISkin skin, Transform parent, string question, string def)
        {
            if (modal != null) Destroy(modal);
            modal = new GameObject("PromptModal", typeof(RectTransform), typeof(Image));
            modal.transform.SetParent(parent, false);
            modal.transform.SetAsLastSibling();
            Anchor((RectTransform)modal.transform, 0.15f, 0.35f, 0.85f, 0.7f);
            modal.GetComponent<Image>().color = Color.white;
            var q = StudioKit.MakeText(modal.transform, skin.font, question, 28, TextAnchor.MiddleCenter);
            Anchor((RectTransform)q.transform, 0.05f, 0.6f, 0.95f, 0.95f);
            var inputGo = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField));
            inputGo.transform.SetParent(modal.transform, false);
            Anchor((RectTransform)inputGo.transform, 0.05f, 0.35f, 0.95f, 0.58f);
            inputGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.08f);
            var txt = StudioKit.MakeText(inputGo.transform, skin.font, "", 28, TextAnchor.MiddleLeft);
            Anchor((RectTransform)txt.transform, 0.02f, 0f, 0.98f, 1f);
            var input = inputGo.GetComponent<InputField>(); input.textComponent = txt; input.text = def ?? "";
            var ok = StudioKit.TextButton(modal.transform, skin.font, "OK", 32, TextAnchor.MiddleCenter, 0, () => { var v = input.text; Destroy(modal); OnPrompt(v); });
            Anchor((RectTransform)ok.transform, 0.1f, 0.05f, 0.45f, 0.3f);
            var cancel = StudioKit.TextButton(modal.transform, skin.font, "CANCEL", 32, TextAnchor.MiddleCenter, 0, () => { callback = null; Destroy(modal); });
            Anchor((RectTransform)cancel.transform, 0.55f, 0.05f, 0.9f, 0.3f);
        }

        private static void Anchor(RectTransform r, float x0, float y0, float x1, float y1)
        { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
