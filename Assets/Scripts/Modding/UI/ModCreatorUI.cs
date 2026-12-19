using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Mod Creator (Studio, phase 3): mod list + editor with Info / Entities / Logic tabs.
    /// The Logic tab is a block editor (WHEN event / IF conditions / THEN actions). Every change is validated
    /// and written to mod.json immediately. Map Editor (phase 5) will fill in coordinates; until then they are typed.
    /// </summary>
    public class ModCreatorUI : MonoBehaviour
    {
        public const string ObjectName = "PepeyoModCreator";
        private enum Tab { Info, Entities, Logic, Map }

        private ModUISkin skin;
        private RectTransform tabBar, body;
        private Text title, status;
        private string modId; private ModManifest m; private Tab tab = Tab.Info;
        private string selEntity, selRule;

        public static void Open(Transform anyUnderCanvas, string modId = null, string tabName = null, string ruleId = null)
        {
            var skin = ModUISkin.Load(); if (skin == null) return;
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anyUnderCanvas;
            var existing = root.Find(ObjectName);
            if (existing != null) { existing.gameObject.SetActive(true); existing.SetAsLastSibling(); var old = existing.GetComponent<ModCreatorUI>(); old.ShowModList(); if (modId != null) old.OpenMod(modId, tabName, ruleId); return; }
            var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var ui = go.AddComponent<ModCreatorUI>(); ui.skin = skin; ui.Build();
            go.transform.SetAsLastSibling();
            if (modId != null) ui.OpenMod(modId, tabName, ruleId);
        }

        // ============================================================ frame
        private void Build()
        {
            var rt = (RectTransform)transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            GetComponent<Image>().color = Color.white;
            title = Place(StudioKit.MakeText(transform, skin.font, "Mod creator", 54, TextAnchor.MiddleCenter), 0.05f, 0.92f, 0.95f, 1f);
            tabBar = NewRect("Tabs", 0.03f, 0.84f, 0.97f, 0.92f);
            body = NewRect("Body", 0.03f, 0.13f, 0.97f, 0.84f);
            status = Place(StudioKit.MakeText(transform, skin.font, "", 26, TextAnchor.MiddleLeft), 0.24f, 0.01f, 0.97f, 0.12f);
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
            if (modId != null) { modId = null; m = null; ShowModList(); }
            else { gameObject.SetActive(false); var ui = transform.parent.Find(ModManagerUI.ObjectName); if (ui != null) ui.GetComponent<ModManagerUI>().Refresh(); }
        }

        private void Say(string s) { status.text = s; }

        // ============================================================ mod list
        public void ShowModList()
        {
            modId = null; m = null; title.text = "Mod creator"; Clear(tabBar);
            var list = NewList();
            Heading(list, "Your mods");
            var mods = ModStore.List();
            if (mods.Count == 0) Line(list, "(none yet)", null);
            foreach (var mod in mods) { var id = mod.Manifest.id; Line(list, mod.Manifest.name + "   (" + id + ")", () => OpenMod(id)); }
            Line(list, "ASSET LIBRARY  (every sprite, sound and entity of the game)", () => AssetLibraryUI.Open(transform), true);
            Line(list, "+ NEW MOD", () => Ask("Name of the new mod:", "My Mod", name =>
            {
                var id = Slug(name);
                var r = ModStore.Create(id, name.Trim());
                Say(r.Message); if (r.Ok) OpenMod(id);
            }), true);
        }

        private void OpenMod(string id, string tabName = null, string ruleId = null)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == id); if (mod == null) return;
            modId = id; m = mod.Manifest; tab = Tab.Info; selEntity = null; selRule = ruleId;
            if (tabName != null && Enum.TryParse(tabName, out Tab parsed)) tab = parsed;
            Rebuild();
        }

        // ============================================================ editor
        private void Rebuild()
        {
            if (m == null) { ShowModList(); return; }
            title.text = m.name;
            Clear(tabBar);
            var row = tabBar.gameObject.GetComponent<HorizontalLayoutGroup>() ?? tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = true; row.spacing = 12;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var tt = t;
                StudioKit.TextButton(tabBar, skin.font, (t == tab ? "[ " : "") + t.ToString().ToUpper() + (t == tab ? " ]" : ""), 34, TextAnchor.MiddleCenter, 0, () => { tab = tt; Rebuild(); }, t == tab);
            }
            var list = NewList();
            switch (tab) { case Tab.Info: BuildInfo(list); break; case Tab.Entities: BuildEntities(list); break; case Tab.Map: BuildMap(list); break; default: BuildLogic(list); break; }
        }

        private void Commit(string okMessage = null)
        {
            var r = ModStore.Save(m);
            if (!r.Ok) { Say("Not saved: " + r.Message); var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod != null) m = mod.Manifest; }
            else if (okMessage != null) Say(okMessage);
            Rebuild();
        }

        // ------------------------------------------------------------ Info tab
        private void BuildInfo(Transform l)
        {
            Heading(l, "Mod information");
            Line(l, "Name:  " + m.name, () => Ask("Mod name:", m.name, v => { if (!string.IsNullOrWhiteSpace(v)) { m.name = v.Trim(); Commit(); } }));
            Line(l, "Id:  " + m.id + "   (fixed)", null);
            Line(l, "Version:  " + m.version, () => Ask("Version:", m.version, v => { m.version = v.Trim(); Commit(); }));
            Line(l, "Author:  " + (string.IsNullOrEmpty(m.author) ? "(empty)" : m.author), () => Ask("Author:", m.author, v => { m.author = v.Trim(); Commit(); }));
            Line(l, "Description:  " + (string.IsNullOrEmpty(m.description) ? "(empty)" : m.description), () => Ask("Description:", m.description, v => { m.description = v.Trim(); Commit(); }));
            Heading(l, "Dependencies");
            var deps = m.dependencies ?? new string[0];
            foreach (var d in deps) { var dd = d; Line(l, "- " + d + "   [remove]", () => { m.dependencies = deps.Where(x => x != dd).ToArray(); Commit(); }); }
            var others = ModStore.List().Select(x => x.Manifest.id).Where(x => x != m.id && !deps.Contains(x)).ToArray();
            if (others.Length > 0) Line(l, "+ ADD DEPENDENCY  (" + others[0] + ")", () => { m.dependencies = deps.Concat(new[] { others[0] }).ToArray(); Commit(); }, true);
        }

        // ------------------------------------------------------------ Entities tab
        private string[] TemplateIds() => LogicSchema.BaseEntities.ToArray();

        private void BuildEntities(Transform l)
        {
            Heading(l, "Entities in this mod (copies of existing ones)");
            var ents = (m.entities ?? new EntityDef[0]).ToList();
            foreach (var e in ents)
            {
                var ee = e; bool sel = selEntity == e.id;
                Line(l, (sel ? "> " : "   ") + e.id + "  (copy of " + e.baseEntity + ")", () => { selEntity = sel ? null : ee.id; Rebuild(); }, sel);
                if (!sel) continue;
                Line(l, "Id:  " + e.id, () => Ask("Entity id (letters, digits, _):", e.id, v =>
                {
                    v = v.Trim(); var old = e.id; if (v == old) return;
                    e.id = v; foreach (var r in m.logic ?? new LogicRule[0]) foreach (var a in r.actions ?? new LogicAction[0]) { if (a.entity == old) a.entity = v; if (a.atEntity == old) a.atEntity = v; }
                    selEntity = v; Commit();
                }), false, 1);
                Line(l, "Copy of:  " + e.baseEntity + "   (tap to change)", () => { e.baseEntity = StudioKit.Next(TemplateIds(), e.baseEntity); Commit(); }, false, 1);
                int n = (e.spriteOverrides ?? new SpriteOverride[0]).Length;
                Line(l, "Sprites replaced:  " + n + (n > 0 ? "   [clear]" : ""), n > 0 ? (Action)(() => { e.spriteOverrides = new SpriteOverride[0]; Commit(); }) : null, false, 1);
                var sources = ModStore.List().Where(x => x.Manifest.id != m.id && (x.Manifest.spriteOverrides?.Length ?? 0) > 0).Select(x => x.Manifest.id).ToArray();
                if (sources.Length == 0) Line(l, "Import a mod with sprites (e.g. Blue Shirt Baldi) to reuse its sprites here.", null, false, 1);
                foreach (var src in sources)
                {
                    var s = src; Line(l, "+ USE SPRITES FROM  " + s, () =>
                    {
                        e.spriteOverrides = ModStore.CopySprites(s, m.id);
                        Commit("Copied " + e.spriteOverrides.Length + " sprites from " + s);
                    }, true, 1);
                }
                Line(l, "Properties of this copy:", null, false, 1);
                var props = (e.propertyOverrides ?? new PropertyOverride[0]).ToList();
                foreach (var p in props)
                {
                    var pp = p; Line(l, p.key + " = " + p.value + "   [remove]", () => { e.propertyOverrides = props.Where(x => x != pp).ToArray(); Commit(); }, false, 2);
                }
                var keys = LogicSchema.KeysFor(e.baseEntity);
                if (keys.Length > 0) Line(l, "+ ADD PROPERTY", () => Ask("Property (" + string.Join(", ", keys.Select(k => k.Substring(k.IndexOf('.') + 1))) + "):", "speed", name =>
                {
                    var key = keys.FirstOrDefault(k => k.EndsWith("." + name.Trim())); if (key == null) { Say("Unknown property."); return; }
                    Ask("Value for " + key + ":", "1", val => { props.Add(new PropertyOverride { entity = e.id, key = key, value = val.Trim() }); e.propertyOverrides = props.ToArray(); Commit(); });
                }), true, 2);
                Line(l, "DELETE ENTITY", () =>
                {
                    m.entities = ents.Where(x => x != ee).ToArray();
                    foreach (var r in m.logic ?? new LogicRule[0]) r.actions = (r.actions ?? new LogicAction[0]).Where(a => a.entity != ee.id).ToArray();
                    selEntity = null; Commit("Entity deleted.");
                }, true, 1);
            }
            Line(l, "+ DUPLICATE AN ENTITY", () =>
            {
                string b = "Baldi", id = b + "Clone"; int i = 2;
                while (ents.Any(x => x.id == id)) id = b + "Clone" + i++;
                ents.Add(new EntityDef { id = id, baseEntity = b }); m.entities = ents.ToArray(); selEntity = id; Commit("Created " + id + ". Pick what it copies, then give it sprites.");
            }, true);
        }

        // ------------------------------------------------------------ Map tab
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
            var edits = m.propertyOverrides ?? new PropertyOverride[0];
            Heading(l, "Character property changes (" + edits.Length + ")");
            if (edits.Length == 0) Line(l, "(none yet)", null);
            foreach (var e in edits) { var ee = e; Line(l, e.entity + "." + e.key + " = " + e.value + "   [remove]", () => { m.propertyOverrides = edits.Where(x => x != ee).ToArray(); Commit(); }); }
        }

        // ------------------------------------------------------------ Logic tab
        private string[] EntityChoices(bool includeEvent) =>
            (includeEvent ? new[] { "$event" } : new string[0]).Concat(LogicSchema.BaseEntities).Concat((m.entities ?? new EntityDef[0]).Select(e => e.id)).ToArray();

        private void BuildLogic(Transform l)
        {
            Heading(l, "Rules: WHEN something happens, IF conditions hold, THEN do actions");
            var rules = (m.logic ?? new LogicRule[0]).ToList();
            foreach (var r in rules)
            {
                var rr = r; bool sel = selRule == r.id;
                Line(l, (sel ? "> " : "   ") + (string.IsNullOrEmpty(r.name) ? r.id : r.name) + (r.enabled ? "" : "  (off)"), () => { selRule = sel ? null : rr.id; Rebuild(); }, sel);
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
            Line(l, "WHEN  " + LogicSchema.Label(r.on) + "   (tap to change)", () => { r.on = StudioKit.Next(LogicSchema.Events, r.on); Commit(); }, false, 1);
            var filters = new[] { "" }.Concat(EntityChoices(false)).ToArray();
            Line(l, "  only for entity:  " + (string.IsNullOrEmpty(r.onEntity) ? "anyone" : r.onEntity), () => { r.onEntity = StudioKit.Next(filters, r.onEntity ?? ""); Commit(); }, false, 1);

            Line(l, "IF", null, true, 1);
            var conds = (r.conditions ?? new LogicCondition[0]).ToList();
            if (conds.Count == 0) Line(l, "(always)", null, false, 2);
            foreach (var c in conds)
            {
                var cc = c;
                Line(l, LogicSchema.Label(c.type) + "  " + CondValue(c) + "   [remove]", () => { r.conditions = conds.Where(x => x != cc).ToArray(); Commit(); }, false, 2);
                Line(l, "change type / value", () => EditCondition(c, r), false, 3);
            }
            Line(l, "+ ADD CONDITION", () => { conds.Add(new LogicCondition { type = LogicSchema.CondNotebooks, value = "1" }); r.conditions = conds.ToArray(); Commit(); }, true, 2);

            Line(l, "THEN", null, true, 1);
            var acts = (r.actions ?? new LogicAction[0]).ToList();
            if (acts.Count == 0) Line(l, "(nothing yet)", null, false, 2);
            foreach (var a in acts)
            {
                var aa = a;
                Line(l, LogicSchema.Label(a.type) + "   [remove]", () => { r.actions = acts.Where(x => x != aa).ToArray(); Commit(); }, false, 2);
                ActionEditor(l, a);
            }
            Line(l, "+ ADD ACTION", () => { acts.Add(new LogicAction { type = LogicSchema.ActSpawn, entity = (m.entities?.Length ?? 0) > 0 ? m.entities[0].id : "" }); r.actions = acts.ToArray(); Commit(); }, true, 2);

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
                default: return c.value;
            }
        }

        private void EditCondition(LogicCondition c, LogicRule r)
        {
            c.type = StudioKit.Next(LogicSchema.Conditions, c.type);
            if (c.type == LogicSchema.CondEntityExists) { c.entity = c.entity ?? "Baldi"; Commit(); }
            else if (c.type == LogicSchema.CondProperty)
            {
                c.entity = string.IsNullOrEmpty(c.entity) ? "Baldi" : c.entity; c.op = string.IsNullOrEmpty(c.op) ? ">=" : c.op;
                var keys = LogicSchema.KeysFor(ResolveBase(c.entity)); c.key = keys.Length > 0 ? keys[0] : ""; c.value = "1";
                Commit("Tap the condition again to cycle; tap its text lines to edit entity, property, operator and value.");
                Ask("Compare: entity.property operator value  (e.g. Baldi BaldiScript.speed >= 20)", c.entity + " " + c.key + " " + c.op + " " + c.value, v =>
                {
                    var p = v.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 4) { c.entity = p[0]; c.key = p[1]; c.op = p[2]; c.value = p[3]; Commit(); } else Say("Format: entity property operator value");
                });
            }
            else Ask(c.type == LogicSchema.CondChance ? "Chance in % (0-100):" : "Notebooks needed:", string.IsNullOrEmpty(c.value) ? "1" : c.value, v => { c.value = v.Trim(); Commit(); });
        }

        private void ActionEditor(Transform l, LogicAction a)
        {
            Line(l, "change action type", () => { a.type = StudioKit.Next(LogicSchema.Actions, a.type); Commit(); }, false, 3);
            switch (a.type)
            {
                case LogicSchema.ActSpawn:
                    Line(l, "Entity:  " + (string.IsNullOrEmpty(a.entity) ? "(create one in Entities)" : a.entity), () => { a.entity = StudioKit.Next((m.entities ?? new EntityDef[0]).Select(e => e.id).ToArray(), a.entity); Commit(); }, false, 3);
                    WhereEditor(l, a); break;
                case LogicSchema.ActTeleport:
                    Line(l, "Entity:  " + a.entity, () => { a.entity = StudioKit.Next(EntityChoices(true), a.entity ?? ""); Commit(); }, false, 3);
                    WhereEditor(l, a); break;
                case LogicSchema.ActDespawn:
                    Line(l, "Entity:  " + a.entity + "   (only mod-made entities)", () => { a.entity = StudioKit.Next((m.entities ?? new EntityDef[0]).Select(e => e.id).ToArray(), a.entity); Commit(); }, false, 3); break;
                case LogicSchema.ActSetProperty:
                    Line(l, "Entity:  " + a.entity, () => { a.entity = StudioKit.Next(EntityChoices(true), a.entity ?? ""); Commit(); }, false, 3);
                    var keys = LogicSchema.KeysFor(string.IsNullOrEmpty(a.entity) || a.entity == "$event" ? "Baldi" : ResolveBase(a.entity));
                    Line(l, "Property:  " + (string.IsNullOrEmpty(a.key) ? "(none)" : a.key), () => { a.key = StudioKit.Next(keys, a.key ?? ""); Commit(); }, false, 3);
                    Line(l, "Value:  " + a.value, () => Ask("New value:", a.value ?? "1", v => { a.value = v.Trim(); Commit(); }), false, 3); break;
                case LogicSchema.ActLog:
                    Line(l, "Message:  " + a.value, () => Ask("Message:", a.value ?? "", v => { a.value = v; Commit(); }), false, 3); break;
            }
        }

        private void WhereEditor(Transform l, LogicAction a)
        {
            string mode = !string.IsNullOrEmpty(a.atEntity) ? "at an entity" : a.hasPosition ? "at coordinates" : "at the original's position";
            Line(l, "Where:  " + mode + "   (tap to change)", () =>
            {
                if (mode == "at the original's position") { a.hasPosition = true; a.atEntity = ""; }
                else if (mode == "at coordinates") { a.hasPosition = false; a.atEntity = "Baldi"; }
                else { a.hasPosition = false; a.atEntity = ""; }
                Commit();
            }, false, 3);
            if (!string.IsNullOrEmpty(a.atEntity)) Line(l, "Position of:  " + a.atEntity, () => { a.atEntity = StudioKit.Next(EntityChoices(true), a.atEntity); Commit(); }, false, 4);
            Line(l, "+ PICK ON THE MAP  (opens the school)", () =>
            {
                var rule = (m.logic ?? new LogicRule[0]).FirstOrDefault(r => r.actions != null && Array.IndexOf(r.actions, a) >= 0);
                if (rule == null) return;
                MapEditorSession.Begin(m.id, rule.id, Array.IndexOf(rule.actions, a));
            }, true, 4);
            if (a.hasPosition) Line(l, "Coordinates:  " + F(a.x) + ", " + F(a.y) + ", " + F(a.z) + "   (the Map Editor will pick these)", () =>
                Ask("Coordinates x, y, z:", F(a.x) + ", " + F(a.y) + ", " + F(a.z), v =>
                {
                    var p = v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
                    { a.x = x; a.y = y; a.z = z; Commit(); }
                    else Say("Type three numbers, like: 10, 0, -25");
                }), false, 4);
        }

        private static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

        // ============================================================ text entry
        private void Ask(string title, string def, Action<string> done) => TextPrompt.Ask(skin, transform, title, def, done);

        private string ResolveBase(string id)
        {
            var d = (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == id);
            return d != null ? d.baseEntity : id;
        }

        // ============================================================ layout helpers
        private Transform NewList()
        {
            Clear(body);
            var scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(Image));
            scroll.transform.SetParent(body, false);
            var srt = (RectTransform)scroll.transform; srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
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
            else { var t = StudioKit.MakeText(l, skin.font, text, 28, TextAnchor.MiddleLeft, emphasis); var rt = (RectTransform)t.transform; go = t.gameObject; t.text = new string(' ', indent * 4) + text; }
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 50; le.preferredHeight = 50;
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
