using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>Makes one rectangle of the screen mock-up draggable: drag the box to move it, drag the little corner to resize it.</summary>
    public class ScreenDragItem : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action onSelect; public Action<Vector2> onMoved, onResized; public bool resizeHandle; public RectTransform moveTarget;
        private Vector2 total; private Canvas canvas;

        public void OnPointerClick(PointerEventData e) { if (!resizeHandle) onSelect?.Invoke(); }
        public void OnBeginDrag(PointerEventData e) { total = Vector2.zero; canvas = GetComponentInParent<Canvas>(); if (!resizeHandle) onSelect?.Invoke(); }
        public void OnDrag(PointerEventData e)
        {
            float k = canvas != null ? 1f / Mathf.Max(0.0001f, canvas.scaleFactor) : 1f; var d = e.delta * k; total += d;
            if (resizeHandle) { var r = moveTarget; r.sizeDelta = new Vector2(Mathf.Max(6f, r.sizeDelta.x + d.x), Mathf.Max(6f, r.sizeDelta.y - d.y)); r.anchoredPosition += new Vector2(0, d.y); }
            else moveTarget.anchoredPosition += d;
        }
        public void OnEndDrag(PointerEventData e) { if (resizeHandle) onResized?.Invoke(total); else onMoved?.Invoke(total); }
    }

    /// <summary>
    /// The screen editor: a 16:9 picture of the game's screen with every piece of the interface as a box.
    /// Tap a box to select it, drag it to move it, drag its corner to resize it. Colour, text, size and hide / show are buttons below.
    /// </summary>
    public partial class ModCreatorUI
    {
        private string scCanvas = "Hud", scSel;
        private static readonly string[][] ScreenNames = { new[] { "Hud", "IN GAME" }, new[] { "PauseMenu", "PAUSE MENU" }, new[] { "JumpRope", "JUMP ROPE" }, new[] { "HighScore", "HIGH SCORE" } };

        private TweakOverride TweakOf(string target, string comp, string member) =>
            (m.tweaks ?? new TweakOverride[0]).FirstOrDefault(x => x.target == target && x.component == comp && x.member == member);

        private bool ReadVec2(TweakTargetInfo t, string comp, string member, out Vector2 v)
        {
            v = Vector2.zero; var s = TweakOf(t.id, comp, member)?.value ?? t.DefaultOf(comp, member);
            if (s == null || !TweakEngine.TryParse(new TweakMember { Kind = TweakKind.Vector2 }, s, out var o)) return false;
            v = (Vector2)o; return true;
        }

        private Vector2 CurAp(TweakTargetInfo t) { var o = TweakOf(t.id, "RectTransform", "anchoredPosition"); return o != null && ReadVec2(t, "RectTransform", "anchoredPosition", out var v) ? v : new Vector2(t.apx, t.apy); }
        private Vector2 CurSd(TweakTargetInfo t) { var o = TweakOf(t.id, "RectTransform", "sizeDelta"); return o != null && ReadVec2(t, "RectTransform", "sizeDelta", out var v) ? v : new Vector2(t.sdx, t.sdy); }

        /// <summary>Where the box sits on screen after the mod's changes: moving shifts it, resizing grows it.</summary>
        private Rect ScreenRectOf(TweakTargetInfo t)
        {
            float x = t.rx, y = t.ry, w = t.rw, h = t.rh;
            if (ReadVec2(t, "RectTransform", "anchoredPosition", out var ap)) { x += ap.x - t.apx; y += ap.y - t.apy; }
            if (ReadVec2(t, "RectTransform", "sizeDelta", out var sd))
            {
                float dw = sd.x - t.sdx, dh = sd.y - t.sdy; w += dw; h += dh;
                x -= dw * t.pvx; y -= dh * t.pvy;
            }
            return new Rect(x, y, w, h);
        }

        private void VisScreen(Transform l)
        {
            Heading(l, "The screen: drag things around");
            var tabs = VisualKit.Grid(l, 128f, 70f);
            foreach (var n in ScreenNames) { var nn = n; Tile(tabs, "picture", n[1], scCanvas == n[0] ? "s" : "n", () => { scCanvas = nn[0]; scSel = null; Rebuild(); }, null, 14); }
            Tile(tabs, "arrow_l", "ALL GROUPS", "b", () => { tkGroup = null; scSel = null; Rebuild(); }, null, 14);

            var items = TweakCatalog.Targets.Where(t => t.group == "screen" && t.hasRect && t.canvas == scCanvas && !t.IsCanvasRoot && t.rw < t.cw * 1.4f && t.rh > 0.5f && t.rw > 0.5f).ToList();
            var cvs = TweakCatalog.Targets.FirstOrDefault(t => t.group == "screen" && t.hasRect && t.canvas == scCanvas);
            float cw = cvs != null ? cvs.cw : 640f, ch = cvs != null ? cvs.ch : 360f;

            const float W = 720f, H = 405f;
            var holder = new GameObject("MockHolder", typeof(RectTransform), typeof(LayoutElement)); holder.transform.SetParent(l, false);
            var le = holder.GetComponent<LayoutElement>(); le.minHeight = le.preferredHeight = H + 16f;
            var mock = new GameObject("Screen", typeof(RectTransform), typeof(Image), typeof(RectMask2D)); mock.transform.SetParent(holder.transform, false);
            var mr = (RectTransform)mock.transform; mr.anchorMin = mr.anchorMax = new Vector2(0.5f, 0.5f); mr.sizeDelta = new Vector2(W, H);
            mock.GetComponent<Image>().color = new Color(0.10f, 0.10f, 0.16f, 1f);
            var hint = StudioKit.MakeText(mock.transform, skin.font, "(the game's screen)", 22, TextAnchor.MiddleCenter); hint.color = new Color(1, 1, 1, 0.25f); hint.raycastTarget = false;
            Place((RectTransform)hint.transform, 0, 0, 1, 1);

            foreach (var t in items.OrderByDescending(x => x.rw * x.rh))
            {
                var tt = t; var r = ScreenRectOf(t); bool sel = scSel == t.id; bool hidden = TweakOf(t.id, "GameObject", "active")?.value == "false";
                bool changed = (m.tweaks ?? new TweakOverride[0]).Any(x => x.target == tt.id);
                var go = new GameObject(t.label, typeof(RectTransform), typeof(Image), typeof(Outline)); go.transform.SetParent(mock.transform, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0, 1);
                rt.anchoredPosition = new Vector2(r.x / cw * W, (r.y + r.height) / ch * H); rt.sizeDelta = new Vector2(r.width / cw * W, r.height / ch * H);
                var img = go.GetComponent<Image>();
                img.color = sel ? new Color(1f, 0.6f, 0.1f, 0.55f) : hidden ? new Color(0.5f, 0.5f, 0.5f, 0.15f) : new Color(0.2f, 0.75f, 0.3f, 0.28f);
                var ol = go.GetComponent<Outline>(); ol.effectColor = sel ? new Color(1f, 0.85f, 0.2f, 1f) : changed ? new Color(1f, 0.5f, 0f, 1f) : new Color(1, 1, 1, 0.55f); ol.effectDistance = new Vector2(sel ? 3f : 1.5f, sel ? 3f : 1.5f);
                var lab = StudioKit.MakeText(go.transform, skin.font, Cut(t.label.Split('/').Last().Trim(), 16), 16, TextAnchor.MiddleCenter); lab.color = Color.white; lab.raycastTarget = false;
                Place((RectTransform)lab.transform, 0, 0, 1, 1);
                var drag = go.AddComponent<ScreenDragItem>(); drag.moveTarget = rt; drag.onSelect = () => { if (scSel != tt.id) { scSel = tt.id; Rebuild(); } };
                drag.onMoved = d => MoveOnScreen(tt, d, cw, W, ch, H);
                if (sel)
                {
                    var hnd = new GameObject("Resize", typeof(RectTransform), typeof(Image)); hnd.transform.SetParent(go.transform, false);
                    var hr = (RectTransform)hnd.transform; hr.anchorMin = hr.anchorMax = new Vector2(1, 0); hr.pivot = new Vector2(1, 0); hr.sizeDelta = new Vector2(26, 26); hr.anchoredPosition = Vector2.zero;
                    hnd.GetComponent<Image>().color = SheetOrange;
                    var rd = hnd.AddComponent<ScreenDragItem>(); rd.resizeHandle = true; rd.moveTarget = rt; rd.onResized = d => ResizeOnScreen(tt, d, cw, W, ch, H);
                }
            }

            if (scSel == null) { Line(l, "Tap a box, then drag it. Drag the orange corner to make it bigger or smaller.", null); return; }
            var cur = TweakCatalog.Find(scSel); if (cur == null) { scSel = null; return; }
            Heading(l, Cut(cur.label.Replace(" / ", " > "), 40));
            var g = VisualKit.Grid(l, 124f, 120f);
            bool hid = TweakOf(cur.id, "GameObject", "active")?.value == "false";
            Tile(g, hid ? "play" : "check", hid ? "SHOW IT" : "HIDE IT", hid ? "s" : "n", () => SetTweak(cur.id, "GameObject", "active", hid ? null : "false"), null, 16);
            Tile(g, "plus", "BIGGER", "n", () => ScaleOnScreen(cur, 1.2f), null, 16);
            Tile(g, "undo", "SMALLER", "n", () => ScaleOnScreen(cur, 1f / 1.2f), null, 16);
            string colorComp = cur.comps.Contains("TMP_Text") ? "TMP_Text" : cur.comps.Contains("Image") ? "Image" : cur.comps.Contains("RawImage") ? "RawImage" : null;
            if (colorComp != null) Tile(g, "picture", "COLOUR", TweakOf(cur.id, colorComp, "color") != null ? "s" : "n", () => EditTweak(cur, colorComp, TweakEngine.Member(colorComp, "color"), TweakOf(cur.id, colorComp, "color")), null, 16);
            if (cur.comps.Contains("TMP_Text")) Tile(g, "text", "TEXT", TweakOf(cur.id, "TMP_Text", "text") != null ? "s" : "n", () => EditTweak(cur, "TMP_Text", TweakEngine.Member("TMP_Text", "text"), TweakOf(cur.id, "TMP_Text", "text")), null, 16);
            if (cur.comps.Contains("TMP_Text")) Tile(g, "gear", "TEXT SIZE", TweakOf(cur.id, "TMP_Text", "fontSize") != null ? "s" : "n", () => EditTweak(cur, "TMP_Text", TweakEngine.Member("TMP_Text", "fontSize"), TweakOf(cur.id, "TMP_Text", "fontSize")), null, 14);
            Tile(g, "gear", "MORE SETTINGS", "b", () => { tkGroup = "screen"; tkTarget = cur.id; Rebuild(); }, null, 13);
            int mine = (m.tweaks ?? new TweakOverride[0]).Count(x => x.target == cur.id);
            if (mine > 0) Tile(g, "trash", "PUT BACK (" + mine + ")", "n", () => { m.tweaks = m.tweaks.Where(x => x.target != cur.id).ToArray(); Commit(); }, null, 14);
        }

        private void MoveOnScreen(TweakTargetInfo t, Vector2 deltaMock, float cw, float W, float ch, float H)
        {
            var ap = CurAp(t);
            var np = new Vector2(ap.x + deltaMock.x / W * cw, ap.y + deltaMock.y / H * ch);
            SetTweak(t.id, "RectTransform", "anchoredPosition", TweakEngine.Format(new Vector2(Mathf.Round(np.x * 10f) / 10f, Mathf.Round(np.y * 10f) / 10f)));
            scSel = t.id;
        }

        private void ResizeOnScreen(TweakTargetInfo t, Vector2 deltaMock, float cw, float W, float ch, float H)
        {
            var sd = CurSd(t); var ap = CurAp(t);
            float dw = deltaMock.x / W * cw, dh = -deltaMock.y / H * ch;                         // dragging the corner down (negative y) makes it taller
            var nsd = new Vector2(Mathf.Max(1f, sd.x + dw), Mathf.Max(1f, sd.y + dh));
            float realDw = nsd.x - sd.x, realDh = nsd.y - sd.y;
            var nap = new Vector2(ap.x + realDw * t.pvx, ap.y - realDh * (1f - t.pvy));         // keep the top-left corner where it is
            var list = (m.tweaks ?? new TweakOverride[0]).Where(x => !(x.target == t.id && x.component == "RectTransform" && (x.member == "sizeDelta" || x.member == "anchoredPosition"))).ToList();
            list.Add(new TweakOverride { target = t.id, component = "RectTransform", member = "sizeDelta", value = TweakEngine.Format(new Vector2(Mathf.Round(nsd.x * 10f) / 10f, Mathf.Round(nsd.y * 10f) / 10f)) });
            list.Add(new TweakOverride { target = t.id, component = "RectTransform", member = "anchoredPosition", value = TweakEngine.Format(new Vector2(Mathf.Round(nap.x * 10f) / 10f, Mathf.Round(nap.y * 10f) / 10f)) });
            m.tweaks = list.ToArray(); scSel = t.id; Commit();
        }

        private void ScaleOnScreen(TweakTargetInfo t, float k)
        {
            var sd = CurSd(t); var ap = CurAp(t);
            var r = ScreenRectOf(t); float nw = Mathf.Max(2f, r.width * k), nh = Mathf.Max(2f, r.height * k);
            var nsd = new Vector2(sd.x + (nw - r.width), sd.y + (nh - r.height));
            var nap = new Vector2(ap.x + (nw - r.width) * (t.pvx - 0.5f), ap.y + (nh - r.height) * (t.pvy - 0.5f));        // grow around the centre
            var list = (m.tweaks ?? new TweakOverride[0]).Where(x => !(x.target == t.id && x.component == "RectTransform" && (x.member == "sizeDelta" || x.member == "anchoredPosition"))).ToList();
            list.Add(new TweakOverride { target = t.id, component = "RectTransform", member = "sizeDelta", value = TweakEngine.Format(nsd) });
            list.Add(new TweakOverride { target = t.id, component = "RectTransform", member = "anchoredPosition", value = TweakEngine.Format(nap) });
            m.tweaks = list.ToArray(); scSel = t.id; Commit();
        }
    }
}
