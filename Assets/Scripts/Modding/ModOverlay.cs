using UnityEngine;
using UnityEngine.UI;
using Pepeyo.Modding.UI;

namespace Pepeyo.Modding
{
    /// <summary>On-screen text for the "show message" action. Lives on top of everything, survives scene loads.</summary>
    public class ModOverlay : MonoBehaviour
    {
        private static ModOverlay inst;
        private Text text; private float until;

        public static void Show(string message, float seconds)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (inst == null) Create();
            inst.text.text = message;
            inst.until = Time.unscaledTime + Mathf.Clamp(seconds <= 0f ? 4f : seconds, 0.5f, 30f);
            inst.text.gameObject.SetActive(true);
        }

        private static void Create()
        {
            var go = new GameObject("ModOverlay", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 4000;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            inst = go.AddComponent<ModOverlay>();

            var t = new GameObject("Message", typeof(RectTransform), typeof(Text), typeof(Outline));
            t.transform.SetParent(go.transform, false);
            var rt = (RectTransform)t.transform; rt.anchorMin = new Vector2(0.1f, 0.62f); rt.anchorMax = new Vector2(0.9f, 0.82f); rt.offsetMin = rt.offsetMax = Vector2.zero;
            var skin = ModUISkin.Load();
            inst.text = t.GetComponent<Text>();
            inst.text.font = skin != null && skin.font != null ? skin.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            inst.text.fontSize = 44; inst.text.alignment = TextAnchor.MiddleCenter; inst.text.color = Color.white; inst.text.raycastTarget = false;
            inst.text.resizeTextForBestFit = true; inst.text.resizeTextMinSize = 16; inst.text.resizeTextMaxSize = 44;
            var o = t.GetComponent<Outline>(); o.effectColor = Color.black; o.effectDistance = new Vector2(3, -3);
            t.SetActive(false);
        }

        private void Update() { if (text != null && text.gameObject.activeSelf && Time.unscaledTime > until) text.gameObject.SetActive(false); }
    }
}
