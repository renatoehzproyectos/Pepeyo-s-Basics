using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Pepeyo.Modding
{
    /// <summary>Checks the data of a mod (not the zip container). Returns null when valid.</summary>
    public static class ModValidator
    {
        public static readonly Regex IdRegex = new Regex("^[a-z0-9_-]{3,40}$");
        public static readonly Regex EntityIdRegex = new Regex("^[A-Za-z][A-Za-z0-9_]{1,39}$");
        public const int MaxEntities = 64, MaxRules = 128, MaxConditions = 8, MaxActions = 32, MaxSpritesPerEntity = 256, MaxPatches = 512, MaxLevels = 8,
            MaxGlobalSprites = 1024, MaxGlobalSounds = 512, MaxProperties = 1024, MaxText = 300;

        public static string Check(ModManifest m, Func<string, bool> fileExists)
        {
            if (m == null || !IdRegex.IsMatch(m.id ?? "")) return "'id' must be 3-40 chars of a-z 0-9 _ -";
            var ents = m.entities ?? new EntityDef[0];
            var rules = m.logic ?? new LogicRule[0];
            if (ents.Length > MaxEntities) return "Too many entities (max " + MaxEntities + ").";
            if (rules.Length > MaxRules) return "Too many rules (max " + MaxRules + ").";
            if (Long(m.name, 80) || Long(m.author, 80) || Long(m.version, 20) || Long(m.description, 2000)) return "Name, author, version or description is too long.";

            var err = Files(m.spriteOverrides, MaxGlobalSprites, ".png", "sprite", fileExists, s => s?.target, s => s?.file);
            if (err != null) return err;
            err = Files(m.soundOverrides, MaxGlobalSounds, ".wav", "sound", fileExists, s => s?.target, s => s?.file);
            if (err != null) return err;

            var props = m.propertyOverrides ?? new PropertyOverride[0];
            if (props.Length > MaxProperties) return "Too many property changes (max " + MaxProperties + ").";
            foreach (var p in props)
                if (p == null || !EntityIdRegex.IsMatch(p.entity ?? "") || string.IsNullOrEmpty(p.key) || p.key.Length > 80 || Long(p.value, 200)) return "A property change has an invalid entity, key or value.";

            var defIds = new HashSet<string>();
            foreach (var e in ents)
            {
                if (e == null || !EntityIdRegex.IsMatch(e.id ?? "")) return "Entity id must start with a letter (letters, digits, _).";
                if (!defIds.Add(e.id)) return "Duplicate entity id: " + e.id;
                if (Array.IndexOf(LogicSchema.BaseEntities, e.baseEntity) < 0 && !IsOwn(e.baseEntity, ents)) return "Entity " + e.id + ": unknown base '" + e.baseEntity + "'.";
                if (Array.IndexOf(LogicSchema.BaseEntities, e.id) >= 0 || e.id == LogicSchema.PlayerId) return "Entity id '" + e.id + "' is reserved by the game.";
                err = Files(e.spriteOverrides, MaxSpritesPerEntity, ".png", "sprite of " + e.id, fileExists, s => s?.target, s => s?.file);
                if (err != null) return err;
                err = Files(e.soundOverrides, MaxSpritesPerEntity, ".wav", "sound of " + e.id, fileExists, s => s?.target, s => s?.file);
                if (err != null) return err;
                foreach (var p in e.propertyOverrides ?? new PropertyOverride[0])
                    if (p == null || string.IsNullOrEmpty(p.key) || p.key.Length > 80 || Long(p.value, 200)) return "Entity " + e.id + ": invalid property change.";
            }
            var tw = m.tweaks ?? new TweakOverride[0];
            if (tw.Length > TweakEngine.MaxTweaks) return "Too many game changes (max " + TweakEngine.MaxTweaks + ").";
            foreach (var t in tw) { var te = TweakEngine.Validate(t); if (te != null) return te; }
            var lvls = m.levels ?? new LevelData[0];
            if (lvls.Length > MaxLevels) return "Too many levels (max " + MaxLevels + ").";
            foreach (var lv in lvls) { var le = LevelOps.Validate(lv); if (le != null) return "Level \"" + (lv?.title ?? "?") + "\": " + le; }
            var patches = m.mapPatches ?? new MapPatch[0];
            if (patches.Length > MaxPatches) return "Too many map changes (max " + MaxPatches + ").";
            foreach (var mp in patches)
                if (mp == null || string.IsNullOrEmpty(mp.path) || mp.path.Length > 400 || mp.scene != "School") return "A map change has an invalid path or scene.";

            var ruleIds = new HashSet<string>();
            foreach (var r in rules)
            {
                if (r == null || string.IsNullOrEmpty(r.id) || !ruleIds.Add(r.id)) return "Rules need unique ids.";
                if (Array.IndexOf(LogicSchema.Events, r.on) < 0) return "Rule " + r.id + ": unknown event '" + r.on + "'.";
                if (Long(r.param, 60) || float.IsNaN(r.cooldown) || r.cooldown < 0f || r.cooldown > 600f) return "Rule " + r.id + ": bad setting or cooldown.";
                var cs = r.conditions ?? new LogicCondition[0]; var acts = r.actions ?? new LogicAction[0];
                if (cs.Length > MaxConditions) return "Rule " + r.id + ": too many conditions.";
                if (acts.Length > MaxActions) return "Rule " + r.id + ": too many actions.";
                foreach (var c in cs)
                {
                    if (c == null || Array.IndexOf(LogicSchema.Conditions, c.type) < 0) return "Rule " + r.id + ": unknown condition '" + c?.type + "'.";
                    if (Long(c.value, 200) || Long(c.key, 80) || Long(c.entity, 60)) return "Rule " + r.id + ": a condition has text that is too long.";
                    if ((c.type == LogicSchema.CondProperty || c.type == LogicSchema.CondVariable) && Array.IndexOf(LogicSchema.Ops, c.op) < 0) return "Rule " + r.id + ": bad operator.";
                    if (c.type == LogicSchema.CondItem && !ItemOk(c.value)) return "Rule " + r.id + ": item must be 1-" + (LogicSchema.Items.Length - 1) + ".";
                }
                foreach (var a in acts)
                {
                    if (a == null || Array.IndexOf(LogicSchema.Actions, a.type) < 0) return "Rule " + r.id + ": unknown action '" + a?.type + "'.";
                    if (Long(a.value, MaxText) || Long(a.key, 80) || Long(a.entity, 60) || Long(a.atEntity, 60)) return "Rule " + r.id + ": an action has text that is too long.";
                    if (float.IsNaN(a.amount) || float.IsInfinity(a.amount) || a.amount < 0f || a.amount > 600f) return "Rule " + r.id + ": amount must be 0-600.";
                    if (Long(a.color, 20)) return "Rule " + r.id + ": bad color.";
                    var frames = a.files ?? new string[0];
                    if (frames.Length > 200) return "Rule " + r.id + ": too many frames (max 200).";
                    foreach (var f in frames) if (!SafePath(f, ".png") || !fileExists(f)) return "Rule " + r.id + ": frame missing: " + f;
                    switch (a.type)
                    {
                        case LogicSchema.ActGiveModItem:
                        case LogicSchema.ActPickup:
                            if (string.IsNullOrWhiteSpace(a.key)) return "Rule " + r.id + ": the item needs a name.";
                            if (!string.IsNullOrEmpty(a.value) && (!SafePath(a.value, ".png") || !fileExists(a.value))) return "Rule " + r.id + ": item icon missing.";
                            break;
                        case LogicSchema.ActSetVar:
                        case LogicSchema.ActAddVar:
                        case LogicSchema.ActText:
                        case LogicSchema.ActHide: if (string.IsNullOrEmpty(a.key)) return "Rule " + r.id + ": " + a.type + " needs a name."; break;
                        case LogicSchema.ActImage:
                        case LogicSchema.ActShoot:
                            if (!string.IsNullOrEmpty(a.value) && (!SafePath(a.value, ".png") || !fileExists(a.value))) return "Rule " + r.id + ": " + a.type + " needs a PNG from this mod.";
                            break;
                        case LogicSchema.ActMusic:
                            if (a.value.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && (!SafePath(a.value, ".wav") || !fileExists(a.value))) return "Rule " + r.id + ": sound file missing: " + a.value;
                            break;
                        case LogicSchema.ActSpawn: if (!defIds.Contains(a.entity ?? "")) return "Rule " + r.id + ": spawn_entity needs an entity defined in this mod."; break;
                        case LogicSchema.ActSetProperty: if (string.IsNullOrEmpty(a.key)) return "Rule " + r.id + ": set_property needs a key."; break;
                        case LogicSchema.ActMessage: if (string.IsNullOrWhiteSpace(a.value)) return "Rule " + r.id + ": show_message needs a text."; break;
                        case LogicSchema.ActItem: if (!ItemOk(a.value)) return "Rule " + r.id + ": give_item needs an item 1-" + (LogicSchema.Items.Length - 1) + "."; break;
                        case LogicSchema.ActLock:
                        case LogicSchema.ActUnlock: if (string.IsNullOrEmpty(a.entity)) return "Rule " + r.id + ": " + a.type + " needs a door."; break;
                        case LogicSchema.ActSound:
                            if (string.IsNullOrWhiteSpace(a.value)) return "Rule " + r.id + ": play_sound needs a sound.";
                            if (a.value.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && (!SafePath(a.value, ".wav") || !fileExists(a.value))) return "Rule " + r.id + ": sound file missing: " + a.value;
                            if (a.amount > 1f) return "Rule " + r.id + ": sound volume must be 0-1.";
                            break;
                    }
                }
            }
            return null;
        }

        /// <summary>Relative path inside the mod: no "..", no absolute paths, right extension.</summary>
        public static bool SafePath(string f, string ext) =>
            !string.IsNullOrEmpty(f) && f.Length <= 200 && !f.Contains("..") && !f.StartsWith("/") && !f.Contains("\\") && !f.Contains(":") &&
            f.EndsWith(ext, StringComparison.OrdinalIgnoreCase);

        private static string Files<T>(T[] list, int max, string ext, string what, Func<string, bool> fileExists, Func<T, string> target, Func<T, string> file)
        {
            if (list == null) return null;
            if (list.Length > max) return "Too many " + what + " replacements (max " + max + ").";
            foreach (var x in list)
            {
                var t = target(x); var f = file(x);
                if (string.IsNullOrEmpty(t) || t.Length > 120) return "A " + what + " replacement has no target name.";
                if (!SafePath(f, ext)) return "Invalid " + what + " file path: " + f;
                if (!fileExists(f)) return "Missing " + what + " file: " + f;
            }
            return null;
        }

        private static bool ItemOk(string v) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i >= 1 && i < LogicSchema.Items.Length;
        private static bool Long(string s, int max) => s != null && s.Length > max;
        private static bool IsOwn(string id, EntityDef[] ents) { foreach (var e in ents) if (e.id == id) return true; return false; }
    }
}
