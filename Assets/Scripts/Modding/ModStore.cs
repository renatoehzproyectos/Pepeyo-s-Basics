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
        public const int MaxZipBytes = 8 * 1024 * 1024;
        public const int MaxEntries = 200;
        public const long MaxTotalBytes = 32L * 1024 * 1024;
        public const int MaxFileBytes = 4 * 1024 * 1024;
        public const int MaxTextureSide = 1024;
        private static readonly string[] AllowedExt = { ".json", ".png" };
        private static readonly Regex IdRegex = new Regex("^[a-z0-9_-]{3,40}$");
        private const string EnabledKey = "Pepeyo.Mods.Enabled";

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
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var m = ReadManifest(dir);
                if (m == null) continue;
                result.Add(new InstalledMod { Manifest = m, Folder = dir, Enabled = enabled.Contains(m.id) });
            }
            result.Sort((a, b) => string.Compare(a.Manifest.name, b.Manifest.name, StringComparison.OrdinalIgnoreCase));
            return result;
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
                    WebFileSystem.Sync();
                    Changed?.Invoke();
                    return ModResult.Success(manifest.id, "Installed " + manifest.name + " " + manifest.version);
                }
            }
            catch (InvalidDataException) { return ModResult.Fail("Not a valid .zip."); }
            catch (Exception e) { Debug.LogException(e); return ModResult.Fail("Install failed: " + e.Message); }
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
                if (Array.IndexOf(AllowedExt, ext) < 0) return "File type not allowed: " + n + " (only .json and .png).";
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
            }
            if (manifestEntry == null) return "mod.json not found at the root of the zip.";
            try
            {
                using (var r = new StreamReader(manifestEntry.Open())) manifest = JsonUtility.FromJson<ModManifest>(r.ReadToEnd());
            }
            catch { return "mod.json is not valid JSON."; }
            if (manifest == null || !IdRegex.IsMatch(manifest.id ?? "")) return "mod.json: 'id' must be 3-40 chars of a-z 0-9 _ -";
            if (string.IsNullOrWhiteSpace(manifest.name)) manifest.name = manifest.id;
            foreach (var s in manifest.spriteOverrides ?? new SpriteOverride[0])
                if (string.IsNullOrEmpty(s.target) || string.IsNullOrEmpty(s.file) || zip.GetEntry(s.file) == null) return "spriteOverrides: missing file " + s?.file;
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
            Directory.CreateDirectory(dir);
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
            if (!AssetCatalog.HasPreviews) return ModResult.Fail("Export the catalog 'with previews' in Unity first.");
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
            if (overrides.Count == 0) { Delete(id); return ModResult.Fail("This entity has no sprites in the catalog."); }
            var m = ReadManifest(dir);
            m.description = "Original sprites of " + ent.id + ". Edit the PNGs (keep names and sizes), then enable the mod.";
            m.entities = new[] { new EntityDef { id = ent.id + "Copy", baseEntity = ent.id, spriteOverrides = overrides.ToArray() } };
            var saved = Save(m);
            return saved.Ok ? ModResult.Success(id, "Created " + id + " with " + overrides.Count + " sprites.") : saved;
        }

        // ------------------------------------------------------------ delete / export
        public static void Delete(string id)
        {
            if (!IdRegex.IsMatch(id)) return;
            var dir = Path.Combine(Root, id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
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
