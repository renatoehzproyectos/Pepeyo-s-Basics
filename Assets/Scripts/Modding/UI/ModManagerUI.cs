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
        private Image toggleImage; private Button toggleBtn, exportBtn, deleteBtn;
        private GameObject detailButtons;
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

            Label("Mod manager", 0.05f, 0.93f, 0.95f, 1f, 54, TextAnchor.MiddleCenter);
            Btn("Import", skin.importZip, skin.importZipSel, 0.03f, 0.72f, 0.45f, 0.90f, null, true);
            Btn("Creator", skin.modCreator, skin.modCreatorSel, 0.55f, 0.72f, 0.97f, 0.90f, () => ModCreatorUI.Open(transform), false);

            var filterBtn = StudioKit.TextButton(transform, skin.font, "SHOW: ALL", 26, TextAnchor.MiddleLeft, 8, () => { filter = (filter + 1) % 3; showCheck = false; Refresh(); }, true);
            Anchor((RectTransform)filterBtn.transform, 0.03f, 0.62f, 0.28f, 0.70f); filterLabel = filterBtn.GetComponentInChildren<Text>();
            var libBtn = StudioKit.TextButton(transform, skin.font, "LIBRARY", 26, TextAnchor.MiddleCenter, 0, () => AssetLibraryUI.Open(transform), true);
            Anchor((RectTransform)libBtn.transform, 0.29f, 0.62f, 0.48f, 0.70f);
            BuildList(0.03f, 0.13f, 0.48f, 0.62f);
            BuildDetails(0.52f, 0.13f, 0.97f, 0.70f);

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
            detailTitle = Label("", x0, y1 - 0.10f, x1, y1, 32, TextAnchor.MiddleLeft);
            var scroll = new GameObject("Details", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scroll.transform.SetParent(transform, false);
            var srt = (RectTransform)scroll.transform; Anchor(srt, x0, y0 + 0.2f, x1, y1 - 0.10f);
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.03f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            detailContent = (RectTransform)content.transform;
            detailContent.anchorMin = new Vector2(0, 1); detailContent.anchorMax = new Vector2(1, 1); detailContent.pivot = new Vector2(0.5f, 1);
            detailContent.offsetMin = detailContent.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>();
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 3; v.padding = new RectOffset(8, 8, 4, 14);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.GetComponent<ScrollRect>();
            sr.content = detailContent; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40; sr.viewport = srt;

            detailButtons = new GameObject("DetailButtons", typeof(RectTransform));
            detailButtons.transform.SetParent(transform, false);
            Anchor((RectTransform)detailButtons.transform, x0, y0, x1, y0 + 0.2f);
            var p = detailButtons.transform;
            var t = BtnIn(p, "Toggle", skin.off, skin.offSel, 0f, 0f, 0.33f, 1f, ToggleSelected);
            toggleBtn = t; toggleImage = t.GetComponent<Image>();
            exportBtn = BtnIn(p, "Export", skin.export, skin.exportSel, 0.33f, 0f, 0.66f, 1f, ExportSelected);
            deleteBtn = BtnIn(p, "Delete", skin.delete, skin.deleteSel, 0.66f, 0f, 1f, 1f, DeleteSelected);
        }

        // ================================================================ data
        public void Refresh()
        {
            foreach (Transform c in listContent) Destroy(c.gameObject);
            if (filterLabel != null) filterLabel.text = "SHOW: " + FilterNames[filter];
            var mods = ModStore.List();
            var shown = mods.FindAll(m => filter == 0 || (filter == 1) == m.Enabled);
            int pos = 0;
            if (mods.Count == 0) AddRow(null, "(no mods installed - tap Import or Creator)");
            else if (shown.Count == 0) AddRow(null, "(no " + FilterNames[filter].ToLower() + " mods)");
            foreach (var m in shown)
            {
                pos++;
                var issues = ModCheck.Run(m, mods);
                bool bad = issues.Exists(i => i.Level == IssueLevel.Error);
                AddRow(m, (m.Enabled ? "[ON]  " : "[OFF] ") + m.Manifest.name + "  v" + m.Manifest.version + (bad ? "  (!)" : ""));
            }
            if (selectedId != null && !mods.Exists(m => m.Manifest.id == selectedId)) selectedId = null;
            ShowDetails(mods.Find(m => m.Manifest.id == selectedId), mods);
        }

        private void AddRow(InstalledMod mod, string text)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(Text), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(listContent, false);
            go.GetComponent<LayoutElement>().minHeight = 44; go.GetComponent<LayoutElement>().preferredHeight = 44;
            var t = go.GetComponent<Text>(); StyleText(t, 26, TextAnchor.MiddleLeft);
            bool sel = mod != null && mod.Manifest.id == selectedId;
            t.text = (sel ? "> " : "   ") + text; t.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal; if (sel) t.color = StudioKit.Accent;
            var b = go.GetComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = t;
            if (mod != null) { var id = mod.Manifest.id; b.onClick.AddListener(() => { selectedId = id; deleteArmed = false; showCheck = false; Refresh(); }); }
        }

        private void DText(string text, bool bold = false)
        {
            var t = StudioKit.MakeText(detailContent, skin.font, text, 22, TextAnchor.UpperLeft, bold);
            var le = t.gameObject.AddComponent<LayoutElement>();
            t.verticalOverflow = VerticalWrapMode.Overflow; t.resizeTextForBestFit = false;
            le.minHeight = 34; le.preferredHeight = Mathf.Max(34, 28 * Mathf.CeilToInt(text.Length / 30f));
        }

        private void DButton(string text, Action click)
        {
            var go = StudioKit.TextButton(detailContent, skin.font, text, 24, TextAnchor.MiddleLeft, 0, click, true);
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 40; le.preferredHeight = 40;
        }

        private void ShowDetails(InstalledMod mod, List<InstalledMod> all)
        {
            detailButtons.SetActive(mod != null);
            foreach (Transform c in detailContent) Destroy(c.gameObject);
            if (mod == null) { detailTitle.text = ""; DText("Select a mod on the left, or import a .zip. Use Creator to make your own."); return; }
            var m = mod.Manifest;
            detailTitle.text = m.name;
            if (showCheck)
            {
                DText("Check of " + m.name, true);
                foreach (var i in ModCheck.Run(mod, all)) DText(i.Tag + i.Text);
                DButton("< BACK TO DETAILS", () => { showCheck = false; Refresh(); });
            }
            else
            {
                var missing = ModStore.MissingDependencies(mod, all);
                var pos = all.FindIndex(x => x.Manifest.id == m.id) + 1;
                DText("Version " + m.version + (string.IsNullOrEmpty(m.author) ? "" : "  by " + m.author));
                if (!string.IsNullOrEmpty(m.description)) DText(m.description);
                DText("Contains: " + ModCheck.Summary(m));
                DText("Load order: " + pos + " of " + all.Count + "  (later mods win)   Size: " + (ModStore.DiskBytes(m.id) / 1024) + " KB");
                if (missing.Count > 0) DText("Missing mods: " + string.Join(", ", missing.ToArray()), true);
                DButton("EDIT IN THE CREATOR", () => ModCreatorUI.Open(transform, m.id));
                DButton("CHECK FOR PROBLEMS", () => { showCheck = true; Refresh(); });
                DButton("MAKE A COPY", () => { var r = ModStore.Duplicate(m.id); Say(r.Message); if (r.Ok) { selectedId = r.ModId; Refresh(); } });
                DButton("MOVE UP IN LOAD ORDER", () => { ModStore.Move(m.id, -1); Refresh(); });
                DButton("MOVE DOWN IN LOAD ORDER", () => { ModStore.Move(m.id, 1); Refresh(); });
            }
            SetSprites(toggleBtn, mod.Enabled ? skin.on : skin.off, mod.Enabled ? skin.onSel : skin.offSel);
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
            Say(mod.Manifest.name + (mod.Enabled ? " disabled." : " enabled.") + " Applies in the next game.");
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
            if (!deleteArmed) { deleteArmed = true; Say("Press DELETE again to remove " + selectedId + "."); return; }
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
