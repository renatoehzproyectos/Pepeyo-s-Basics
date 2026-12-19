using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Asset Library: browse every entity, map object, sprite and sound of the game (from catalog.json).
    /// Sprites can be exported as PNG; characters can become a ready-to-edit mod template.
    /// </summary>
    public class AssetLibraryUI : MonoBehaviour
    {
        public const string ObjectName = "PepeyoAssetLibrary";
        private enum Tab { Entities, Objects, Sprites, Sounds, Prefabs }
        private const int PageSize = 25;

        private ModUISkin skin;
        private RectTransform tabBar, body;
        private Text status;
        private Tab tab = Tab.Entities;
        private string filter = ""; private int page; private string selected;
        private AudioSource preview;
        private List<string> picker; private Func<string, string> pickerLabel; private Action<string> pickerDone;

        public static void Open(Transform anyUnderCanvas)
        {
            var skin = ModUISkin.Load(); if (skin == null) return;
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anyUnderCanvas;
            var existing = root.Find(ObjectName);
            if (existing != null) { existing.gameObject.SetActive(true); existing.SetAsLastSibling(); existing.GetComponent<AssetLibraryUI>().Rebuild(); return; }
            var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(AudioSource));
            go.transform.SetParent(root, false);
            var ui = go.AddComponent<AssetLibraryUI>(); ui.skin = skin; ui.preview = go.GetComponent<AudioSource>(); ui.preview.playOnAwake = false;
            ui.Build(); go.transform.SetAsLastSibling();
        }

        private void Build()
        {
            var rt = (RectTransform)transform; Anchor(rt, 0, 0, 1, 1);
            GetComponent<Image>().color = Color.white;
            var title = StudioKit.MakeText(transform, skin.font, "Asset library", 54, TextAnchor.MiddleCenter); Anchor((RectTransform)title.transform, 0.05f, 0.92f, 0.95f, 1f);
            tabBar = NewRect("Tabs", 0.03f, 0.84f, 0.97f, 0.92f);
            body = NewRect("Body", 0.03f, 0.13f, 0.97f, 0.84f);
            status = StudioKit.MakeText(transform, skin.font, "", 26, TextAnchor.MiddleLeft); Anchor((RectTransform)status.transform, 0.24f, 0.01f, 0.97f, 0.12f);
            var back = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
            back.transform.SetParent(transform, false); Anchor((RectTransform)back.transform, 0.02f, 0.01f, 0.22f, 0.12f);
            back.GetComponent<Image>().preserveAspect = true;
            ModManagerUI.SetSprites(back.GetComponent<Button>(), skin.back, skin.backSel);
            back.GetComponent<Button>().onClick.AddListener(() => { preview.Stop(); gameObject.SetActive(false); });
            Rebuild();
        }

        // ====================================================================== layout
        public void Rebuild()
        {
            Clear(tabBar);
            var row = tabBar.gameObject.GetComponent<HorizontalLayoutGroup>() ?? tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = true; row.spacing = 8;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var tt = t; int n = Count(t);
                StudioKit.TextButton(tabBar, skin.font, (t == tab ? "[ " : "") + t.ToString().ToUpper() + " " + n + (t == tab ? " ]" : ""), 28, TextAnchor.MiddleCenter, 0,
                    () => { tab = tt; page = 0; selected = null; Rebuild(); }, t == tab);
            }
            var l = NewList();
            if (picker != null)
            {
                Heading(l, "Add it to which mod?");
                Line(l, "CANCEL", () => { picker = null; Rebuild(); }, true);
                foreach (var id in picker) { var i2 = id; Line(l, pickerLabel(id), () => { var done = pickerDone; picker = null; Rebuild(); done(i2); }); }
                return;
            }
            if (!AssetCatalog.Loaded)
            {
                Heading(l, "No catalog found.");
                Line(l, "Run the 'export-catalog' workflow on GitHub (Actions tab),", null);
                Line(l, "or in Unity:  Pepeyo > Modding > Export Asset Catalog (with previews).", null);
                Line(l, "Then build the game again.", null);
                return;
            }
            if (!AssetCatalog.HasPreviews) Line(l, "Metadata only: export 'with previews' to see and export images and sounds.", null);
            Line(l, "FILTER:  " + (string.IsNullOrEmpty(filter) ? "(none)  tap to search" : filter), () => TextPrompt.Ask(skin, transform, "Search by name (empty = all):", filter, v => { filter = v.Trim(); page = 0; Rebuild(); }), true);
            switch (tab)
            {
                case Tab.Entities: EntityList(l, true); break;
                case Tab.Objects: EntityList(l, false); break;
                case Tab.Sprites: SpriteList(l); break;
                case Tab.Sounds: SoundList(l); break;
                default: PrefabList(l); break;
            }
        }

        private void PrefabList(Transform l)
        {
            Line(l, "Prefabs are built into the game; mods cannot add them, but their sprites and sounds can be replaced.", null);
            foreach (var p in AssetCatalog.Data.prefabs.Where(x => Match(x.name)))
                Line(l, p.name + "     " + p.path, null);
        }

        private void UseInMod(bool sprite, string target, byte[] bytes)
        {
            var mods = ModStore.List();
            if (mods.Count == 0) { Say("Create a mod first (Mod creator > NEW EMPTY MOD)."); return; }
            if (bytes == null) { Say("Could not read that asset."); return; }
            var ids = mods.Select(x => x.Manifest.id).ToList();
            var names = mods.ToDictionary(x => x.Manifest.id, x => x.Manifest.name);
            picker = new List<string>(ids); pickerLabel = id => names[id] + "  (" + id + ")";
            pickerDone = id =>
            {
                var mod = ModStore.List().Find(x => x.Manifest.id == id); if (mod == null) return;
                var r = ModStore.AddAsset(mod.Manifest, sprite, target, bytes, null);
                Say(r.Ok ? "Added " + target + " to " + mod.Manifest.name + "." : r.Message);
            };
            Rebuild();
        }

        private int Count(Tab t)
        {
            var d = AssetCatalog.Data;
            switch (t) { case Tab.Entities: return d.entities.Count(e => e.isEntity); case Tab.Objects: return d.entities.Count(e => !e.isEntity); case Tab.Sprites: return d.sprites.Length; case Tab.Sounds: return d.sounds.Length; default: return d.prefabs.Length; }
        }

        private bool Match(string name) => string.IsNullOrEmpty(filter) || (name ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        private void Say(string s) { status.text = s; }

        // ====================================================================== entities
        private void EntityList(Transform l, bool characters)
        {
            foreach (var e in AssetCatalog.Data.entities.Where(x => x.isEntity == characters && (Match(x.id) || Match(x.kind))))
            {
                var ee = e; bool sel = selected == e.id;
                Line(l, (sel ? "> " : "   ") + e.id + (e.kind != e.id ? "   (" + e.kind + ")" : "") + "   [" + e.scene + "]", () => { selected = sel ? null : ee.id; Rebuild(); }, sel);
                if (!sel) continue;
                Line(l, "Position:  " + AssetCatalog.Format(e.x) + ", " + AssetCatalog.Format(e.y) + ", " + AssetCatalog.Format(e.z), null, false, 1);
                Line(l, "Components:  " + string.Join(", ", e.components), null, false, 1);
                Line(l, "Properties you can change (" + LogicSchema.PropertiesOf(e.id).Count + "):", null, true, 1);
                foreach (var p in LogicSchema.PropertiesOf(e.id))
                    Line(l, p.Key + "  [" + p.Type + (p.Limited ? ", " + AssetCatalog.Format(p.Min) + " to " + AssetCatalog.Format(p.Max) : "") + "]" + (string.IsNullOrEmpty(p.Value) ? "" : "  now = " + p.Value), null, false, 2);
                Line(l, "Sprites used (" + e.sprites.Length + "):  " + string.Join(", ", e.sprites.Take(6)) + (e.sprites.Length > 6 ? ", ..." : ""), null, false, 1);
                if (AssetCatalog.HasPreviews) ThumbStrip(l, e.sprites.Take(10));
                Line(l, "Sounds used (" + e.sounds.Length + "):  " + string.Join(", ", e.sounds.Take(6)) + (e.sounds.Length > 6 ? ", ..." : ""), null, false, 1);
                if (characters)
                    Line(l, "+ CREATE A MOD TEMPLATE FROM THIS CHARACTER", () =>
                    {
                        var r = ModStore.CreateEntityTemplate(ee); Say(r.Message);
                    }, true, 1);
            }
        }

        // ====================================================================== sprites
        private void SpriteList(Transform l)
        {
            var all = new List<int>();
            for (int i = 0; i < AssetCatalog.Data.sprites.Length; i++) if (Match(AssetCatalog.Data.sprites[i].name) || Match(AssetCatalog.Data.sprites[i].group)) all.Add(i);
            int pages = Mathf.Max(1, (all.Count + PageSize - 1) / PageSize); page = Mathf.Clamp(page, 0, pages - 1);
            Pager(l, all.Count, pages);
            foreach (var i in all.Skip(page * PageSize).Take(PageSize))
            {
                var sp = AssetCatalog.Data.sprites[i]; int idx = i; bool sel = selected == "s" + i;
                ThumbLine(l, AssetCatalog.SpriteAt(i), (sel ? "> " : "   ") + sp.name + "   " + sp.w + "x" + sp.h, () => { selected = sel ? null : "s" + idx; Rebuild(); }, sel);
                if (!sel) continue;
                Line(l, "Folder:  " + sp.group + "      Pixels per unit:  " + AssetCatalog.Format(sp.ppu), null, false, 1);
                Line(l, "Pivot:  " + AssetCatalog.Format(sp.pivotX) + ", " + AssetCatalog.Format(sp.pivotY) + "      Mod target name:  " + sp.name, null, false, 1);
                if (AssetCatalog.HasPreviews)
                    Line(l, "+ EXPORT AS PNG", () =>
                    {
                        var png = SpriteExport.ToPng(AssetCatalog.SpriteAt(idx));
                        if (png == null) { Say("Could not export."); return; }
                        WebFileSystem.Download(sp.name + ".png", png); Say("Exported " + sp.name + ".png");
                    }, true, 1);
                if (AssetCatalog.HasPreviews)
                    Line(l, "+ USE IN A MOD  (replace this sprite)", () => UseInMod(true, sp.name, SpriteExport.ToPng(AssetCatalog.SpriteAt(idx))), true, 1);
            }
            Pager(l, all.Count, pages);
        }

        private void Pager(Transform l, int count, int pages)
        {
            var row = new GameObject("Pager", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(l, false);
            var h = row.GetComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true;
            row.GetComponent<LayoutElement>().preferredHeight = 50; row.GetComponent<LayoutElement>().minHeight = 50;
            StudioKit.TextButton(row.transform, skin.font, "< PREVIOUS", 26, TextAnchor.MiddleCenter, 0, () => { page = (page + pages - 1) % pages; selected = null; Rebuild(); });
            StudioKit.MakeText(row.transform, skin.font, count + " sprites - page " + (page + 1) + "/" + pages, 26, TextAnchor.MiddleCenter);
            StudioKit.TextButton(row.transform, skin.font, "NEXT >", 26, TextAnchor.MiddleCenter, 0, () => { page = (page + 1) % pages; selected = null; Rebuild(); });
        }

        // ====================================================================== sounds
        private void SoundList(Transform l)
        {
            var d = AssetCatalog.Data;
            for (int i = 0; i < d.sounds.Length; i++)
            {
                var s = d.sounds[i]; if (!Match(s.name) && !Match(s.group)) continue;
                int idx = i; bool sel = selected == "a" + i;
                Line(l, (sel ? "> " : "   ") + s.name + "   " + s.length.ToString("0.0") + " s", () => { selected = sel ? null : "a" + idx; Rebuild(); }, sel);
                if (!sel) continue;
                Line(l, "Folder:  " + s.group + "      Channels:  " + s.channels, null, false, 1);
                if (AssetCatalog.HasPreviews)
                {
                    Line(l, "+ PLAY", () => { var c = AssetCatalog.SoundAt(idx); if (c != null) { preview.Stop(); preview.PlayOneShot(c); } }, true, 1);
                    Line(l, "+ STOP", () => preview.Stop(), true, 1);
                    Line(l, "+ EXPORT AS WAV", () =>
                    {
                        var wav = WavTools.FromClip(AssetCatalog.SoundAt(idx));
                        if (wav == null) { Say("Could not export (streamed clip)."); return; }
                        WebFileSystem.Download(s.name + ".wav", wav); Say("Exported " + s.name + ".wav");
                    }, true, 1);
                    Line(l, "+ USE IN A MOD  (replace this sound)", () => UseInMod(false, s.name, WavTools.FromClip(AssetCatalog.SoundAt(idx))), true, 1);
                }
            }
        }

        // ====================================================================== widgets
        private void ThumbStrip(Transform l, IEnumerable<string> names)
        {
            var row = new GameObject("Thumbs", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(l, false);
            var h = row.GetComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = false; h.childForceExpandWidth = false; h.spacing = 8; h.padding = new RectOffset(72, 0, 0, 0);
            row.GetComponent<LayoutElement>().preferredHeight = 120; row.GetComponent<LayoutElement>().minHeight = 120;
            foreach (var n in names)
            {
                var sp = AssetCatalog.SpriteAt(AssetCatalog.IndexOfSprite(n)); if (sp == null) continue;
                var img = new GameObject("T", typeof(RectTransform), typeof(Image)); img.transform.SetParent(row.transform, false);
                ((RectTransform)img.transform).sizeDelta = new Vector2(100, 110);
                var im = img.GetComponent<Image>(); im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false;
            }
        }

        private void ThumbLine(Transform l, Sprite thumb, string text, Action click, bool emphasis)
        {
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(l, false);
            var h = row.GetComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.spacing = 10;
            var le = row.GetComponent<LayoutElement>(); le.minHeight = 70; le.preferredHeight = 70;
            var img = new GameObject("Thumb", typeof(RectTransform), typeof(Image), typeof(LayoutElement)); img.transform.SetParent(row.transform, false);
            var im = img.GetComponent<Image>(); im.sprite = thumb; im.preserveAspect = true; im.raycastTarget = false; im.enabled = thumb != null;
            var ile = img.GetComponent<LayoutElement>(); ile.minWidth = ile.preferredWidth = 64; ile.minHeight = ile.preferredHeight = 64;
            var b = StudioKit.TextButton(row.transform, skin.font, text, 28, TextAnchor.MiddleLeft, 0, click, emphasis);
            b.AddComponent<LayoutElement>().flexibleWidth = 1;
        }

        private Transform NewList()
        {
            Clear(body);
            var scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(Image));
            scroll.transform.SetParent(body, false);
            var srt = (RectTransform)scroll.transform; Anchor(srt, 0, 0, 1, 1);
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.03f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            var crt = (RectTransform)content.transform; crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1); crt.offsetMin = crt.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>(); v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 4; v.padding = new RectOffset(12, 12, 8, 24);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.GetComponent<ScrollRect>(); sr.content = crt; sr.viewport = srt; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;
            return content.transform;
        }

        private void Heading(Transform l, string text)
        {
            var t = StudioKit.MakeText(l, skin.font, text, 32, TextAnchor.MiddleLeft, true);
            var le = t.gameObject.AddComponent<LayoutElement>(); le.minHeight = 56; le.preferredHeight = 56;
        }

        private void Line(Transform l, string text, Action click, bool emphasis = false, int indent = 0)
        {
            GameObject go;
            if (click != null) go = StudioKit.TextButton(l, skin.font, text, 28, TextAnchor.MiddleLeft, indent * 36f, click, emphasis);
            else { var t = StudioKit.MakeText(l, skin.font, new string(' ', indent * 4) + text, 28, TextAnchor.MiddleLeft, emphasis); go = t.gameObject; }
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 50; le.preferredHeight = 50;
        }

        private RectTransform NewRect(string name, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; Anchor(rt, x0, y0, x1, y1); return rt;
        }

        private static void Anchor(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }
    }
}
