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
    /// The Studio (Mod Creator): a picture-tile editor. An icon rail on the left (CHARACTERS / RULES / MAP / FINISH) and pages made of tiles:
    /// pick a face, see its sprites and sounds as tiles, tap one to replace it. Rules are built from WHEN / IF / DO tiles. No text lists, no code.
    /// </summary>
    public partial class ModCreatorUI : MonoBehaviour
    {
        public const string ObjectName = "PepeyoModCreator";

        private class Picker { public string Heading; public List<string> Options; public Func<string, string> Label; public Action<string> OnPick; public Func<string, Sprite> Icon; public string Filter = ""; public int Page; }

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
            VisModList(NewList());
        }

        private void OpenMod(string id, string tabName = null, string ruleId = null)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == id); if (mod == null) return;
            modId = id; m = mod.Manifest; picker = null; selEntity = null; sheetEntity = pendTarget = null; selRule = ruleId; selAsset = null; selCond = selAct = -1; deleteArmed = false;
            cat = 0; sub = 0; Say(""); visual = true; vPage = 0; vObjects = false; delArm = null;
            tkGroup = tkTarget = null;
            if (tabName == "Map") vPage = 3; else if (tabName == "Logic" || ruleId != null) vPage = 2;
            Rebuild();
        }

        // ============================================================ editor frame
        private void Rebuild()
        {
            if (m == null) { ShowModList(); return; }
            title.text = m.name;
            RebuildVisual();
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
        private void Pick(string heading, IEnumerable<string> options, Func<string, string> label, Action<string> onPick, Func<string, Sprite> icon = null)
        {
            picker = new Picker { Heading = heading, Options = options.ToList(), Label = label ?? (s => s), OnPick = onPick, Icon = icon };
            Redraw();
        }

        /// <summary>Rebuilds the current screen; works from the mod list too (picker without an open mod).</summary>
        private void Redraw()
        {
            if (m != null) Rebuild();
            else if (picker != null) { Clear(catBar); Clear(subBar); DrawPicker(NewList()); }
            else ShowModList();
        }

        private void DrawPicker(Transform l) => DrawVisualPicker(l);
        private void PlayPreview(byte[] wav)
        {
            if (previewClip != null) Destroy(previewClip);
            previewClip = WavTools.ToClip(wav, "preview");
            if (previewClip == null) { Say("Could not decode that WAV."); return; }
            preview.Stop(); preview.PlayOneShot(previewClip);
        }

        // ============================================================ import flow (device files)
        private void BeginImport(bool sprite, string entityId, string fixedTarget)
        {
            importAction = null; importSprite = sprite; importEntity = entityId; importTarget = fixedTarget;
            WebFileSystem.PickFile(gameObject.name, nameof(OnFilePicked), nameof(OnFileError), ModStore.MaxFileBytes, sprite ? ".png" : ".wav");
        }

        private LogicAction importAction;
        private int importSlot; // 0 = value, 1 = key, 2 = add a frame
        private void ImportForAction(LogicAction a, bool sprite, int slot = 0)
        {
            importSlot = slot; importAction = a; importSprite = sprite;
            WebFileSystem.PickFile(gameObject.name, nameof(OnFilePicked), nameof(OnFileError), ModStore.MaxFileBytes, sprite ? ".png" : ".wav");
        }

        // called by the browser file picker (SendMessage) - names must match
        public void OnFilePicked(string payload)
        {
            int nl = payload.IndexOf('\n'); if (nl < 0) { Say("Could not read the file."); return; }
            var name = payload.Substring(0, nl); byte[] bytes;
            try { bytes = Convert.FromBase64String(payload.Substring(nl + 1)); } catch { Say("Could not read the file."); return; }
            var stem = Path.GetFileNameWithoutExtension(name);
            if (importAction != null)
            {
                var rel = ModStore.AddRuleFile(m, importSprite, stem, bytes, out var error);
                if (rel == null) { Say(error); return; }
                if (importSlot == 1) importAction.key = rel;
                else if (importSlot == 2) importAction.files = (importAction.files ?? new string[0]).Concat(new[] { rel }).ToArray();
                else importAction.value = rel;
                importAction = null; Commit("Imported " + rel + "."); return;
            }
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
        private EntityDef OwnDef(string id) => m == null ? null : (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == id);

        private string RootOf(string id)
        {
            for (int i = 0; i < 8; i++) { var d = OwnDef(id); if (d == null) break; id = d.baseEntity; }
            return id;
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

        private List<string> Family(string id)
        {
            var root = RootOf(id); var list = new List<string> { root };
            foreach (var e in m.entities ?? new EntityDef[0]) if (RootOf(e.id) == root && !list.Contains(e.id)) list.Add(e.id);
            return list;
        }

        private static bool ParseXYZ(string v, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            var p = (v ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            return p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z);
        }

        private void ApplyProp(string id, string key, string value)
        {
            var family = Family(id);
            if (family.Count < 2 || LogicSchema.IsObject(RootOf(id))) { SetProp(id, key, value); Commit(); return; }
            Pick("Apply this change to...", new[] { "one", "all" },
                s => s == "one" ? "Only " + id : "All " + family.Count + ":  " + string.Join(", ", family.ToArray()),
                choice => { foreach (var t in choice == "all" ? family : new List<string> { id }) SetProp(t, key, value); Commit(); },
                s => VisualKit.Glyph(s == "one" ? "person" : "copy"));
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
            }, ev => VisualKit.Glyph(EventGlyph(ev)));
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
                }, k => VisualKit.Glyph(PropGlyph(all.First(x => x.Key == k))));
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
                }, s2 => VisualKit.Glyph(s2 == "coords" ? "spawnpoint_tool" : s2 == "map" ? "map" : "npc_baldi"));
        }

        // ============================================================ ENTITIES: copies (classic view)
        private string[] OwnIds() => (m.entities ?? new EntityDef[0]).Select(e => e.id).ToArray();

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

        // ============================================================ LOGIC: rules
        private string[] EntityChoices(bool includeEvent) =>
            (includeEvent ? new[] { "$event" } : new string[0]).Concat(LogicSchema.TargetIds(true, true)).Concat(OwnIds()).Distinct().ToArray();

        private string ResolveBase(string id)
        {
            var d = (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == id);
            return d != null ? d.baseEntity : id;
        }

        private static string CondValue(LogicCondition c)
        {
            switch (c.type)
            {
                case LogicSchema.CondEntityExists: return c.entity;
                case LogicSchema.CondProperty: return c.entity + "." + c.key + " " + c.op + " " + c.value;
                case LogicSchema.CondItem: return LogicSchema.ItemName(c.value);
                case LogicSchema.CondVariable: return c.key + " " + c.op + " " + c.value;
                case LogicSchema.CondDistance: return c.entity + " - " + c.key + " < " + c.value;
                case LogicSchema.CondPressed: return c.key + " " + c.value + " s";
                case LogicSchema.CondModItem: return c.value;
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
                case LogicSchema.ActSetVar: return a.key + " = " + a.value;
                case LogicSchema.ActAddVar: return a.key + " + " + a.value;
                case LogicSchema.ActText: case LogicSchema.ActImage: case LogicSchema.ActHide: return a.key;
                case LogicSchema.ActSignal: case LogicSchema.ActFlash: case LogicSchema.ActFog: case LogicSchema.ActMusic: case LogicSchema.ActZoom: return a.value;
                case LogicSchema.ActWait: return F(a.amount) + " s";
                case LogicSchema.ActTween: return a.entity + " " + a.key + " " + a.value;
                case LogicSchema.ActPush: case LogicSchema.ActFreeze: case LogicSchema.ActShoot: case LogicSchema.ActJump: case LogicSchema.ActDrive: return a.entity;
                case LogicSchema.ActBar: case LogicSchema.ActButton: case LogicSchema.ActGiveModItem: case LogicSchema.ActPickup: case LogicSchema.ActScreen: return a.key;
                case LogicSchema.ActCatch: return a.value;
                case LogicSchema.ActCutscene: return (a.files?.Length ?? 0) + " frames";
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
                case LogicSchema.CondVariable: c.key = "health"; c.op = "<="; c.value = "0"; break;
                case LogicSchema.CondDistance: c.entity = "Baldi"; c.key = "Player"; c.value = "10"; break;
                case LogicSchema.CondPressed: c.key = "E"; c.value = "0.3"; break;
                case LogicSchema.CondModItem: c.value = "My item"; break;
                case LogicSchema.CondProperty:
                    c.entity = "Baldi"; c.op = ">="; c.value = "1"; var k = LogicSchema.KeysFor("Baldi"); c.key = k.Length > 0 ? k[0] : ""; break;
            }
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
            a.type = type; a.entity = a.key = a.value = a.atEntity = ""; a.amount = 0f; a.hasPosition = false; a.x = a.y = a.z = a.offsetX = a.offsetY = a.offsetZ = 0f; a.color = ""; a.files = new string[0];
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
                case LogicSchema.ActWait: a.amount = 1f; break;
                case LogicSchema.ActSetVar: a.key = "health"; a.value = "100"; break;
                case LogicSchema.ActAddVar: a.key = "health"; a.value = "-10"; break;
                case LogicSchema.ActSignal: a.value = "signal1"; break;
                case LogicSchema.ActText: a.key = "text1"; a.value = "Health: {health}"; a.x = 0.5f; a.y = 0.9f; break;
                case LogicSchema.ActImage: a.key = "image1"; a.x = a.y = 0.5f; a.z = 0.25f; break;
                case LogicSchema.ActHide: a.key = "text1"; break;
                case LogicSchema.ActFlash: a.value = "#FF0000"; a.amount = 0.4f; break;
                case LogicSchema.ActShake: a.amount = 0.5f; a.value = "0.5"; break;
                case LogicSchema.ActZoom: a.value = "-15"; a.amount = 1f; break;
                case LogicSchema.ActFog: a.value = "#808080"; a.amount = 0.03f; break;
                case LogicSchema.ActMusic: a.value = SoundChoices().FirstOrDefault() ?? ""; a.amount = 1f; break;
                case LogicSchema.ActTween: a.entity = "Baldi"; a.key = "scale"; a.value = "1.5"; a.amount = 2f; break;
                case LogicSchema.ActPush: a.entity = "Player"; a.amount = 15f; a.value = "0.3"; break;
                case LogicSchema.ActFreeze: a.entity = "Baldi"; a.amount = 3f; break;
                case LogicSchema.ActShoot: a.entity = "Player"; a.key = "shot"; a.amount = 30f; break;
                case LogicSchema.ActJump: a.entity = "Player"; a.amount = 3f; a.value = "0.7"; break;
                case LogicSchema.ActDrive: a.entity = "Baldi"; a.atEntity = "Player"; a.amount = 30f; a.x = 40f; a.y = 120f; break;
                case LogicSchema.ActBar: a.key = "bar1"; a.value = "health"; a.amount = 100f; a.x = 0.5f; a.y = 0.95f; a.color = "#FF0000"; break;
                case LogicSchema.ActButton: a.key = "USE"; a.value = "E"; a.x = 0.9f; a.y = 0.45f; break;
                case LogicSchema.ActGiveModItem: a.key = "My item"; a.amount = 1f; break;
                case LogicSchema.ActPickup: a.key = "My item"; a.amount = 1f; a.atEntity = "Player"; a.offsetX = 8f; break;
                case LogicSchema.ActCatch: a.value = "off"; break;
                case LogicSchema.ActCutscene: a.amount = 1f; a.x = 1f; break;
                case LogicSchema.ActScreen: a.key = "grayscale"; a.amount = 1f; a.value = "0"; a.color = "#FF0000"; break;
            }
        }

        // ============================================================ text entry + helpers
        private void Ask(string title, string def, Action<string> done) => TextPrompt.Ask(skin, transform, title, def, done);

        private static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
        private static float Num(string s, float fallback) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : fallback;
        // ============================================================ layout helpers
        private void ClearThumbs() { foreach (var t in thumbs) if (t != null) Destroy(t); thumbs.Clear(); foreach (var sp in thumbSprites) if (sp != null) Destroy(sp); thumbSprites.Clear(); }

        private string lastScrollKey;
        private string ScrollKeyNow() => modId + "|" + visual + "|" + vPage + "|" + cat + "|" + sub + "|" + sheetEntity + "|" + (picker != null ? "p" + picker.Page + picker.Heading : "") + "|" + selRule;

        private Transform NewList()
        {
            float keepY = ScrollKeep.Take(body, ScrollKeyNow(), ref lastScrollKey);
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
