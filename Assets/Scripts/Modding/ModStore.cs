using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Pepeyo.Modding
{
    public struct ModResult
    {
        public bool Ok; public string Message; public string ModId;
        public static ModResult Fail(string m) => new ModResult { Ok = false, Message = m };
        public static ModResult Success(string id, string m) => new ModResult { Ok = true, ModId = id, Message = m };
    }

    /// <summary>
    /// Installs, validates, lists, enables and exports mods.
    /// Mods live in persistentDataPath/mods/{id}/ (IndexedDB-backed on WebGL; Safari may evict it,
    /// so the manager offers Export to .zip). Enabled ids are kept in PlayerPrefs.
    /// </summary>
    public static class ModStore
    {
        // ---- security limits (every zip is untrusted) ----
        public const int MaxZipBytes = 24 * 1024 * 1024;
        public const int MaxEntries = 400;
        public const long MaxTotalBytes = 64L * 1024 * 1024;
        public const int MaxFileBytes = 6 * 1024 * 1024;
        public const int MaxTextureSide = 1024;
        private static readonly string[] AllowedExt = { ".json", ".png", ".wav" };
        private static readonly Regex IdRegex = new Regex("^[a-z0-9_-]{3,40}$");
        private const string EnabledKey = "Pepeyo.Mods.Enabled";
        private const string OrderKey = "Pepeyo.Mods.Order";

        public static event Action Changed;

        public static string Root
        {
            get { var p = Path.Combine(Application.persistentDataPath, "mods"); Directory.CreateDirectory(p); return p; }
        }

        // ------------------------------------------------------------ listing
        public static List<InstalledMod> List()
        {
            var result = new List<InstalledMod>();
            var enabled = EnabledSet();
            var deleted = DeletedSet();
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var m = ReadManifest(dir);
                if (m == null || deleted.Contains(m.id)) continue;
                result.Add(new InstalledMod { Manifest = m, Folder = dir, Enabled = enabled.Contains(m.id) });
            }
            var order = OrderList();
            result.Sort((a, b) =>
            {
                int ia = order.IndexOf(a.Manifest.id), ib = order.IndexOf(b.Manifest.id);
                if (ia >= 0 && ib >= 0) return ia.CompareTo(ib);
                if (ia >= 0) return -1; if (ib >= 0) return 1;
                return string.Compare(a.Manifest.name, b.Manifest.name, StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        // ------------------------------------------------------------ load order (later mods win when two change the same thing)
        private static List<string> OrderList() => new List<string>(PlayerPrefs.GetString(OrderKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Moves a mod up (-1) or down (+1) in the load order. Returns the new position (0-based).</summary>
        public static int Move(string id, int delta)
        {
            var all = List().Select(m => m.Manifest.id).ToList();
            int i = all.IndexOf(id); if (i < 0) return -1;
            int j = Mathf.Clamp(i + delta, 0, all.Count - 1);
            all.RemoveAt(i); all.Insert(j, id);
            PlayerPrefs.SetString(OrderKey, string.Join(",", all)); PlayerPrefs.Save();
            Changed?.Invoke();
            return j;
        }

        public static ModManifest ReadManifest(string dir)
        {
            try
            {
                var path = Path.Combine(dir, "mod.json");
                if (!File.Exists(path)) return null;
                var m = JsonUtility.FromJson<ModManifest>(File.ReadAllText(path));
                return m != null && IdRegex.IsMatch(m.id ?? "") ? m : null;
            }
            catch (Exception e) { Debug.LogWarning("[Mods] bad manifest in " + dir + ": " + e.Message); return null; }
        }

        // ------------------------------------------------------------ enable
        private static HashSet<string> EnabledSet()
        {
            var s = PlayerPrefs.GetString(EnabledKey, "");
            return new HashSet<string>(s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        }

        public static void SetEnabled(string id, bool on)
        {
            var set = EnabledSet();
            if (on) set.Add(id); else set.Remove(id);
            PlayerPrefs.SetString(EnabledKey, string.Join(",", set));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Returns the dependencies of <paramref name="mod"/> that are not installed.</summary>
        public static List<string> MissingDependencies(InstalledMod mod, List<InstalledMod> all)
        {
            var missing = new List<string>();
            foreach (var d in mod.Manifest.dependencies ?? new string[0])
                if (!all.Exists(x => x.Manifest.id == d)) missing.Add(d);
            return missing;
        }

        // ------------------------------------------------------------ install
        public static ModResult InstallFromZip(byte[] zipBytes)
        {
            if (zipBytes == null || zipBytes.Length == 0) return ModResult.Fail("Empty file.");
            var original = DetectOriginalBaldiMod(zipBytes);
            if (original != null) return ModResult.Fail(original);
            if (zipBytes.Length > MaxZipBytes) return ModResult.Fail("Zip too big (max " + MaxZipBytes / 1024 / 1024 + " MB).");
            try
            {
                using (var ms = new MemoryStream(zipBytes))
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
                {
                    var check = Validate(zip, out var manifest);
                    if (check != null) return ModResult.Fail(check);

                    var target = Path.Combine(Root, manifest.id);
                    var temp = target + ".tmp";
                    if (Directory.Exists(temp)) Directory.Delete(temp, true);
                    Directory.CreateDirectory(temp);
                    foreach (var e in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(e.Name)) continue;                 // directory entry
                        var dest = SafeCombine(temp, e.FullName);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        using (var src = e.Open()) using (var dst = File.Create(dest)) src.CopyTo(dst);
                    }
                    if (Directory.Exists(target)) Directory.Delete(target, true);
                    Directory.Move(temp, target);
                    SetDeleted(manifest.id, false);
                    WebFileSystem.Sync();
                    Changed?.Invoke();
                    return ModResult.Success(manifest.id, "Installed " + manifest.name + " " + manifest.version);
                }
            }
            catch (InvalidDataException) { return ModResult.Fail("Not a valid .zip."); }
            catch (Exception e) { Debug.LogException(e); return ModResult.Fail("Install failed: " + e.Message); }
        }

        /// <summary>Recognizes a compiled Unity game (a mod of the original Baldi's Basics). Null if it is not one.</summary>
        private static string DetectOriginalBaldiMod(byte[] bytes)
        {
            try
            {
                using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
                {
                    bool data = false, player = false;
                    foreach (var e in zip.Entries)
                    {
                        var n = e.FullName.Replace('\\', '/');
                        if (n == "mod.json") return null;
                        if (n.EndsWith("_Data/globalgamemanagers", StringComparison.OrdinalIgnoreCase)) data = true;
                        if (e.Name.Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase) ||
                            n.EndsWith("_Data/Managed/Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase)) player = true;
                    }
                    return data && player
                        ? "This is a mod for the original Baldi's Basics (a full PC game), not a Pepeyo's mod. It can't be imported yet."
                        : null;
                }
            }
            catch (InvalidDataException) { return null; }
        }

        /// <summary>Returns null if the zip is acceptable, otherwise a human-readable reason.</summary>
        private static string Validate(ZipArchive zip, out ModManifest manifest)
        {
            manifest = null;
            if (zip.Entries.Count > MaxEntries) return "Too many files (max " + MaxEntries + ").";
            long total = 0;
            ZipArchiveEntry manifestEntry = null;
            foreach (var e in zip.Entries)
            {
                var n = e.FullName;
                if (n.Contains("\\") || n.Contains("..") || n.StartsWith("/") || n.Contains(":") || n.Contains("\0"))
                    return "Unsafe path in zip: " + n;
                if (string.IsNullOrEmpty(e.Name)) continue;
                var ext = Path.GetExtension(e.Name).ToLowerInvariant();
                if (Array.IndexOf(AllowedExt, ext) < 0) return "File type not allowed: " + n + " (only .json, .png and .wav).";
                if (e.Length > MaxFileBytes) return "File too big: " + n;
                total += e.Length;
                if (total > MaxTotalBytes) return "Mod is too big when unpacked.";
                if (n == "mod.json") manifestEntry = e;
                if (ext == ".png")
                {
                    var side = PngSide(e);
                    if (side == null) return "Corrupt PNG: " + n;
                    if (side.Value.x > MaxTextureSide || side.Value.y > MaxTextureSide) return "Texture larger than " + MaxTextureSide + "px: " + n;
                }
                if (ext == ".wav")
                {
                    byte[] head;
                    using (var s = e.Open()) using (var ms = new MemoryStream()) { s.CopyTo(ms); head = ms.ToArray(); }
                    var wavErr = WavTools.Check(head);
                    if (wavErr != null) return n + ": " + wavErr;
                }
            }
            if (manifestEntry == null) return "mod.json not found at the root of the zip.";
            try
            {
                using (var r = new StreamReader(manifestEntry.Open())) manifest = JsonUtility.FromJson<ModManifest>(r.ReadToEnd());
            }
            catch { return "mod.json is not valid JSON."; }
            if (manifest == null || !IdRegex.IsMatch(manifest.id ?? "")) return "mod.json: 'id' must be 3-40 chars of a-z 0-9 _ -";
            if (string.IsNullOrWhiteSpace(manifest.name)) manifest.name = manifest.id;
            var zipRef = zip;
            var err = ModValidator.Check(manifest, f => zipRef.GetEntry(f) != null);
            if (err != null) return err;
            return null;
        }

        private static Vector2Int? PngSide(ZipArchiveEntry e)
        {
            using (var s = e.Open())
            {
                var h = new byte[24]; int read = 0;
                while (read < 24) { int r = s.Read(h, read, 24 - read); if (r <= 0) return null; read += r; }
                if (h[0] != 0x89 || h[1] != 0x50 || h[2] != 0x4E || h[3] != 0x47) return null;
                int w = (h[16] << 24) | (h[17] << 16) | (h[18] << 8) | h[19];
                int hh = (h[20] << 24) | (h[21] << 16) | (h[22] << 8) | h[23];
                return new Vector2Int(w, hh);
            }
        }

        private static string SafeCombine(string root, string relative)
        {
            var full = Path.GetFullPath(Path.Combine(root, relative));
            var rootFull = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(rootFull, StringComparison.Ordinal)) throw new InvalidDataException("Path escapes mod folder.");
            return full;
        }


        // ------------------------------------------------------------ authoring (Mod Creator)
        public static ModResult Create(string id, string name)
        {
            if (!IdRegex.IsMatch(id ?? "")) return ModResult.Fail("Id must be 3-40 chars of a-z 0-9 _ -");
            var dir = Path.Combine(Root, id);
            if (Directory.Exists(dir)) return ModResult.Fail("A mod with that id already exists.");
            Directory.CreateDirectory(dir); SetDeleted(id, false);
            var m = new ModManifest { id = id, name = string.IsNullOrWhiteSpace(name) ? id : name, author = "", description = "" };
            File.WriteAllText(Path.Combine(dir, "mod.json"), JsonUtility.ToJson(m, true));
            WebFileSystem.Sync(); Changed?.Invoke();
            return ModResult.Success(id, "Created " + m.name);
        }

        /// <summary>Validates and writes mod.json of an installed mod.</summary>
        public static ModResult Save(ModManifest m)
        {
            var dir = m != null && IdRegex.IsMatch(m.id ?? "") ? Path.Combine(Root, m.id) : null;
            if (dir == null || !Directory.Exists(dir)) return ModResult.Fail("Mod not found.");
            var err = ModValidator.Check(m, f => File.Exists(Path.Combine(dir, f)));
            if (err != null) return ModResult.Fail(err);
            File.WriteAllText(Path.Combine(dir, "mod.json"), JsonUtility.ToJson(m, true));
            WebFileSystem.Sync(); Changed?.Invoke();
            return ModResult.Success(m.id, "Saved.");
        }

        /// <summary>Copies the PNGs a source mod uses for <paramref name="baseEntity"/>'s sprites into this mod, returns the overrides.</summary>
        public static SpriteOverride[] CopySprites(string sourceModId, string targetModId)
        {
            var list = new List<SpriteOverride>();
            var srcDir = Path.Combine(Root, sourceModId); var dstDir = Path.Combine(Root, targetModId);
            var src = ReadManifest(srcDir);
            if (src == null || !Directory.Exists(dstDir)) return list.ToArray();
            foreach (var so in src.spriteOverrides ?? new SpriteOverride[0])
            {
                var from = Path.Combine(srcDir, so.file);
                if (!File.Exists(from)) continue;
                var rel = "sprites/" + Path.GetFileName(so.file);
                Directory.CreateDirectory(Path.Combine(dstDir, "sprites"));
                File.Copy(from, Path.Combine(dstDir, rel), true);
                list.Add(new SpriteOverride { target = so.target, file = rel });
            }
            return list.ToArray();
        }

        /// <summary>
        /// Creates a ready-to-edit mod from a catalog entity: a copy entity ("{id}Copy") whose sprite overrides are PNGs
        /// of the original sprites. Edit the PNGs (same names and sizes), re-import, done.
        /// </summary>
        public static ModResult CreateEntityTemplate(CatalogEntity ent)
        {
            if (ent == null || !ent.isEntity) return ModResult.Fail("Only characters can be duplicated.");
            if (!AssetCatalog.HasPreviews) return ModResult.Fail("The catalog has no previews. Run the export-catalog workflow (or Export Asset Catalog with previews in Unity) and build again.");
            var slug = new string(ent.id.ToLowerInvariant().Where(ch => char.IsLetterOrDigit(ch) && ch < 128).ToArray());
            if (slug.Length > 28) slug = slug.Substring(0, 28);
            if (slug.Length < 2) slug += "xx";
            var id = slug + "_template"; int n = 2;
            while (Directory.Exists(Path.Combine(Root, id))) id = slug + "_template_" + n++;
            var created = Create(id, ent.id + " template");
            if (!created.Ok) return created;
            var dir = Path.Combine(Root, id); Directory.CreateDirectory(Path.Combine(dir, "sprites"));
            var overrides = new List<SpriteOverride>(); var used = new HashSet<string>();
            foreach (var name in ent.sprites ?? new string[0])
            {
                var safe = Regex.Replace(name, "[^A-Za-z0-9_-]", "_");
                if (!used.Add(safe)) continue;
                var png = SpriteExport.ToPng(AssetCatalog.SpriteAt(AssetCatalog.IndexOfSprite(name)));
                if (png == null || png.Length > MaxFileBytes) continue;
                var rel = "sprites/" + safe + ".png";
                File.WriteAllBytes(Path.Combine(dir, rel), png);
                overrides.Add(new SpriteOverride { target = name, file = rel });
            }
            var soundOverrides = new List<SoundOverride>(); var usedSounds = new HashSet<string>();
            foreach (var name in ent.sounds ?? new string[0])
            {
                var safe = SafeName(name); if (!usedSounds.Add(safe)) continue;
                var wav = WavTools.FromClip(AssetCatalog.SoundAt(AssetCatalog.IndexOfSound(name)));
                if (wav == null || wav.Length > MaxFileBytes) continue;
                Directory.CreateDirectory(Path.Combine(dir, "sounds"));
                var srel = "sounds/" + safe + ".wav";
                File.WriteAllBytes(Path.Combine(dir, srel), wav);
                soundOverrides.Add(new SoundOverride { target = name, file = srel });
            }
            if (overrides.Count == 0 && soundOverrides.Count == 0) { Delete(id); return ModResult.Fail("This entity has no sprites or sounds in the catalog."); }
            var m = ReadManifest(dir);
            m.description = "Original sprites and sounds of " + ent.id + ". Edit the PNG/WAV files (keep names and sizes), then enable the mod.";
            m.entities = new[] { new EntityDef { id = ent.id + "Copy", baseEntity = ent.id, spriteOverrides = overrides.ToArray(), soundOverrides = soundOverrides.ToArray() } };
            var saved = Save(m);
            return saved.Ok ? ModResult.Success(id, "Created " + id + " with " + overrides.Count + " sprites and " + soundOverrides.Count + " sounds.") : saved;
        }

        // ------------------------------------------------------------ assets (import / copy from the game)
        public static string SafeName(string s)
        {
            var r = Regex.Replace(s ?? "", "[^A-Za-z0-9_-]", "_").Trim('_');
            if (r.Length == 0) r = "asset";
            return r.Length > 60 ? r.Substring(0, 60) : r;
        }

        /// <summary>Checks PNG bytes (signature, size limits). Returns null when fine.</summary>
        public static string CheckPng(byte[] b)
        {
            if (b == null || b.Length < 24) return "Not a PNG.";
            if (b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47) return "Not a PNG file.";
            int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            if (w < 1 || h < 1) return "Corrupt PNG.";
            if (w > MaxTextureSide || h > MaxTextureSide) return "Image is " + w + "x" + h + "; the maximum is " + MaxTextureSide + "x" + MaxTextureSide + ".";
            if (b.Length > MaxFileBytes) return "File too big (max " + MaxFileBytes / 1024 / 1024 + " MB).";
            return null;
        }

        public static Vector2Int? PngSize(byte[] b)
        {
            if (CheckPng(b) != null) return null;
            return new Vector2Int((b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
        }

        /// <summary>
        /// Stores a PNG or WAV in the mod and registers it as a replacement for <paramref name="target"/>
        /// (a sprite or clip name of the game). entityId = null replaces it everywhere, otherwise only for that copy.
        /// </summary>
        public static ModResult AddAsset(ModManifest m, bool sprite, string target, byte[] bytes, string entityId = null)
        {
            if (m == null) return ModResult.Fail("No mod.");
            if (string.IsNullOrWhiteSpace(target)) return ModResult.Fail("Type the name of the game " + (sprite ? "sprite" : "sound") + " to replace.");
            target = target.Trim();
            var err = sprite ? CheckPng(bytes) : (bytes != null && bytes.Length > MaxFileBytes ? "File too big (max " + MaxFileBytes / 1024 / 1024 + " MB)." : WavTools.Check(bytes));
            if (err != null) return ModResult.Fail(err);
            var dir = Path.Combine(Root, m.id);
            if (!Directory.Exists(dir)) return ModResult.Fail("Mod not found.");
            var rel = (sprite ? "sprites/" : "sounds/") + (entityId != null ? SafeName(entityId) + "__" : "") + SafeName(target) + (sprite ? ".png" : ".wav");
            Directory.CreateDirectory(Path.Combine(dir, sprite ? "sprites" : "sounds"));
            File.WriteAllBytes(Path.Combine(dir, rel), bytes);

            if (sprite)
            {
                var list = ListFor(entityId, m, d => d.spriteOverrides, m.spriteOverrides, out var def);
                list.RemoveAll(x => x.target == target); list.Add(new SpriteOverride { target = target, file = rel });
                if (def != null) def.spriteOverrides = list.ToArray(); else m.spriteOverrides = list.ToArray();
            }
            else
            {
                var list = ListFor(entityId, m, d => d.soundOverrides, m.soundOverrides, out var def);
                list.RemoveAll(x => x.target == target); list.Add(new SoundOverride { target = target, file = rel });
                if (def != null) def.soundOverrides = list.ToArray(); else m.soundOverrides = list.ToArray();
            }
            var saved = Save(m);
            return saved.Ok ? ModResult.Success(m.id, "Added " + rel) : saved;
        }

        private static List<T> ListFor<T>(string entityId, ModManifest m, Func<EntityDef, T[]> pick, T[] global, out EntityDef def)
        {
            def = entityId == null ? null : (m.entities ?? new EntityDef[0]).FirstOrDefault(e => e.id == entityId);
            return new List<T>((def != null ? pick(def) : global) ?? new T[0]);
        }

        /// <summary>Stores a new PNG or WAV used by a rule action (not a replacement). Returns its path inside the mod.</summary>
        public static string AddRuleFile(ModManifest m, bool sprite, string name, byte[] bytes, out string error)
        {
            error = sprite ? CheckPng(bytes) : (bytes != null && bytes.Length > MaxFileBytes ? "File too big." : WavTools.Check(bytes));
            var dir = Path.Combine(Root, m.id);
            if (error == null && !Directory.Exists(dir)) error = "Mod not found.";
            if (error != null) return null;
            var folder = sprite ? "sprites" : "sounds";
            var rel = folder + "/rule__" + SafeName(name) + (sprite ? ".png" : ".wav");
            Directory.CreateDirectory(Path.Combine(dir, folder));
            File.WriteAllBytes(Path.Combine(dir, rel), bytes);
            WebFileSystem.Sync();
            return rel;
        }

        /// <summary>Every file in the mod that mod.json (or a play_sound action) points to.</summary>
        public static HashSet<string> ReferencedFiles(ModManifest m)
        {
            var set = new HashSet<string>();
            foreach (var s in m.spriteOverrides ?? new SpriteOverride[0]) set.Add(s.file);
            foreach (var s in m.soundOverrides ?? new SoundOverride[0]) set.Add(s.file);
            foreach (var e in m.entities ?? new EntityDef[0])
            {
                foreach (var s in e.spriteOverrides ?? new SpriteOverride[0]) set.Add(s.file);
                foreach (var s in e.soundOverrides ?? new SoundOverride[0]) set.Add(s.file);
            }
            foreach (var r in m.logic ?? new LogicRule[0])
                foreach (var a in r.actions ?? new LogicAction[0])
                {
                    // any rule field that names a file of this mod counts as a use
                    foreach (var v in new[] { a.value, a.key })
                        if (!string.IsNullOrEmpty(v) && (v.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || v.EndsWith(".png", StringComparison.OrdinalIgnoreCase))) set.Add(v);
                    foreach (var f in a.files ?? new string[0]) set.Add(f);
                }
            return set;
        }

        /// <summary>Files in the mod folder that nothing uses (mod.json excluded), as relative paths.</summary>
        public static List<string> UnusedFiles(ModManifest m)
        {
            var dir = Path.Combine(Root, m.id); var used = ReferencedFiles(m); var result = new List<string>();
            if (!Directory.Exists(dir)) return result;
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                var rel = f.Substring(dir.Length + 1).Replace('\\', '/');
                if (rel != "mod.json" && !used.Contains(rel)) result.Add(rel);
            }
            return result;
        }

        public static int CleanUnused(ModManifest m)
        {
            var dir = Path.Combine(Root, m.id); int n = 0;
            foreach (var rel in UnusedFiles(m)) { try { File.Delete(Path.Combine(dir, rel)); n++; } catch { } }
            if (n > 0) { WebFileSystem.Sync(); Changed?.Invoke(); }
            return n;
        }

        public static long DiskBytes(string id)
        {
            var dir = Path.Combine(Root, id); long n = 0;
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) n += new FileInfo(f).Length;
            return n;
        }

        public static byte[] ReadFile(string modId, string relative)
        {
            try
            {
                var dir = Path.GetFullPath(Path.Combine(Root, modId)) + Path.DirectorySeparatorChar;
                var full = Path.GetFullPath(Path.Combine(dir, relative));
                return full.StartsWith(dir, StringComparison.Ordinal) && File.Exists(full) ? File.ReadAllBytes(full) : null;
            }
            catch { return null; }
        }

        /// <summary>Copies the sounds a source mod replaces into this mod and returns the overrides.</summary>
        public static SoundOverride[] CopySounds(string sourceModId, string targetModId)
        {
            var list = new List<SoundOverride>();
            var srcDir = Path.Combine(Root, sourceModId); var dstDir = Path.Combine(Root, targetModId);
            var src = ReadManifest(srcDir);
            if (src == null || !Directory.Exists(dstDir)) return list.ToArray();
            foreach (var so in src.soundOverrides ?? new SoundOverride[0])
            {
                var from = Path.Combine(srcDir, so.file); if (!File.Exists(from)) continue;
                var rel = "sounds/" + Path.GetFileName(so.file);
                Directory.CreateDirectory(Path.Combine(dstDir, "sounds"));
                File.Copy(from, Path.Combine(dstDir, rel), true);
                list.Add(new SoundOverride { target = so.target, file = rel });
            }
            return list.ToArray();
        }

        /// <summary>Makes an editable copy of an installed mod under a new id.</summary>
        public static ModResult Duplicate(string id)
        {
            var srcDir = Path.Combine(Root, id); var src = ReadManifest(srcDir);
            if (src == null) return ModResult.Fail("Mod not found.");
            var slug = id.Length > 33 ? id.Substring(0, 33) : id; var newId = slug + "_copy"; int n = 2;
            while (Directory.Exists(Path.Combine(Root, newId))) newId = slug + "_copy" + n++;
            var dst = Path.Combine(Root, newId);
            foreach (var f in Directory.GetFiles(srcDir, "*", SearchOption.AllDirectories))
            {
                var rel = f.Substring(srcDir.Length + 1); var to = Path.Combine(dst, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(f, to, true);
            }
            src.id = newId; src.name = src.name + " (copy)";
            File.WriteAllText(Path.Combine(dst, "mod.json"), JsonUtility.ToJson(src, true));
            WebFileSystem.Sync(); Changed?.Invoke();
            return ModResult.Success(newId, "Copied to " + newId);
        }

        // ------------------------------------------------------------ delete / export
        private const string DeletedKey = "Pepeyo.Mods.Deleted";
        private static HashSet<string> DeletedSet() => new HashSet<string>(PlayerPrefs.GetString(DeletedKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        private static void SetDeleted(string id, bool on)
        {
            var set = DeletedSet(); if (on) set.Add(id); else set.Remove(id);
            PlayerPrefs.SetString(DeletedKey, string.Join(",", set.ToArray())); PlayerPrefs.Save();
        }

        public static void Delete(string id)
        {
            if (!IdRegex.IsMatch(id)) return;
            var dir = Path.Combine(Root, id);
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception e) { Debug.LogWarning("[Mods] " + e.Message); }
            if (Directory.Exists(dir))                      // some browsers' file system refuses recursive delete: go file by file
            {
                try
                {
                    foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.Delete(f);
                    foreach (var d in Directory.GetDirectories(dir, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length)) Directory.Delete(d);
                    Directory.Delete(dir);
                }
                catch (Exception e) { Debug.LogWarning("[Mods] " + e.Message); }
            }
            SetDeleted(id, Directory.Exists(dir) && File.Exists(Path.Combine(dir, "mod.json")));   // last resort: hide it for good
            var order = OrderList(); if (order.Remove(id)) PlayerPrefs.SetString(OrderKey, string.Join(",", order.ToArray()));
            SetEnabled(id, false);
            WebFileSystem.Sync();
            Changed?.Invoke();
        }

        public static byte[] Export(string id)
        {
            if (!IdRegex.IsMatch(id)) return null;
            var dir = Path.Combine(Root, id);
            if (!Directory.Exists(dir)) return null;
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                    foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        var rel = file.Substring(dir.Length + 1).Replace('\\', '/');
                        var entry = zip.CreateEntry(rel);
                        using (var dst = entry.Open()) { var b = File.ReadAllBytes(file); dst.Write(b, 0, b.Length); }
                    }
                return ms.ToArray();
            }
        }
    }
}
