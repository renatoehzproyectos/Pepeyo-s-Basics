using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Pepeyo.Modding
{
    /// <summary>Checks the data of a mod (not the zip container). Returns null when valid.</summary>
    public static class ModValidator
    {
        public static readonly Regex IdRegex = new Regex("^[a-z0-9_-]{3,40}$");
        public static readonly Regex EntityIdRegex = new Regex("^[A-Za-z][A-Za-z0-9_]{1,39}$");
        public const int MaxEntities = 64, MaxRules = 128, MaxConditions = 8, MaxActions = 32, MaxSpritesPerEntity = 256, MaxPatches = 512;

        public static string Check(ModManifest m, Func<string, bool> fileExists)
        {
            if (m == null || !IdRegex.IsMatch(m.id ?? "")) return "'id' must be 3-40 chars of a-z 0-9 _ -";
            var ents = m.entities ?? new EntityDef[0];
            var rules = m.logic ?? new LogicRule[0];
            if (ents.Length > MaxEntities) return "Too many entities (max " + MaxEntities + ").";
            if (rules.Length > MaxRules) return "Too many rules (max " + MaxRules + ").";

            var defIds = new HashSet<string>();
            foreach (var e in ents)
            {
                if (e == null || !EntityIdRegex.IsMatch(e.id ?? "")) return "Entity id must start with a letter (letters, digits, _).";
                if (!defIds.Add(e.id)) return "Duplicate entity id: " + e.id;
                if (Array.IndexOf(LogicSchema.BaseEntities, e.baseEntity) < 0 && !IsOwn(e.baseEntity, ents)) return "Entity " + e.id + ": unknown base '" + e.baseEntity + "'.";
                if (Array.IndexOf(LogicSchema.BaseEntities, e.id) >= 0) return "Entity id '" + e.id + "' is reserved by the game.";
                var sp = e.spriteOverrides ?? new SpriteOverride[0];
                if (sp.Length > MaxSpritesPerEntity) return "Entity " + e.id + ": too many sprites.";
                foreach (var s in sp)
                    if (string.IsNullOrEmpty(s.target) || string.IsNullOrEmpty(s.file) || !fileExists(s.file)) return "Entity " + e.id + ": missing sprite file " + s?.file;
            }
            var patches = m.mapPatches ?? new MapPatch[0];
            if (patches.Length > MaxPatches) return "Too many map changes (max " + MaxPatches + ").";
            foreach (var mp in patches)
                if (mp == null || string.IsNullOrEmpty(mp.path) || mp.path.Length > 400 || mp.scene != "School") return "A map change has an invalid path or scene.";
            var ruleIds = new HashSet<string>();
            foreach (var r in rules)
            {
                if (r == null || string.IsNullOrEmpty(r.id) || !ruleIds.Add(r.id)) return "Rules need unique ids.";
                if (Array.IndexOf(LogicSchema.Events, r.on) < 0) return "Rule " + r.id + ": unknown event '" + r.on + "'.";
                var cs = r.conditions ?? new LogicCondition[0]; var acts = r.actions ?? new LogicAction[0];
                if (cs.Length > MaxConditions) return "Rule " + r.id + ": too many conditions.";
                if (acts.Length > MaxActions) return "Rule " + r.id + ": too many actions.";
                foreach (var c in cs)
                {
                    if (Array.IndexOf(LogicSchema.Conditions, c.type) < 0) return "Rule " + r.id + ": unknown condition '" + c.type + "'.";
                    if (c.type == LogicSchema.CondProperty && Array.IndexOf(LogicSchema.Ops, c.op) < 0) return "Rule " + r.id + ": bad operator.";
                }
                foreach (var a in acts)
                {
                    if (Array.IndexOf(LogicSchema.Actions, a.type) < 0) return "Rule " + r.id + ": unknown action '" + a.type + "'.";
                    if (a.type == LogicSchema.ActSpawn && !defIds.Contains(a.entity ?? "")) return "Rule " + r.id + ": spawn_entity needs an entity defined in this mod.";
                    if (a.type == LogicSchema.ActSetProperty && string.IsNullOrEmpty(a.key)) return "Rule " + r.id + ": set_property needs a key.";
                }
            }
            return null;
        }

        private static bool IsOwn(string id, EntityDef[] ents) { foreach (var e in ents) if (e.id == id) return true; return false; }
    }
}
