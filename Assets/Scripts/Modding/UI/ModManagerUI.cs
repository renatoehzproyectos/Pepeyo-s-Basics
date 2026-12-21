using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Mod Manager screen, built at runtime from the game's own art (Back button, COMIC font) plus the
    /// new buttons drawn in the same style. Layout follows the wireframe: Import / Mod Creator on top,
    /// scrolling mod list on the left, details panel on the right.
    /// </summary>
    public class ModManagerUI : MonoBehaviour
    {
        public const string ObjectName = "PepeyoModManager";
        private ModUISkin skin;
        private RectTransform listContent;
        private Text status, detailTitle, filterLabel;
        private RectTransform detailContent;
        private int filter;                       // 0 all, 1 enabled, 2 disabled
        private bool showCheck;
        private static readonly string[] FilterNames = { "ALL", "ENABLED", "DISABLED" };
        private string selectedId; private bool deleteArmed;

        public static void Open(Transform anyUnderCanvas)
        {
            var skin = ModUISkin.Load();
            if (skin == null) { Debug.LogError("[Mods] Resources/ModUISkin.asset missing."); return; }
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anyUnderCanvas;
            var existing = root.Find(ObjectName);
            if (existing != null) { existing.gameObject.SetActive(true); existing.SetAsLastSibling(); existing.GetComponent<ModManagerUI>().Refresh(); return; }
            var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var ui = go.AddComponent<ModManagerUI>();
            ui.skin = skin; ui.Build();
            go.transform.SetAsLastSibling();
        }

        // ================================================================ build
        private void Build()
        {
            var rt = (RectTransform)transform; Stretch(rt);
            GetComponent<Image>().color = Color.white;                                  // same white frame as the menus

            Label("MODS", 0.05f, 0.90f, 0.95f, 1f, 58, TextAnchor.MiddleCenter);
            Btn("Import", skin.importZip, skin.importZipSel, 0.03f, 0.73f, 0.30f, 0.90f, null, true);
            Btn("Creator", skin.modCreator, skin.modCreatorSel, 0.33f, 0.73f, 0.60f, 0.90f, () => ModCreatorUI.Open(transform), false);
            var libBtn = StudioKit.TextButton(transform, skin.font, "ASSET LIBRARY", 24, TextAnchor.MiddleCenter, 0, () => AssetLibraryUI.Open(transform), true);
            Anchor((RectTransform)libBtn.transform, 0.63f, 0.73f, 0.80f, 0.90f);
            var filterBtn = StudioKit.TextButton(transform, skin.font, "SHOW: ALL", 24, TextAnchor.MiddleCenter, 0, () => { filter = (filter + 1) % 3; Refresh(); }, true);
            Anchor((RectTransform)filterBtn.transform, 0.82f, 0.73f, 0.97f, 0.90f); filterLabel = filterBtn.GetComponentInChildren<Text>();
            BuildList(0.03f, 0.13f, 0.50f, 0.72f);
            BuildDetails(0.52f, 0.13f, 0.97f, 0.72f);

            status = Label("", 0.24f, 0.01f, 0.97f, 0.12f, 28, TextAnchor.MiddleLeft);
            Btn("Back", skin.back, skin.backSel, 0.02f, 0.01f, 0.22f, 0.12f, Close, false);
            Refresh();
        }
        private void BuildList(float x0, float y0, float x1, float y1)
        {
            var scroll = new GameObject("List", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scroll.transform.SetParent(transform, false);
            var srt = (RectTransform)scroll.transform; Anchor(srt, x0, y0, x1, y1);
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.04f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            listContent = (RectTransform)content.transform;
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1);
            listContent.offsetMin = listContent.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>();
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 6; v.padding = new RectOffset(8, 8, 8, 8);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.GetComponent<ScrollRect>();
            sr.content = listContent; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40; sr.viewport = srt;
        }

        private void BuildDetails(float x0, float y0, float x1, float y1)
        {
            detailTitle = Label("", x0, y1 - 0.09f, x1, y1, 34, TextAnchor.MiddleLeft);
            var scroll = new GameObject("Details", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scroll.transform.SetParent(transform, false);
            var srt = (RectTransform)scroll.transform; Anchor(srt, x0, y0, x1, y1 - 0.09f);
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.03f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            detailContent = (RectTransform)content.transform;
            detailContent.anchorMin = new Vector2(0, 1); detailContent.anchorMax = new Vector2(1, 1); detailContent.pivot = new Vector2(0.5f, 1);
            detailContent.offsetMin = detailContent.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>();
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 6; v.padding = new RectOffset(8, 8, 6, 14);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.GetComponent<ScrollRect>();
            sr.content = detailContent; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40; sr.viewport = srt;
        }
        // ================================================================ data
        public void Refresh()
        {
            foreach (Transform c in listContent) Destroy(c.gameObject);
            if (filterLabel != null) filterLabel.text = "SHOW: " + FilterNames[filter];
            var mods = ModStore.List();
            var shown = mods.FindAll(m => filter == 0 || (filter == 1) == m.Enabled);
            var grid = VisualKit.Grid(listContent, 112f, 128f);
            foreach (var m in shown)
            {
                var id = m.Manifest.id; bool bad = ModCheck.Run(m, mods).Exists(i => i.Level == IssueLevel.Error);
                VisualKit.Tile(grid, skin.font, VisualKit.Glyph("folder"), Shorten(m.Manifest.name, 16) + "\n" + (m.Enabled ? "ON" : "off"), id == selectedId ? "s" : "n",
                    () => { selectedId = id; deleteArmed = false; showCheck = false; Refresh(); }, bad ? VisualKit.Glyph("info") : m.Enabled ? VisualKit.Glyph("check") : null, 15);
            }
            VisualKit.Tile(grid, skin.font, VisualKit.Glyph("plus"), "NEW MOD", "b", () => ModCreatorUI.Open(transform), null, 16);
            if (mods.Count == 0) DList(listContent, "No mods yet. Tap IMPORT to add a .zip, or NEW MOD to make your own!");
            else if (shown.Count == 0) DList(listContent, "No " + FilterNames[filter].ToLower() + " mods.");
            if (selectedId != null && !mods.Exists(m => m.Manifest.id == selectedId)) selectedId = null;
            ShowDetails(mods.Find(m => m.Manifest.id == selectedId), mods);
        }

        private static string Shorten(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + "..";

        private void DList(Transform parent, string text)
        {
            var t = StudioKit.MakeText(parent, skin.font, text, 22, TextAnchor.UpperLeft);
            var le = t.gameObject.AddComponent<LayoutElement>(); le.minHeight = 70; le.preferredHeight = 70;
        }
        private void DText(string text, bool bold = false)
        {
            var t = StudioKit.MakeText(detailContent, skin.font, text, 22, TextAnchor.UpperLeft, bold);
            var le = t.gameObject.AddComponent<LayoutElement>();
            t.verticalOverflow = VerticalWrapMode.Overflow; t.resizeTextForBestFit = false;
            le.minHeight = 34; le.preferredHeight = Mathf.Max(34, 28 * Mathf.CeilToInt(text.Length / 30f));
        }

        private void ShowDetails(InstalledMod mod, List<InstalledMod> all)
        {
            foreach (Transform c in detailContent) Destroy(c.gameObject);
            if (mod == null) { detailTitle.text = ""; DText("Tap a mod to see what you can do with it."); return; }
            var m = mod.Manifest; detailTitle.text = m.name;
            var missing = ModStore.MissingDependencies(mod, all);
            DText("v" + m.version + (string.IsNullOrEmpty(m.author) ? "" : "  by " + m.author) + (string.IsNullOrEmpty(m.description) ? "" : "\n" + m.description));
            var g = VisualKit.Grid(detailContent, 112f, 124f);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph(mod.Enabled ? "check" : "play"), mod.Enabled ? "ON" : "TURN ON", mod.Enabled ? "s" : "n", ToggleSelected, null, 17);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph("pencil"), "EDIT", "b", () => ModCreatorUI.Open(transform, m.id), null, 17);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph("export"), "EXPORT", "n", ExportSelected, null, 16);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph("copy"), "COPY", "n", () => { var r = ModStore.Duplicate(m.id); Say(r.Message); if (r.Ok) { selectedId = r.ModId; Refresh(); } }, null, 17);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph("arrow_l"), "EARLIER", "n", () => { ModStore.Move(m.id, -1); Refresh(); }, null, 15);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph("arrow_r"), "LATER", "n", () => { ModStore.Move(m.id, 1); Refresh(); }, null, 15);
            var issues = ModCheck.Run(mod, all); int errors = issues.FindAll(i => i.Level == IssueLevel.Error).Count;
            VisualKit.Tile(g, skin.font, VisualKit.Glyph(errors == 0 ? "check" : "info"), errors == 0 ? "NO PROBLEMS" : errors + " PROBLEMS", showCheck ? "s" : "n", () => { showCheck = !showCheck; Refresh(); }, null, 13);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph("trash"), deleteArmed ? "TAP AGAIN" : "DELETE", deleteArmed ? "s" : "n", DeleteSelected, null, 16);
            if (missing.Count > 0) DText("Install these mods first: " + string.Join(", ", missing.ToArray()));
            if (showCheck) foreach (var i in issues) if (i.Level != IssueLevel.Info) DText(i.Tag + i.Text);
            DText(ModCheck.Summary(m) + "   -   order " + (all.FindIndex(x => x.Manifest.id == m.id) + 1) + " of " + all.Count + " (later mods win)");
        }
        // ================================================================ actions
        private void ToggleSelected()
        {
            if (selectedId == null) return;
            var mods = ModStore.List(); var mod = mods.Find(m => m.Manifest.id == selectedId); if (mod == null) return;
            if (!mod.Enabled)
            {
                var missing = ModStore.MissingDependencies(mod, mods);
                if (missing.Count > 0) { Say("Install first: " + string.Join(", ", missing)); return; }
            }
            ModStore.SetEnabled(selectedId, !mod.Enabled);
            Say(mod.Manifest.name + (mod.Enabled ? " turned off." : " turned on.") + " Applies in the next game.");
            Refresh();
        }

        private void ExportSelected()
        {
            if (selectedId == null) return;
            var data = ModStore.Export(selectedId);
            if (data == null) { Say("Could not export."); return; }
            WebFileSystem.Download(selectedId + ".zip", data); Say("Exported " + selectedId + ".zip");
        }

        private void DeleteSelected()
        {
            if (selectedId == null) return;
            if (!deleteArmed) { deleteArmed = true; Say("Tap DELETE again to remove " + selectedId + "."); Refresh(); return; }
            ModStore.Delete(selectedId); deleteArmed = false; selectedId = null; Say("Mod deleted."); Refresh();
        }

        // called by the browser file picker (SendMessage) - names must match
        public void OnZipPicked(string base64)
        {
            byte[] bytes;
            try { bytes = Convert.FromBase64String(base64); } catch { Say("Could not read the file."); return; }
            var r = ModStore.InstallFromZip(bytes);
            Say(r.Message);
            if (r.Ok) { selectedId = r.ModId; Refresh(); }
        }
        public void OnZipError(string message) => Say(message);

        private void Close() { gameObject.SetActive(false); }
        private void Say(string s) { if (status != null) status.text = s; }

        // ================================================================ widget helpers
        private Text Label(string text, float x0, float y0, float x1, float y1, int size, TextAnchor a)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            Anchor((RectTransform)go.transform, x0, y0, x1, y1);
            var t = go.GetComponent<Text>(); StyleText(t, size, a); t.text = text; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;
            return t;
        }

        private void StyleText(Text t, int size, TextAnchor a)
        {
            t.font = skin.font; t.fontSize = size; t.alignment = a; t.color = Color.black;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private Button Btn(string name, Sprite normal, Sprite selected, float x0, float y0, float x1, float y1, Action click, bool pickZip, float alpha = 1f)
        {
            var b = BtnIn(transform, name, normal, selected, x0, y0, x1, y1, click);
            if (alpha < 1f) b.GetComponent<Image>().color = new Color(1, 1, 1, alpha);
            if (pickZip)
            {
                // open the file picker on press so the browser still sees the user gesture
                var trig = b.gameObject.AddComponent<EventTrigger>();
                var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                e.callback.AddListener(_ => WebFileSystem.PickZip(gameObject.name, nameof(OnZipPicked), nameof(OnZipError), ModStore.MaxZipBytes));
                trig.triggers.Add(e);
            }
            return b;
        }

        private Button BtnIn(Transform parent, string name, Sprite normal, Sprite selected, float x0, float y0, float x1, float y1, Action click)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Anchor((RectTransform)go.transform, x0, y0, x1, y1);
            var img = go.GetComponent<Image>(); img.sprite = normal; img.preserveAspect = true;
            var b = go.GetComponent<Button>(); SetSprites(b, normal, selected);
            if (click != null) b.onClick.AddListener(() => click());
            return b;
        }

        public static void SetSprites(Button b, Sprite normal, Sprite selected)
        {
            b.transition = Selectable.Transition.SpriteSwap;
            b.targetGraphic = b.GetComponent<Image>();
            b.GetComponent<Image>().sprite = normal;
            b.spriteState = new SpriteState { highlightedSprite = selected, selectedSprite = selected, pressedSprite = selected, disabledSprite = normal };
        }

        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Anchor(RectTransform r, float x0, float y0, float x1, float y1)
        { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
