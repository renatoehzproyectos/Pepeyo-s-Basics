using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Pop-up sheets with sliders instead of typing: a number sheet, a colour sheet (RGBA sliders + a palette) and a vector sheet (one slider per axis).
    /// Every sheet shows the original value and has an ORIGINAL button to go back to it.
    /// </summary>
    public partial class ModCreatorUI
    {
        private GameObject sheet;
        private static readonly Color SheetGreen = new Color(0.07f, 0.55f, 0.12f), SheetOrange = new Color(0.85f, 0.42f, 0.10f);

        private void CloseSheet() { if (sheet != null) Destroy(sheet); sheet = null; }

        private RectTransform OpenSheet(string title, float x0 = 0.08f, float y0 = 0.12f, float x1 = 0.92f, float y1 = 0.88f)
        {
            CloseSheet();
            sheet = new GameObject("Sheet", typeof(RectTransform), typeof(Image)); sheet.transform.SetParent(transform, false); sheet.transform.SetAsLastSibling();
            Place((RectTransform)sheet.transform, 0, 0, 1, 1); sheet.GetComponent<Image>().color = new Color(0, 0, 0, 0.45f);      // dims and blocks what is behind
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(sheet.transform, false);
            Place((RectTransform)panel.transform, x0, y0, x1, y1); panel.GetComponent<Image>().color = SheetOrange;
            var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image)); inner.transform.SetParent(panel.transform, false);
            var ir = (RectTransform)inner.transform; Place(ir, 0, 0, 1, 1); ir.offsetMin = new Vector2(6, 6); ir.offsetMax = new Vector2(-6, -6); inner.GetComponent<Image>().color = Color.white;
            var t = StudioKit.MakeText(inner.transform, skin.font, title, 34, TextAnchor.MiddleCenter, true); t.color = new Color(0.25f, 0.15f, 0f);
            Place((RectTransform)t.transform, 0.03f, 0.86f, 0.97f, 0.99f);
            return ir;
        }

        private Text SheetText(RectTransform parent, string text, int size, float x0, float y0, float x1, float y1, TextAnchor a = TextAnchor.MiddleCenter, bool bold = false)
        {
            var t = StudioKit.MakeText(parent, skin.font, text, size, a, bold); t.color = new Color(0.25f, 0.15f, 0f); t.raycastTarget = false; Place((RectTransform)t.transform, x0, y0, x1, y1); return t;
        }

        private void SheetButton(RectTransform parent, string label, float x0, float y0, float x1, float y1, Action click, int size = 28)
        {
            var b = StudioKit.TextButton(parent, skin.font, label, size, TextAnchor.MiddleCenter, 0, click, true);
            Place((RectTransform)b.transform, x0, y0, x1, y1);
        }

        /// <summary>A uGUI slider built in code (background, fill, handle).</summary>
        private Slider MakeSlider(RectTransform parent, float x0, float y0, float x1, float y1, float min, float max, float value, bool whole, Color fill, Action<float> onChange)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider)); go.transform.SetParent(parent, false); Place((RectTransform)go.transform, x0, y0, x1, y1);
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(go.transform, false);
            var br = (RectTransform)bg.transform; br.anchorMin = new Vector2(0, 0.5f); br.anchorMax = new Vector2(1, 0.5f); br.sizeDelta = new Vector2(0, 22); br.anchoredPosition = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0, 0, 0, 0.18f);
            var fa = new GameObject("Fill Area", typeof(RectTransform)); fa.transform.SetParent(go.transform, false);
            var far = (RectTransform)fa.transform; far.anchorMin = new Vector2(0, 0.5f); far.anchorMax = new Vector2(1, 0.5f); far.sizeDelta = new Vector2(-24, 22); far.anchoredPosition = Vector2.zero;
            var fl = new GameObject("Fill", typeof(RectTransform), typeof(Image)); fl.transform.SetParent(fa.transform, false); fl.GetComponent<Image>().color = fill;
            var ha = new GameObject("Handle Slide Area", typeof(RectTransform)); ha.transform.SetParent(go.transform, false);
            var har = (RectTransform)ha.transform; har.anchorMin = Vector2.zero; har.anchorMax = Vector2.one; har.offsetMin = new Vector2(14, 0); har.offsetMax = new Vector2(-14, 0);
            var hd = new GameObject("Handle", typeof(RectTransform), typeof(Image)); hd.transform.SetParent(ha.transform, false);
            var hr = (RectTransform)hd.transform; hr.sizeDelta = new Vector2(34, 46); hd.GetComponent<Image>().color = SheetOrange;
            var s = go.GetComponent<Slider>(); s.fillRect = (RectTransform)fl.transform; s.handleRect = hr; s.targetGraphic = hd.GetComponent<Image>(); s.direction = Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = Mathf.Max(max, min + 0.0001f); s.wholeNumbers = whole; s.value = Mathf.Clamp(value, s.minValue, s.maxValue);
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        private static (float min, float max) SensibleRange(float reference, float lo, float hi)
        {
            if (hi - lo <= 4000f) return (lo, hi);                                           // the setting has its own limits
            if (Mathf.Abs(reference) < 0.0001f) return (-10f, 10f);
            return reference > 0 ? (0f, Mathf.Max(reference * 4f, reference + 10f)) : (Mathf.Min(reference * 4f, reference - 10f), 0f);
        }

        // ============================================================ number
        private void NumberSheet(string title, float value, float min, float max, bool whole, string original, Action<float> onSet, Action onReset)
        {
            var p = OpenSheet(title); float v = value; var s = (Slider)null;
            var big = SheetText(p, whole ? Mathf.RoundToInt(v).ToString() : F(v), 76, 0.2f, 0.55f, 0.8f, 0.85f, TextAnchor.MiddleCenter, true);
            if (!string.IsNullOrEmpty(original)) SheetText(p, "original: " + original, 24, 0.2f, 0.47f, 0.8f, 0.56f);
            s = MakeSlider(p, 0.06f, 0.34f, 0.94f, 0.46f, min, max, value, whole, SheetGreen, x => { v = x; big.text = whole ? Mathf.RoundToInt(x).ToString() : F(x); });
            float step = whole ? 1f : Mathf.Max((max - min) / 100f, 0.01f);
            SheetButton(p, "-", 0.06f, 0.2f, 0.16f, 0.32f, () => s.value = Mathf.Clamp(s.value - step, s.minValue, s.maxValue), 40);
            SheetButton(p, "+", 0.17f, 0.2f, 0.27f, 0.32f, () => s.value = Mathf.Clamp(s.value + step, s.minValue, s.maxValue), 40);
            SheetButton(p, "HALF", 0.30f, 0.2f, 0.46f, 0.32f, () => s.value = Mathf.Clamp(s.value * 0.5f, s.minValue, s.maxValue), 26);
            SheetButton(p, "DOUBLE", 0.47f, 0.2f, 0.64f, 0.32f, () => s.value = Mathf.Clamp(s.value * 2f, s.minValue, s.maxValue), 26);
            SheetButton(p, "ORIGINAL", 0.67f, 0.2f, 0.94f, 0.32f, () => { CloseSheet(); onReset(); }, 26);
            SheetButton(p, "OK", 0.06f, 0.04f, 0.48f, 0.17f, () => { CloseSheet(); onSet(whole ? Mathf.Round(v) : v); }, 34);
            SheetButton(p, "CANCEL", 0.52f, 0.04f, 0.94f, 0.17f, CloseSheet, 34);
        }

        // ============================================================ colour
        private void ColorSheet(string title, Color start, bool hasOriginal, Action<Color> onSet, Action onReset)
        {
            var p = OpenSheet(title); var c = start;
            var prev = new GameObject("Preview", typeof(RectTransform), typeof(Image)); prev.transform.SetParent(p, false); Place((RectTransform)prev.transform, 0.06f, 0.70f, 0.30f, 0.86f);
            var pim = prev.GetComponent<Image>(); pim.color = c;
            var hex = SheetText(p, "#" + ColorUtility.ToHtmlStringRGBA(c), 34, 0.32f, 0.70f, 0.94f, 0.86f, TextAnchor.MiddleLeft, true);
            var sliders = new Slider[4]; bool lock_ = false;
            void Repaint() { pim.color = c; hex.text = "#" + ColorUtility.ToHtmlStringRGBA(c); }
            string[] names = { "RED", "GREEN", "BLUE", "SEE-THROUGH" }; Color[] cols = { Color.red, new Color(0.1f, 0.7f, 0.1f), Color.blue, Color.gray };
            for (int i = 0; i < 4; i++)
            {
                int k = i; float y1 = 0.66f - i * 0.085f;
                SheetText(p, names[i], 20, 0.04f, y1 - 0.075f, 0.24f, y1, TextAnchor.MiddleLeft);
                float val = k == 0 ? c.r : k == 1 ? c.g : k == 2 ? c.b : c.a;
                sliders[i] = MakeSlider(p, 0.25f, y1 - 0.08f, 0.94f, y1, 0f, 255f, val * 255f, true, cols[i], x =>
                {
                    if (lock_) return; float f = x / 255f; if (k == 0) c.r = f; else if (k == 1) c.g = f; else if (k == 2) c.b = f; else c.a = f; Repaint();
                });
            }
            // palette
            for (int i = 0; i < Palette.Length; i++)
            {
                var pal = Palette[i]; int col = i % 7, row = i / 7;
                var sw = new GameObject("Swatch", typeof(RectTransform), typeof(Image), typeof(Button)); sw.transform.SetParent(p, false);
                Place((RectTransform)sw.transform, 0.05f + col * 0.13f, 0.215f - row * 0.095f, 0.05f + col * 0.13f + 0.115f, 0.215f - row * 0.095f + 0.082f);
                ColorUtility.TryParseHtmlString(pal[1], out var pc); sw.GetComponent<Image>().color = pc;
                sw.GetComponent<Button>().onClick.AddListener(() =>
                {
                    c = pc; lock_ = true; sliders[0].value = c.r * 255f; sliders[1].value = c.g * 255f; sliders[2].value = c.b * 255f; sliders[3].value = c.a * 255f; lock_ = false; Repaint();
                });
            }
            SheetButton(p, "OK", 0.05f, 0.0f, 0.3f, 0.085f, () => { CloseSheet(); onSet(c); }, 28);
            SheetButton(p, "CANCEL", 0.32f, 0.0f, 0.62f, 0.085f, CloseSheet, 28);
            if (hasOriginal) SheetButton(p, "ORIGINAL", 0.64f, 0.0f, 0.95f, 0.085f, () => { CloseSheet(); onReset(); }, 28);
        }

        // ============================================================ vectors: one slider per axis
        private void VectorSheet(string title, string[] axes, float[] start, float[] refs, float lo, float hi, string original, Action<float[]> onSet, Action onReset)
        {
            var p = OpenSheet(title); var v = (float[])start.Clone(); int n = axes.Length;
            if (!string.IsNullOrEmpty(original)) SheetText(p, "original: " + original, 24, 0.1f, 0.77f, 0.9f, 0.85f);
            for (int i = 0; i < n; i++)
            {
                int k = i; float y1 = 0.74f - i * 0.2f; var (mn, mx) = SensibleRange(refs[i], lo, hi);
                SheetText(p, axes[i], 28, 0.03f, y1 - 0.14f, 0.12f, y1, TextAnchor.MiddleCenter, true);
                var val = SheetText(p, F(v[i]), 30, 0.80f, y1 - 0.14f, 0.97f, y1, TextAnchor.MiddleCenter, true);
                MakeSlider(p, 0.13f, y1 - 0.14f, 0.79f, y1, mn, mx, v[i], false, SheetGreen, x => { v[k] = x; val.text = F(x); });
            }
            SheetButton(p, "OK", 0.05f, 0.04f, 0.32f, 0.16f, () => { CloseSheet(); onSet(v); }, 32);
            SheetButton(p, "CANCEL", 0.34f, 0.04f, 0.64f, 0.16f, CloseSheet, 32);
            SheetButton(p, "ORIGINAL", 0.66f, 0.04f, 0.95f, 0.16f, () => { CloseSheet(); onReset(); }, 28);
        }

        // ============================================================ helpers for rules: a number with a slider
        private void RuleNumber(string title, string current, float min, float max, bool whole, float fallback, Action<string> set)
        {
            float v = Num(current, fallback);
            NumberSheet(title, v, min, max, whole, null, x => set(whole ? Mathf.RoundToInt(x).ToString(CultureInfo.InvariantCulture) : F(x)), () => set(whole ? Mathf.RoundToInt(fallback).ToString(CultureInfo.InvariantCulture) : F(fallback)));
        }
    }
}
