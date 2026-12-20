using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Icon-first widgets for the Studio (same look as the game's own editor): rounded white tiles with a green border
    /// (orange when selected), a big picture and a short label. Frames are drawn in code; the icons are
    /// Resources/ModIcons/*.png (plain textures, turned into sprites on first use).
    /// </summary>
    public static class VisualKit
    {
        public static readonly Color Green = new Color(0.07f, 0.55f, 0.12f), Orange = new Color(0.85f, 0.42f, 0.10f), Blue = new Color(0.12f, 0.45f, 0.80f);
        private static readonly Dictionary<string, Sprite> frames = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> glyphs = new Dictionary<string, Sprite>();

        /// <summary>kind: "n" normal (green), "s" selected (orange), "b" navigation (blue), "r" rail (orange-brown).</summary>
        public static Sprite Frame(string kind)
        {
            if (frames.TryGetValue(kind, out var cached) && cached != null) return cached;
            Color border = kind == "s" ? Orange : kind == "b" ? Blue : kind == "r" ? new Color(0.80f, 0.55f, 0.15f) : Green;
            const int S = 48; const float R = 11f, B = 4f;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float px0 = Mathf.Abs(x + 0.5f - S * 0.5f) - (S * 0.5f - R), py0 = Mathf.Abs(y + 0.5f - S * 0.5f) - (S * 0.5f - R);
                    float d = new Vector2(Mathf.Max(px0, 0f), Mathf.Max(py0, 0f)).magnitude + Mathf.Min(Mathf.Max(px0, py0), 0f) - R;
                    float a = Mathf.Clamp01(0.5f - d);
                    float inner = Mathf.Clamp01(-d - B + 0.5f);
                    var c = Color.Lerp(border, Color.white, inner); c.a = a;
                    px[y * S + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
            frames[kind] = sp; return sp;
        }

        public static Sprite Glyph(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (glyphs.TryGetValue(name, out var cached) && cached != null) return cached;
            var tex = Resources.Load<Texture2D>("ModIcons/" + name) ?? Resources.Load<Texture2D>("ModIcons/Studio/" + name);
            if (tex == null) { glyphs[name] = null; return null; }
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            glyphs[name] = sp; return sp;
        }

        /// <summary>Picture from the Level Studio icon set (Resources/ModIcons/Studio) for a game entity or object id, or null.</summary>
        public static Sprite StudioIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var sb = new System.Text.StringBuilder();
            foreach (var ch in id.ToLowerInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            var k = sb.ToString(); if (k.Length == 0) return null;
            if (k == "firstprize") k = "prize";
            foreach (var pre in new[] { "npc_", "object_", "door_", "activity_", "light_", "window_", "structure_" })
            { var s = Glyph(pre + k); if (s != null) return s; }
            if (k.StartsWith("door")) return Glyph("door_standard");
            if (k.Contains("notebook")) return Glyph("activity_notebook");
            if (k.Contains("locker")) return Glyph("object_bluelocker");
            if (k.Contains("light")) return Glyph("light");
            if (k.Contains("window")) return Glyph("window_standard");
            if (k.Contains("desk")) return Glyph("object_desk");
            if (k.Contains("chair")) return Glyph("object_chair");
            if (k.Contains("table")) return Glyph("object_cafeteriatable");
            if (k.Contains("plant")) return Glyph("object_plant");
            if (k.Contains("elevator") || k.Contains("exit")) return Glyph("exit_elevator");
            if (k.Contains("vent")) return Glyph("structure_vent");
            return null;
        }

        public static Sprite FromTexture(Texture2D tex) =>
            tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);

        /// <summary>One tile: picture on top, short label under it. onClick may be null (then attach your own handler).</summary>
        public static GameObject Tile(Transform parent, Font font, Sprite icon, string label, string frameKind, Action onClick, Sprite badge = null, int labelSize = 18)
        {
            var go = new GameObject("Tile", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var frame = go.GetComponent<Image>(); frame.sprite = Frame(frameKind); frame.type = Image.Type.Sliced; frame.color = Color.white;
            var b = go.GetComponent<Button>(); b.targetGraphic = frame; b.transition = Selectable.Transition.ColorTint;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(0.92f, 0.97f, 1f); cb.pressedColor = new Color(0.72f, 0.84f, 0.95f);
            cb.selectedColor = Color.white; cb.fadeDuration = 0.05f; b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());

            bool hasLabel = !string.IsNullOrEmpty(label);
            var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(go.transform, false);
            var im = ig.GetComponent<Image>(); im.sprite = icon; im.preserveAspect = true; im.raycastTarget = false; im.enabled = icon != null;
            var irt = (RectTransform)ig.transform; irt.anchorMin = new Vector2(0.14f, hasLabel ? 0.36f : 0.14f); irt.anchorMax = new Vector2(0.86f, 0.92f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;

            if (hasLabel)
            {
                var t = StudioKit.MakeText(go.transform, font, label, labelSize, TextAnchor.MiddleCenter);
                var trt = (RectTransform)t.transform; trt.anchorMin = new Vector2(0.04f, 0.03f); trt.anchorMax = new Vector2(0.96f, 0.36f); trt.offsetMin = trt.offsetMax = Vector2.zero;
            }
            if (badge != null)
            {
                var bg = new GameObject("Badge", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(go.transform, false);
                var bi = bg.GetComponent<Image>(); bi.sprite = badge; bi.preserveAspect = true; bi.raycastTarget = false;
                var brt = (RectTransform)bg.transform; brt.anchorMin = new Vector2(0.64f, 0.66f); brt.anchorMax = new Vector2(0.98f, 1.0f); brt.offsetMin = brt.offsetMax = Vector2.zero;
            }
            return go;
        }

        /// <summary>Wrapping grid of tiles inside a vertical list.</summary>
        public static Transform Grid(Transform parent, float cellW = 124f, float cellH = 140f)
        {
            var go = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
            go.transform.SetParent(parent, false);
            var g = go.GetComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(cellW, cellH); g.spacing = new Vector2(8, 8); g.padding = new RectOffset(4, 4, 4, 4);
            g.startCorner = GridLayoutGroup.Corner.UpperLeft; g.startAxis = GridLayoutGroup.Axis.Horizontal; g.childAlignment = TextAnchor.UpperLeft;
            g.constraint = GridLayoutGroup.Constraint.Flexible;
            return go.transform;
        }
    }

    /// <summary>Keeps the scroll position when a screen is rebuilt after a tap (instead of jumping back to the top).</summary>
    public static class ScrollKeep
    {
        /// <summary>Position to restore: the old one if the screen is the same (same key), else 0.</summary>
        public static float Take(Transform body, string key, ref string lastKey)
        {
            float y = 0f;
            var all = body.GetComponentsInChildren<ScrollRect>();
            if (all.Length > 0 && key == lastKey) { var old = all[all.Length - 1]; if (old != null && old.content != null) y = old.content.anchoredPosition.y; }
            lastKey = key; return y;
        }

        public static void Restore(MonoBehaviour host, ScrollRect sr, float y)
        {
            if (y <= 1f || host == null || !host.isActiveAndEnabled) return;
            var cg = sr.gameObject.GetComponent<CanvasGroup>() ?? sr.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;                                   // hidden for the two frames the layout needs, so there is no flash at the top
            host.StartCoroutine(Run(sr, cg, y));
        }

        private static IEnumerator Run(ScrollRect sr, CanvasGroup cg, float y)
        {
            yield return null; yield return null;
            if (sr == null) yield break;
            Canvas.ForceUpdateCanvases();
            if (sr.content != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                float max = Mathf.Max(0f, sr.content.rect.height - ((RectTransform)sr.viewport).rect.height);
                sr.velocity = Vector2.zero;
                sr.content.anchoredPosition = new Vector2(sr.content.anchoredPosition.x, Mathf.Clamp(y, 0f, max));
            }
            if (cg != null) cg.alpha = 1f;
        }
    }
}
