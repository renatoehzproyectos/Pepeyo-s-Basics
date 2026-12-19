using System;
using System.Globalization;
using System.Linq;
using Pepeyo.Modding.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>Touch-friendly overlay of the Map Editor: top toolbar + side panel (bottom panel in portrait), game fonts and style.</summary>
    public class MapEditorUI : MonoBehaviour
    {
        private MapEditorController c;
        private ModUISkin skin;
        private RectTransform side, bar, listHolder;
        private Text status;
        private bool lastLandscape = true;
        private static readonly float[] Steps = { 0.1f, 0.25f, 0.5f, 1f, 2f, 5f };

        public static void Create(MapEditorController controller)
        {
            var skin = ModUISkin.Load();
            if (skin == null) { Debug.LogError("[MapEditor] Resources/ModUISkin.asset missing."); return; }
            var go = new GameObject("MapEditorUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 0.5f;
            if (EventSystem.current == null) { var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)); es.transform.SetParent(go.transform.parent); }
            var ui = go.AddComponent<MapEditorUI>(); ui.c = controller; ui.skin = skin;
            controller.RegisterCanvas(canvas);
            ui.Build();
        }

        private void Build()
        {
            // toolbar over the viewport
            bar = Panel("Toolbar", new Color(1, 1, 1, 0.88f));
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.spacing = 10; h.padding = new RectOffset(10, 10, 4, 4);
            Tool("< BACK", () => c.Exit(false));
            Tool("TOP VIEW", c.TopView);
            Tool("RESET VIEW", c.ResetView);
            Tool("FOCUS", c.FocusSelected);
            var ceiling = Tool("CEILING", c.ToggleCeiling); ceilingLabel = ceiling.GetComponentInChildren<Text>();
            side = Panel("Side", new Color(1, 1, 1, 0.95f));
            var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)); frame.transform.SetParent(side, false);
            frame.GetComponent<Image>().color = Color.black; frame.GetComponent<Image>().raycastTarget = false;
            var frt = (RectTransform)frame.transform; frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(0, 1); frt.pivot = new Vector2(0, 0.5f); frt.sizeDelta = new Vector2(3, 0);
            listHolder = new GameObject("Holder", typeof(RectTransform)).GetComponent<RectTransform>();
            listHolder.SetParent(side, false); Anchor(listHolder, 0.01f, 0.07f, 1f, 1f);
            var st = StudioKit.MakeText(side, skin.font, "", 24, TextAnchor.MiddleLeft); status = st; Anchor((RectTransform)st.transform, 0.03f, 0f, 0.97f, 0.07f);
            c.Changed += Refresh;
            ApplyLayout(true); Refresh();
        }

        private Text ceilingLabel;

        private void OnDestroy() { if (c != null) c.Changed -= Refresh; }

        private void Update()
        {
            bool landscape = Screen.width >= Screen.height;
            if (landscape != lastLandscape) ApplyLayout(landscape);
        }

        private void ApplyLayout(bool landscape)
        {
            lastLandscape = landscape;
            if (landscape) { Anchor(bar, 0.005f, 0.92f, 0.60f, 0.995f); Anchor(side, 0.62f, 0f, 1f, 1f); }
            else { Anchor(bar, 0.005f, 0.93f, 0.995f, 0.995f); Anchor(side, 0f, 0f, 1f, 0.5f); }
        }

        private void Say(string s) { if (status != null) status.text = s; }

        // ====================================================================== side panel
        private void Refresh()
        {
            if (ceilingLabel != null) ceilingLabel.text = "CEILING: " + (c.CeilingHidden ? "HIDDEN" : "SHOWN");
            foreach (Transform t in listHolder) Destroy(t.gameObject);
            var l = NewList();
            Heading(l, "Map editor" + (string.IsNullOrEmpty(c.ModName) ? "" : "  -  " + c.ModName));
            bool picking = !string.IsNullOrEmpty(MapEditorSession.PickRuleId);
            if (picking) Line(l, "Pick the place for the spawn/teleport of your rule.", null);

            if (c.Point.HasValue)
            {
                var txt = MapEditorController.Fmt(c.Point.Value);
                Heading(l, "POINT");
                Line(l, txt, null, true, 1);
                Line(l, "+ COPY COORDINATES", () => { WebFileSystem.CopyText(txt); Say("Copied: " + txt); }, true, 1);
                if (picking) Line(l, "+ USE THESE COORDINATES AND GO BACK", () =>
                {
                    var r = c.UsePointForRule(); Say(r.Message);
                    if (r.Ok) c.Exit(true);
                }, true, 1);
            }
            else if (c.Selected == null)
            {
                Line(l, "Tap the map to pick a point or an object.", null);
                Line(l, "One finger drag: look around.  Pinch: zoom.  Two fingers: move.", null);
            }

            if (c.Selected != null) ObjectSection(l);
            ChangesSection(l);
            Line(l, "+ SAVE NOW" + (c.Dirty ? "   (unsaved changes)" : ""), () => { var r = c.Save(); Say(r.Ok ? "Saved to " + c.ModName : r.Message); Refresh(); }, true);
        }

        private void ObjectSection(Transform l)
        {
            var t = c.Selected; var id = t.GetComponent<EntityId>();
            Heading(l, "OBJECT:  " + t.name);
            Line(l, ShortPath(MapPath.Of(t)), null, false, 1);
            if (id != null) Line(l, "Entity id:  " + id.Id + (id.IsEntity ? "  (character)" : ""), null, false, 1);
            Line(l, "Position:  " + MapEditorController.Fmt(t.position) + "   (tap to type)", () => Ask("Position x, y, z:", MapEditorController.Fmt(t.position), v =>
            {
                var p = v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 3 && F(p[0], out var x) && F(p[1], out var y) && F(p[2], out var z)) c.SetPosition(new Vector3(x, y, z)); else Say("Type three numbers, like: 10, 0, -25");
            }), false, 1);
            Line(l, "Rotation Y:  " + t.eulerAngles.y.ToString("0.#", CultureInfo.InvariantCulture) + "   (tap to type)", () => Ask("Rotation Y in degrees:", t.eulerAngles.y.ToString("0.#", CultureInfo.InvariantCulture), v =>
            { if (F(v, out var deg)) c.RotateY(deg - t.eulerAngles.y); }), false, 1);
            if (t.parent != null) Line(l, "+ SELECT PARENT  (" + t.parent.name + ")", c.SelectParent, true, 1);

            Line(l, "+ MOVE WITH FINGER:  " + (c.MoveMode ? "ON  (drag on the map)" : "off"), () => { c.MoveMode = !c.MoveMode; Refresh(); }, true, 1);
            Row(l, new[] { "X-", "X+", "Y-", "Y+", "Z-", "Z+" }, i =>
            {
                var d = new[] { Vector3.left, Vector3.right, Vector3.down, Vector3.up, Vector3.back, Vector3.forward }[i];
                c.Nudge(d * c.Step);
            });
            Line(l, "Step:  " + c.Step.ToString("0.##", CultureInfo.InvariantCulture) + " m   (tap to change)", () =>
            {
                int i = Array.IndexOf(Steps, c.Step); c.Step = Steps[(i + 1) % Steps.Length]; Refresh();
            }, false, 1);
            Row(l, new[] { "ROTATE LEFT", "ROTATE RIGHT" }, i => c.RotateY(i == 0 ? -15f : 15f));
            Line(l, "+ " + (t.gameObject.activeSelf ? "HIDE" : "SHOW") + " THIS OBJECT", c.ToggleActive, true, 1);
            Line(l, "+ BLOCK AI PATHS:  " + (c.BlocksAI ? "ON" : "off") + "   (Baldi and co. walk around it)", c.ToggleBlockAI, true, 1);
            Line(l, "+ RESET THIS OBJECT", c.ResetSelected, true, 1);

            if (id != null)
            {
                var props = ExposedProperties.List(t.gameObject);
                Heading(l, "PROPERTIES  (tap to change)");
                if (props.Count == 0) Line(l, "(none exposed)", null, false, 1);
                foreach (var p in props)
                {
                    var pp = p; ExposedProperties.TryGet(t.gameObject, p.Key, out var cur);
                    var curText = cur is float f ? f.ToString("0.###", CultureInfo.InvariantCulture) : cur is bool b ? (b ? "true" : "false") : Convert.ToString(cur, CultureInfo.InvariantCulture);
                    Line(l, p.Label + "  =  " + curText, () => Ask(pp.Label + " (" + pp.Key + "):", curText, v => { if (!c.SetEntityProperty(pp.Key, v.Trim())) Say("That value is not valid."); }), false, 1);
                }
            }
        }

        private void ChangesSection(Transform l)
        {
            var patches = c.Patches.ToList(); var props = c.PropertyEdits.ToList();
            Heading(l, "CHANGES IN THIS MOD  (" + (patches.Count + props.Count) + ")");
            if (patches.Count + props.Count == 0) Line(l, "(none yet)", null, false, 1);
            foreach (var p in patches)
            {
                var path = p.path;
                var what = (p.move ? "moved " : "") + (p.rotate ? "rotated " : "") + (p.active == 0 ? "hidden " : p.active == 1 ? "shown " : "") + (p.blockAI ? "blocks-AI" : "");
                Line(l, ShortPath(path) + "  -  " + what.Trim(), () => c.SelectPath(path), false, 1);
            }
            foreach (var p in props)
            {
                var pp = p;
                Line(l, p.entity + "." + p.key + " = " + p.value + "   [remove]", () => c.RemovePropertyEdit(pp.entity, pp.key), false, 1);
            }
        }

        private static string ShortPath(string path)
        {
            var parts = path.Split('/'); return parts.Length <= 3 ? path : ".../" + parts[parts.Length - 3] + "/" + parts[parts.Length - 2] + "/" + parts[parts.Length - 1];
        }

        private static bool F(string s, out float f) => float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f);
        private void Ask(string title, string def, Action<string> done) => TextPrompt.Ask(skin, transform, title, def, done);

        // ====================================================================== widgets
        private RectTransform Panel(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(transform, false);
            go.GetComponent<Image>().color = color; return (RectTransform)go.transform;
        }

        private GameObject Tool(string label, Action click)
        {
            var b = StudioKit.TextButton(bar, skin.font, label, 24, TextAnchor.MiddleCenter, 0, click);
            return b;
        }

        private Transform NewList()
        {
            var scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(Image));
            scroll.transform.SetParent(listHolder, false);
            var srt = (RectTransform)scroll.transform; Anchor(srt, 0, 0, 1, 1); scroll.GetComponent<Image>().color = new Color(1, 1, 1, 0.01f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            var crt = (RectTransform)content.transform; crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1); crt.offsetMin = crt.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>(); v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 2; v.padding = new RectOffset(10, 10, 6, 20);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.GetComponent<ScrollRect>(); sr.content = crt; sr.viewport = srt; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;
            return content.transform;
        }

        private void Heading(Transform l, string text)
        {
            var t = StudioKit.MakeText(l, skin.font, text, 28, TextAnchor.MiddleLeft, true);
            var le = t.gameObject.AddComponent<LayoutElement>(); le.minHeight = 50; le.preferredHeight = 50;
        }

        private void Line(Transform l, string text, Action click, bool emphasis = false, int indent = 0)
        {
            GameObject go;
            if (click != null) go = StudioKit.TextButton(l, skin.font, text, 24, TextAnchor.MiddleLeft, indent * 24f, click, emphasis);
            else { var t = StudioKit.MakeText(l, skin.font, new string(' ', indent * 3) + text, 24, TextAnchor.MiddleLeft, emphasis); go = t.gameObject; }
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 46; le.preferredHeight = 46;
        }

        private void Row(Transform l, string[] labels, Action<int> click)
        {
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement)); row.transform.SetParent(l, false);
            var h = row.GetComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.spacing = 8; h.padding = new RectOffset(24, 0, 0, 0);
            var le = row.GetComponent<LayoutElement>(); le.minHeight = 56; le.preferredHeight = 56;
            for (int i = 0; i < labels.Length; i++) { int idx = i; StudioKit.TextButton(row.transform, skin.font, labels[i], 24, TextAnchor.MiddleCenter, 0, () => click(idx), true); }
        }

        private static void Anchor(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
