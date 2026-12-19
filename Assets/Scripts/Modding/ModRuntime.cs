using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Applies the enabled mods: sprite replacements (by original sprite name, so animations keep working)
    /// and property overrides (set when the entity appears, via EntityId + [Expose]).
    /// Mods are data only; nothing here executes mod code.
    /// </summary>
    public class ModRuntime : MonoBehaviour
    {
        public static ModRuntime Instance { get; private set; }

        private readonly Dictionary<string, string> spriteFiles = new Dictionary<string, string>();   // target -> file path
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<Sprite, Sprite> replacements = new Dictionary<Sprite, Sprite>();
        private readonly HashSet<Sprite> replacementSet = new HashSet<Sprite>();
        private readonly List<PropertyOverride> props = new List<PropertyOverride>();
        private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private readonly List<Image> images = new List<Image>();
        private float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("ModRuntime");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ModRuntime>();
        }

        private void OnEnable()
        {
            ModStore.Changed += Reload;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EventBus.Subscribe(GameEvents.EntitySpawned, OnEntitySpawned);
            Reload();
        }

        private void OnDisable()
        {
            ModStore.Changed -= Reload;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            EventBus.Unsubscribe(GameEvents.EntitySpawned, OnEntitySpawned);
        }

        /// <summary>Rebuilds the override tables from the enabled mods (dependencies first).</summary>
        public void Reload()
        {
            spriteFiles.Clear(); props.Clear();
            foreach (var t in textures.Values) if (t != null) Destroy(t);
            foreach (var s in replacements.Values) if (s != null) Destroy(s);
            textures.Clear(); replacements.Clear(); replacementSet.Clear();

            var all = ModStore.List();
            var enabled = all.FindAll(m => m.Enabled);
            foreach (var mod in Order(enabled, all))
            {
                foreach (var so in mod.Manifest.spriteOverrides ?? new SpriteOverride[0])
                {
                    var path = Path.Combine(mod.Folder, so.file);
                    if (File.Exists(path)) spriteFiles[so.target] = path;
                }
                foreach (var po in mod.Manifest.propertyOverrides ?? new PropertyOverride[0]) props.Add(po);
            }
            nextScan = 0f;
            foreach (var e in EntityId.All) ApplyProps(e);
        }

        private static List<InstalledMod> Order(List<InstalledMod> enabled, List<InstalledMod> all)
        {
            var result = new List<InstalledMod>(); var seen = new HashSet<string>();
            void Visit(InstalledMod m, int depth)
            {
                if (depth > 16 || !seen.Add(m.Manifest.id)) return;
                foreach (var d in m.Manifest.dependencies ?? new string[0])
                {
                    var dep = all.Find(x => x.Manifest.id == d);
                    if (dep == null) { Debug.LogWarning("[Mods] " + m.Manifest.id + " needs missing mod '" + d + "'"); continue; }
                    if (dep.Enabled) Visit(dep, depth + 1);
                }
                result.Add(m);
            }
            foreach (var m in enabled) Visit(m, 0);
            return result;
        }

        // ---------------------------------------------------------------- properties
        private void OnEntitySpawned(GameEvent e) { var ent = EntityId.Find(e.EntityId); if (ent != null) ApplyProps(ent); nextScan = 0f; }

        private void ApplyProps(EntityId e)
        {
            foreach (var p in props)
                if (p.entity == e.Id && !ExposedProperties.TrySet(e.gameObject, p.key, p.value))
                    Debug.LogWarning("[Mods] Could not set " + p.entity + "." + p.key + " = " + p.value);
        }

        // ---------------------------------------------------------------- sprites
        private void OnSceneLoaded(Scene s, LoadSceneMode m) { nextScan = 0f; }

        private void Update()
        {
            if (spriteFiles.Count == 0 || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 1f;
            renderers.Clear(); images.Clear();
            renderers.AddRange(FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            images.AddRange(FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        // LateUpdate runs after Animators, so replaced sprites win every frame.
        private void LateUpdate()
        {
            if (spriteFiles.Count == 0) return;
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var rep = Replace(r.sprite);
                if (rep != null) r.sprite = rep;
            }
            for (int i = 0; i < images.Count; i++)
            {
                var im = images[i];
                if (im == null) continue;
                var rep = Replace(im.sprite);
                if (rep != null) im.sprite = rep;
            }
        }

        private Sprite Replace(Sprite original)
        {
            if (original == null || replacementSet.Contains(original)) return null;
            if (replacements.TryGetValue(original, out var cached)) return cached;
            if (!spriteFiles.TryGetValue(original.name, out var path)) { return null; }
            if (!textures.TryGetValue(path, out var tex))
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = original.name };
                if (!tex.LoadImage(File.ReadAllBytes(path))) { Destroy(tex); spriteFiles.Remove(original.name); return null; }
                tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
                textures[path] = tex;
            }
            // same on-screen size as the original even if the PNG has another resolution
            float ppu = original.pixelsPerUnit * tex.width / original.rect.width;
            var pivot = new Vector2(original.pivot.x / original.rect.width, original.pivot.y / original.rect.height);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            sp.name = original.name;
            replacements[original] = sp; replacementSet.Add(sp);
            return sp;
        }
    }
}
