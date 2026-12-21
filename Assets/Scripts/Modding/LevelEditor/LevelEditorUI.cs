using System;
using System.Collections.Generic;
using Pepeyo.Modding.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Level Editor overlay laid out like LevelStudio: categories down the left (orange frames), the tools of the selected category
    /// along the top (green frames), global tools along the bottom, play / save / undo bottom-right, panels on the right.
    /// Tiles use frames + the game's font; sprites from the Asset Library are shown on tiles that have art.
    /// </summary>
    public class LevelEditorUI : MonoBehaviour
    {
        private LevelEditorController c;
        private ModUISkin skin;
        private RectTransform root, topRow, leftCol, bottomRow, rightCol, roomPanel, levelPanel;
        private Text status, ceilingLabel, roomTitle, roomFloor, roomWall, roomCeil, levelInfo;
        private readonly Dictionary<LTool, Image> toolFrames = new Dictionary<LTool, Image>();
        private readonly Dictionary<string, Image> topFrames = new Dictionary<string, Image>();
        private readonly Dictionary<string, Image> catFrames = new Dictionary<string, Image>();
        private GameObject useBtn; private Image undoFrame, redoFrame; private string shownCategory;

        private static readonly Color Orange = new Color(0.82f, 0.52f, 0.12f), Green = new Color(0.1f, 0.62f, 0.12f), Blue = new Color(0.12f, 0.45f, 0.8f),
            Red = new Color(0.8f, 0.1f, 0.1f), Yellow = new Color(1f, 0.85f, 0.05f), Sel = new Color(1f, 1f, 0.4f), Off = new Color(0.55f, 0.55f, 0.55f);
        private const float T = 76f, Gap = 8f;

        public static void Create(LevelEditorController controller)
        {
            var skin = ModUISkin.Load();
            if (skin == null) { Debug.LogError("[LevelEditor] Resources/ModUISkin.asset missing."); return; }
            var go = new GameObject("LevelEditorUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, controller.gameObject.scene);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 0.5f;
            var ui = go.AddComponent<LevelEditorUI>(); ui.c = controller; ui.skin = skin; controller.RegisterCanvas(canvas);
            ui.Build();
        }

        private void Build()
        {
            root = (RectTransform)transform;
            leftCol = Group("Left", new Vector2(0, 1), new Vector2(14, -14));
            topRow = Group("Top", new Vector2(0, 1), new Vector2(14 + T + 24, -14));
            bottomRow = Group("Bottom", new Vector2(0, 0), new Vector2(14 + T + 24, 14));
            rightCol = Group("Right", new Vector2(1, 0), new Vector2(-14, 14));

            int row = 0;
            foreach (var cat in LevelContent.Categories)
            {
                var id = cat;
                catFrames[id] = Tile(leftCol, LevelContent.CategoryCode(id), Orange, Yellow, () => { c.SelectCategory(id); ShowTools(); }, 0, row++, false, false, VisualKit.Glyph(LevelContent.CategoryIcon(id)));
            }
            Tile(Group("Gear", new Vector2(0, 0), new Vector2(14, 14)), "SET", Orange, Blue, ToggleLevelPanel, 0, 0, true, false, VisualKit.Glyph("gear"));

            int k = 0;
            toolFrames[LTool.Select] = Tile(bottomRow, "SEL", Green, Blue, () => c.SelectTool(LTool.Select), k++, 0, true);
            toolFrames[LTool.Erase] = Tile(bottomRow, "X", Green, Red, () => c.SelectTool(LTool.Erase), k++, 0, true, false, VisualKit.Glyph("eraser"));
            toolFrames[LTool.Delete] = Tile(bottomRow, "DEL", Green, Red, () => c.SelectTool(LTool.Delete), k++, 0, true, false, VisualKit.Glyph("delete"));
            Tile(bottomRow, "ROT", Green, Blue, c.RotatePlacement, k++, 0, true);
            Tile(bottomRow, "DEL\nSEL", Green, Red, c.DeleteSelected, k++, 0, true);
            toolFrames[LTool.Point] = Tile(bottomRow, "PT", Green, Blue, () => c.SelectTool(LTool.Point), k++, 0, true);
            Tile(bottomRow, "TOP", Green, Blue, c.TopView, k++, 0, true);
            Tile(bottomRow, "RST", Green, Blue, c.ResetView, k++, 0, true);
            ceilingLabel = Tile(bottomRow, "CEIL", Green, Blue, c.ToggleCeiling, k++, 0, true).GetComponentInChildren<Text>();

            Tile(rightCol, "BACK", Orange, Blue, () => c.Exit(), 4, 0, true, true, VisualKit.Glyph("arrow_l"));
            Tile(rightCol, "LOAD", Orange, Blue, () => c.Reload(), 3, 0, true, true, VisualKit.Glyph("import"));
            Tile(rightCol, "SAVE", Orange, Blue, () => { var r = c.Save(); Say(r.Ok ? "Saved." : r.Message); }, 2, 0, true, true);
            undoFrame = Tile(rightCol, "UNDO", Orange, Blue, c.Undo, 1, 0, true, true, VisualKit.Glyph("undo"));
            redoFrame = Tile(rightCol, "REDO", Orange, Blue, c.Redo, 0, 0, true, true);
            Tile(rightCol, "PLAY", Green, Blue, c.Play, 4, 1, true, true, VisualKit.Glyph("play"));
            useBtn = Tile(rightCol, "USE\nPOINT", Orange, Red, () => { var r = c.UsePointForRule(); if (r.Ok) c.Exit(); else Say(r.Message); }, 3, 1, true, true).gameObject;
            useBtn.SetActive(!string.IsNullOrEmpty(MapEditorSession.PickRuleId));

            status = StudioKit.MakeText(root, skin.font, "", 26, TextAnchor.LowerLeft);
            var hr = (RectTransform)status.transform; hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(1, 0); hr.pivot = new Vector2(0, 0);
            hr.anchoredPosition = new Vector2(14 + T + 24, 14 + T + 8); hr.sizeDelta = new Vector2(-380, 40); status.color = Color.black; status.raycastTarget = false;

            BuildRoomPanel(); BuildLevelPanel();
            c.Changed += Refresh; c.Message += Say;
            ShowTools(); Refresh(); Say("Level Editor - " + c.ModName);
        }

        private void Update()
        {
            if (EventSystem.current == null)   // the previous scene's EventSystem is gone once it finished unloading
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(es, gameObject.scene);
            }
        }

        private void OnDestroy() { if (c != null) { c.Changed -= Refresh; c.Message -= Say; } }

        // ------------------------------------------------------------------ top row: the tools of the current category
        private void ShowTools()
        {
            foreach (Transform t in topRow) Destroy(t.gameObject);
            topFrames.Clear(); shownCategory = c.Category; int i = 0;
            if (c.Category == "rooms")
                foreach (var rt in LevelCatalog.Rooms) { var id = rt.id; topFrames[id] = Tile(topRow, rt.code, Green, Yellow, () => c.SelectRoomTool(id), i++, 0, true, false, VisualKit.Glyph(rt.icon)); }
            else
                foreach (var def in LevelContent.In(c.Category)) { var d2 = def; topFrames[def.id] = Tile(topRow, def.code, Green, Yellow, () => c.SelectContent(d2), i++, 0, true, false, LevelContent.SpriteOf(def) ?? VisualKit.Glyph(LevelContent.IconName(def))); }
            Refresh();
        }

        private void Refresh()
        {
            if (shownCategory != c.Category) { ShowTools(); return; }
            foreach (var kv in catFrames) if (kv.Value != null) kv.Value.color = c.Category == kv.Key ? Sel : Orange;
            foreach (var kv in topFrames) if (kv.Value != null)
                    kv.Value.color = (c.Category == "rooms" ? (c.Tool == LTool.Room && c.RoomType == kv.Key) : (c.Tool == LTool.Place && c.Content != null && c.Content.id == kv.Key)) ? Sel : Green;
            foreach (var kv in toolFrames) if (kv.Value != null) kv.Value.color = c.Tool == kv.Key ? Sel : Green;
            if (undoFrame != null) undoFrame.color = c.History.CanUndo ? Orange : Off;
            if (redoFrame != null) redoFrame.color = c.History.CanRedo ? Orange : Off;
            if (ceilingLabel != null) ceilingLabel.text = c.CeilingHidden ? "CEIL\nOFF" : "CEIL\nON";

            bool showRoom = c.Tool == LTool.Select && c.SelectedRoom != 0;
            roomPanel.gameObject.SetActive(showRoom);
            if (showRoom) { roomTitle.text = c.RoomName(); roomFloor.text = "Floor: " + c.RoomTextureName("floor"); roomWall.text = "Wall: " + c.RoomTextureName("wall"); roomCeil.text = "Ceiling: " + c.RoomTextureName("ceiling"); }
            if (levelPanel.gameObject.activeSelf) levelInfo.text = "Size: " + c.Data.sizeX + " x " + c.Data.sizeZ + "\nRooms: " + c.Data.rooms.Count + "   Notebooks: " + c.Data.tileObjects.Count
                + "\nExits: " + c.Data.exits.Count + "   Doors: " + c.Data.doors.Count;

            switch (c.Tool)
            {
                case LTool.Room: Say(LevelCatalog.Room(c.RoomType).name + ": drag to paint a rectangle"); break;
                case LTool.Erase: Say("Eraser: drag to clear cells"); break;
                case LTool.Delete: Say("Delete: tap an object, or a room"); break;
                case LTool.Point: Say(c.Point.HasValue ? "Point: " + LevelEditorController.Fmt(c.Point.Value) : "Point: tap a cell"); break;
                case LTool.Select: Say(c.Selected.Valid ? "Selected: " + c.Selected.kind + " - drag to move, ROT / DEL SEL" : c.SelectedRoom != 0 ? "Room selected" : "Select: tap something, drag to move it"); break;
                case LTool.Place: Say(c.Content != null ? c.Content.name + (c.Content.kind == PlaceKind.Edge ? ": tap a wall" : c.Content.kind == PlaceKind.Free ? ": tap inside a room" : ": tap a cell") : ""); break;
            }
        }

        private void Say(string s) { if (status != null) status.text = s; }

        // ------------------------------------------------------------------ panels
        private void BuildRoomPanel()
        {
            roomPanel = Panel("RoomPanel", new Vector2(1, 1), new Vector2(-14, -14), new Vector2(380, 230));
            roomTitle = Label(roomPanel, "", 30, 0);
            roomFloor = Label(roomPanel, "", 24, 1); roomWall = Label(roomPanel, "", 24, 2); roomCeil = Label(roomPanel, "", 24, 3);
            foreach (var (kind, row) in new[] { ("floor", 1), ("wall", 2), ("ceiling", 3) })
            {
                var kk = kind; SmallButton(roomPanel, "<", new Vector2(-96, -20 - row * 48), () => c.CycleTexture(kk, -1)); SmallButton(roomPanel, ">", new Vector2(-48, -20 - row * 48), () => c.CycleTexture(kk, 1));
            }
            roomPanel.gameObject.SetActive(false);
        }

        private void BuildLevelPanel()
        {
            levelPanel = Panel("LevelPanel", new Vector2(0, 0), new Vector2(14 + T + 24, 14 + T + 60), new Vector2(430, 330));
            Label(levelPanel, "Level settings", 30, 0);
            levelInfo = Label(levelPanel, "", 22, 1); ((RectTransform)levelInfo.transform).sizeDelta = new Vector2(400, 70);
            Label(levelPanel, "Width", 24, 3); SmallButton(levelPanel, "-5", new Vector2(150, -20 - 3 * 48), () => c.ResizeLevel(-5, 0)); SmallButton(levelPanel, "+5", new Vector2(200, -20 - 3 * 48), () => c.ResizeLevel(5, 0));
            Label(levelPanel, "Depth", 24, 4); SmallButton(levelPanel, "-5", new Vector2(150, -20 - 4 * 48), () => c.ResizeLevel(0, -5)); SmallButton(levelPanel, "+5", new Vector2(200, -20 - 4 * 48), () => c.ResizeLevel(0, 5));
            SmallWide(levelPanel, "ORIGINAL SCHOOL", new Vector2(18, -20 - 5 * 48), () => c.ReplaceLevel(true));
            SmallWide(levelPanel, "BLANK LEVEL", new Vector2(18, -20 - 6 * 48 + 4), () => c.ReplaceLevel(false));
            levelPanel.gameObject.SetActive(false);
        }

        private void SmallWide(RectTransform parent, string label, Vector2 pos, Action onClick)
        {
            SmallButton(parent, label, pos, onClick);
            var rt = (RectTransform)parent.GetChild(parent.childCount - 1); rt.sizeDelta = new Vector2(394, 40);
            var t = rt.GetComponentInChildren<Text>(); if (t != null) t.fontSize = 22;
        }

        private void ToggleLevelPanel() { levelPanel.gameObject.SetActive(!levelPanel.gameObject.activeSelf); Refresh(); }

        private RectTransform Panel(string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.92f);
            var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)); frame.transform.SetParent(go.transform, false);
            var fr = (RectTransform)frame.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            frame.GetComponent<Image>().color = Orange; frame.transform.SetAsFirstSibling();
            var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image)); inner.transform.SetParent(go.transform, false); inner.transform.SetSiblingIndex(1);
            var ir = (RectTransform)inner.transform; ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one; ir.offsetMin = new Vector2(6, 6); ir.offsetMax = new Vector2(-6, -6);
            inner.GetComponent<Image>().color = Color.white; go.GetComponent<Image>().raycastTarget = true;
            return rt;
        }

        private Text Label(RectTransform parent, string text, int size, int row)
        {
            var t = StudioKit.MakeText(parent, skin.font, text, size, TextAnchor.MiddleLeft); t.color = new Color(0.25f, 0.15f, 0f); t.raycastTarget = false;
            var r = (RectTransform)t.transform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(18, -14 - row * 48); r.sizeDelta = new Vector2(parent.sizeDelta.x - 130, 44);
            return t;
        }

        private void SmallButton(RectTransform parent, string label, Vector2 pos, Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(pos.x < 0 ? 1 : 0, 1); rt.pivot = new Vector2(pos.x < 0 ? 1 : 0, 1); rt.anchoredPosition = new Vector2(pos.x, pos.y); rt.sizeDelta = new Vector2(44, 40);
            go.GetComponent<Image>().color = Green;
            var t = StudioKit.MakeText(go.transform, skin.font, label, 26, TextAnchor.MiddleCenter, true); t.color = Color.white; t.raycastTarget = false;
            var tr = (RectTransform)t.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
        }

        // ------------------------------------------------------------------ building blocks
        private RectTransform Group(string name, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = Vector2.zero;
            return rt;
        }

        /// <summary>A framed square tile like LevelStudio's: coloured frame, white inside, label in the game's font (or the item's sprite). Returns the frame image.</summary>
        private Image Tile(RectTransform parent, string label, Color frame, Color text, Action onClick, int col, int row, bool horizontal = false, bool fromRight = false, Sprite icon = null)
        {
            var go = new GameObject("Tile_" + label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(T, T);
            float step = T + Gap; Vector2 anchor = parent.anchorMin;
            float dx = horizontal ? col * step : 0f, dy = row * step;
            float sx = anchor.x > 0.5f ? -1f : 1f, sy = anchor.y > 0.5f ? -1f : 1f;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(anchor.x > 0.5f ? 1 : 0, anchor.y > 0.5f ? 1 : 0);
            rt.anchoredPosition = new Vector2(dx * sx, dy * sy);
            var img = go.GetComponent<Image>(); img.color = frame;
            var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image)); inner.transform.SetParent(go.transform, false);
            var ir = (RectTransform)inner.transform; ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one; ir.offsetMin = new Vector2(5, 5); ir.offsetMax = new Vector2(-5, -5);
            inner.GetComponent<Image>().color = Color.white; inner.GetComponent<Image>().raycastTarget = false;
            if (icon != null)
            {
                var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ic.transform.SetParent(inner.transform, false);
                var icr = (RectTransform)ic.transform; icr.anchorMin = Vector2.zero; icr.anchorMax = Vector2.one; icr.offsetMin = new Vector2(4, 4); icr.offsetMax = new Vector2(-4, -4);
                var im = ic.GetComponent<Image>(); im.sprite = icon; im.preserveAspect = true; im.raycastTarget = false;
            }
            var t = StudioKit.MakeText(inner.transform, skin.font, label, label.Length > 3 ? 22 : 34, icon != null ? TextAnchor.LowerRight : TextAnchor.MiddleCenter, true);
            t.color = text; var tr = (RectTransform)t.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            if (icon != null) t.fontSize = 18;
            t.raycastTarget = false;
            var outline = t.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(0.3f, 0.2f, 0f, 0.9f); outline.effectDistance = new Vector2(1.5f, -1.5f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            return img;
        }
    }
}
