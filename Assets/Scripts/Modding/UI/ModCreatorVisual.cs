using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Visual mode of the Mod Creator: an icon rail on the left (ENTITIES / RULES / MAP / FINISH) and pages made of
    /// picture tiles. Pick a face, see its sprites and sounds as tiles, tap one to replace it, tap a property to change it.
    /// There is no text mode any more: rules are built from tiles too (ModCreatorRules.cs).
    /// </summary>
    public partial class ModCreatorUI
    {
        private bool visual, vObjects;
        private int vPage, sprPage, sndPage;
        private string sprFilter = "", delArm;
        private RectTransform rail;
        private readonly List<Sprite> thumbSprites = new List<Sprite>();

        private static readonly string[] RailNames = { "ENTITIES", "GAME", "RULES", "MAP", "FINISH" };
        private static readonly string[] RailIcons = { "npc_baldi", "gear", "rule", "map", "check" };
        private const int TilesPerPage = 22;

        private void ApplyLayout(bool vis)
        {
            if (rail != null) rail.gameObject.SetActive(vis);
            catBar.gameObject.SetActive(false); subBar.gameObject.SetActive(false);        // the old text tab bars are gone
            if (vis) Anchor(body, 0.15f, 0.13f, 0.985f, 0.995f);
            else Anchor(body, 0.03f, 0.13f, 0.97f, 0.995f);
        }

        private void RebuildVisual()
        {
            ApplyLayout(true); DrawRail();
            var l = NewList();
            if (picker != null) { DrawPicker(l); return; }
            switch (vPage)
            {
                case 0: VisEntities(l); break;
                case 1: VisGame(l); break;
                case 2: VisRules(l); break;
                case 3: VisMap(l); break;
                default: VisFinish(l); break;
            }
        }

        private void DrawRail()
        {
            Clear(rail);
            var v = rail.gameObject.GetComponent<VerticalLayoutGroup>() ?? rail.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = true; v.spacing = 6;
            for (int i = 0; i < RailNames.Length; i++)
            {
                int ii = i;
                VisualKit.Tile(rail, skin.font, VisualKit.Glyph(RailIcons[i]), RailNames[i], i == vPage ? "s" : "r", () =>
                {
                    picker = null; Say(""); vPage = ii; delArm = null; deleteArmed = false; selRule = null; selCond = selAct = -1; delArm = null;
                    Rebuild();
                }, null, 16);
            }
        }

        // ============================================================ helpers
        private Sprite ModPng(string file)
        {
            var bytes = ModStore.ReadFile(m.id, file); if (bytes == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) { Destroy(tex); return null; }
            tex.filterMode = FilterMode.Point; thumbs.Add(tex);
            var sp = VisualKit.FromTexture(tex); thumbSprites.Add(sp); return sp;
        }

        private static Sprite SpriteByName(string name)
        {
            if (!AssetCatalog.HasPreviews || string.IsNullOrEmpty(name)) return null;
            int i = AssetCatalog.IndexOfSprite(name); return i >= 0 ? AssetCatalog.SpriteAt(i) : null;
        }

        private Sprite EntityThumb(string id)
        {
            var def = OwnDef(id);
            if (def != null && def.spriteOverrides != null && def.spriteOverrides.Length > 0) { var s = ModPng(def.spriteOverrides[0].file); if (s != null) return s; }
            var studio = VisualKit.StudioIcon(RootOf(id)); if (studio != null) return studio;
            var ce = AssetCatalog.Entity(RootOf(id));
            if (ce != null && ce.sprites != null) foreach (var n in ce.sprites) { var s = SpriteByName(n); if (s != null) return s; }
            return VisualKit.Glyph(id == LogicSchema.PlayerId ? "person" : LogicSchema.IsObject(RootOf(id)) ? "door" : "head");
        }

        private GameObject Tile(Transform grid, string glyph, string label, string frame, Action click, string badge = null, int size = 18) =>
            VisualKit.Tile(grid, skin.font, VisualKit.Glyph(glyph), label, frame, click, badge != null ? VisualKit.Glyph(badge) : null, size);

        private GameObject DownTile(Transform grid, string glyph, string label, Action onDown)
        {
            var go = Tile(grid, glyph, label, "b", null, null, 16);
            go.AddComponent<PointerDownRelay>().OnDown = onDown;   // file pickers must start inside the pointer-down gesture
            return go;
        }

        private static string Shorten(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : ".." + s.Substring(s.Length - n);

        private static string PropGlyph(LogicSchema.PropMeta p)
        {
            var t = ((p.Label ?? "") + " " + (p.Group ?? "")).ToLowerInvariant();
            if (t.Contains("speed") || t.Contains("stamina") || t.Contains("accel")) return "bolt";
            if (t.Contains("hear") || t.Contains("vibration") || t.Contains("sound")) return "speaker";
            if (t.Contains("door") || t.Contains("opening")) return "door";
            if (t.Contains("notebook") || t.Contains("pickup")) return "notebook";
            return "gear";
        }

        private void OpenRule(string ruleId)
        {
            vPage = 2; selRule = ruleId; selCond = selAct = -1; picker = null; delArm = null; Rebuild();
        }

        private void CopyFlow(string id)
        {
            Ask("How many copies? (1-8)", "1", v =>
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(Num(v, 1f)), 1, 8);
                if (n > 1) { MakeCopies(id, n, null); return; }
                var ents = (m.entities ?? new EntityDef[0]).ToList();
                Ask("Name of the copy (letters, digits, _):", FreeEntityId(id, ents), name => MakeCopies(id, 1, CleanId(name)));
            });
        }

        // ============================================================ ENTITIES page
        private void VisEntities(Transform l)
        {
            if (sheetEntity != null && !EntityChoices(false).Contains(sheetEntity)) sheetEntity = null;
            Heading(l, vObjects ? "Pick an object" : "Who do you want to change?");
            var g = VisualKit.Grid(l);
            var ids = vObjects ? LogicSchema.TargetIds(false, true).ToList() : LogicSchema.TargetIds(true, false).Concat(OwnIds()).Distinct().ToList();
            foreach (var eid in ids)
            {
                var e2 = eid; bool own = OwnDef(eid) != null;
                VisualKit.Tile(g, skin.font, EntityThumb(eid), eid, eid == sheetEntity ? "s" : "n",
                    () => { sheetEntity = sheetEntity == e2 ? null : e2; selAsset = null; sprPage = sndPage = 0; sprFilter = ""; delArm = null; Rebuild(); },
                    own ? VisualKit.Glyph("copy") : null, 16);
            }
            if (!vObjects) Tile(g, "plus", "NEW COPY", "b", () => Pick("Copy which character?", LogicSchema.BaseEntities, Who, b => { sheetEntity = b; CopyFlow(b); }, EntityThumb));
            Tile(g, vObjects ? "npc_baldi" : "door_standard", vObjects ? "CHARACTERS" : "OBJECTS", "b", () => { vObjects = !vObjects; sheetEntity = null; Rebuild(); });
            if (sheetEntity == null) { Line(l, "Tap a face to see its sprites, sounds and properties.", null); return; }

            var id = sheetEntity; var def = OwnDef(id); var baseId = RootOf(id); var ce = AssetCatalog.Entity(baseId);
            bool isPlayer = id == LogicSchema.PlayerId, isObject = LogicSchema.IsObject(baseId);
            bool canCopy = !isPlayer && !isObject && Array.IndexOf(LogicSchema.BaseEntities, baseId) >= 0;

            Heading(l, id + (def != null ? "   (copy of " + def.baseEntity + ")" : ""));
            if (canCopy)
            {
                var ag = VisualKit.Grid(l);
                Tile(ag, "copy", "COPY IT", "n", () => CopyFlow(id));
                if (def != null) Tile(ag, "trash", delArm == id ? "TAP AGAIN" : "DELETE COPY", delArm == id ? "s" : "n", () =>
                {
                    if (delArm != id) { delArm = id; Say("Tap again to delete " + id + "."); Rebuild(); return; }
                    m.entities = (m.entities ?? new EntityDef[0]).Where(x => x != def).ToArray();
                    foreach (var r in m.logic ?? new LogicRule[0]) r.actions = (r.actions ?? new LogicAction[0]).Where(a => a.entity != id).ToArray();
                    delArm = null; sheetEntity = baseId; Commit("Copy deleted.");
                });
            }
            VisSprites(l, id, def, ce);
            VisSounds(l, id, def, ce);
            VisProperties(l, id, baseId);
            VisEntityRules(l, id, def != null);
        }

        private void VisSprites(Transform l, string id, EntityDef def, CatalogEntity ce)
        {
            Heading(l, "Sprites  (tap one to replace it)");
            var full = (def != null ? def.spriteOverrides : m.spriteOverrides) ?? new SpriteOverride[0];
            var names = ce != null && ce.sprites != null ? ce.sprites.Distinct().ToList() : new List<string>();
            if (def != null) foreach (var o in full) if (!names.Contains(o.target)) names.Add(o.target);
            if (!string.IsNullOrEmpty(sprFilter)) names = names.Where(n => n.IndexOf(sprFilter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (names.Count == 0 && string.IsNullOrEmpty(sprFilter)) { Line(l, "(this entity has no sprites in the catalog)", null); }
            int pages = Mathf.Max(1, (names.Count + TilesPerPage - 1) / TilesPerPage); sprPage = Mathf.Clamp(sprPage, 0, pages - 1);
            var g = VisualKit.Grid(l);
            Tile(g, "search", string.IsNullOrEmpty(sprFilter) ? "SEARCH" : sprFilter, "b", () => Ask("Search sprites (empty = all):", sprFilter, v => { sprFilter = v.Trim(); sprPage = 0; Rebuild(); }));
            foreach (var n in names.Skip(sprPage * TilesPerPage).Take(TilesPerPage))
            {
                var name = n; var ov = full.FirstOrDefault(x => x.target == name); bool sel = selAsset == "s:" + name;
                Sprite icon = ov != null ? ModPng(ov.file) : SpriteByName(name);
                VisualKit.Tile(g, skin.font, icon ?? VisualKit.Glyph("picture"), Shorten(name, 16), sel ? "s" : "n",
                    () => { selAsset = sel ? null : "s:" + name; Rebuild(); }, ov != null ? VisualKit.Glyph("check") : null, 14);
            }
            if (pages > 1)
            {
                Tile(g, "arrow_l", "PAGE " + (sprPage + 1) + "/" + pages, "b", () => { sprPage = (sprPage + pages - 1) % pages; Rebuild(); });
                Tile(g, "arrow_r", "NEXT", "b", () => { sprPage = (sprPage + 1) % pages; Rebuild(); });
            }
            if (selAsset == null || !selAsset.StartsWith("s:")) return;
            var target = selAsset.Substring(2); var cur = full.FirstOrDefault(x => x.target == target);
            Line(l, "> " + target, null, true);
            var dg = VisualKit.Grid(l);
            DownTile(dg, "import", "REPLACE WITH MY PNG", () => BeginImport(true, def != null ? id : null, target));
            if (cur != null)
            {
                var bytes = ModStore.ReadFile(m.id, cur.file);
                if (bytes != null) Tile(dg, "export", "EXPORT MY PNG", "n", () => { WebFileSystem.Download(System.IO.Path.GetFileName(cur.file), bytes); Say("Exported."); }, null, 16);
                Tile(dg, "undo", "BACK TO ORIGINAL", "n", () =>
                {
                    var rest = full.Where(x => x != cur).ToArray();
                    if (def != null) def.spriteOverrides = rest; else m.spriteOverrides = rest;
                    selAsset = null; Commit("Back to the game's sprite.");
                }, null, 16);
            }
            else
            {
                var orig = SpriteByName(target);
                if (orig != null) Tile(dg, "export", "EXPORT ORIGINAL", "n", () =>
                {
                    var png = SpriteExport.ToPng(orig); if (png == null) { Say("That sprite cannot be exported."); return; }
                    WebFileSystem.Download(target + ".png", png); Say("Exported " + target + ".png  (edit it, then REPLACE).");
                }, null, 16);
            }
        }

        private void VisSounds(Transform l, string id, EntityDef def, CatalogEntity ce)
        {
            Heading(l, "Sounds  (tap one to replace it)");
            var full = (def != null ? def.soundOverrides : m.soundOverrides) ?? new SoundOverride[0];
            var names = ce != null && ce.sounds != null ? ce.sounds.Distinct().ToList() : new List<string>();
            if (def != null) foreach (var o in full) if (!names.Contains(o.target)) names.Add(o.target);
            if (names.Count == 0) { Line(l, "(this entity has no sounds in the catalog)", null); return; }
            int pages = Mathf.Max(1, (names.Count + TilesPerPage - 1) / TilesPerPage); sndPage = Mathf.Clamp(sndPage, 0, pages - 1);
            var g = VisualKit.Grid(l);
            foreach (var n in names.Skip(sndPage * TilesPerPage).Take(TilesPerPage))
            {
                var name = n; var ov = full.FirstOrDefault(x => x.target == name); bool sel = selAsset == "a:" + name;
                VisualKit.Tile(g, skin.font, VisualKit.Glyph("speaker"), Shorten(name, 16), sel ? "s" : "n",
                    () => { selAsset = sel ? null : "a:" + name; Rebuild(); }, ov != null ? VisualKit.Glyph("check") : null, 14);
            }
            if (pages > 1)
            {
                Tile(g, "arrow_l", "PAGE " + (sndPage + 1) + "/" + pages, "b", () => { sndPage = (sndPage + pages - 1) % pages; Rebuild(); });
                Tile(g, "arrow_r", "NEXT", "b", () => { sndPage = (sndPage + 1) % pages; Rebuild(); });
            }
            if (selAsset == null || !selAsset.StartsWith("a:")) return;
            var target = selAsset.Substring(2); var cur = full.FirstOrDefault(x => x.target == target);
            Line(l, "> " + target, null, true);
            var dg = VisualKit.Grid(l);
            byte[] mine = cur != null ? ModStore.ReadFile(m.id, cur.file) : null;
            Tile(dg, "play", "PLAY", "n", () =>
            {
                if (mine != null) { PlayPreview(mine); return; }
                var clip = AssetCatalog.SoundAt(AssetCatalog.IndexOfSound(target));
                if (clip == null) { Say("No preview for this sound."); return; }
                preview.Stop(); preview.PlayOneShot(clip);
            }, null, 16);
            DownTile(dg, "import", "REPLACE WITH MY WAV", () => BeginImport(false, def != null ? id : null, target));
            Tile(dg, "export", "EXPORT WAV", "n", () =>
            {
                var wav = mine ?? WavTools.FromClip(AssetCatalog.SoundAt(AssetCatalog.IndexOfSound(target)));
                if (wav == null) { Say("That sound cannot be exported."); return; }
                WebFileSystem.Download(target + ".wav", wav); Say("Exported " + target + ".wav");
            }, null, 16);
            if (cur != null) Tile(dg, "undo", "BACK TO ORIGINAL", "n", () =>
            {
                var rest = full.Where(x => x != cur).ToArray();
                if (def != null) def.soundOverrides = rest; else m.soundOverrides = rest;
                selAsset = null; Commit("Back to the game's sound.");
            }, null, 16);
        }

        private void VisProperties(Transform l, string id, string baseId)
        {
            Heading(l, "Properties  (tap one to change it)");
            var props = LogicSchema.PropertiesOf(baseId);
            if (props.Count == 0) { Line(l, "(nothing to tune here)", null); return; }
            var def = OwnDef(id);
            var mine = def != null ? (def.propertyOverrides ?? new PropertyOverride[0]).ToList() : (m.propertyOverrides ?? new PropertyOverride[0]).Where(x => x.entity == id).ToList();
            var g = VisualKit.Grid(l);
            foreach (var p in props)
            {
                var pp = p; var ov = mine.FirstOrDefault(x => x.key == pp.Key);
                string val = ov != null ? ov.value : pp.Value;
                string label = pp.Label + (string.IsNullOrEmpty(val) ? "" : "\n= " + Shorten(val, 9));
                VisualKit.Tile(g, skin.font, VisualKit.Glyph(PropGlyph(pp)), label, ov != null ? "s" : "n", () => PropTap(id, pp, ov, val), ov != null ? VisualKit.Glyph("check") : null, 14);
            }
        }

        private void PropTap(string id, LogicSchema.PropMeta p, PropertyOverride ov, string val)
        {
            LogicSchema.PropMeta? meta = p;
            if (p.Type == "bool") { bool cur = val == "true" || val == "True" || val == "1"; ApplyProp(id, p.Key, cur ? "false" : "true"); return; }
            Ask(ValueHelp(meta) + ValueTip(meta) + "\n(empty = back to normal)", ov != null ? ov.value : (string.IsNullOrEmpty(p.Value) ? "1" : p.Value), v =>
            {
                v = NormValue(meta, v);
                if (v.Length == 0) { SetProp(id, p.Key, null); Commit("Back to normal."); return; }
                var err = ValueError(meta, v); if (err != null) { Say(err); return; }
                ApplyProp(id, p.Key, v);
            });
        }

        private void VisEntityRules(Transform l, string id, bool isCopy)
        {
            Heading(l, "Rules");
            var g = VisualKit.Grid(l);
            foreach (var r in (m.logic ?? new LogicRule[0]).Where(x => Involves(x, id)))
            {
                var rr = r;
                Tile(g, "rule", string.IsNullOrEmpty(r.name) ? r.id : r.name, "n", () => OpenRule(rr.id), r.enabled ? null : "undo", 14);
            }
            Tile(g, "bolt", "WHEN... CHANGE IT", "b", () => QuickRule(id, false), null, 15);
            if (isCopy) Tile(g, "spawnpoint_tool", "WHEN... APPEAR", "b", () => QuickRule(id, true), null, 15);
        }

        private void VisRules(Transform l)
        {
            var rules = (m.logic ?? new LogicRule[0]).ToList();
            var open = selRule == null ? null : rules.FirstOrDefault(x => x.id == selRule);
            if (open != null) { VisRuleEditor(l, open, rules); return; }
            selRule = null;
            Heading(l, "Rules: when something happens, do something");
            var g = VisualKit.Grid(l);
            foreach (var r in rules)
            {
                var rr = r;
                VisualKit.Tile(g, skin.font, VisualKit.Glyph(EventGlyph(r.on)), Shorten(string.IsNullOrEmpty(r.name) ? r.id : r.name, 18), "n", () => OpenRule(rr.id), r.enabled ? null : VisualKit.Glyph("undo"), 14);
            }
            Tile(g, "plus", "NEW RULE", "b", () =>
            {
                string rid = NewRuleId(rules); rules.Add(new LogicRule { id = rid, name = "New rule", on = GameEvents.SpoopMode }); m.logic = rules.ToArray();
                var res = ModStore.Save(m); if (!res.Ok) { Say("Not saved: " + res.Message); return; }
                OpenRule(rid);
            });
            if (rules.Count == 0) Line(l, "A rule says: WHEN this happens, DO that. Tap NEW RULE to make your first one.", null);
        }

        private void VisMap(Transform l)
        {
            Heading(l, "The map");
            var g = VisualKit.Grid(l, 170f, 150f);
            bool own = m.levels != null && m.levels.Length > 0;
            Tile(g, "map", "EDIT THE MAP", "s", () => MapEditorSession.Begin(m.id));
            if (own) Tile(g, "undo", delArm == "map" ? "TAP AGAIN" : "BACK TO THE ORIGINAL", delArm == "map" ? "s" : "n", () =>
            {
                if (delArm != "map") { delArm = "map"; Say("Tap again: your map changes will be thrown away."); Rebuild(); return; }
                delArm = null; m.levels = new LevelData[0]; Commit("The mod uses the original school again.");
            }, null, 14);
            int old = m.mapPatches?.Length ?? 0;
            if (old > 0) Tile(g, "trash", "REMOVE OLD TWEAKS (" + old + ")", "n", () => { m.mapPatches = new MapPatch[0]; Commit("Old map tweaks removed."); }, null, 13);
            Line(l, own ? "This mod has its own map." : "A new map starts as the original Baldi school: change it however you like.", null);
        }

        // ============================================================ FINISH page
        private void VisFinish(Transform l)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod == null) return;
            Heading(l, m.name + "   v" + m.version);
            var g = VisualKit.Grid(l);
            Tile(g, mod.Enabled ? "check" : "play", mod.Enabled ? "ON  (tap to turn off)" : "OFF  (tap to turn on)", mod.Enabled ? "s" : "n", () =>
            {
                if (!mod.Enabled) { var missing = ModStore.MissingDependencies(mod, ModStore.List()); if (missing.Count > 0) { Say("Install first: " + string.Join(", ", missing.ToArray())); return; } }
                ModStore.SetEnabled(m.id, !mod.Enabled); Say(mod.Enabled ? "Turned off." : "Turned on. Applies in the next game."); Rebuild();
            }, null, 15);
            Tile(g, "export", "EXPORT .ZIP", "n", () =>
            {
                var data = ModStore.Export(m.id); if (data == null) { Say("Could not export."); return; }
                WebFileSystem.Download(m.id + ".zip", data); Say("Exported " + m.id + ".zip");
            });
            Tile(g, "copy", "MAKE A COPY", "n", () => { var r = ModStore.Duplicate(m.id); Say(r.Message); if (r.Ok) OpenMod(r.ModId); });
            Tile(g, "trash", deleteArmed ? "TAP AGAIN" : "DELETE MOD", deleteArmed ? "s" : "n", () =>
            {
                if (!deleteArmed) { deleteArmed = true; Say("Tap DELETE again to confirm."); Rebuild(); return; }
                ModStore.Delete(m.id); deleteArmed = false; Say("Mod deleted."); ShowModList();
            });
            Heading(l, "About this mod");
            var ig = VisualKit.Grid(l);
            Tile(ig, "pencil", "NAME\n" + Shorten(m.name, 12), "n", () => Ask("Mod name:", m.name, v => { if (!string.IsNullOrWhiteSpace(v)) { m.name = v.Trim(); Commit(); } }), null, 14);
            Tile(ig, "pencil", "VERSION\n" + Shorten(m.version, 10), "n", () => Ask("Version:", m.version, v => { m.version = v.Trim(); Commit(); }), null, 14);
            Tile(ig, "pencil", "AUTHOR\n" + (string.IsNullOrEmpty(m.author) ? "-" : Shorten(m.author, 10)), "n", () => Ask("Author:", m.author, v => { m.author = v.Trim(); Commit(); }), null, 14);
            Tile(ig, "pencil", "DESCRIPTION", "n", () => Ask("Description:", m.description, v => { m.description = v.Trim(); Commit(); }), null, 14);
            VisCheck(l);
        }

        // ============================================================ visual picker (tiles instead of a text list)
        private static string EventGlyph(string ev)
        {
            var e = (ev ?? "").ToLowerInvariant();
            if (e.Contains("notebook")) return "activity_notebook";
            if (e.Contains("door")) return "door_standard";
            if (e.Contains("start")) return "ui_play";
            if (e.Contains("spoop") || e.Contains("chase") || e.Contains("baldi")) return "npc_baldi";
            if (e.Contains("item")) return "itemspawn";
            if (e.Contains("timer")) return "ui_settings";
            return "bolt";
        }

        private void DrawVisualPicker(Transform l)
        {
            var p = picker;
            Heading(l, p.Heading);
            var shown = p.Options.Where(o => string.IsNullOrEmpty(p.Filter) || p.Label(o).IndexOf(p.Filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            const int per = 24;
            int pages = Mathf.Max(1, (shown.Count + per - 1) / per); p.Page = Mathf.Clamp(p.Page, 0, pages - 1);
            var g = VisualKit.Grid(l);
            Tile(g, "arrow_l", "CANCEL", "b", () => { picker = null; Redraw(); });
            Tile(g, "search", string.IsNullOrEmpty(p.Filter) ? "SEARCH" : p.Filter, "b", () => Ask("Search (empty = all):", p.Filter, v => { p.Filter = v.Trim(); p.Page = 0; Redraw(); }));
            if (pages > 1)
            {
                Tile(g, "arrow_l", "PAGE " + (p.Page + 1) + "/" + pages, "b", () => { p.Page = (p.Page + pages - 1) % pages; Redraw(); });
                Tile(g, "arrow_r", "NEXT", "b", () => { p.Page = (p.Page + 1) % pages; Redraw(); });
            }
            foreach (var o in shown.Skip(p.Page * per).Take(per))
            {
                var opt = o; var ic = p.Icon != null ? p.Icon(o) : null;
                VisualKit.Tile(g, skin.font, ic ?? VisualKit.Glyph("star"), Shorten(p.Label(o), 30), "n", () => { var cb = p.OnPick; picker = null; Redraw(); cb(opt); }, null, 14);
            }
            if (shown.Count == 0) Line(l, "(nothing matches)", null);
        }

        // ============================================================ visual mod list
        private void VisModList(Transform list)
        {
            Heading(list, "Your mods");
            var g = VisualKit.Grid(list, 130f, 150f);
            foreach (var mod in ModStore.List())
            {
                var id = mod.Manifest.id;
                VisualKit.Tile(g, skin.font, VisualKit.Glyph("folder"), Shorten(mod.Manifest.name, 18), mod.Enabled ? "s" : "n", () => OpenMod(id), mod.Enabled ? VisualKit.Glyph("check") : null, 15);
            }
            Tile(g, "plus", "NEW MOD", "b", () => Ask("Name of the new mod:", "My Mod", name =>
            {
                var id = Slug(name); var r = ModStore.Create(id, name.Trim()); Say(r.Message); if (r.Ok) OpenMod(id);
            }));
            Tile(g, "npc_baldi", "FROM A CHARACTER", "b", () => Pick("Which character?", LogicSchema.BaseEntities, s2 => s2, id =>
            {
                var ent = AssetCatalog.Entity(id); var r = ModStore.CreateEntityTemplate(ent); Say(r.Message);
                if (r.Ok) OpenMod(r.ModId); else ShowModList();
            }, EntityThumb), null, 15);
            Tile(g, "picture", "ASSET LIBRARY", "b", () => AssetLibraryUI.Open(transform), null, 15);
            if (ModStore.List().Count == 0) Line(list, "Make your first mod with NEW MOD.", null);
        }
    }
}
