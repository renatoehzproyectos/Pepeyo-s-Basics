using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// Visual rule builder: a rule is three rows of tiles. WHEN (what starts it), ONLY IF (optional conditions) and DO THIS (actions).
    /// Tap a tile to open its settings as more tiles; every value is chosen from a picture picker or typed in a small box.
    /// </summary>
    public partial class ModCreatorUI
    {
        private static string CondGlyph(string t)
        {
            switch (t)
            {
                case LogicSchema.CondNotebooks: return "notebook";
                case LogicSchema.CondChance: return "star";
                case LogicSchema.CondEntityExists: return "head";
                case LogicSchema.CondItem: return "itemspawn";
                default: return "gear";
            }
        }

        private static string ActGlyph(string t)
        {
            switch (t)
            {
                case LogicSchema.ActSpawn: return "spawnpoint_tool";
                case LogicSchema.ActTeleport: return "arrow_r";
                case LogicSchema.ActDespawn: return "trash";
                case LogicSchema.ActMessage: return "text";
                case LogicSchema.ActSound: return "speaker";
                case LogicSchema.ActItem: return "itemspawn";
                case LogicSchema.ActNotebook: return "notebook";
                case LogicSchema.ActLock: case LogicSchema.ActUnlock: return "door_standard";
                case LogicSchema.ActLog: return "info";
                default: return "gear";
            }
        }

        private static string ParamName(string ev) =>
            ev == GameEvents.KeyPressed ? "KEY" : ev == GameEvents.PlayerNear ? "DISTANCE" : ev == GameEvents.Signal ? "SIGNAL" :
            ev == GameEvents.VarChanged ? "VARIABLE" : ev == GameEvents.ProjectileHit ? "PROJECTILE TAG" : ev == GameEvents.ItemUsed ? "ITEM NAME" : null;

        /// <summary>A tile that edits one typed value.</summary>
        private void Field(Transform g, string name, string value, Action<string> set) =>
            Prop(g, "pencil", name, value, () => Ask(name + ":", value ?? "", v => { set(v.Trim()); Commit(); }));

        /// <summary>A settings tile: icon, the setting's name and its current value.</summary>
        private void Prop(Transform g, string glyph, string name, string value, Action click, Sprite icon = null) =>
            VisualKit.Tile(g, skin.font, icon ?? VisualKit.Glyph(glyph), name + "\n" + Shorten(string.IsNullOrEmpty(value) ? "-" : value, 14), "n", click, null, 14);

        private void VisRuleEditor(Transform l, LogicRule r, List<LogicRule> rules)
        {
            Heading(l, string.IsNullOrEmpty(r.name) ? r.id : r.name);
            var top = VisualKit.Grid(l, 118f, 126f);
            Tile(top, "arrow_l", "ALL RULES", "b", () => { selRule = null; selCond = selAct = -1; delArm = null; Rebuild(); }, null, 15);
            Tile(top, "pencil", "NAME\n" + Shorten(r.name, 10), "n", () => Ask("Rule name:", r.name, v => { r.name = v.Trim(); Commit(); }), null, 14);
            Tile(top, r.enabled ? "check" : "undo", r.enabled ? "ON" : "OFF", r.enabled ? "s" : "n", () => { r.enabled = !r.enabled; Commit(); });
            Tile(top, "star", r.once ? "ONLY ONCE" : "EVERY TIME", r.once ? "s" : "n", () => { r.once = !r.once; Commit(); }, null, 14);
            Tile(top, "trash", delArm == r.id ? "TAP AGAIN" : "DELETE", delArm == r.id ? "s" : "n", () =>
            {
                if (delArm != r.id) { delArm = r.id; Say("Tap again to delete this rule."); Rebuild(); return; }
                delArm = null; m.logic = rules.Where(x => x != r).ToArray(); selRule = null; Commit("Rule deleted.");
            });

            // ---- WHEN
            Heading(l, "1.  WHEN does it happen?");
            var wg = VisualKit.Grid(l, 150f, 140f);
            VisualKit.Tile(wg, skin.font, VisualKit.Glyph(EventGlyph(r.on)), Shorten(LogicSchema.Label(r.on), 22), "s", () =>
                Pick("When does this rule run?", LogicSchema.Events, LogicSchema.Label, ev => { r.on = ev; Commit(); }, ev => VisualKit.Glyph(EventGlyph(ev))), null, 15);
            bool anyone = string.IsNullOrEmpty(r.onEntity);
            VisualKit.Tile(wg, skin.font, anyone ? VisualKit.Glyph("person") : EntityThumb(r.onEntity), "ONLY FOR\n" + (anyone ? "anyone" : Shorten(r.onEntity, 12)), "n", () =>
                Pick("Only when it is about...", new[] { "" }.Concat(EntityChoices(false)), s2 => s2 == "" ? "anyone" : Who(s2), id => { r.onEntity = id; Commit(); },
                    id => id == "" ? VisualKit.Glyph("person") : EntityThumb(id)), null, 14);

            string p = ParamName(r.on);
            if (p != null)
                Prop(wg, "pencil", p, r.param, () => Ask(p + (r.on == GameEvents.KeyPressed ? " (E, Q, Space, LeftShift...):" : ":"), r.param ?? "", v => { r.param = v.Trim(); Commit(); }));
            Prop(wg, "gear", "COOLDOWN", F(r.cooldown), () => RuleNumber("Seconds before it can run again", F(r.cooldown), 0, 600, false, 0f, v => { r.cooldown = Num(v, 0f); Commit(); }));

            // ---- IF
            Heading(l, "2.  ONLY IF...  (optional)");
            var conds = (r.conditions ?? new LogicCondition[0]).ToList();
            var cg = VisualKit.Grid(l, 150f, 140f);
            for (int i = 0; i < conds.Count; i++)
            {
                int ci = i; var c = conds[i];
                VisualKit.Tile(cg, skin.font, VisualKit.Glyph(CondGlyph(c.type)), Shorten(LogicSchema.Label(c.type), 16) + "\n" + Shorten(CondValue(c), 16), selCond == i ? "s" : "n",
                    () => { selCond = selCond == ci ? -1 : ci; selAct = -1; Rebuild(); }, null, 13);
            }
            Tile(cg, "plus", "ADD A CONDITION", "b", () => Pick("What must be true?", LogicSchema.Conditions, LogicSchema.Label, t =>
            {
                var c = new LogicCondition(); ResetCond(c, t); conds.Add(c); r.conditions = conds.ToArray(); selCond = conds.Count - 1; selAct = -1; Commit();
            }, t => VisualKit.Glyph(CondGlyph(t))), null, 14);
            if (selCond >= 0 && selCond < conds.Count) CondTiles(l, r, conds, conds[selCond]);

            // ---- DO
            Heading(l, "3.  DO THIS");
            var acts = (r.actions ?? new LogicAction[0]).ToList();
            var ag = VisualKit.Grid(l, 150f, 140f);
            for (int i = 0; i < acts.Count; i++)
            {
                int ai = i; var a = acts[i];
                VisualKit.Tile(ag, skin.font, VisualKit.Glyph(ActGlyph(a.type)), Shorten(LogicSchema.Label(a.type), 16) + "\n" + Shorten(ActText(a), 16), selAct == i ? "s" : "n",
                    () => { selAct = selAct == ai ? -1 : ai; selCond = -1; Rebuild(); }, null, 13);
            }
            Tile(ag, "plus", "ADD AN ACTION", "b", () => Pick("What should happen?", LogicSchema.Actions, LogicSchema.Label, t =>
            {
                var a = new LogicAction(); ResetAct(a, t); acts.Add(a); r.actions = acts.ToArray(); selAct = acts.Count - 1; selCond = -1; Commit();
            }, t => VisualKit.Glyph(ActGlyph(t))), null, 14);
            if (selAct >= 0 && selAct < acts.Count) ActionTiles(l, r, acts, selAct);
        }

        // ============================================================ condition settings
        private void CondTiles(Transform l, LogicRule r, List<LogicCondition> conds, LogicCondition c)
        {
            Heading(l, "Condition: " + LogicSchema.Label(c.type));
            var g = VisualKit.Grid(l, 140f, 130f);
            Prop(g, CondGlyph(c.type), "TYPE", LogicSchema.Label(c.type), () => Pick("What must be true?", LogicSchema.Conditions, LogicSchema.Label, t => { ResetCond(c, t); Commit(); }, t => VisualKit.Glyph(CondGlyph(t))));
            switch (c.type)
            {
                case LogicSchema.CondNotebooks: Prop(g, "notebook", "NOTEBOOKS", c.value, () => RuleNumber("Notebooks needed", c.value, 0, 20, true, 1, v => { c.value = v; Commit(); })); break;
                case LogicSchema.CondChance: Prop(g, "star", "CHANCE %", c.value, () => RuleNumber("Chance in %", c.value, 0, 100, true, 50, v => { c.value = v; Commit(); })); break;
                case LogicSchema.CondSeconds: Prop(g, "gear", "SECONDS", c.value, () => RuleNumber("Seconds since the game started", c.value, 0, 600, true, 30, v => { c.value = v; Commit(); })); break;
                case LogicSchema.CondItem: Prop(g, "itemspawn", "ITEM", LogicSchema.ItemName(c.value), () => PickItem(id => { c.value = id; Commit(); })); break;
                case LogicSchema.CondVariable:
                    Field(g, "VARIABLE", c.key, v => c.key = v);
                    Prop(g, "arrow_r", "IS", c.op, () => Pick("Compare how?", LogicSchema.Ops, s2 => s2, o => { c.op = o; Commit(); }));
                    Field(g, "VALUE", c.value, v => c.value = v); break;
                case LogicSchema.CondDistance:
                    Prop(g, "head", "WHO", c.entity, () => Pick("Which one?", EntityChoices(true), Who, id => { c.entity = id; Commit(); }, EntityThumb), EntityThumb(c.entity));
                    Prop(g, "head", "AND WHO", c.key, () => Pick("And which one?", EntityChoices(true), Who, id => { c.key = id; Commit(); }, EntityThumb), EntityThumb(c.key));
                    Field(g, "CLOSER THAN", c.value, v => c.value = v); break;
                case LogicSchema.CondPressed: Field(g, "KEY", c.key, v => c.key = v); Field(g, "WITHIN SECONDS", c.value, v => c.value = v); break;
                case LogicSchema.CondModItem: Field(g, "ITEM NAME", c.value, v => c.value = v); break;
                case LogicSchema.CondEntityExists:
                    Prop(g, "head", "WHO", c.entity, () => Pick("Which one?", EntityChoices(false), Who, id => { c.entity = id; Commit(); }, EntityThumb), EntityThumb(c.entity)); break;
                case LogicSchema.CondProperty:
                    Prop(g, "head", "WHO", c.entity, () => Pick("Which one?", EntityChoices(false), Who, id =>
                    { c.entity = id; var k = LogicSchema.KeysFor(ResolveBase(id)); c.key = k.Length > 0 ? k[0] : ""; Commit(); }, EntityThumb), EntityThumb(c.entity));
                    Prop(g, "gear", "PROPERTY", c.key, () =>
                    {
                        var all = LogicSchema.PropertiesOf(ResolveBase(c.entity));
                        Pick("Property of " + c.entity, all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), k => { c.key = k; Commit(); }, k => VisualKit.Glyph(PropGlyph(all.First(x => x.Key == k))));
                    });
                    Prop(g, "arrow_r", "IS", c.op, () => Pick("Compare how?", LogicSchema.Ops, s2 => s2, o => { c.op = o; Commit(); }));
                    Prop(g, "pencil", "VALUE", c.value, () => Ask("Compare with (number, true/false or text):", c.value, v => { c.value = v.Trim(); Commit(); })); break;
            }
            Tile(g, "trash", "REMOVE", "n", () => { r.conditions = conds.Where(x => x != c).ToArray(); selCond = -1; Commit(); });
        }

        // ============================================================ action settings
        private void ActionTiles(Transform l, LogicRule r, List<LogicAction> acts, int index)
        {
            var a = acts[index];
            Heading(l, LogicSchema.Label(a.type));
            Line(l, LogicSchema.Help(a.type), null);
            var g = VisualKit.Grid(l, 140f, 130f);
            Prop(g, ActGlyph(a.type), "TYPE", LogicSchema.Label(a.type), () => Pick("What should happen?", LogicSchema.Actions, LogicSchema.Label, t => { ResetAct(a, t); Commit(); }, t => VisualKit.Glyph(ActGlyph(t))));
            switch (a.type)
            {
                case LogicSchema.ActSpawn:
                    Prop(g, "head", "CHARACTER", string.IsNullOrEmpty(a.entity) ? "make a copy first" : a.entity, () => Pick("Which of your characters?", OwnIds(), s2 => s2, id => { a.entity = id; Commit(); }, EntityThumb), string.IsNullOrEmpty(a.entity) ? null : EntityThumb(a.entity));
                    WhereTiles(g, r, a, index, false); break;
                case LogicSchema.ActTeleport:
                    Prop(g, "head", "WHO", a.entity, () => Pick("Move which one?", EntityChoices(true), Who, id => { a.entity = id; Commit(); }, EntityThumb), EntityThumb(a.entity));
                    WhereTiles(g, r, a, index, false); break;
                case LogicSchema.ActDespawn:
                    Prop(g, "head", "CHARACTER", a.entity, () => Pick("Remove which character?", OwnIds(), s2 => s2, id => { a.entity = id; Commit(); }, EntityThumb), string.IsNullOrEmpty(a.entity) ? null : EntityThumb(a.entity)); break;
                case LogicSchema.ActSetProperty:
                    Prop(g, "head", "WHO", a.entity, () => Pick("Change which one?", EntityChoices(true), Who, id =>
                    { a.entity = id; var k = LogicSchema.KeysFor(id == "$event" ? "Baldi" : ResolveBase(id)); a.key = k.Length > 0 ? k[0] : ""; Commit(); }, EntityThumb), EntityThumb(a.entity));
                    Prop(g, "gear", "PROPERTY", a.key, () =>
                    {
                        var all = LogicSchema.PropertiesOf(a.entity == "$event" || string.IsNullOrEmpty(a.entity) ? "Baldi" : ResolveBase(a.entity));
                        Pick("Property", all.Select(x => x.Key), k => PropLabel(all.First(x => x.Key == k)), k => { a.key = k; Commit(); }, k => VisualKit.Glyph(PropGlyph(all.First(x => x.Key == k))));
                    });
                    Prop(g, "pencil", "NEW VALUE", a.value, () => Ask("New value:", a.value ?? "1", v => { a.value = v.Trim(); Commit(); })); break;
                case LogicSchema.ActMessage:
                    Prop(g, "text", "TEXT", a.value, () => Ask("Message to show:", a.value ?? "", v => { a.value = v; Commit(); }));
                    Prop(g, "gear", "SECONDS", F(a.amount), () => RuleNumber("Seconds to show it", F(a.amount), 1, 30, false, 4f, v => { a.amount = Num(v, 4f); Commit(); })); break;
                case LogicSchema.ActSound:
                    Prop(g, "speaker", "SOUND", a.value, () => Pick("Which sound?", SoundChoices(), s2 => s2.EndsWith(".wav") ? "[mod]  " + s2 : s2, s2 => { a.value = s2; Commit(); }, s2 => VisualKit.Glyph("speaker")));
                    Prop(g, "gear", "VOLUME", F(a.amount <= 0f ? 1f : a.amount), () => RuleNumber("Volume", F(a.amount <= 0f ? 1f : a.amount), 0, 1, false, 1f, v => { a.amount = Mathf.Clamp01(Num(v, 1f)); Commit(); }));
                    WhereTiles(g, r, a, index, true); break;
                case LogicSchema.ActItem: Prop(g, "itemspawn", "ITEM", LogicSchema.ItemName(a.value), () => PickItem(id => { a.value = id; Commit(); })); break;
                case LogicSchema.ActNotebook:
                    Prop(g, "notebook", "HOW MANY", F(a.amount <= 0f ? 1f : a.amount), () => RuleNumber("Notebooks to count", F(a.amount <= 0f ? 1f : a.amount), 1, 10, true, 1f, v => { a.amount = Mathf.Clamp(Num(v, 1f), 1f, 10f); Commit(); })); break;
                case LogicSchema.ActLock:
                case LogicSchema.ActUnlock:
                    Prop(g, "door_standard", "DOOR", a.entity, () =>
                    {
                        var doors = DoorIds();
                        if (doors.Count > 0) Pick("Which door?", doors, s2 => s2, id => { a.entity = id; Commit(); }, VisualKit.StudioIcon);
                        else Ask("Door id (for example Door_01):", a.entity, v => { a.entity = v.Trim(); Commit(); });
                    });
                    if (a.type == LogicSchema.ActLock) Prop(g, "gear", "SECONDS", F(a.amount), () => RuleNumber("Seconds locked", F(a.amount), 1, 120, true, 15f, v => { a.amount = Num(v, 15f); Commit(); }));
                    break;
                case LogicSchema.ActWait: Field(g, "SECONDS", F(a.amount), v => a.amount = Num(v, 1f)); break;
                case LogicSchema.ActSetVar:
                case LogicSchema.ActAddVar: Field(g, "VARIABLE", a.key, v => a.key = v); Field(g, "NUMBER", a.value, v => a.value = v); break;
                case LogicSchema.ActSignal: Field(g, "SIGNAL", a.value, v => a.value = v); break;
                case LogicSchema.ActText:
                    Field(g, "ID", a.key, v => a.key = v); Field(g, "TEXT", a.value, v => a.value = v);
                    Field(g, "X (0-1)", F(a.x), v => a.x = Num(v, 0.5f)); Field(g, "Y (0-1)", F(a.y), v => a.y = Num(v, 0.9f)); break;
                case LogicSchema.ActImage:
                    Field(g, "ID", a.key, v => a.key = v);
                    Tile(g, "import", string.IsNullOrEmpty(a.value) ? "IMPORT PNG" : Shorten(a.value, 14), "b", () => ImportForAction(a, true), null, 13);
                    Field(g, "X (0-1)", F(a.x), v => a.x = Num(v, 0.5f)); Field(g, "Y (0-1)", F(a.y), v => a.y = Num(v, 0.5f));
                    Field(g, "HEIGHT (0-1)", F(a.z), v => a.z = Num(v, 0.25f)); Field(g, "SECONDS (0=stays)", F(a.amount), v => a.amount = Num(v, 0f)); break;
                case LogicSchema.ActHide: Field(g, "ID", a.key, v => a.key = v); break;
                case LogicSchema.ActFlash: Field(g, "COLOR #RRGGBB", a.value, v => a.value = v); Field(g, "SECONDS", F(a.amount), v => a.amount = Num(v, 0.4f)); break;
                case LogicSchema.ActShake: Field(g, "STRENGTH", F(a.amount), v => a.amount = Num(v, 0.5f)); Field(g, "SECONDS", a.value, v => a.value = v); break;
                case LogicSchema.ActZoom: Field(g, "DEGREES", a.value, v => a.value = v); Field(g, "SECONDS (0=stays)", F(a.amount), v => a.amount = Num(v, 1f)); break;
                case LogicSchema.ActFog: Field(g, "COLOR or off", a.value, v => a.value = v); Field(g, "DENSITY", F(a.amount), v => a.amount = Num(v, 0.03f)); break;
                case LogicSchema.ActMusic:
                    Prop(g, "speaker", "SOUND", a.value, () => Pick("Which sound?", SoundChoices(), s2 => s2, s2 => { a.value = s2; Commit(); }, s2 => VisualKit.Glyph("speaker")));
                    Tile(g, "import", "IMPORT WAV", "b", () => ImportForAction(a, false), null, 13);
                    Field(g, "VOLUME (0-1)", F(a.amount), v => a.amount = Mathf.Clamp01(Num(v, 1f))); break;
                case LogicSchema.ActStopMusic:
                case LogicSchema.ActEndGame: break;
                case LogicSchema.ActTween:
                    Who2(g, a);
                    Prop(g, "gear", "EFFECT", a.key, () => Pick("Which effect?", LogicSchema.Tweens, s2 => s2, k => { a.key = k; Commit(); }));
                    Field(g, "AMOUNT", a.value, v => a.value = v); Field(g, "SECONDS (0=stays)", F(a.amount), v => a.amount = Num(v, 2f));
                    Field(g, "EASE / PERIOD", F(a.x), v => a.x = Num(v, 0.25f)); Field(g, "LOOP (1=yes)", F(a.y), v => a.y = Num(v, 0f)); break;
                case LogicSchema.ActPush:
                    Who2(g, a);
                    Field(g, "AWAY FROM (empty=forward)", a.atEntity, v => a.atEntity = v);
                    Field(g, "DISTANCE", F(a.amount), v => a.amount = Num(v, 15f)); Field(g, "SECONDS", a.value, v => a.value = v); break;
                case LogicSchema.ActFreeze: Who2(g, a); Field(g, "SECONDS", F(a.amount), v => a.amount = Num(v, 3f)); break;
                case LogicSchema.ActShoot:
                    Who2(g, a);
                    Tile(g, "import", string.IsNullOrEmpty(a.value) ? "IMPORT PNG" : Shorten(a.value, 14), "b", () => ImportForAction(a, true), null, 13);
                    Field(g, "SPEED", F(a.amount), v => a.amount = Num(v, 30f)); Field(g, "TAG", a.key, v => a.key = v);
                    FrameTiles(g, a); Field(g, "BOUNCES", F(a.x), v => a.x = Num(v, 0f)); Field(g, "FRAMES PER SECOND", F(a.y), v => a.y = Num(v, 12f)); break;
                case LogicSchema.ActJump: Who2(g, a); Field(g, "HEIGHT", F(a.amount), v => a.amount = Num(v, 3f)); Field(g, "SECONDS", a.value, v => a.value = v); break;
                case LogicSchema.ActDrive:
                    Who2(g, a); Field(g, "CHASES", a.atEntity, v => a.atEntity = v);
                    Field(g, "TOP SPEED (0=stop)", F(a.amount), v => a.amount = Num(v, 30f)); Field(g, "ACCELERATION", F(a.x), v => a.x = Num(v, 40f));
                    Field(g, "TURN SPEED", F(a.y), v => a.y = Num(v, 120f)); Field(g, "SECONDS (0=stays)", F(a.z), v => a.z = Num(v, 0f));
                    Prop(g, "speaker", "ENGINE SOUND", a.value, () => Pick("Which sound?", SoundChoices(), s2 => s2, s2 => { a.value = s2; Commit(); }, s2 => VisualKit.Glyph("speaker")));
                    Tile(g, "import", "IMPORT WAV", "b", () => ImportForAction(a, false), null, 13); break;
                case LogicSchema.ActBar:
                    Field(g, "ID", a.key, v => a.key = v); Field(g, "VARIABLE", a.value, v => a.value = v); Field(g, "MAXIMUM", F(a.amount), v => a.amount = Num(v, 100f));
                    Field(g, "X (0-1)", F(a.x), v => a.x = Num(v, 0.5f)); Field(g, "Y (0-1)", F(a.y), v => a.y = Num(v, 0.95f)); Field(g, "COLOR", a.color, v => a.color = v); break;
                case LogicSchema.ActButton:
                    Field(g, "LABEL", a.key, v => a.key = v); Field(g, "KEY", a.value, v => a.value = v);
                    Field(g, "X (0-1)", F(a.x), v => a.x = Num(v, 0.9f)); Field(g, "Y (0-1)", F(a.y), v => a.y = Num(v, 0.45f)); break;
                case LogicSchema.ActGiveModItem:
                case LogicSchema.ActPickup:
                    Field(g, "ITEM NAME", a.key, v => a.key = v);
                    Tile(g, "import", string.IsNullOrEmpty(a.value) ? "IMPORT ICON" : Shorten(a.value, 14), "b", () => ImportForAction(a, true), null, 13);
                    Field(g, "USED UP (1=yes)", F(a.amount), v => a.amount = Num(v, 1f));
                    if (a.type == LogicSchema.ActPickup) WhereTiles(g, r, a, index, false); break;
                case LogicSchema.ActCutscene:
                    FrameTiles(g, a); Field(g, "SECONDS PER FRAME", F(a.amount), v => a.amount = Num(v, 1f)); Field(g, "PAUSE GAME (1=yes)", F(a.x), v => a.x = Num(v, 1f));
                    Tile(g, "import", string.IsNullOrEmpty(a.key) ? "IMPORT WAV" : Shorten(a.key, 14), "b", () => ImportForAction(a, false, 1), null, 13); break;
                case LogicSchema.ActScreen:
                    Prop(g, "gear", "EFFECT", a.key, () => Pick("Which effect?", ModCameraFx.Effects, s2 => s2, k => { a.key = k; Commit(); }));
                    Field(g, "STRENGTH (0=off)", F(a.amount), v => a.amount = Num(v, 1f)); Field(g, "SECONDS (0=stays)", a.value, v => a.value = v);
                    Field(g, "TINT COLOR", a.color, v => a.color = v); break;
                case LogicSchema.ActCatch: Field(g, "CATCH (on/off)", a.value, v => a.value = v); break;
                case LogicSchema.ActLog: Prop(g, "info", "MESSAGE", a.value, () => Ask("Message:", a.value ?? "", v => { a.value = v; Commit(); })); break;
            }
            Tile(g, "trash", "REMOVE", "n", () => { r.actions = acts.Where(x => x != a).ToArray(); selAct = -1; Commit(); });
        }

        private void Who2(Transform g, LogicAction a) =>
            Prop(g, "head", "WHO", a.entity, () => Pick("Which one?", EntityChoices(true), Who, id => { a.entity = id; Commit(); }, EntityThumb), EntityThumb(a.entity));

        private void FrameTiles(Transform g, LogicAction a)
        {
            Tile(g, "import", "ADD FRAME (" + (a.files?.Length ?? 0) + ")", "b", () => ImportForAction(a, true, 2), null, 13);
            Tile(g, "undo", "CLEAR FRAMES", "n", () => { a.files = new string[0]; Commit(); }, null, 13);
        }

        private void WhereTiles(Transform g, LogicRule r, LogicAction a, int index, bool allowEverywhere)
        {
            string mode = !string.IsNullOrEmpty(a.atEntity) ? "at someone" : a.hasPosition ? "at a spot" : allowEverywhere ? "everywhere" : "same place";
            Prop(g, "arrow_r", "WHERE", mode, () =>
            {
                if (!string.IsNullOrEmpty(a.atEntity)) { a.atEntity = ""; a.hasPosition = true; }
                else if (a.hasPosition) { a.hasPosition = false; }
                else { a.atEntity = "Baldi"; }
                Commit();
            });
            if (!string.IsNullOrEmpty(a.atEntity))
                Prop(g, "head", "AT WHO", a.atEntity, () => Pick("At which one?", EntityChoices(true), Who, id => { a.atEntity = id; Commit(); }, EntityThumb), EntityThumb(a.atEntity));
            Tile(g, "map", "PICK ON THE MAP", "b", () => MapEditorSession.Begin(m.id, r.id, index), null, 13);
            if (a.hasPosition) Prop(g, "pencil", "SPOT", F(a.x) + ", " + F(a.y) + ", " + F(a.z), () =>
                Ask("Position x, y, z:", F(a.x) + ", " + F(a.y) + ", " + F(a.z), v =>
                {
                    var p = v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    float x, y, z;
                    if (p.Length == 3 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
                    { a.x = x; a.y = y; a.z = z; Commit(); }
                    else Say("Type three numbers, like: 10, 0, -25");
                }));
        }

        // ============================================================ mod check as a traffic light instead of a text report
        private void VisCheck(Transform l)
        {
            var mod = ModStore.List().Find(x => x.Manifest.id == modId); if (mod == null) return;
            var issues = ModCheck.Run(mod, ModStore.List());
            int errors = issues.Count(i => i.Level == IssueLevel.Error), warns = issues.Count(i => i.Level == IssueLevel.Warning);
            Heading(l, "Is it ready?");
            var g = VisualKit.Grid(l, 150f, 140f);
            VisualKit.Tile(g, skin.font, VisualKit.Glyph(errors == 0 ? "check" : "info"), errors == 0 ? (warns == 0 ? "ALL GOOD" : warns + " TIPS") : errors + " PROBLEMS", errors == 0 && warns == 0 ? "s" : "n", null, null, 16);
            var unused = ModStore.UnusedFiles(m);
            if (unused.Count > 0) Tile(g, "trash", "CLEAN UNUSED FILES (" + unused.Count + ")", "n", () => { var n = ModStore.CleanUnused(m); Say("Deleted " + n + " file(s)."); Rebuild(); }, null, 12);
            foreach (var i in issues.Where(x => x.Level != IssueLevel.Info).Take(6)) Line(l, i.Tag + i.Text, null);
        }
    }
}
