using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Pepeyo.Modding
{
    // ---- catalog.json model (written by the editor exporter, read at runtime and by the multiplayer server) ----
    [Serializable] public class CatalogSprite { public string name, path, group; public int w, h; public float ppu, pivotX, pivotY; }
    [Serializable] public class CatalogSound { public string name, path, group; public float length; public int channels; }
    [Serializable] public class CatalogPrefab { public string name, path; }
    [Serializable]
    public class CatalogProperty
    {
        public string key, label, group, type, value;   // type: float, int, bool, string, vector3, color
        public float min, max;                          // +-1e9 means "no limit"
        public bool hostEditableInGame;
    }
    [Serializable]
    public class CatalogEntity
    {
        public string id, kind, scene;
        public bool isEntity;                           // true = character/NPC, false = map object
        public float x, y, z;
        public string[] components = new string[0];
        public string[] sprites = new string[0];        // sprite names it uses (incl. animation frames)
        public string[] sounds = new string[0];
        public CatalogProperty[] properties = new CatalogProperty[0];
    }
    [Serializable]
    public class CatalogData
    {
        public int version = 1;
        public string generated, gameVersion;
        public CatalogSprite[] sprites = new CatalogSprite[0];
        public CatalogSound[] sounds = new CatalogSound[0];
        public CatalogPrefab[] prefabs = new CatalogPrefab[0];
        public CatalogEntity[] entities = new CatalogEntity[0];
    }

    /// <summary>
    /// Runtime access to the Asset Library. Data: Resources/catalog.json (metadata) and, optionally,
    /// Resources/AssetLibraryData.asset (sprite/sound references in the same order, for previews and export).
    /// Generate both with the menu Pepeyo > Modding > Export Asset Catalog.
    /// </summary>
    public static class AssetCatalog
    {
        private static CatalogData data;
        private static AssetLibraryData refs;
        private static bool tried;
        private static Dictionary<string, CatalogEntity> byId;

        public static bool Loaded { get { Ensure(); return data != null; } }
        private static readonly CatalogData Empty = new CatalogData();
        public static CatalogData Data { get { Ensure(); return data ?? Empty; } }
        public static bool HasPreviews { get { Ensure(); return refs != null; } }

        private static void Ensure()
        {
            if (tried) return; tried = true;
            try
            {
                var t = Resources.Load<TextAsset>("catalog");
                if (t != null) data = JsonUtility.FromJson<CatalogData>(t.text);
                refs = Resources.Load<AssetLibraryData>("AssetLibraryData");
                if (data != null) byId = data.entities.GroupBy(e => e.id).ToDictionary(g => g.Key, g => g.First());
            }
            catch (Exception e) { Debug.LogWarning("[Catalog] " + e.Message); }
        }

        public static void Reload() { tried = false; data = null; refs = null; byId = null; Ensure(); }

        public static CatalogEntity Entity(string id)
        {
            Ensure(); if (byId == null || string.IsNullOrEmpty(id)) return null;
            byId.TryGetValue(id, out var e); return e;
        }

        /// <summary>Characters that can be duplicated (null if there is no catalog yet).</summary>
        public static string[] TemplateIds()
        {
            Ensure(); if (data == null) return null;
            var ids = data.entities.Where(e => e.isEntity).Select(e => e.id).Distinct().ToArray();
            return ids.Length > 0 ? ids : null;
        }

        public static string[] KeysFor(string entityId)
        {
            var e = Entity(entityId);
            return e == null ? null : e.properties.Select(p => p.key).ToArray();
        }

        public static CatalogProperty Property(string entityId, string key)
        {
            var e = Entity(entityId); return e?.properties.FirstOrDefault(p => p.key == key);
        }

        public static Sprite SpriteAt(int index) => refs != null && index >= 0 && index < refs.sprites.Length ? refs.sprites[index] : null;
        public static AudioClip SoundAt(int index) => refs != null && index >= 0 && index < refs.sounds.Length ? refs.sounds[index] : null;

        public static int IndexOfSprite(string name)
        {
            Ensure(); if (data == null) return -1;
            for (int i = 0; i < data.sprites.Length; i++) if (data.sprites[i].name == name) return i;
            return -1;
        }

        public static int IndexOfSound(string name)
        {
            Ensure(); if (data == null || string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < data.sounds.Length; i++) if (data.sounds[i].name == name) return i;
            return -1;
        }

        public static bool HasSprite(string name) => IndexOfSprite(name) >= 0;
        public static bool HasSound(string name) => IndexOfSound(name) >= 0;

        public static string Format(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
