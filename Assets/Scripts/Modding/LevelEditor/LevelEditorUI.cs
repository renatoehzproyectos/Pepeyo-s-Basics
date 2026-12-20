using System;
using System.Collections.Generic;
using Pepeyo.Modding.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Level Editor overlay laid out like LevelStudio: category column on the left (orange frames), the tools of the
    /// selected category along the top (green frames), global tools along the bottom, save / undo / back bottom-right.
    /// Tiles are drawn with frames + the game's font until the final icon art is added.
    /// </summary>
    public class LevelEditorUI : MonoBehaviour
    {
        private LevelEditorController c;
        private ModUISkin skin;
        private RectTransform root, topRow, leftCol, bottomRow, rightCol;
        private Text status, hint;
        private readonly Dictionary<LTool, Image> toolFrames = new Dictionary<LTool, Image>();
        private readonly Dictionary<string, Image> roomFrames = new Dictionary<string, Image>();
        private Text ceilingLabel; private GameObject useBtn; private Image undoFrame, redoFrame;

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
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(es, controller.gameObject.scene);
            }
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

            // categories (left). Phase B only has Rooms; later phases add Doors, Objects, Items, NPCs...
            int row = 0;
            Tile(leftCol, "RM", Orange, Yellow, () => ShowRooms(), 0, row++);
            Say("Level Editor - " + c.ModName);

            // global tools (bottom row)
            int k = 0;
            toolFrames[LTool.Erase] = Tile(bottomRow, "X", Green, Red, () => c.SelectTool(LTool.Erase), k++, 0, true);
            toolFrames[LTool.DeleteRoom] = Tile(bottomRow, "DEL", Green, Red, () => c.SelectTool(LTool.DeleteRoom), k++, 0, true);
            toolFrames[LTool.Point] = Tile(bottomRow, "PT", Green, Blue, () => c.SelectTool(LTool.Point), k++, 0, true);
            Tile(bottomRow, "TOP", Green, Blue, c.TopView, k++, 0, true);
            Tile(bottomRow, "RST", Green, Blue, c.ResetView, k++, 0, true);
            var cl = Tile(bottomRow, "CEIL", Green, Blue, c.ToggleCeiling, k++, 0, true); ceilingLabel = cl.GetComponentInChildren<Text>();

            // save / undo / redo / back (bottom right)
            Tile(rightCol, "BACK", Orange, Blue, () => c.Exit(), 3, 0, true, true);
            Tile(rightCol, "SAVE", Orange, Blue, () => { var r = c.Save(); Say(r.Ok ? "Saved." : r.Message); }, 2, 0, true, true);
            undoFrame = Tile(rightCol, "UNDO", Orange, Blue, c.Undo, 1, 0, true, true);
            redoFrame = Tile(rightCol, "REDO", Orange, Blue, c.Redo, 0, 0, true, true);
            useBtn = Tile(rightCol, "USE\nPOINT", Orange, Red, () => { var r = c.UsePointForRule(); if (r.Ok) c.Exit(); else Say(r.Message); }, 0, 1, true, true).gameObject;
            useBtn.SetActive(!string.IsNullOrEmpty(MapEditorSession.PickRuleId));

            hint = StudioKit.MakeText(root, skin.font, "", 26, TextAnchor.LowerLeft);
            var hr = (RectTransform)hint.transform; hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(1, 0); hr.pivot = new Vector2(0, 0); hr.anchoredPosition = new Vector2(14 + T + 24, 14 + T + 8); hr.sizeDelta = new Vector2(-380, 40);
            hint.color = Color.black;
            status = hint;

            c.Changed += Refresh; c.Message += Say;
            ShowRooms(); Refresh();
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

        private void ShowRooms()
        {
            foreach (Transform t in topRow) Destroy(t.gameObject);
            roomFrames.Clear();
            int i = 0;
            foreach (var rt in LevelCatalog.Rooms)
            {
                var id = rt.id; roomFrames[id] = Tile(topRow, rt.code, Green, Yellow, () => c.SelectRoomTool(id), i++, 0, true);
            }
            if (c.Tool != LTool.Room) c.SelectRoomTool(c.RoomType);
            Refresh();
        }

        private void Refresh()
        {
            foreach (var kv in roomFrames) if (kv.Value != null) kv.Value.color = c.Tool == LTool.Room && c.RoomType == kv.Key ? Sel : Green;
            foreach (var kv in toolFrames) if (kv.Value != null) kv.Value.color = c.Tool == kv.Key ? Sel : Green;
            if (undoFrame != null) undoFrame.color = c.History.CanUndo ? Orange : Off;
            if (redoFrame != null) redoFrame.color = c.History.CanRedo ? Orange : Off;
            if (ceilingLabel != null) ceilingLabel.text = c.CeilingHidden ? "CEIL\nOFF" : "CEIL\nON";
            if (useBtn != null && c.Point.HasValue) Say("Point: " + LevelEditorController.Fmt(c.Point.Value));
            else switch (c.Tool)
            {
                case LTool.Room: Say(LevelCatalog.Room(c.RoomType).name + ": drag to paint a rectangle"); break;
                case LTool.Erase: Say("Eraser: drag to clear cells"); break;
                case LTool.DeleteRoom: Say("Delete room: tap a room"); break;
                case LTool.Point: Say("Point: tap a cell"); break;
            }
        }

        private void Say(string s) { if (status != null) status.text = s; }

        // ------------------------------------------------------------------ building blocks
        private RectTransform Group(string name, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = Vector2.zero;
            return rt;
        }

        /// <summary>A framed square tile like LevelStudio's: coloured frame, white inside, label in the game's font. Returns the frame image.</summary>
        private Image Tile(RectTransform parent, string label, Color frame, Color text, Action onClick, int col, int row, bool horizontal = false, bool fromRight = false)
        {
            var go = new GameObject("Tile_" + label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(T, T);
            float step = T + Gap;
            Vector2 anchor = parent.anchorMin;
            // columns advance away from the anchor corner; rows advance inwards (up for bottom anchors, down for top anchors)
            float dx = horizontal ? col * step : 0f, dy = horizontal ? row * step : row * step;
            if (!horizontal) dy = row * step;
            float sx = anchor.x > 0.5f ? -1f : 1f, sy = anchor.y > 0.5f ? -1f : 1f;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(anchor.x > 0.5f ? 1 : 0, anchor.y > 0.5f ? 1 : 0);
            rt.anchoredPosition = new Vector2(dx * sx, dy * sy);
            var img = go.GetComponent<Image>(); img.color = frame;
            var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image)); inner.transform.SetParent(go.transform, false);
            var ir = (RectTransform)inner.transform; ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one; ir.offsetMin = new Vector2(5, 5); ir.offsetMax = new Vector2(-5, -5);
            inner.GetComponent<Image>().color = Color.white; inner.GetComponent<Image>().raycastTarget = false;
            var t = StudioKit.MakeText(inner.transform, skin.font, label, label.Length > 3 ? 22 : 34, TextAnchor.MiddleCenter, true);
            t.color = text; var tr = (RectTransform)t.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            t.raycastTarget = false;
            var outline = t.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(0.3f, 0.2f, 0f, 0.9f); outline.effectDistance = new Vector2(1.5f, -1.5f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            return img;
        }
    }
}
