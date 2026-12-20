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
        private const int PageSize = 30;

        private ModUISkin skin;
        private RectTransform tabBar, body;
        private Text status;
        private Tab tab = Tab.Entities;
        private string filter = ""; private int page; private string selected;
        private AudioSource preview;
        private List<string> picker; private Func<string, string> pickerLabel; private Action<string> pickerDone;
        private string lastScrollKey;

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
            tabBar = NewRect("Tabs", 0.03f, 0.82f, 0.97f, 0.995f);
            body = NewRect("Body", 0.03f, 0.13f, 0.97f, 0.815f);
            status = StudioKit.MakeText(transform, skin.font, "", 22, TextAnchor.MiddleLeft); Anchor((RectTransform)status.transform, 0.24f, 0.01f, 0.97f, 0.12f);
            var back = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
            back.transform.SetParent(transform, false); Anchor((RectTransform)back.transform, 0.02f, 0.01f, 0.22f, 0.12f);
            back.GetComponent<Image>().preserveAspect = true;
            ModManagerUI.SetSprites(back.GetComponent<Button>(), skin.back, skin.backSel);
            back.GetComponent<Button>().onClick.AddListener(() => { preview.Stop(); gameObject.SetActive(false); });
            Rebuild();
        }

        // ====================================================================== layout
        private static readonly string[] TabIcons = { "npc_baldi", "door_standard", "picture", "speaker", "gear" };

        private GameObject T(Transform g, Sprite icon, string label, string frame, Action click, Sprite badge = null, int size = 14) =>
            VisualKit.Tile(g, skin.font, icon, label, frame, click, badge, size);

        private static Sprite SpriteByName(string n) { int i = AssetCatalog.IndexOfSprite(n); return i >= 0 ? AssetCatalog.SpriteAt(i) : null; }

        private Sprite EntityIcon(CatalogEntity e)
        {
            var studio = VisualKit.StudioIcon(e.id); if (studio != null) return studio;
            if (AssetCatalog.HasPreviews && e.sprites != null) foreach (var n in e.sprites) { var sp = SpriteByName(n); if (sp != null) return sp; }
            return VisualKit.Glyph(e.isEntity ? "head" : "door");
        }

        public void Rebuild()
        {
            Clear(tabBar);
            var row = tabBar.gameObject.GetComponent<HorizontalLayoutGroup>() ?? tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = true; row.spacing = 6;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var tt = t; int n = Count(t);
                T(tabBar, VisualKit.Glyph(TabIcons[(int)t]), t.ToString().ToUpper() + " " + n, t == tab ? "s" : "b", () => { tab = tt; page = 0; selected = null; Rebuild(); }, null, 15);
            }
            var l = NewList();
            if (picker != null)
            {
                Heading(l, "Add it to which mod?");
                var pg = VisualKit.Grid(l);
                T(pg, VisualKit.Glyph("arrow_l"), "CANCEL", "b", () => { picker = null; Rebuild(); });
                foreach (var id in picker) { var i2 = id; T(pg, VisualKit.Glyph("folder"), Short(pickerLabel(id), 22), "n", () => { var done = pickerDone; picker = null; Rebuild(); done(i2); }); }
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
            switch (tab)
            {
                case Tab.Entities: EntityList(l, true); break;
                case Tab.Objects: EntityList(l, false); break;
                case Tab.Sprites: SpriteList(l); break;
                case Tab.Sounds: SoundList(l); break;
                default: PrefabList(l); break;
            }
        }

        private static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : ".." + s.Substring(s.Length - n);

        private void SearchTile(Transform g) =>
            T(g, VisualKit.Glyph("search"), string.IsNullOrEmpty(filter) ? "SEARCH" : filter, "b", () => TextPrompt.Ask(skin, transform, "Search by name (empty = all):", filter, v => { filter = v.Trim(); page = 0; selected = null; Rebuild(); }), null, 15);

        private void PrefabList(Transform l)
        {
            Line(l, "Prefabs are built into the game; mods cannot add them, but their sprites and sounds can be replaced.", null);
            var g = VisualKit.Grid(l); SearchTile(g);
            foreach (var p in AssetCatalog.Data.prefabs.Where(x => Match(x.name))) T(g, VisualKit.Glyph("gear"), Short(p.name, 22), "n", null, null, 13);
        }

        private void UseInMod(bool sprite, string target, byte[] bytes)
        {
            var mods = ModStore.List();
            if (mods.Count == 0) { Say("Create a mod first (Mod creator > NEW MOD)."); return; }
            if (bytes == null) { Say("Could not read that asset."); return; }
            var ids = mods.Select(x => x.Manifest.id).ToList();
            var names = mods.ToDictionary(x => x.Manifest.id, x => x.Manifest.name);
            picker = new List<string>(ids); pickerLabel = id => names[id];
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

        private void PlaySound(int idx)
        {
            var c = AssetCatalog.SoundAt(idx); if (c == null) { Say("No preview for this sound."); return; }
            preview.Stop(); preview.PlayOneShot(c);
        }

        // ====================================================================== entities
        private void EntityList(Transform l, bool characters)
        {
            var g = VisualKit.Grid(l); SearchTile(g);
            var list = AssetCatalog.Data.entities.Where(x => x.isEntity == characters && (Match(x.id) || Match(x.kind))).ToList();
            foreach (var e in list)
            {
                var ee = e; bool sel = selected == e.id;
                T(g, EntityIcon(e), Short(e.id, 18), sel ? "s" : "n", () => { selected = sel ? null : ee.id; Rebuild(); }, null, 15);
            }
            var cur = list.FirstOrDefault(x => x.id == selected); if (cur == null) { Line(l, "Tap one to see what it uses.", null); return; }
            Heading(l, cur.id + (cur.kind != cur.id ? "   (" + cur.kind + ")" : ""));
            Line(l, "Scene: " + cur.scene + "     " + LogicSchema.PropertiesOf(cur.id).Count + " properties you can change     " + cur.sprites.Length + " sprites     " + cur.sounds.Length + " sounds", null);
            if (characters)
            {
                var ag = VisualKit.Grid(l);
                T(ag, VisualKit.Glyph("plus"), "MAKE A MOD FROM IT", "b", () => { var r = ModStore.CreateEntityTemplate(cur); Say(r.Message); }, null, 14);
            }
            if (cur.sprites.Length > 0 && AssetCatalog.HasPreviews)
            {
                Heading(l, "Sprites  (tap to open it)");
                var sg = VisualKit.Grid(l);
                foreach (var n in cur.sprites.Distinct().Take(PageSize))
                {
                    var name = n;
                    T(sg, SpriteByName(name) ?? VisualKit.Glyph("picture"), Short(name, 16), "n", () => { tab = Tab.Sprites; filter = name; page = 0; selected = "s" + AssetCatalog.IndexOfSprite(name); Rebuild(); });
                }
            }
            if (cur.sounds.Length > 0)
            {
                Heading(l, "Sounds  (tap to listen)");
                var dg = VisualKit.Grid(l);
                foreach (var n in cur.sounds.Distinct().Take(PageSize))
                {
                    var name = n;
                    T(dg, VisualKit.Glyph("speaker"), Short(name, 16), "n", () => { if (AssetCatalog.HasPreviews) PlaySound(AssetCatalog.IndexOfSound(name)); else Say("Metadata only: no preview."); });
                }
            }
        }

        // ====================================================================== sprites
        private void SpriteList(Transform l)
        {
            var all = new List<int>();
            for (int i = 0; i < AssetCatalog.Data.sprites.Length; i++) if (Match(AssetCatalog.Data.sprites[i].name) || Match(AssetCatalog.Data.sprites[i].group)) all.Add(i);
            int pages = Mathf.Max(1, (all.Count + PageSize - 1) / PageSize); page = Mathf.Clamp(page, 0, pages - 1);
            var g = VisualKit.Grid(l); SearchTile(g);
            foreach (var i in all.Skip(page * PageSize).Take(PageSize))
            {
                var sp = AssetCatalog.Data.sprites[i]; int idx = i; bool sel = selected == "s" + i;
                T(g, AssetCatalog.HasPreviews ? AssetCatalog.SpriteAt(i) : VisualKit.Glyph("picture"), Short(sp.name, 16), sel ? "s" : "n", () => { selected = sel ? null : "s" + idx; Rebuild(); });
            }
            PagerTiles(g, pages);
            if (all.Count == 0) Line(l, "(nothing matches)", null);
            int cur; if (selected == null || !selected.StartsWith("s") || !int.TryParse(selected.Substring(1), out cur) || cur < 0 || cur >= AssetCatalog.Data.sprites.Length) return;
            var s = AssetCatalog.Data.sprites[cur];
            Heading(l, s.name);
            Line(l, s.w + "x" + s.h + " px     folder: " + s.group, null);
            if (!AssetCatalog.HasPreviews) return;
            var ag = VisualKit.Grid(l);
            T(ag, VisualKit.Glyph("export"), "EXPORT PNG", "n", () =>
            {
                var png = SpriteExport.ToPng(AssetCatalog.SpriteAt(cur));
                if (png == null) { Say("Could not export."); return; }
                WebFileSystem.Download(s.name + ".png", png); Say("Exported " + s.name + ".png");
            });
            T(ag, VisualKit.Glyph("import"), "USE IN A MOD", "n", () => UseInMod(true, s.name, SpriteExport.ToPng(AssetCatalog.SpriteAt(cur))));
        }

        private void PagerTiles(Transform g, int pages)
        {
            if (pages <= 1) return;
            T(g, VisualKit.Glyph("arrow_l"), "PAGE " + (page + 1) + "/" + pages, "b", () => { page = (page + pages - 1) % pages; selected = null; Rebuild(); });
            T(g, VisualKit.Glyph("arrow_r"), "NEXT", "b", () => { page = (page + 1) % pages; selected = null; Rebuild(); });
        }

        // ====================================================================== sounds
        private void SoundList(Transform l)
        {
            var d = AssetCatalog.Data;
            var all = new List<int>();
            for (int i = 0; i < d.sounds.Length; i++) if (Match(d.sounds[i].name) || Match(d.sounds[i].group)) all.Add(i);
            int pages = Mathf.Max(1, (all.Count + PageSize - 1) / PageSize); page = Mathf.Clamp(page, 0, pages - 1);
            var g = VisualKit.Grid(l); SearchTile(g);
            foreach (var i in all.Skip(page * PageSize).Take(PageSize))
            {
                var s = d.sounds[i]; int idx = i; bool sel = selected == "a" + i;
                T(g, VisualKit.Glyph("speaker"), Short(s.name, 16) + "\n" + s.length.ToString("0.0") + " s", sel ? "s" : "n", () =>
                {
                    selected = "a" + idx; if (AssetCatalog.HasPreviews) PlaySound(idx); Rebuild();   // tapping plays it, and the list stays where it is
                });
            }
            PagerTiles(g, pages);
            if (all.Count == 0) Line(l, "(nothing matches)", null);
            int cur; if (selected == null || !selected.StartsWith("a") || !int.TryParse(selected.Substring(1), out cur) || cur < 0 || cur >= d.sounds.Length) return;
            var sn = d.sounds[cur];
            Heading(l, sn.name);
            Line(l, sn.length.ToString("0.0") + " s     channels: " + sn.channels + "     folder: " + sn.group, null);
            if (!AssetCatalog.HasPreviews) return;
            var ag = VisualKit.Grid(l);
            T(ag, VisualKit.Glyph("play"), "PLAY", "n", () => PlaySound(cur));
            T(ag, VisualKit.Glyph("trash"), "STOP", "n", () => preview.Stop());
            T(ag, VisualKit.Glyph("export"), "EXPORT WAV", "n", () =>
            {
                var wav = WavTools.FromClip(AssetCatalog.SoundAt(cur));
                if (wav == null) { Say("Could not export (streamed clip)."); return; }
                WebFileSystem.Download(sn.name + ".wav", wav); Say("Exported " + sn.name + ".wav");
            });
            T(ag, VisualKit.Glyph("import"), "USE IN A MOD", "n", () => UseInMod(false, sn.name, WavTools.FromClip(AssetCatalog.SoundAt(cur))));
        }

        // ====================================================================== widgets
        private string ScrollKeyNow() => tab + "|" + page + "|" + (picker != null);

        private Transform NewList()
        {
            float keepY = ScrollKeep.Take(body, ScrollKeyNow(), ref lastScrollKey);
            Clear(body);
            var scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(Image));
            scroll.transform.SetParent(body, false);
            var srt = (RectTransform)scroll.transform; Anchor(srt, 0, 0, 1, 1);
            scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.03f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            var crt = (RectTransform)content.transform; crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1); crt.offsetMin = crt.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>(); v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 3; v.padding = new RectOffset(10, 10, 6, 20);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.GetComponent<ScrollRect>(); sr.content = crt; sr.viewport = srt; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;
            ScrollKeep.Restore(this, sr, keepY);
            return content.transform;
        }

        private void Heading(Transform l, string text)
        {
            var t = StudioKit.MakeText(l, skin.font, text, 27, TextAnchor.MiddleLeft, true);
            var le = t.gameObject.AddComponent<LayoutElement>(); le.minHeight = 46; le.preferredHeight = 46;
        }

        private void Line(Transform l, string text, Action click, bool emphasis = false, int indent = 0)
        {
            GameObject go;
            if (click != null) go = StudioKit.TextButton(l, skin.font, text, 24, TextAnchor.MiddleLeft, indent * 30f, click, emphasis);
            else { var t = StudioKit.MakeText(l, skin.font, new string(' ', indent * 4) + text, 24, TextAnchor.MiddleLeft, emphasis); go = t.gameObject; }
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 42; le.preferredHeight = 42;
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
