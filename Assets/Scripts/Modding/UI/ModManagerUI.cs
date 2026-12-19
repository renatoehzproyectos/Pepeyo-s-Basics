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
        private Text status, detailTitle, detailBody;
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
            Btn("Creator", skin.modCreator, skin.modCreatorSel, 0.55f, 0.72f, 0.97f, 0.90f, () => Say("The Mod Creator arrives in the next phase."), false, 0.55f);

            Label("All of your mods", 0.04f, 0.62f, 0.48f, 0.70f, 34, TextAnchor.MiddleLeft);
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
            detailTitle = Label("", x0, y1 - 0.14f, x1, y1, 40, TextAnchor.MiddleLeft);
            detailBody = Label("Select a mod, or import a .zip.", x0, y0 + 0.2f, x1, y1 - 0.14f, 28, TextAnchor.UpperLeft);
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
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
            var mods = ModStore.List();
            if (mods.Count == 0) AddRow(null, "(no mods installed)");
            foreach (var m in mods) AddRow(m, (m.Enabled ? "[ON]  " : "[OFF] ") + m.Manifest.name + "  v" + m.Manifest.version);
            if (selectedId != null && !mods.Exists(m => m.Manifest.id == selectedId)) selectedId = null;
            ShowDetails(mods.Find(m => m.Manifest.id == selectedId), mods);
        }

        private void AddRow(InstalledMod mod, string text)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(Text), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(listContent, false);
            go.GetComponent<LayoutElement>().minHeight = 52; go.GetComponent<LayoutElement>().preferredHeight = 52;
            var t = go.GetComponent<Text>(); StyleText(t, 30, TextAnchor.MiddleLeft);
            bool sel = mod != null && mod.Manifest.id == selectedId;
            t.text = (sel ? "> " : "   ") + text; t.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal;
            var b = go.GetComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = t;
            if (mod != null) { var id = mod.Manifest.id; b.onClick.AddListener(() => { selectedId = id; deleteArmed = false; Refresh(); }); }
        }

        private void ShowDetails(InstalledMod mod, List<InstalledMod> all)
        {
            detailButtons.SetActive(mod != null);
            if (mod == null) { detailTitle.text = ""; detailBody.text = "Select a mod, or import a .zip."; return; }
            var m = mod.Manifest;
            detailTitle.text = m.name;
            var missing = ModStore.MissingDependencies(mod, all);
            detailBody.text = "Version " + m.version + (string.IsNullOrEmpty(m.author) ? "" : "  by " + m.author) + "\n\n" + m.description
                + "\n\nSprites: " + (m.spriteOverrides?.Length ?? 0) + "   Properties: " + (m.propertyOverrides?.Length ?? 0)
                + (missing.Count > 0 ? "\n\nMissing: " + string.Join(", ", missing) : "");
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
