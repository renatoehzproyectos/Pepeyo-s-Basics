using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pepeyo.Modding
{
    public enum IssueLevel { Error, Warning, Info }
    public struct ModIssue
    {
        public IssueLevel Level; public string Text;
        public string Tag => Level == IssueLevel.Error ? "[ERROR] " : Level == IssueLevel.Warning ? "[WARNING] " : "[INFO] ";
    }

    public struct ModStats { public int Sprites, Sounds, Characters, Properties, Rules, MapChanges, Dependencies; }

    /// <summary>
    /// The CHECK tab and the manager details: counts what a mod contains and looks for mistakes that the
    /// validator allows but that would do nothing in game (unknown sprite names, wrong sizes, conflicts, unused files).
    /// </summary>
    public static class ModCheck
    {
        public static ModStats Count(ModManifest m)
        {
            int sprites = (m.spriteOverrides?.Length ?? 0), sounds = (m.soundOverrides?.Length ?? 0);
            foreach (var e in m.entities ?? new EntityDef[0]) { sprites += e.spriteOverrides?.Length ?? 0; sounds += e.soundOverrides?.Length ?? 0; }
            return new ModStats
            {
                Sprites = sprites, Sounds = sounds, Characters = m.entities?.Length ?? 0,
                Properties = (m.propertyOverrides?.Length ?? 0) + (m.entities ?? new EntityDef[0]).Sum(e => e.propertyOverrides?.Length ?? 0),
                Rules = m.logic?.Length ?? 0, MapChanges = m.mapPatches?.Length ?? 0, Dependencies = m.dependencies?.Length ?? 0,
            };
        }

        public static string Summary(ModManifest m)
        {
            var s = Count(m);
            return s.Sprites + " sprites, " + s.Sounds + " sounds, " + s.Characters + " characters, " + s.Properties + " property changes, " + s.Rules + " rules, " + s.MapChanges + " map changes";
        }

        private static void Add(List<ModIssue> list, IssueLevel l, string t) { list.Add(new ModIssue { Level = l, Text = t }); }

        private static void CheckSprites(List<ModIssue> list, ModManifest m, SpriteOverride[] sprites, string who, bool catalog)
        {
            foreach (var s in sprites ?? new SpriteOverride[0])
            {
                if (catalog && !AssetCatalog.HasSprite(s.target)) { Add(list, IssueLevel.Warning, who + "sprite '" + s.target + "' does not exist in the game (typo?)."); continue; }
                var bytes = ModStore.ReadFile(m.id, s.file); var size = bytes != null ? ModStore.PngSize(bytes) : null;
                if (bytes != null && size == null) { Add(list, IssueLevel.Error, who + s.file + ": " + ModStore.CheckPng(bytes)); continue; }
                if (catalog && size != null)
                {
                    var game = AssetCatalog.Data.sprites[AssetCatalog.IndexOfSprite(s.target)];
                    float a = (float)size.Value.x / size.Value.y, b = (float)game.w / game.h;
                    if (Math.Abs(a - b) / b > 0.02f) Add(list, IssueLevel.Warning, who + s.target + ": image is " + size.Value.x + "x" + size.Value.y + ", the game uses " + game.w + "x" + game.h + " (different proportions, it will look stretched).");
                }
            }
        }

        private static void CheckSounds(List<ModIssue> list, ModManifest m, SoundOverride[] sounds, string who, bool catalog)
        {
            foreach (var s in sounds ?? new SoundOverride[0])
            {
                if (catalog && !AssetCatalog.HasSound(s.target)) Add(list, IssueLevel.Warning, who + "sound '" + s.target + "' does not exist in the game (typo?).");
                var bytes = ModStore.ReadFile(m.id, s.file);
                var e = bytes != null ? WavTools.Check(bytes) : null;
                if (e != null) Add(list, IssueLevel.Error, who + s.file + ": " + e);
            }
        }

        private static void CheckProp(List<ModIssue> list, Dictionary<string, string> own, bool catalog, string entity, string key, string value, string where)
        {
            string b;
            var kindOf = own.TryGetValue(entity, out b) ? b : entity;
            if (catalog && !own.ContainsKey(entity) && Array.IndexOf(LogicSchema.TargetIds(true, true), entity) < 0) { Add(list, IssueLevel.Warning, where + "'" + entity + "' is not a character or object of the game."); return; }
            var meta = LogicSchema.Meta(kindOf, key);
            if (meta == null) { Add(list, IssueLevel.Warning, where + entity + " has no property '" + key + "'."); return; }
            var mt = meta.Value;
            if (mt.Type == "float" || mt.Type == "int")
            {
                float f;
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) Add(list, IssueLevel.Warning, where + entity + "." + key + " needs a number, not '" + value + "'.");
                else if (f < mt.Min || f > mt.Max) Add(list, IssueLevel.Info, where + entity + "." + key + " = " + value + " is outside " + AssetCatalog.Format(mt.Min) + " to " + AssetCatalog.Format(mt.Max) + "; the game will clamp it.");
            }
        }

        public static List<ModIssue> Run(InstalledMod mod, List<InstalledMod> all)
        {
            var list = new List<ModIssue>(); var m = mod.Manifest;
            bool catalog = AssetCatalog.Loaded;

            foreach (var d in ModStore.MissingDependencies(mod, all)) Add(list, IssueLevel.Error, "Needs mod '" + d + "' which is not installed.");
            var err = ModValidator.Check(m, f => ModStore.ReadFile(m.id, f) != null);
            if (err != null) Add(list, IssueLevel.Error, err);

            CheckSprites(list, m, m.spriteOverrides, "", catalog);
            foreach (var e in m.entities ?? new EntityDef[0]) CheckSprites(list, m, e.spriteOverrides, e.id + ": ", catalog);
            CheckSounds(list, m, m.soundOverrides, "", catalog);
            foreach (var e in m.entities ?? new EntityDef[0]) CheckSounds(list, m, e.soundOverrides, e.id + ": ", catalog);

            var own = new Dictionary<string, string>();
            foreach (var e in m.entities ?? new EntityDef[0]) own[e.id] = e.baseEntity;
            foreach (var p in m.propertyOverrides ?? new PropertyOverride[0]) CheckProp(list, own, catalog, p.entity, p.key, p.value, "");
            foreach (var e in m.entities ?? new EntityDef[0]) foreach (var p in e.propertyOverrides ?? new PropertyOverride[0]) CheckProp(list, own, catalog, e.id, p.key, p.value, e.id + ": ");

            foreach (var r in m.logic ?? new LogicRule[0])
            {
                var name = string.IsNullOrEmpty(r.name) ? r.id : r.name;
                if (!r.enabled) Add(list, IssueLevel.Info, "Rule '" + name + "' is switched off.");
                if ((r.actions?.Length ?? 0) == 0) Add(list, IssueLevel.Warning, "Rule '" + name + "' has no actions.");
                foreach (var a in r.actions ?? new LogicAction[0])
                {
                    if (!string.IsNullOrEmpty(a.entity) && a.entity != "$event" && !own.ContainsKey(a.entity) && catalog && Array.IndexOf(LogicSchema.TargetIds(true, true), a.entity) < 0)
                        Add(list, IssueLevel.Warning, "Rule '" + name + "': entity '" + a.entity + "' does not exist.");
                    if (a.type == LogicSchema.ActSound && !string.IsNullOrEmpty(a.value) && !a.value.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && catalog && !AssetCatalog.HasSound(a.value))
                        Add(list, IssueLevel.Warning, "Rule '" + name + "': game sound '" + a.value + "' does not exist.");
                }
            }

            foreach (var other in all.Where(x => x.Manifest.id != m.id && x.Enabled))
            {
                var mine = new HashSet<string>((m.spriteOverrides ?? new SpriteOverride[0]).Select(s => s.target));
                var clash = (other.Manifest.spriteOverrides ?? new SpriteOverride[0]).Select(s => s.target).Where(t => mine.Contains(t)).ToList();
                if (clash.Count > 0) Add(list, IssueLevel.Info, "Also replaced by '" + other.Manifest.name + "': " + string.Join(", ", clash.Take(3).ToArray()) + (clash.Count > 3 ? ", ..." : "") + ". The mod lower in the load order wins.");
                var mineS = new HashSet<string>((m.soundOverrides ?? new SoundOverride[0]).Select(s => s.target));
                var clashS = (other.Manifest.soundOverrides ?? new SoundOverride[0]).Select(s => s.target).Where(t => mineS.Contains(t)).ToList();
                if (clashS.Count > 0) Add(list, IssueLevel.Info, "Sounds also replaced by '" + other.Manifest.name + "': " + string.Join(", ", clashS.Take(3).ToArray()) + ".");
            }
            var unused = ModStore.UnusedFiles(m);
            if (unused.Count > 0) Add(list, IssueLevel.Info, unused.Count + " file(s) are not used by anything (CLEAN UNUSED FILES removes them).");

            if (!list.Any(i => i.Level != IssueLevel.Info)) list.Insert(0, new ModIssue { Level = IssueLevel.Info, Text = "No problems found." });
            list.Sort((a, b) => a.Level.CompareTo(b.Level));
            return list;
        }
    }
}
