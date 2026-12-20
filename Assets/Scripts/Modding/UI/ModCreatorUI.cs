using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Mod Creator (final): a category bar (INFO / ASSETS / ENTITIES / WORLD / LOGIC / FINISH) with a sub-tab bar under it.
    /// Everything is chosen from searchable lists (no blind cycling), every change is validated and written to mod.json at once,
    /// and PNG / WAV files can be imported from the device or copied from the game's own assets.
    /// </summary>
    public partial class ModCreatorUI : MonoBehaviour
    {
        public const string ObjectName = "PepeyoModCreator";

        private static readonly string[] CatNames = { "INFO", "ASSETS", "ENTITIES", "WORLD", "LOGIC", "FINISH" };
        private static readonly string[] CatNamesPlus = { "INFO", "ASSETS", "ENTITIES", "WORLD", "LOGIC", "FINISH", "VISUAL" };
        private static readonly string[][] SubNames =
        {
            new[] { "Details", "Dependencies" }, new[] { "Sprites", "Sounds", "Library" }, new[] { "Sheet", "Copies", "Tuning" },
            new[] { "Map", "Objects" }, new[] { "Rules", "Guide" }, new[] { "Check", "Share" },
        };

        private class Picker { public string Heading; public List<string> Options; public Func<string, string> Label; public Action<string> OnPick; public string Filter = ""; public int Page; }
        private const int PickerPage = 30;

        private ModUISkin skin;
        private RectTransform catBar, subBar, body;
        private Text title, status;
        private string modId; private ModManifest m;
        private int cat, sub;
        private string selEntity, selRule, selAsset; private int selCond = -1, selAct = -1;
        private bool deleteArmed;
        private Picker picker;
        private AudioSource preview; private AudioClip previewClip;
        private readonly List<Texture2D> thumbs = new List<Texture2D>();
        private bool importSprite; private string importEntity, importTarget;
        private string sheetEntity, pendTarget; private bool pendSprite;   // entity sheet state

        // ============================================================ open / frame
        public static void Open(Transform anyUnderCanvas, string modId = null, string tabName = null, string ruleId = null)
        {
            var skin = ModUISkin.Load(); if (skin == null) return;
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anyUnderCanvas;
            var existing = root.Find(ObjectName);
            if (existing != null)
            {
                existing.gameObject.SetActive(true); existing.SetAsLastSibling();
                var old = existing.GetComponent<ModCreatorUI>(); old.ShowModList(); if (modId != null) old.OpenMod(modId, tabName, ruleId); return;
            }
            var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(AudioSource));
            go.transform.SetParent(root, false);
            var ui = go.AddComponent<ModCreatorUI>(); ui.skin = skin; ui.preview = go.GetComponent<AudioSource>(); ui.preview.playOnAwake = false;
            ui.Build();
            go.transform.SetAsLastSibling();
            if (modId != null) ui.OpenMod(modId, tabName, ruleId);
        }

        private void Build()
        {
            Anchor((RectTransform)transform, 0, 0, 1, 1);
            GetComponent<Image>().color = Color.white;
            title = Place(StudioKit.MakeText(transform, skin.font, "", 20, TextAnchor.MiddleCenter), 0.05f, 0.5f, 0.06f, 0.51f);
            title.gameObject.SetActive(false);                                  // no big title: the tabs are the header
            catBar = NewRect("Categories", 0.03f, 0.925f, 0.97f, 0.995f);
            subBar = NewRect("SubTabs", 0.03f, 0.855f, 0.97f, 0.925f);
            body = NewRect("Body", 0.03f, 0.13f, 0.97f, 0.85f);
            rail = NewRect("Rail", 0.01f, 0.13f, 0.145f, 0.995f);
            status = Place(StudioKit.MakeText(transform, skin.font, "", 22, TextAnchor.MiddleLeft), 0.24f, 0.01f, 0.97f, 0.12f);
            var back = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
            back.transform.SetParent(transform, false);
            Anchor((RectTransform)back.transform, 0.02f, 0.01f, 0.22f, 0.12f);
            back.GetComponent<Image>().preserveAspect = true;
            ModManagerUI.SetSprites(back.GetComponent<Button>(), skin.back, skin.backSel);
            back.GetComponent<Button>().onClick.AddListener(OnBack);
            ShowModList();
        }

        private void OnBack()
        {
            if (picker != null) { picker = null; Redraw(); return; }
            if (modId != null) { modId = null; m = null; ShowModList(); return; }
            gameObject.SetActive(false);
            var ui = transform.parent.Find(ModManagerUI.ObjectName);
            if (ui != null) ui.GetComponent<ModManagerUI>().Refresh();
        }

        private void Say(string s) { status.text = s; }
        private void OnDisable() { ClearThumbs(); }

        // ============================================================ mod list
        public void ShowModList()
        {
            ApplyLayout(false);
            modId = null; m = null; picker = null; Say(""); Clear(catBar); Clear(subBar);
            var list = NewList();
            Heading(list, "Your mods");
            var mods = ModStore.List();
            if (mods.Count == 0) Line(list, "(none yet)", null);
            foreach (var mod in mods)
            {
                var id = mod.Manifest.id;
                Line(list, (mod.Enabled ? "[ON]  " : "[OFF] ") + mod.Manifest.name + "   (" + id + ")", () => OpenMod(id));
            }
            Heading(list, "Start something new");
            Line(list, "+ NEW EMPTY MOD", () => Ask("Name of the new mod:", "My Mod", name =>
            {
                var id = Slug(name); var r = ModStore.Create(id, name.Trim()); Say(r.Message); if (r.Ok) OpenMod(id);
            }), true);
            Line(list, "+ NEW MOD FROM A GAME CHARACTER  (copies its sprites and sounds)", () =>
                Pick("Which character?", LogicSchema.BaseEntities, s => s, id =>
                {
                    var ent = AssetCatalog.Entity(id); var r = ModStore.CreateEntityTemplate(ent); Say(r.Message);
                    if (r.Ok) OpenMod(r.ModId); else ShowModList();
                }), true);
            Line(list, "ASSET LIBRARY  (every sprite, sound, character and object of the game)", () => AssetLibraryUI.Open(transform), true);
        }

        private void OpenMod(string id, string tabName = null, string ruleId = null)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == id); if (mod == null) return;
            modId = id; m = mod.Manifest; picker = null; selEntity = null; sheetEntity = pendTarget = null; selRule = ruleId; selAsset = null; selCond = selAct = -1; deleteArmed = false;
            cat = 0; sub = 0; Say(""); visual = tabName == null && ruleId == null; vPage = 0; vObjects = false; delArm = null;
            switch (tabName)
            {
                case "Entities": cat = 2; break;
                case "Map": cat = 3; break;
                case "Logic": cat = 4; break;
            }
            Rebuild();
        }

        // ============================================================ editor frame
        private void Rebuild()
        {
            if (m == null) { ShowModList(); return; }
            title.text = m.name;
            if (visual) { RebuildVisual(); return; }
            ApplyLayout(false);
            DrawBar(catBar, CatNamesPlus, cat, 24, i => { picker = null; selAsset = null; Say(""); if (i >= CatNames.Length) { visual = true; Rebuild(); return; } cat = i; sub = 0; Rebuild(); });
            DrawBar(subBar, SubNames[cat], sub, 22, i => { sub = i; picker = null; selAsset = null; Say(""); Rebuild(); });
            var l = NewList();
            if (picker != null) { DrawPicker(l); return; }
            switch (CatNames[cat] + "/" + SubNames[cat][sub])
            {
                case "INFO/Details": BuildInfo(l); break;
                case "INFO/Dependencies": BuildDependencies(l); break;
                case "ASSETS/Sprites": BuildSprites(l, null); break;
                case "ASSETS/Sounds": BuildSounds(l, null); break;
                case "ASSETS/Library": BuildLibrary(l); break;
                case "ENTITIES/Sheet": BuildSheet(l); break;
                case "ENTITIES/Copies": BuildCopies(l); break;
                case "ENTITIES/Tuning": BuildTuning(l, true); break;
                case "WORLD/Map": BuildMap(l); break;
                case "WORLD/Objects": BuildTuning(l, false); break;
                case "LOGIC/Rules": BuildLogic(l); break;
                case "LOGIC/Guide": BuildGuide(l); break;
                case "FINISH/Check": BuildCheck(l); break;
                default: BuildShare(l); break;
            }
        }

        private void DrawBar(RectTransform bar, string[] names, int current, int size, Action<int> pick)
        {
            Clear(bar);
            var row = bar.gameObject.GetComponent<HorizontalLayoutGroup>();
            if (row == null) row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = true; row.spacing = 4;
            for (int i = 0; i < names.Length; i++)
            {
                int ii = i;
                StudioKit.TextButton(bar, skin.font, (i == current ? "[ " : "") + names[i].ToUpper() + (i == current ? " ]" : ""), size, TextAnchor.MiddleCenter, 0, () => pick(ii), i == current);
            }
        }

        private void Commit(string okMessage = null)
        {
            var r = ModStore.Save(m);
            if (!r.Ok)
            {
                Say("Not saved: " + r.Message);
                var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod != null) m = mod.Manifest;
            }
            else if (okMessage != null) Say(okMessage);
            Rebuild();
        }

        // ============================================================ searchable picker
        private void Pick(string heading, IEnumerable<string> options, Func<string, string> label, Action<string> onPick)
        {
            picker = new Picker { Heading = heading, Options = options.ToList(), Label = label ?? (s => s), OnPick = onPick };
            Redraw();
        }

        /// <summary>Rebuilds the current screen; works from the mod list too (picker without an open mod).</summary>
        private void Redraw()
        {
            if (m != null) Rebuild();
            else if (picker != null) { Clear(catBar); Clear(subBar); DrawPicker(NewList()); }
            else ShowModList();
        }

        private void DrawPicker(Transform l)
        {
            var p = picker;
            Heading(l, p.Heading);
            Line(l, "SEARCH:  " + (string.IsNullOrEmpty(p.Filter) ? "(all)  tap to search" : p.Filter), () => Ask("Search (empty = all):", p.Filter, v => { p.Filter = v.Trim(); p.Page = 0; Redraw(); }), true);
            Line(l, "CANCEL", () => { picker = null; Redraw(); }, true);
            var shown = p.Options.Where(o => string.IsNullOrEmpty(p.Filter) || p.Label(o).IndexOf(p.Filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            int pages = Mathf.Max(1, (shown.Count + PickerPage - 1) / PickerPage); p.Page = Mathf.Clamp(p.Page, 0, pages - 1);
            if (shown.Count == 0) Line(l, "(nothing matches)", null);
            if (pages > 1) Pager(l, shown.Count, pages, p);
            foreach (var o in shown.Skip(p.Page * PickerPage).Take(PickerPage))
            {
                var opt = o;
                Line(l, p.Label(o), () => { var cb = p.OnPick; picker = null; Redraw(); cb(opt); });
            }
            if (pages > 1) Pager(l, shown.Count, pages, p);
        }

        private void Pager(Transform l, int count, int pages, Picker p)
        {
            var row = new GameObject("Pager", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(l, false);
            var h = row.GetComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true;
            row.GetComponent<LayoutElement>().preferredHeight = 42; row.GetComponent<LayoutElement>().minHeight = 42;
            StudioKit.TextButton(row.transform, skin.font, "< PREVIOUS", 22, TextAnchor.MiddleCenter, 0, () => { p.Page = (p.Page + pages - 1) % pages; Redraw(); });
            StudioKit.MakeText(row.transform, skin.font, count + " found - page " + (p.Page + 1) + "/" + pages, 22, TextAnchor.MiddleCenter);
            StudioKit.TextButton(row.transform, skin.font, "NEXT >", 22, TextAnchor.MiddleCenter, 0, () => { p.Page = (p.Page + 1) % pages; Redraw(); });
        }

        // ============================================================ INFO
        private void BuildInfo(Transform l)
        {
            Heading(l, "Mod information");
            Line(l, "Name:  " + m.name, () => Ask("Mod name:", m.name, v => { if (!string.IsNullOrWhiteSpace(v)) { m.name = v.Trim(); Commit(); } }));
            Line(l, "Id:  " + m.id + "   (fixed)", null);
            Line(l, "Version:  " + m.version, () => Ask("Version:", m.version, v => { m.version = v.Trim(); Commit(); }));
            Line(l, "Author:  " + (string.IsNullOrEmpty(m.author) ? "(empty)" : m.author), () => Ask("Author:", m.author, v => { m.author = v.Trim(); Commit(); }));
            Line(l, "Description:  " + (string.IsNullOrEmpty(m.description) ? "(empty)" : m.description), () => Ask("Description:", m.description, v => { m.description = v.Trim(); Commit(); }));
            Heading(l, "What is inside");
            Line(l, ModCheck.Summary(m), null);
            Line(l, "Format version " + m.formatVersion + "   -   size on device " + Size(ModStore.DiskBytes(m.id)), null);
        }

        private void BuildDependencies(Transform l)
        {
            Heading(l, "This mod needs these mods installed and enabled");
            var deps = (m.dependencies ?? new string[0]).ToList();
            if (deps.Count == 0) Line(l, "(none)", null);
            foreach (var d in deps) { var dd = d; Line(l, "- " + d + "   [remove]", () => { m.dependencies = deps.Where(x => x != dd).ToArray(); Commit(); }); }
            var others = ModStore.List().Select(x => x.Manifest.id).Where(x => x != m.id && !deps.Contains(x)).ToList();
            if (others.Count > 0) Line(l, "+ ADD A DEPENDENCY", () => Pick("Mods you can depend on", others, s => s, id => { deps.Add(id); m.dependencies = deps.ToArray(); Commit(); }), true);
            else Line(l, "(no other mods installed)", null);
        }

        // ============================================================ ASSETS: sprites
        private void BuildSprites(Transform l, string entityId, ICollection<string> only = null)
        {
            var def = entityId == null ? null : (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == entityId);
            var full = (def != null ? def.spriteOverrides : m.spriteOverrides) ?? new SpriteOverride[0];
            var list = only == null ? full : full.Where(x => only.Contains(x.target)).ToArray();
            int indent = entityId == null ? 0 : 2;
            if (entityId == null && only == null) { Heading(l, "Sprites this mod replaces (" + list.Length + ")"); Line(l, "Each one swaps a game sprite everywhere it appears. Animations keep working.", null); }
            int shownThumbs = 0;
            foreach (var so in list)
            {
                var s = so; bool sel = selAsset == "s:" + entityId + ":" + so.target;
                var bytes = ModStore.ReadFile(m.id, so.file); var size = bytes != null ? ModStore.PngSize(bytes) : null;
                string text = (sel ? "> " : "   ") + so.target + (size != null ? "   " + size.Value.x + "x" + size.Value.y : "   (file missing)");
                Texture2D tex = null;
                if (bytes != null && shownThumbs < 40) { tex = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (tex.LoadImage(bytes)) { tex.filterMode = FilterMode.Point; thumbs.Add(tex); shownThumbs++; } else { Destroy(tex); tex = null; } }
                ThumbLine(l, tex, text, () => { selAsset = sel ? null : "s:" + entityId + ":" + s.target; Rebuild(); }, sel);
                if (!sel) continue;
                Line(l, "File:  " + so.file, null, false, 1 + indent / 2);
                PickerLine(l, "+ REPLACE THE FILE  (choose a PNG from your device)", () => BeginImport(true, entityId, s.target), 1 + indent / 2);
                if (bytes != null) Line(l, "+ EXPORT THE PNG  (edit it, then replace the file)", () => { WebFileSystem.Download(Path.GetFileName(s.file), bytes); Say("Exported " + Path.GetFileName(s.file)); }, true, 1 + indent / 2);
                Line(l, "+ REMOVE THIS REPLACEMENT", () =>
                {
                    var rest = full.Where(x => x != s).ToArray();
                    if (def != null) def.spriteOverrides = rest; else m.spriteOverrides = rest;
                    selAsset = null; Commit("Removed (the file stays until you clean unused files).");
                }, true, 1 + indent / 2);
            }
            if (list.Length == 0) Line(l, "(none yet)", null, false, indent / 2);
            PickerLine(l, "+ IMPORT A PNG FROM YOUR DEVICE", () => BeginImport(true, entityId, null), indent / 2);
            Line(l, "+ START FROM A GAME SPRITE  (copies the original so you can edit it)", () => StartFromGameSprite(entityId, only != null ? sheetBaseFor(entityId) : null), true, indent / 2);
            if (entityId == null && only == null) Line(l, "+ OPEN THE ASSET LIBRARY", () => AssetLibraryUI.Open(transform), true);
        }

        private void StartFromGameSprite(string entityId, string forBase = null)
        {
            if (!AssetCatalog.Loaded) { Say("No catalog yet: run the export-catalog workflow first."); return; }
            if (!AssetCatalog.HasPreviews) { Say("The catalog has no previews, so sprites cannot be copied."); return; }
            IEnumerable<string> names = AssetCatalog.Data.sprites.Select(x => x.name);
            string heading = "Choose the game sprite to start from";
            var def = entityId == null ? null : (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == entityId);
            var baseEnt = def != null ? AssetCatalog.Entity(def.baseEntity) : forBase != null ? AssetCatalog.Entity(forBase) : null;
            if (baseEnt != null && baseEnt.sprites != null && baseEnt.sprites.Length > 0) { names = baseEnt.sprites; heading = "Sprites of " + baseEnt.id; }
            Pick(heading, names.Distinct(), n => { int i = AssetCatalog.IndexOfSprite(n); return i >= 0 ? n + "   " + AssetCatalog.Data.sprites[i].w + "x" + AssetCatalog.Data.sprites[i].h : n; }, n =>
            {
                var png = SpriteExport.ToPng(AssetCatalog.SpriteAt(AssetCatalog.IndexOfSprite(n)));
                var r = ModStore.AddAsset(m, true, n, png, entityId);
                selAsset = null; Commit(r.Ok ? "Copied " + n + ". Export it, edit it, then replace the file." : r.Message);
            });
        }

        // ============================================================ ASSETS: sounds
        private void BuildSounds(Transform l, string entityId, ICollection<string> only = null)
        {
            var def = entityId == null ? null : (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == entityId);
            var full = (def != null ? def.soundOverrides : m.soundOverrides) ?? new SoundOverride[0];
            var list = only == null ? full : full.Where(x => only.Contains(x.target)).ToArray();
            int indent = entityId == null ? 0 : 2;
            if (entityId == null && only == null) { Heading(l, "Sounds this mod replaces (" + list.Length + ")"); Line(l, "Only .wav files. Convert mp3/ogg to .wav first (max 90 s, mono or stereo).", null); }
            foreach (var so in list)
            {
                var s = so; bool sel = selAsset == "a:" + entityId + ":" + so.target;
                var bytes = ModStore.ReadFile(m.id, so.file);
                Line(l, (sel ? "> " : "   ") + so.target + (bytes != null ? "   " + Size(bytes.Length) : "   (file missing)"), () => { selAsset = sel ? null : "a:" + entityId + ":" + s.target; Rebuild(); }, sel, indent / 2);
                if (!sel) continue;
                Line(l, "File:  " + so.file, null, false, 1 + indent / 2);
                if (bytes != null) Line(l, "+ TEST", () => PlayPreview(bytes), true, 1 + indent / 2);
                if (bytes != null) Line(l, "+ EXPORT THE WAV", () => { WebFileSystem.Download(Path.GetFileName(s.file), bytes); Say("Exported " + Path.GetFileName(s.file)); }, true, 1 + indent / 2);
                PickerLine(l, "+ REPLACE THE FILE  (choose a WAV from your device)", () => BeginImport(false, entityId, s.target), 1 + indent / 2);
                Line(l, "+ REMOVE THIS REPLACEMENT", () =>
                {
                    var rest = full.Where(x => x != s).ToArray();
                    if (def != null) def.soundOverrides = rest; else m.soundOverrides = rest;
                    selAsset = null; Commit("Removed.");
                }, true, 1 + indent / 2);
            }
            if (list.Length == 0) Line(l, "(none yet)", null, false, indent / 2);
            PickerLine(l, "+ IMPORT A WAV FROM YOUR DEVICE", () => BeginImport(false, entityId, null), indent / 2);
            Line(l, "+ START FROM A GAME SOUND  (copies the original)", () => StartFromGameSound(entityId, only != null ? sheetBaseFor(entityId) : null), true, indent / 2);
        }

        private void StartFromGameSound(string entityId, string forBase = null)
        {
            if (!AssetCatalog.Loaded) { Say("No catalog yet: run the export-catalog workflow first."); return; }
            if (!AssetCatalog.HasPreviews) { Say("The catalog has no previews, so sounds cannot be copied."); return; }
            IEnumerable<string> names = AssetCatalog.Data.sounds.Select(x => x.name);
            string heading = "Choose the game sound to start from";
            var def = entityId == null ? null : (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == entityId);
            var baseEnt = def != null ? AssetCatalog.Entity(def.baseEntity) : forBase != null ? AssetCatalog.Entity(forBase) : null;
            if (baseEnt != null && baseEnt.sounds != null && baseEnt.sounds.Length > 0) { names = baseEnt.sounds; heading = "Sounds of " + baseEnt.id; }
            Pick(heading, names.Distinct(), n => { int i = AssetCatalog.IndexOfSound(n); return i >= 0 ? n + "   " + AssetCatalog.Data.sounds[i].length.ToString("0.0") + " s" : n; }, n =>
            {
                var wav = WavTools.FromClip(AssetCatalog.SoundAt(AssetCatalog.IndexOfSound(n)));
                if (wav == null) { Say("That sound cannot be copied (streamed or unreadable)."); Rebuild(); return; }
                var r = ModStore.AddAsset(m, false, n, wav, entityId);
                selAsset = null; Commit(r.Ok ? "Copied " + n + "." : r.Message);
            });
        }

        private void PlayPreview(byte[] wav)
        {
            if (previewClip != null) Destroy(previewClip);
            previewClip = WavTools.ToClip(wav, "preview");
            if (previewClip == null) { Say("Could not decode that WAV."); return; }
            preview.Stop(); preview.PlayOneShot(previewClip);
        }

        private void BuildLibrary(Transform l)
        {
            Heading(l, "Game assets");
            if (!AssetCatalog.Loaded)
            {
                Line(l, "No catalog found. Run the 'export-catalog' workflow on GitHub (or in Unity:", null);
                Line(l, "Pepeyo > Modding > Export Asset Catalog) and build again.", null);
            }
            else
            {
                var d = AssetCatalog.Data;
                Line(l, d.entities.Count(e => e.isEntity) + " characters, " + d.entities.Count(e => !e.isEntity) + " objects, " + d.sprites.Length + " sprites, " + d.sounds.Length + " sounds.", null);
                Line(l, AssetCatalog.HasPreviews ? "Previews included: sprites and sounds can be copied into your mod." : "Metadata only: export the catalog 'with previews' to copy sprites and sounds.", null);
            }
            Line(l, "+ OPEN THE ASSET LIBRARY", () => AssetLibraryUI.Open(transform), true);
            Heading(l, "How to replace an asset");
            Line(l, "1. Sprites / Sounds: START FROM a game asset, export it, edit it, REPLACE THE FILE.", null);
            Line(l, "2. Or IMPORT your own PNG / WAV and type the name of the game asset it replaces.", null);
            Line(l, "3. Characters: ENTITIES > Sheet makes copies of characters with their own sprites and sounds.", null);
        }

        // ============================================================ import flow (device files)
        private void BeginImport(bool sprite, string entityId, string fixedTarget)
        {
            importSprite = sprite; importEntity = entityId; importTarget = fixedTarget;
            WebFileSystem.PickFile(gameObject.name, nameof(OnFilePicked), nameof(OnFileError), ModStore.MaxFileBytes, sprite ? ".png" : ".wav");
        }

        // called by the browser file picker (SendMessage) - names must match
        public void OnFilePicked(string payload)
        {
            int nl = payload.IndexOf('\n'); if (nl < 0) { Say("Could not read the file."); return; }
            var name = payload.Substring(0, nl); byte[] bytes;
            try { bytes = Convert.FromBase64String(payload.Substring(nl + 1)); } catch { Say("Could not read the file."); return; }
            var stem = Path.GetFileNameWithoutExtension(name);
            if (importTarget != null) { FinishImport(importTarget, bytes); return; }
            Ask("Name of the game " + (importSprite ? "sprite" : "sound") + " this replaces:", stem, target => FinishImport(target.Trim(), bytes));
        }
        public void OnFileError(string message) => Say(message);

        private void FinishImport(string target, byte[] bytes)
        {
            pendTarget = null;
            if (AssetCatalog.Loaded && !(importSprite ? AssetCatalog.HasSprite(target) : AssetCatalog.HasSound(target)))
            { Say("The game has no " + (importSprite ? "sprite" : "sound") + " named '" + target + "'. Use START FROM to browse the names."); Rebuild(); return; }
            var r = ModStore.AddAsset(m, importSprite, target, bytes, importEntity);
            selAsset = null; Commit(r.Ok ? "Imported for " + target + "." : r.Message);
        }

        // ============================================================ ENTITIES: sheet (everything about ONE entity in one place)
        private EntityDef OwnDef(string id) => (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == id);

        private string RootOf(string id)
        {
            for (int i = 0; i < 8; i++) { var d = OwnDef(id); if (d == null) break; id = d.baseEntity; }
            return id;
        }

        private string sheetBaseFor(string entityId) => RootOf(entityId ?? sheetEntity);

        /// <summary>The original entity plus every copy of it made by this mod.</summary>
        private List<string> Family(string id)
        {
            var root = RootOf(id); var list = new List<string> { root };
            foreach (var e in m.entities ?? new EntityDef[0]) if (RootOf(e.id) == root && !list.Contains(e.id)) list.Add(e.id);
            return list;
        }

        private static string CleanId(string s)
        {
            var t = new string((s ?? "").Trim().Select(ch => char.IsLetterOrDigit(ch) && ch < 128 ? ch : '_').ToArray()).Trim('_');
            return t.Length > 39 ? t.Substring(0, 39) : t;
        }

        private string FreeEntityId(string prefix, List<EntityDef> ents)
        {
            prefix = CleanId(prefix); if (prefix.Length == 0 || !char.IsLetter(prefix[0])) prefix = "Copy" + prefix;
            if (prefix.Length > 34) prefix = prefix.Substring(0, 34);
            for (int i = 2; i < 1000; i++)
            {
                var id = prefix + i;
                if (ents.Any(x => x.id == id) || Array.IndexOf(LogicSchema.BaseEntities, id) >= 0 || id == LogicSchema.PlayerId) continue;
                return id;
            }
            return prefix + "X";
        }

        private static string NormValue(LogicSchema.PropMeta? meta, string v)
        {
            v = (v ?? "").Trim(); if (!meta.HasValue) return v;
            var p = meta.Value; var w = v.ToLowerInvariant();
            if (p.Type == "float" || p.Type == "int")
            {
                if (w == "inf" || w == "infinite" || w == "infinity" || w == "\u221e" || w == "max") return AssetCatalog.Format(p.Max);
                if (w == "min") return AssetCatalog.Format(p.Min);
            }
            return v;
        }

        private static string ValueTip(LogicSchema.PropMeta? meta) =>
            meta.HasValue && (meta.Value.Type == "float" || meta.Value.Type == "int") ? "\n(type max for the highest allowed value)" : "";

        private void SetProp(string id, string key, string value)
        {
            var def = OwnDef(id);
            if (def != null)
            {
                var l = (def.propertyOverrides ?? new PropertyOverride[0]).Where(x => x.key != key).ToList();
                if (value != null) l.Add(new PropertyOverride { entity = id, key = key, value = value });
                def.propertyOverrides = l.ToArray();
            }
            else
            {
                var l = (m.propertyOverrides ?? new PropertyOverride[0]).Where(x => !(x.entity == id && x.key == key)).ToList();
                if (value != null) l.Add(new PropertyOverride { entity = id, key = key, value = value });
                m.propertyOverrides = l.ToArray();
            }
        }

        private void ApplyProp(string id, string key, string value)
        {
            var family = Family(id);
            if (family.Count < 2 || LogicSchema.IsObject(RootOf(id))) { SetProp(id, key, value); Commit(); return; }
            Pick("Apply this change to...", new[] { "one", "all" },
                s => s == "one" ? "Only " + id : "All " + family.Count + ":  " + string.Join(", ", family.ToArray()),
                choice => { foreach (var t in choice == "all" ? family : new List<string> { id }) SetProp(t, key, value); Commit(); });
        }

        private void MakeCopies(string srcId, int n, string name)
        {
            var ents = (m.entities ?? new EntityDef[0]).ToList(); var src = OwnDef(srcId); var root = RootOf(srcId); string last = null;
            for (int i = 0; i < n; i++)
            {
                var id = name ?? FreeEntityId(srcId, ents);
                if (!ModValidator.EntityIdRegex.IsMatch(id) || ents.Any(x => x.id == id) || Array.IndexOf(LogicSchema.BaseEntities, id) >= 0 || id == LogicSchema.PlayerId)
                { Say("'" + id + "' is not a free name. Start with a letter; letters, digits and _ only."); return; }
                var d = new EntityDef { id = id, baseEntity = root };
                if (src != null)
                {
                    d.spriteOverrides = (src.spriteOverrides ?? new SpriteOverride[0]).Select(x => new SpriteOverride { target = x.target, file = x.file }).ToArray();
                    d.soundOverrides = (src.soundOverrides ?? new SoundOverride[0]).Select(x => new SoundOverride { target = x.target, file = x.file }).ToArray();
                    d.propertyOverrides = (src.propertyOverrides ?? new PropertyOverride[0]).Select(x => new PropertyOverride { entity = id, key = x.key, value = x.value }).ToArray();
                }
                ents.Add(d); last = id;
            }
            m.entities = ents.ToArray();
            if (n == 1) sheetEntity = last;
            Commit(n == 1 ? "Created " + last + "." : "Created " + n + " copies of " + srcId + ".");
        }

        private static bool ParseXYZ(string v, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            var p = (v ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            return p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z);
        }

        private bool Involves(LogicRule r, string id) =>
            r.onEntity == id || (r.conditions ?? new LogicCondition[0]).Any(c => c.entity == id)
            || (r.actions ?? new LogicAction[0]).Any(a => a.entity == id || a.atEntity == id);

        private string NewRuleId(List<LogicRule> rules)
        {
            int i = rules.Count + 1; string id = "rule_" + i;
            while (rules.Any(x => x.id == id)) id = "rule_" + (++i);
            return id;
        }

        private void AddRule(LogicRule r, bool pickOnMap = false)
        {
            var rules = (m.logic ?? new LogicRule[0]).ToList(); r.id = NewRuleId(rules); rules.Add(r); m.logic = rules.ToArray();
            var res = ModStore.Save(m);
            if (!res.Ok) { Say("Not saved: " + res.Message); var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod != null) m = mod.Manifest; Rebuild(); return; }
            if (pickOnMap) { MapEditorSession.Begin(m.id, r.id, 0); return; }
            Say("Rule added: " + r.name); Rebuild();
        }

        /// <summary>WHEN [event] (+ notebooks) THEN change a property of this entity, or spawn it. Builds the LOGIC rule for you.</summary>
        private void QuickRule(string id, bool spawn)
        {
            Pick("WHEN does it happen?", LogicSchema.Events, LogicSchema.Label, ev =>
            {
                if (ev == GameEvents.NotebookCollected) Ask("After how many notebooks? (1-10)", "3", v => QuickRuleBody(id, spawn, ev, Mathf.Clamp(Mathf.RoundToInt(Num(v, 3f)), 1, 10)));
                else QuickRuleBody(id, spawn, ev, 0);
            });
        }

        private void QuickRuleBody(string id, bool spawn, string ev, int notebooks)
        {
            var r = new LogicRule { name = "", on = ev, once = true, conditions = new LogicCondition[0], actions = new LogicAction[0] };
            if (notebooks > 0) { var c = new LogicCondition(); ResetCond(c, LogicSchema.CondNotebooks); c.value = notebooks.ToString(CultureInfo.InvariantCulture); r.conditions = new[] { c }; }
            string when = (notebooks > 0 ? notebooks + " notebooks" : LogicSchema.Label(ev));
            if (!spawn)
            {
                var all = LogicSchema.PropertiesOf(RootOf(id));
                if (all.Count == 0) { Say(id + " has no properties to change."); return; }
                Pick("Property of " + id, all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), key =>
                {
                    var meta = all.First(x => x.Key == key);
                    Ask(ValueHelp(meta) + ValueTip(meta), string.IsNullOrEmpty(meta.Value) ? "1" : meta.Value, v =>
                    {
                        v = NormValue(meta, v); var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                        var a = new LogicAction(); ResetAct(a, LogicSchema.ActSetProperty); a.entity = id; a.key = key; a.value = v;
                        r.actions = new[] { a }; r.name = "When " + when + ": " + meta.Label + " of " + id + " = " + v; AddRule(r);
                    });
                });
                return;
            }
            Pick("Where does " + id + " appear?", new[] { "coords", "map", "baldi" },
                s => s == "coords" ? "At coordinates (type x, y, z)" : s == "map" ? "Pick a point on the map (opens the school)" : "Next to Baldi",
                where =>
                {
                    var a = new LogicAction(); ResetAct(a, LogicSchema.ActSpawn); a.entity = id;
                    r.actions = new[] { a }; r.name = "When " + when + ": " + id + " appears";
                    if (where == "baldi") { a.atEntity = "Baldi"; a.offsetX = 4f; AddRule(r); }
                    else if (where == "map") { a.hasPosition = true; AddRule(r, true); }
                    else Ask("Coordinates x, y, z:", "0, 0, 0", v =>
                    {
                        float x, y, z; if (!ParseXYZ(v, out x, out y, out z)) { Say("Type three numbers, like: 5.87, 0, 4.22"); return; }
                        a.hasPosition = true; a.x = x; a.y = y; a.z = z; AddRule(r);
                    });
                });
        }

        private void BuildSheet(Transform l)
        {
            Heading(l, "Entity sheet");
            if (sheetEntity != null && !EntityChoices(false).Contains(sheetEntity)) sheetEntity = null;
            Action choose = () => Pick("Which entity?", EntityChoices(false), Who, e => { sheetEntity = e; pendTarget = null; Rebuild(); });
            if (sheetEntity == null)
            {
                Line(l, "Pick an entity: its copies, sprites, sounds, properties and rules are all here.", null);
                Line(l, "+ SELECT AN ENTITY", choose, true);
                return;
            }
            var id = sheetEntity; var def = OwnDef(id); var baseId = RootOf(id);
            bool isPlayer = id == LogicSchema.PlayerId, isObject = LogicSchema.IsObject(baseId);
            bool canCopy = !isPlayer && !isObject && Array.IndexOf(LogicSchema.BaseEntities, baseId) >= 0;
            var ce = AssetCatalog.Entity(baseId);
            Line(l, "> " + Who(id) + (def != null ? "   (copy of " + def.baseEntity + ")" : "") + "      [tap to change]", choose, true);

            // ---- copies
            if (canCopy)
            {
                Heading(l, "Copies");
                var family = Family(id);
                if (family.Count > 1) foreach (var f in family) { var ff = f; Line(l, (ff == id ? "> " : "   ") + ff + (ff == baseId ? "   (original)" : ""), () => { sheetEntity = ff; pendTarget = null; Rebuild(); }, ff == id, 1); }
                Line(l, "+ COPY THIS ENTITY  (one or several)", () => Ask("How many copies? (1-8)", "1", v =>
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt(Num(v, 1f)), 1, 8);
                    if (n > 1) { MakeCopies(id, n, null); return; }
                    var ents = (m.entities ?? new EntityDef[0]).ToList();
                    Ask("Name of the copy (letters, digits, _):", FreeEntityId(id, ents), name => MakeCopies(id, 1, CleanId(name)));
                }), true, 1);
                if (def != null) Line(l, "DELETE THIS COPY", () =>
                {
                    m.entities = (m.entities ?? new EntityDef[0]).Where(x => x != def).ToArray();
                    foreach (var r in m.logic ?? new LogicRule[0]) r.actions = (r.actions ?? new LogicAction[0]).Where(a => a.entity != id).ToArray();
                    sheetEntity = baseId; Commit("Copy deleted.");
                }, true, 1);
            }

            // ---- sprites
            Heading(l, "Sprites");
            if (def == null && !isObject) Line(l, "Changing a game character's sprite changes it everywhere. Make a copy to change only one.", null);
            if (def != null) BuildSprites(l, id);
            else BuildSprites(l, null, ce != null ? new HashSet<string>(ce.sprites) : null);
            if (ce != null && ce.sprites != null && ce.sprites.Length > 0)
                Line(l, "+ REPLACE A SPRITE WITH MY PNG  (pick which one first)", () => Pick("Sprite of " + baseId, ce.sprites.Distinct(), n => n, n => { pendTarget = n; pendSprite = true; Rebuild(); }), true);

            // ---- sounds
            Heading(l, "Sounds");
            if (def != null) BuildSounds(l, id);
            else BuildSounds(l, null, ce != null ? new HashSet<string>(ce.sounds) : null);
            if (ce != null && ce.sounds != null && ce.sounds.Length > 0)
                Line(l, "+ REPLACE A SOUND WITH MY WAV  (pick which one first)", () => Pick("Sound of " + baseId, ce.sounds.Distinct(), n => n, n => { pendTarget = n; pendSprite = false; Rebuild(); }), true);
            if (pendTarget != null)
            {
                Line(l, "Replacing " + (pendSprite ? "sprite " : "sound ") + pendTarget + ":", null, true);
                PickerLine(l, "+ CHOOSE THE " + (pendSprite ? "PNG" : "WAV") + " FILE FROM YOUR DEVICE", () => BeginImport(pendSprite, def != null ? id : null, pendTarget), 1);
                Line(l, "CANCEL", () => { pendTarget = null; Rebuild(); }, true, 1);
            }

            // ---- properties
            Heading(l, "Properties");
            var mine = def != null ? (def.propertyOverrides ?? new PropertyOverride[0]).ToList() : (m.propertyOverrides ?? new PropertyOverride[0]).Where(x => x.entity == id).ToList();
            if (mine.Count == 0) Line(l, "(no changes yet)", null, false, 1);
            foreach (var p in mine)
            {
                var pp = p; var meta = LogicSchema.Meta(baseId, p.key);
                Line(l, (meta.HasValue ? meta.Value.Label : p.key) + " = " + p.value + "   (tap to change, empty removes)", () => Ask(ValueHelp(meta) + ValueTip(meta), pp.value, v =>
                {
                    v = NormValue(meta, v);
                    if (v.Length == 0) { SetProp(id, pp.key, null); Commit("Removed."); return; }
                    var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                    SetProp(id, pp.key, v); Commit();
                }), false, 1);
            }
            Line(l, "+ CHANGE A PROPERTY", () =>
            {
                var all = LogicSchema.PropertiesOf(baseId);
                if (all.Count == 0) { Say(id + " has no properties to change."); return; }
                Pick("Property of " + id, all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), key =>
                {
                    var meta = all.First(x => x.Key == key);
                    Ask(ValueHelp(meta) + ValueTip(meta), string.IsNullOrEmpty(meta.Value) ? "1" : meta.Value, v =>
                    {
                        v = NormValue(meta, v); var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                        ApplyProp(id, key, v);
                    });
                });
            }, true, 1);

            // ---- rules
            Heading(l, "Rules");
            var related = (m.logic ?? new LogicRule[0]).Where(r => Involves(r, id)).ToList();
            if (related.Count == 0) Line(l, "(no rules mention " + id + " yet)", null, false, 1);
            foreach (var r in related)
            {
                var rr = r;
                Line(l, (string.IsNullOrEmpty(r.name) ? r.id : r.name) + (r.enabled ? "" : "  (off)") + "   [open in LOGIC]", () => { cat = 4; sub = 0; selRule = rr.id; selCond = selAct = -1; picker = null; Rebuild(); }, false, 1);
            }
            Line(l, "+ WHEN ... THEN CHANGE A PROPERTY OF " + id, () => QuickRule(id, false), true, 1);
            if (def != null) Line(l, "+ WHEN ... THEN MAKE " + id + " APPEAR", () => QuickRule(id, true), true, 1);
            else if (canCopy) Line(l, "(to make something appear, copy this entity first)", null, false, 1);

            // ---- finish
            Heading(l, "Finish");
            var mod = ModStore.List().Find(x => x.Manifest.id == modId);
            if (mod != null)
            {
                Line(l, mod.Enabled ? "+ DISABLE THIS MOD  (now ENABLED)" : "+ ENABLE THIS MOD  (now disabled)", () =>
                {
                    if (!mod.Enabled) { var missing = ModStore.MissingDependencies(mod, ModStore.List()); if (missing.Count > 0) { Say("Install first: " + string.Join(", ", missing.ToArray())); return; } }
                    ModStore.SetEnabled(m.id, !mod.Enabled); Say(mod.Enabled ? "Disabled." : "Enabled. Applies in the next game."); Rebuild();
                }, true, 1);
                Line(l, "+ EXPORT AS .ZIP", () =>
                {
                    var data = ModStore.Export(m.id); if (data == null) { Say("Could not export."); return; }
                    WebFileSystem.Download(m.id + ".zip", data); Say("Exported " + m.id + ".zip");
                }, true, 1);
            }
        }

        // ============================================================ ENTITIES: copies (classic view)
        private string[] OwnIds() => (m.entities ?? new EntityDef[0]).Select(e => e.id).ToArray();

        private void BuildCopies(Transform l)
        {
            Heading(l, "Characters in this mod (copies of existing ones)");
            Line(l, "A copy has its own sprites, sounds and properties. Spawn it from the LOGIC tab.", null);
            var ents = (m.entities ?? new EntityDef[0]).ToList();
            foreach (var e in ents)
            {
                var ee = e; bool sel = selEntity == e.id;
                Line(l, (sel ? "> " : "   ") + e.id + "  (copy of " + e.baseEntity + ")", () => { selEntity = sel ? null : ee.id; selAsset = null; Rebuild(); }, sel);
                if (!sel) continue;
                Line(l, "Id:  " + e.id, () => Ask("Entity id (letters, digits, _):", e.id, v =>
                {
                    v = v.Trim(); var old = e.id; if (v == old) return;
                    e.id = v;
                    foreach (var r in m.logic ?? new LogicRule[0]) foreach (var a in r.actions ?? new LogicAction[0]) { if (a.entity == old) a.entity = v; if (a.atEntity == old) a.atEntity = v; }
                    foreach (var p in m.propertyOverrides ?? new PropertyOverride[0]) if (p.entity == old) p.entity = v;
                    selEntity = v; Commit();
                }), false, 1);
                Line(l, "Copy of:  " + e.baseEntity + "   (tap to change)", () => Pick("Copy which character?", LogicSchema.BaseEntities, s2 => s2, b => { ee.baseEntity = b; Commit(); }), false, 1);
                Line(l, "SPRITES", null, true, 1);
                BuildSprites(l, e.id);
                Line(l, "SOUNDS", null, true, 1);
                BuildSounds(l, e.id);
                var sources = ModStore.List().Where(x => x.Manifest.id != m.id && ((x.Manifest.spriteOverrides?.Length ?? 0) > 0 || (x.Manifest.soundOverrides?.Length ?? 0) > 0)).Select(x => x.Manifest.id).ToList();
                if (sources.Count > 0) Line(l, "+ USE THE ASSETS OF ANOTHER MOD", () => Pick("Copy sprites and sounds from", sources, s2 => s2, src =>
                {
                    ee.spriteOverrides = ModStore.CopySprites(src, m.id); ee.soundOverrides = ModStore.CopySounds(src, m.id);
                    Commit("Copied " + ee.spriteOverrides.Length + " sprites and " + ee.soundOverrides.Length + " sounds from " + src);
                }), true, 1);
                Line(l, "PROPERTIES OF THIS COPY", null, true, 1);
                var props = (e.propertyOverrides ?? new PropertyOverride[0]).ToList();
                foreach (var p in props)
                {
                    var pp = p; var meta = LogicSchema.Meta(e.baseEntity, p.key);
                    Line(l, (meta.HasValue ? meta.Value.Label : p.key) + " = " + p.value + "   (tap to change, empty removes)", () => Ask(ValueHelp(meta), pp.value, v =>
                    {
                        v = v.Trim();
                        if (v.Length == 0) { ee.propertyOverrides = props.Where(x => x != pp).ToArray(); Commit(); return; }
                        var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                        pp.value = v; Commit();
                    }), false, 2);
                }
                Line(l, "+ ADD A PROPERTY", () =>
                {
                    var all = LogicSchema.PropertiesOf(ee.baseEntity);
                    if (all.Count == 0) { Say(ee.baseEntity + " has no properties to change."); return; }
                    Pick("Property of " + ee.baseEntity, all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), key =>
                    {
                        var meta = all.First(x => x.Key == key);
                        Ask(ValueHelp(meta), string.IsNullOrEmpty(meta.Value) ? "1" : meta.Value, v =>
                        {
                            v = v.Trim(); var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                            props.RemoveAll(x => x.key == key); props.Add(new PropertyOverride { entity = ee.id, key = key, value = v });
                            ee.propertyOverrides = props.ToArray(); Commit();
                        });
                    });
                }, true, 2);
                Line(l, "DELETE THIS CHARACTER", () =>
                {
                    m.entities = ents.Where(x => x != ee).ToArray();
                    foreach (var r in m.logic ?? new LogicRule[0]) r.actions = (r.actions ?? new LogicAction[0]).Where(a => a.entity != ee.id).ToArray();
                    selEntity = null; Commit("Character deleted.");
                }, true, 1);
            }
            Line(l, "+ DUPLICATE A CHARACTER", () => Pick("Which character do you want to copy?", LogicSchema.BaseEntities, s2 => s2, b =>
            {
                string id = b + "Copy"; int i = 2;
                while (ents.Any(x => x.id == id)) id = b + "Copy" + i++;
                ents.Add(new EntityDef { id = id, baseEntity = b }); m.entities = ents.ToArray(); selEntity = id; Commit("Created " + id + ". Give it sprites and sounds below.");
            }), true);
        }

        // ============================================================ CHARACTERS / WORLD: tuning properties
        private static string PropLabel(LogicSchema.PropMeta p) =>
            p.Label + "   [" + p.Type + (p.Limited ? " " + AssetCatalog.Format(p.Min) + " to " + AssetCatalog.Format(p.Max) : "") + "]" + (string.IsNullOrEmpty(p.Value) ? "" : "  now " + p.Value);

        private static string ValueHelp(LogicSchema.PropMeta? meta)
        {
            if (!meta.HasValue) return "New value:";
            var p = meta.Value;
            return p.Label + " (" + p.Type + (p.Limited ? ", " + AssetCatalog.Format(p.Min) + " to " + AssetCatalog.Format(p.Max) : "") + (p.Type == "bool" ? ", true or false" : "") + "):";
        }

        private static string ValueError(LogicSchema.PropMeta? meta, string v)
        {
            if (string.IsNullOrEmpty(v)) return "Type a value.";
            if (!meta.HasValue) return null;
            var p = meta.Value; float f;
            if ((p.Type == "float" || p.Type == "int") && !float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return "'" + v + "' is not a number.";
            if (p.Type == "bool" && v != "true" && v != "false" && v != "1" && v != "0") return "Type true or false.";
            return null;
        }

        private static string Who(string id)
        {
            if (id == LogicSchema.PlayerId) return "Player  (you)";
            if (id == "$event") return "the entity of the event";
            var e = AssetCatalog.Entity(id);
            return e != null && e.kind != id ? id + "   (" + e.kind + ")" : id;
        }

        private void BuildTuning(Transform l, bool characters)
        {
            Heading(l, characters ? "Change how characters and the player behave" : "Change doors, notebooks and other objects");
            Line(l, "Tap a change to edit it; an empty value removes it. Applied when the entity appears.", null);
            var all = (m.propertyOverrides ?? new PropertyOverride[0]).ToList(); int shown = 0;
            foreach (var p in all)
            {
                if (LogicSchema.IsObject(p.entity) == characters) continue;
                shown++; var pp = p; var meta = LogicSchema.Meta(p.entity, p.key);
                Line(l, p.entity + " - " + (meta.HasValue ? meta.Value.Label : p.key) + " = " + p.value, () => Ask(ValueHelp(meta), pp.value, v =>
                {
                    v = v.Trim();
                    if (v.Length == 0) { m.propertyOverrides = all.Where(x => x != pp).ToArray(); Commit("Removed."); return; }
                    var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                    pp.value = v; Commit();
                }));
            }
            if (shown == 0) Line(l, "(none yet)", null);
            Line(l, "+ ADD A CHANGE", () => Pick(characters ? "Which character (or the player)?" : "Which object?", LogicSchema.TargetIds(characters, !characters), Who, ent =>
            {
                var props = LogicSchema.PropertiesOf(ent);
                if (props.Count == 0) { Say(ent + " has no properties to change yet."); return; }
                Pick("Property of " + ent, props.Select(x => x.Key), k => PropLabel(props.First(x => x.Key == k)), key =>
                {
                    var meta = props.First(x => x.Key == key);
                    Ask(ValueHelp(meta), string.IsNullOrEmpty(meta.Value) ? "1" : meta.Value, v =>
                    {
                        v = v.Trim(); var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                        all.RemoveAll(x => x.entity == ent && x.key == key); all.Add(new PropertyOverride { entity = ent, key = key, value = v });
                        m.propertyOverrides = all.ToArray(); Commit();
                    });
                });
            }), true);
        }

        // ============================================================ WORLD: map
        private static string ShortPath(string path)
        {
            var parts = path.Split('/'); return parts.Length <= 2 ? path : ".../" + parts[parts.Length - 2] + "/" + parts[parts.Length - 1];
        }

        private void BuildMap(Transform l)
        {
            Heading(l, "Map editor");
            Line(l, "Opens the real school with the game switched off. Tap to pick a point or an object,", null);
            Line(l, "then copy coordinates, move, rotate, hide objects or tune a character's properties.", null);
            Line(l, "+ OPEN THE MAP EDITOR", () => MapEditorSession.Begin(m.id), true);
            var patches = (m.mapPatches ?? new MapPatch[0]).ToList();
            Heading(l, "Map changes in this mod (" + patches.Count + ")");
            if (patches.Count == 0) Line(l, "(none yet)", null);
            foreach (var p in patches)
            {
                var pp = p;
                var what = (p.move ? "moved " : "") + (p.rotate ? "rotated " : "") + (p.active == 0 ? "hidden " : p.active == 1 ? "shown " : "") + (p.blockAI ? "blocks-AI" : "");
                Line(l, ShortPath(p.path) + "  -  " + what.Trim() + "   [remove]", () => { m.mapPatches = patches.Where(x => x != pp).ToArray(); Commit(); });
            }
        }

        // ============================================================ LOGIC: rules
        private string[] EntityChoices(bool includeEvent) =>
            (includeEvent ? new[] { "$event" } : new string[0]).Concat(LogicSchema.TargetIds(true, true)).Concat(OwnIds()).Distinct().ToArray();

        private string ResolveBase(string id)
        {
            var d = (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == id);
            return d != null ? d.baseEntity : id;
        }

        private void BuildLogic(Transform l)
        {
            Heading(l, "Rules: WHEN something happens, IF conditions hold, THEN do actions");
            var rules = (m.logic ?? new LogicRule[0]).ToList();
            foreach (var r in rules)
            {
                var rr = r; bool sel = selRule == r.id;
                Line(l, (sel ? "> " : "   ") + (string.IsNullOrEmpty(r.name) ? r.id : r.name) + (r.enabled ? "" : "  (off)"), () => { selRule = sel ? null : rr.id; selCond = selAct = -1; Rebuild(); }, sel);
                if (sel) RuleEditor(l, r, rules);
            }
            Line(l, "+ NEW RULE", () =>
            {
                string id = "rule_" + (rules.Count + 1); int i = rules.Count + 1;
                while (rules.Any(x => x.id == id)) id = "rule_" + (++i);
                rules.Add(new LogicRule { id = id, name = "New rule", on = GameEvents.SpoopMode }); m.logic = rules.ToArray(); selRule = id; Commit();
            }, true);
        }

        private void RuleEditor(Transform l, LogicRule r, List<LogicRule> rules)
        {
            Line(l, "Name:  " + r.name, () => Ask("Rule name:", r.name, v => { r.name = v.Trim(); Commit(); }), false, 1);
            Line(l, "WHEN  " + LogicSchema.Label(r.on) + "   (tap to change)", () => Pick("When does this rule run?", LogicSchema.Events, LogicSchema.Label, ev => { r.on = ev; Commit(); }), false, 1);
            Line(l, "only for entity:  " + (string.IsNullOrEmpty(r.onEntity) ? "anyone" : r.onEntity), () =>
                Pick("Only when the event concerns...", new[] { "" }.Concat(EntityChoices(false)), s => s == "" ? "anyone" : Who(s), id => { r.onEntity = id; Commit(); }), false, 1);

            Line(l, "IF", null, true, 1);
            var conds = (r.conditions ?? new LogicCondition[0]).ToList();
            if (conds.Count == 0) Line(l, "(always)", null, false, 2);
            for (int i = 0; i < conds.Count; i++)
            {
                int ci = i; var c = conds[i]; bool open = selCond == i;
                Line(l, (open ? "> " : "") + LogicSchema.Label(c.type) + "  " + CondValue(c), () => { selCond = open ? -1 : ci; Rebuild(); }, open, 2);
                if (open) CondEditor(l, r, conds, c);
            }
            Line(l, "+ ADD CONDITION", () => { var c = new LogicCondition(); ResetCond(c, LogicSchema.CondNotebooks); conds.Add(c); r.conditions = conds.ToArray(); selCond = conds.Count - 1; Commit(); }, true, 2);

            Line(l, "THEN", null, true, 1);
            var acts = (r.actions ?? new LogicAction[0]).ToList();
            if (acts.Count == 0) Line(l, "(nothing yet)", null, false, 2);
            for (int i = 0; i < acts.Count; i++)
            {
                int ai = i; var a = acts[i]; bool open = selAct == i;
                Line(l, (open ? "> " : "") + LogicSchema.Label(a.type) + "  " + ActText(a), () => { selAct = open ? -1 : ai; Rebuild(); }, open, 2);
                if (open) ActionEditor(l, r, acts, ai);
            }
            Line(l, "+ ADD ACTION", () => { var a = new LogicAction(); ResetAct(a, LogicSchema.ActMessage); acts.Add(a); r.actions = acts.ToArray(); selAct = acts.Count - 1; Commit(); }, true, 2);

            Line(l, "Runs only once:  " + (r.once ? "YES" : "no"), () => { r.once = !r.once; Commit(); }, false, 1);
            Line(l, "Rule enabled:  " + (r.enabled ? "YES" : "no"), () => { r.enabled = !r.enabled; Commit(); }, false, 1);
            Line(l, "DELETE RULE", () => { m.logic = rules.Where(x => x != r).ToArray(); selRule = null; Commit("Rule deleted."); }, true, 1);
        }

        private static string CondValue(LogicCondition c)
        {
            switch (c.type)
            {
                case LogicSchema.CondEntityExists: return c.entity;
                case LogicSchema.CondProperty: return c.entity + "." + c.key + " " + c.op + " " + c.value;
                case LogicSchema.CondItem: return LogicSchema.ItemName(c.value);
                default: return c.value;
            }
        }

        private static string ActText(LogicAction a)
        {
            switch (a.type)
            {
                case LogicSchema.ActMessage: return "\"" + a.value + "\"";
                case LogicSchema.ActSound: return a.value;
                case LogicSchema.ActItem: return LogicSchema.ItemName(a.value);
                case LogicSchema.ActSetProperty: return a.entity + "." + a.key + " = " + a.value;
                case LogicSchema.ActLog: return a.value;
                case LogicSchema.ActNotebook: return "x" + (a.amount <= 0f ? 1 : Mathf.RoundToInt(a.amount));
                default: return a.entity;
            }
        }

        private void ResetCond(LogicCondition c, string type)
        {
            c.type = type; c.entity = c.key = c.op = c.value = "";
            switch (type)
            {
                case LogicSchema.CondNotebooks: c.value = "1"; break;
                case LogicSchema.CondChance: c.value = "50"; break;
                case LogicSchema.CondEntityExists: c.entity = "Baldi"; break;
                case LogicSchema.CondItem: c.value = "1"; break;
                case LogicSchema.CondSeconds: c.value = "30"; break;
                case LogicSchema.CondProperty:
                    c.entity = "Baldi"; c.op = ">="; c.value = "1"; var k = LogicSchema.KeysFor("Baldi"); c.key = k.Length > 0 ? k[0] : ""; break;
            }
        }

        private void CondEditor(Transform l, LogicRule r, List<LogicCondition> conds, LogicCondition c)
        {
            Line(l, "Type:  " + LogicSchema.Label(c.type) + "   (tap to change)", () => Pick("Condition type", LogicSchema.Conditions, LogicSchema.Label, t => { ResetCond(c, t); Commit(); }), false, 3);
            switch (c.type)
            {
                case LogicSchema.CondNotebooks: Line(l, "Notebooks:  " + c.value, () => Ask("Notebooks needed:", c.value, v => { c.value = v.Trim(); Commit(); }), false, 3); break;
                case LogicSchema.CondChance: Line(l, "Chance (%):  " + c.value, () => Ask("Chance in % (0-100):", c.value, v => { c.value = v.Trim(); Commit(); }), false, 3); break;
                case LogicSchema.CondSeconds: Line(l, "Seconds:  " + c.value, () => Ask("Seconds since the game started:", c.value, v => { c.value = v.Trim(); Commit(); }), false, 3); break;
                case LogicSchema.CondItem: Line(l, "Item:  " + LogicSchema.ItemName(c.value), () => PickItem(id => { c.value = id; Commit(); }), false, 3); break;
                case LogicSchema.CondEntityExists: Line(l, "Entity:  " + c.entity, () => Pick("Which entity?", EntityChoices(false), Who, id => { c.entity = id; Commit(); }), false, 3); break;
                case LogicSchema.CondProperty:
                    Line(l, "Entity:  " + c.entity, () => Pick("Which entity?", EntityChoices(false), Who, id =>
                    { c.entity = id; var k = LogicSchema.KeysFor(ResolveBase(id)); c.key = k.Length > 0 ? k[0] : ""; Commit(); }), false, 3);
                    Line(l, "Property:  " + c.key, () =>
                    {
                        var all = LogicSchema.PropertiesOf(ResolveBase(c.entity));
                        Pick("Property of " + c.entity, all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), k => { c.key = k; Commit(); });
                    }, false, 3);
                    Line(l, "Operator:  " + c.op, () => Pick("Operator", LogicSchema.Ops, s => s, o => { c.op = o; Commit(); }), false, 3);
                    Line(l, "Value:  " + c.value, () => Ask("Compare with (number, true/false or text):", c.value, v => { c.value = v.Trim(); Commit(); }), false, 3);
                    break;
            }
            Line(l, "Remove this condition", () => { r.conditions = conds.Where(x => x != c).ToArray(); selCond = -1; Commit(); }, true, 3);
        }

        private void PickItem(Action<string> done) =>
            Pick("Which item?", Enumerable.Range(1, LogicSchema.Items.Length - 1).Select(i => i.ToString()), s => LogicSchema.Items[int.Parse(s)], done);

        private List<string> DoorIds() =>
            AssetCatalog.Loaded ? AssetCatalog.Data.entities.Where(e => e.kind == "Door").Select(e => e.id).ToList() : new List<string>();

        private List<string> SoundChoices()
        {
            var list = new List<string>();
            var dir = Path.Combine(ModStore.Root, m.id, "sounds");
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.wav")) list.Add("sounds/" + Path.GetFileName(f));
            if (AssetCatalog.Loaded) list.AddRange(AssetCatalog.Data.sounds.Select(s => s.name));
            return list;
        }

        private void ResetAct(LogicAction a, string type)
        {
            a.type = type; a.entity = a.key = a.value = a.atEntity = ""; a.amount = 0f; a.hasPosition = false; a.x = a.y = a.z = a.offsetX = a.offsetY = a.offsetZ = 0f;
            switch (type)
            {
                case LogicSchema.ActSpawn: a.entity = OwnIds().FirstOrDefault() ?? ""; break;
                case LogicSchema.ActTeleport: a.entity = "$event"; a.hasPosition = true; break;
                case LogicSchema.ActDespawn: a.entity = OwnIds().FirstOrDefault() ?? ""; break;
                case LogicSchema.ActSetProperty: { a.entity = "Baldi"; var k = LogicSchema.KeysFor("Baldi"); a.key = k.Length > 0 ? k[0] : ""; a.value = "1"; break; }
                case LogicSchema.ActMessage: a.value = "Hello!"; a.amount = 4f; break;
                case LogicSchema.ActSound: a.value = SoundChoices().FirstOrDefault() ?? ""; a.amount = 1f; break;
                case LogicSchema.ActItem: a.value = "1"; break;
                case LogicSchema.ActNotebook: a.amount = 1f; break;
                case LogicSchema.ActLock: a.entity = DoorIds().FirstOrDefault() ?? ""; a.amount = 15f; break;
                case LogicSchema.ActUnlock: a.entity = DoorIds().FirstOrDefault() ?? ""; break;
                case LogicSchema.ActLog: a.value = "log"; break;
            }
        }

        private void ActionEditor(Transform l, LogicRule r, List<LogicAction> acts, int index)
        {
            var a = acts[index];
            Line(l, "Type:  " + LogicSchema.Label(a.type) + "   (tap to change)", () => Pick("Action type", LogicSchema.Actions, LogicSchema.Label, t => { ResetAct(a, t); Commit(); }), false, 3);
            Line(l, LogicSchema.Help(a.type), null, false, 3);
            switch (a.type)
            {
                case LogicSchema.ActSpawn:
                    Line(l, "Character:  " + (string.IsNullOrEmpty(a.entity) ? "(create one in ENTITIES > Sheet)" : a.entity), () => Pick("Which of your characters?", OwnIds(), s => s, id => { a.entity = id; Commit(); }), false, 3);
                    WhereEditor(l, r, acts, index, false); break;
                case LogicSchema.ActTeleport:
                    Line(l, "Entity:  " + a.entity, () => Pick("Move which entity?", EntityChoices(true), Who, id => { a.entity = id; Commit(); }), false, 3);
                    WhereEditor(l, r, acts, index, false); break;
                case LogicSchema.ActDespawn:
                    Line(l, "Character:  " + a.entity + "   (only ones this mod made)", () => Pick("Remove which character?", OwnIds(), s => s, id => { a.entity = id; Commit(); }), false, 3); break;
                case LogicSchema.ActSetProperty:
                    Line(l, "Entity:  " + a.entity, () => Pick("Change which entity?", EntityChoices(true), Who, id =>
                    { a.entity = id; var k = LogicSchema.KeysFor(id == "$event" ? "Baldi" : ResolveBase(id)); a.key = k.Length > 0 ? k[0] : ""; Commit(); }), false, 3);
                    Line(l, "Property:  " + (string.IsNullOrEmpty(a.key) ? "(none)" : a.key), () =>
                    {
                        var all = LogicSchema.PropertiesOf(a.entity == "$event" || string.IsNullOrEmpty(a.entity) ? "Baldi" : ResolveBase(a.entity));
                        Pick("Property", all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), k => { a.key = k; Commit(); });
                    }, false, 3);
                    Line(l, "Value:  " + a.value, () => Ask("New value:", a.value ?? "1", v => { a.value = v.Trim(); Commit(); }), false, 3); break;
                case LogicSchema.ActMessage:
                    Line(l, "Text:  " + a.value, () => Ask("Message to show:", a.value ?? "", v => { a.value = v; Commit(); }), false, 3);
                    Line(l, "Seconds on screen:  " + F(a.amount), () => Ask("Seconds (1-30):", F(a.amount), v => { a.amount = Num(v, 4f); Commit(); }), false, 3); break;
                case LogicSchema.ActSound:
                    Line(l, "Sound:  " + a.value, () => Pick("Which sound?", SoundChoices(), s => s.EndsWith(".wav") ? "[mod]  " + s : "[game]  " + s, s => { a.value = s; Commit(); }), false, 3);
                    Line(l, "Volume (0-1):  " + F(a.amount <= 0f ? 1f : a.amount), () => Ask("Volume 0 to 1:", F(a.amount <= 0f ? 1f : a.amount), v => { a.amount = Mathf.Clamp01(Num(v, 1f)); Commit(); }), false, 3);
                    WhereEditor(l, r, acts, index, true); break;
                case LogicSchema.ActItem:
                    Line(l, "Item:  " + LogicSchema.ItemName(a.value), () => PickItem(id => { a.value = id; Commit(); }), false, 3); break;
                case LogicSchema.ActNotebook:
                    Line(l, "How many:  " + F(a.amount <= 0f ? 1f : a.amount), () => Ask("Notebooks to count (1-10):", F(a.amount <= 0f ? 1f : a.amount), v => { a.amount = Mathf.Clamp(Num(v, 1f), 1f, 10f); Commit(); }), false, 3); break;
                case LogicSchema.ActLock:
                case LogicSchema.ActUnlock:
                    Line(l, "Door:  " + a.entity, () =>
                    {
                        var doors = DoorIds();
                        if (doors.Count > 0) Pick("Which door?", doors, s => s, id => { a.entity = id; Commit(); });
                        else Ask("Door id (for example Door_01):", a.entity, v => { a.entity = v.Trim(); Commit(); });
                    }, false, 3);
                    if (a.type == LogicSchema.ActLock) Line(l, "Seconds locked:  " + F(a.amount), () => Ask("Seconds:", F(a.amount), v => { a.amount = Num(v, 15f); Commit(); }), false, 3);
                    break;
                case LogicSchema.ActLog:
                    Line(l, "Message:  " + a.value, () => Ask("Message:", a.value ?? "", v => { a.value = v; Commit(); }), false, 3); break;
            }
            Line(l, "Remove this action", () => { r.actions = acts.Where(x => x != a).ToArray(); selAct = -1; Commit(); }, true, 3);
        }

        private void WhereEditor(Transform l, LogicRule r, List<LogicAction> acts, int index, bool allowEverywhere)
        {
            var a = acts[index];
            string mode = !string.IsNullOrEmpty(a.atEntity) ? "at an entity" : a.hasPosition ? "at coordinates" : allowEverywhere ? "everywhere (no position)" : "at the original's position";
            Line(l, "Where:  " + mode + "   (tap to change)", () =>
            {
                if (!string.IsNullOrEmpty(a.atEntity)) { a.atEntity = ""; a.hasPosition = true; }
                else if (a.hasPosition) { a.hasPosition = false; }
                else { a.atEntity = "Baldi"; }
                Commit();
            }, false, 3);
            if (!string.IsNullOrEmpty(a.atEntity)) Line(l, "Position of:  " + a.atEntity, () => Pick("At which entity?", EntityChoices(true), Who, id => { a.atEntity = id; Commit(); }), false, 4);
            Line(l, "+ PICK ON THE MAP  (opens the school)", () => MapEditorSession.Begin(m.id, r.id, index), true, 4);
            if (a.hasPosition) Line(l, "Coordinates:  " + F(a.x) + ", " + F(a.y) + ", " + F(a.z), () =>
                Ask("Coordinates x, y, z:", F(a.x) + ", " + F(a.y) + ", " + F(a.z), v =>
                {
                    var p = v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    float x, y, z;
                    if (p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
                    { a.x = x; a.y = y; a.z = z; Commit(); }
                    else Say("Type three numbers, like: 10, 0, -25");
                }), false, 4);
        }

        // ============================================================ LOGIC: guide
        private void BuildGuide(Transform l)
        {
            Heading(l, "Events (WHEN)");
            foreach (var e in LogicSchema.Events) { Line(l, LogicSchema.Label(e), null, true); Line(l, LogicSchema.Help(e), null, false, 1); }
            Heading(l, "Conditions (IF)");
            foreach (var c in LogicSchema.Conditions) { Line(l, LogicSchema.Label(c), null, true); Line(l, LogicSchema.Help(c), null, false, 1); }
            Heading(l, "Actions (THEN)");
            foreach (var a in LogicSchema.Actions) { Line(l, LogicSchema.Label(a), null, true); Line(l, LogicSchema.Help(a), null, false, 1); }
            Heading(l, "Tips");
            Line(l, "'the entity of the event' targets whoever triggered the rule (the door that opened, the item taker...).", null);
            Line(l, "Limits: 128 rules, 32 actions per rule, 16 spawned characters at once.", null);
            Line(l, "Rules run one frame after the event. Mods never run code: only these blocks.", null);
        }

        // ============================================================ FINISH
        private void BuildCheck(Transform l)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod == null) return;
            var issues = ModCheck.Run(mod, ModStore.List());
            Heading(l, "Check: " + issues.Count(i => i.Level == IssueLevel.Error) + " errors, " + issues.Count(i => i.Level == IssueLevel.Warning) + " warnings");
            Line(l, ModCheck.Summary(m), null);
            foreach (var i in issues) Line(l, i.Tag + i.Text, null);
            var unused = ModStore.UnusedFiles(m);
            if (unused.Count > 0) Line(l, "+ CLEAN UNUSED FILES  (" + unused.Count + ")", () => { var n = ModStore.CleanUnused(m); Say("Deleted " + n + " file(s)."); Rebuild(); }, true);
            Line(l, "+ CHECK AGAIN", () => Rebuild(), true);
        }

        private void BuildShare(Transform l)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod == null) return;
            Heading(l, m.name + "  v" + m.version);
            Line(l, "Size on device:  " + Size(ModStore.DiskBytes(m.id)) + "   -   " + (mod.Enabled ? "ENABLED" : "disabled"), null);
            Line(l, mod.Enabled ? "+ DISABLE THIS MOD" : "+ ENABLE THIS MOD", () =>
            {
                if (!mod.Enabled) { var missing = ModStore.MissingDependencies(mod, ModStore.List()); if (missing.Count > 0) { Say("Install first: " + string.Join(", ", missing.ToArray())); return; } }
                ModStore.SetEnabled(m.id, !mod.Enabled); Say(mod.Enabled ? "Disabled." : "Enabled. Applies in the next game."); Rebuild();
            }, true);
            Line(l, "+ EXPORT AS .ZIP  (share it, back it up)", () =>
            {
                var data = ModStore.Export(m.id); if (data == null) { Say("Could not export."); return; }
                WebFileSystem.Download(m.id + ".zip", data); Say("Exported " + m.id + ".zip");
            }, true);
            Line(l, "+ MAKE AN EDITABLE COPY", () => { var r = ModStore.Duplicate(m.id); Say(r.Message); if (r.Ok) OpenMod(r.ModId); }, true);
            Line(l, deleteArmed ? "TAP AGAIN TO DELETE THIS MOD FOR EVER" : "DELETE THIS MOD", () =>
            {
                if (!deleteArmed) { deleteArmed = true; Say("Tap DELETE again to confirm."); Rebuild(); return; }
                ModStore.Delete(m.id); deleteArmed = false; Say("Mod deleted."); ShowModList();
            }, true);
        }

        // ============================================================ text entry + helpers
        private void Ask(string title, string def, Action<string> done) => TextPrompt.Ask(skin, transform, title, def, done);

        private static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
        private static float Num(string s, float fallback) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : fallback;
        private static string Size(long bytes) => bytes >= 1048576 ? (bytes / 1048576f).ToString("0.0") + " MB" : Mathf.Max(1, (int)(bytes / 1024)) + " KB";

        // ============================================================ layout helpers
        private void ClearThumbs() { foreach (var t in thumbs) if (t != null) Destroy(t); thumbs.Clear(); foreach (var sp in thumbSprites) if (sp != null) Destroy(sp); thumbSprites.Clear(); }

        private Transform NewList()
        {
            Clear(body); ClearThumbs();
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

        private void PickerLine(Transform l, string text, Action onDown, int indent)
        {
            var go = StudioKit.PickerButton(l, skin.font, text, 24, TextAnchor.MiddleLeft, indent * 30f, onDown, true);
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 42; le.preferredHeight = 42;
        }

        private void ThumbLine(Transform l, Texture2D tex, string text, Action click, bool emphasis)
        {
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(l, false);
            var h = row.GetComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.spacing = 10;
            var le = row.GetComponent<LayoutElement>(); le.minHeight = 60; le.preferredHeight = 60;
            var img = new GameObject("Thumb", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement)); img.transform.SetParent(row.transform, false);
            var ri = img.GetComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false; ri.enabled = tex != null;
            var ile = img.GetComponent<LayoutElement>(); ile.minWidth = ile.preferredWidth = 54; ile.minHeight = ile.preferredHeight = 54;
            var b = StudioKit.TextButton(row.transform, skin.font, text, 24, TextAnchor.MiddleLeft, 0, click, emphasis);
            b.AddComponent<LayoutElement>().flexibleWidth = 1;
        }

        private RectTransform NewRect(string name, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; Anchor(rt, x0, y0, x1, y1); return rt;
        }

        private static T Place<T>(T c, float x0, float y0, float x1, float y1) where T : Component { Anchor((RectTransform)c.transform, x0, y0, x1, y1); return c; }
        private static void Anchor(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }

        private static string Slug(string name)
        {
            var s = new string((name ?? "").ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) && ch < 128 ? ch : '_').ToArray()).Trim('_');
            while (s.Length < 3) s += "x";
            if (s.Length > 32) s = s.Substring(0, 32);
            var id = s; int i = 2; var existing = ModStore.List().Select(x => x.Manifest.id).ToList();
            while (existing.Contains(id)) id = s + "_" + i++;
            return id;
        }
    }
}
