using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Tiny widget kit for the Studio screens: black COMIC text on white, and the game's "underline when
    /// selected" look for buttons (same convention as START / START_Selected).
    /// </summary>
    public static class StudioKit
    {
        /// <summary>Orange of the game's own round button; used for whatever is selected ("> row", "[ TAB ]").</summary>
        public static readonly Color Accent = new Color(0.78f, 0.34f, 0.12f);
        public static bool IsSelectedText(string s) => !string.IsNullOrEmpty(s) && (s.StartsWith("> ") || s.StartsWith("[ "));

        public static Text MakeText(Transform parent, Font font, string text, int size, TextAnchor anchor, bool bold = false)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = anchor; t.color = IsSelectedText(text) ? Accent : Color.black; t.text = text;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;   // shrinks instead of disappearing when the box is small
            return t;
        }

        /// <summary>A text button that gets the black underline on hover / press / selection.</summary>
        public static GameObject TextButton(Transform parent, Font font, string text, int size, TextAnchor anchor, float indent, Action onClick, bool bold = false)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>(); bg.color = new Color(1, 1, 1, 0.001f);      // invisible but raycastable
            var label = MakeText(go.transform, font, text, size, anchor, bold);
            var lrt = (RectTransform)label.transform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(indent, 0); lrt.offsetMax = Vector2.zero;
            var ul = new GameObject("Underline", typeof(RectTransform), typeof(Image));
            ul.transform.SetParent(go.transform, false);
            ul.GetComponent<Image>().color = label.color; ul.GetComponent<Image>().raycastTarget = false;
            var urt = (RectTransform)ul.transform; urt.anchorMin = urt.anchorMax = new Vector2(0, 0); urt.pivot = new Vector2(0, 0);
            float w = Mathf.Min(label.preferredWidth, 2000f);
            float x = anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter ? -1f : indent;
            if (x < 0f) { urt.anchorMin = urt.anchorMax = new Vector2(0.5f, 0); urt.pivot = new Vector2(0.5f, 0); x = 0; }
            urt.sizeDelta = new Vector2(w, 2); urt.anchoredPosition = new Vector2(x, 3);
            ul.SetActive(false);
            var hv = go.AddComponent<UnderlineOnHover>(); hv.underline = ul;
            var b = go.GetComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = bg;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return go;
        }

        /// <summary>A text button that acts on pointer DOWN (browsers only open file pickers inside the user gesture).</summary>
        public static GameObject PickerButton(Transform parent, Font font, string text, int size, TextAnchor anchor, float indent, Action onPointerDown, bool bold = false)
        {
            var go = TextButton(parent, font, text, size, anchor, indent, null, bold);
            go.AddComponent<PointerDownRelay>().OnDown = onPointerDown;
            return go;
        }

        public static string Next(string[] options, string current)
        {
            if (options == null || options.Length == 0) return current;
            int i = Array.IndexOf(options, current);
            return options[(i + 1) % options.Length];
        }
    }

    /// <summary>Only IPointerDownHandler (not EventTrigger), so scroll lists keep receiving drags.</summary>
    public class PointerDownRelay : MonoBehaviour, IPointerDownHandler
    {
        public Action OnDown;
        public void OnPointerDown(PointerEventData e) { if (OnDown != null) OnDown(); }
    }

    public class UnderlineOnHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public GameObject underline;
        private bool over, down, sel;
        private void Refresh() { if (underline != null) underline.SetActive(over || down || sel); }
        public void OnPointerEnter(PointerEventData e) { over = true; Refresh(); }
        public void OnPointerExit(PointerEventData e) { over = false; Refresh(); }
        public void OnPointerDown(PointerEventData e) { down = true; Refresh(); }
        public void OnPointerUp(PointerEventData e) { down = false; Refresh(); }
        public void OnSelect(BaseEventData e) { sel = true; Refresh(); }
        public void OnDeselect(BaseEventData e) { sel = false; Refresh(); }
        private void OnDisable() { over = down = sel = false; Refresh(); }
    }
}
