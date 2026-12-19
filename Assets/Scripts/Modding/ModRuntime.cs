using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Applies the enabled mods: global + per-entity sprite replacement (by original sprite name, so animations
    /// keep working), property overrides, and the rule interpreter (LogicEngine). Data only: mods never run code.
    /// </summary>
    public class ModRuntime : MonoBehaviour
    {
        public static ModRuntime Instance { get; private set; }
        public LogicEngine Logic { get; } = new LogicEngine();

        private readonly Dictionary<string, string> globalSprites = new Dictionary<string, string>();                         // target -> file
        private readonly Dictionary<string, Dictionary<string, string>> entitySprites = new Dictionary<string, Dictionary<string, string>>(); // entity -> target -> file
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<(string, Sprite), Sprite> replacements = new Dictionary<(string, Sprite), Sprite>();
        private readonly HashSet<Sprite> replacementSet = new HashSet<Sprite>();
        private readonly List<PropertyOverride> props = new List<PropertyOverride>();
        private readonly List<MapPatch> mapPatches = new List<MapPatch>();

        private struct SpriteTarget { public SpriteRenderer R; public string Owner; }
        private struct ImageTarget { public Image I; }
        private readonly List<SpriteTarget> spriteTargets = new List<SpriteTarget>();
        private readonly List<ImageTarget> imageTargets = new List<ImageTarget>();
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
            EventBus.SubscribeAll(Logic.OnEvent);
            Reload();
        }

        private void OnDisable()
        {
            ModStore.Changed -= Reload;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            EventBus.Unsubscribe(GameEvents.EntitySpawned, OnEntitySpawned);
            EventBus.UnsubscribeAll(Logic.OnEvent);
        }

        public void Reload()
        {
            globalSprites.Clear(); entitySprites.Clear(); props.Clear(); mapPatches.Clear();
            foreach (var t in textures.Values) if (t != null) Destroy(t);
            foreach (var s in replacements.Values) if (s != null) Destroy(s);
            textures.Clear(); replacements.Clear(); replacementSet.Clear();

            var all = ModStore.List();
            var ordered = Order(all.FindAll(m => m.Enabled), all);
            foreach (var mod in ordered)
            {
                foreach (var so in mod.Manifest.spriteOverrides ?? new SpriteOverride[0])
                {
                    var path = Path.Combine(mod.Folder, so.file);
                    if (File.Exists(path)) globalSprites[so.target] = path;
                }
                foreach (var po in mod.Manifest.propertyOverrides ?? new PropertyOverride[0]) props.Add(po);
                foreach (var mp in mod.Manifest.mapPatches ?? new MapPatch[0]) mapPatches.Add(mp);
                foreach (var def in mod.Manifest.entities ?? new EntityDef[0])
                {
                    var map = new Dictionary<string, string>();
                    foreach (var so in def.spriteOverrides ?? new SpriteOverride[0])
                    {
                        var path = Path.Combine(mod.Folder, so.file);
                        if (File.Exists(path)) map[so.target] = path;
                    }
                    entitySprites[def.id] = map;
                }
            }
            Logic.Load(ordered);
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
        private void OnEntitySpawned(GameEvent e) { if (MapEditorSession.Active) return; var ent = EntityId.Find(e.EntityId); if (ent != null) ApplyProps(ent); nextScan = 0f; }

        private void ApplyProps(EntityId e)
        {
            foreach (var p in props)
                if (p.entity == e.Id && !ExposedProperties.TrySet(e.gameObject, p.key, p.value))
                    Debug.LogWarning("[Mods] Could not set " + p.entity + "." + p.key + " = " + p.value);
        }

        // ---------------------------------------------------------------- scenes / logic tick
        private void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            Logic.ResetGameState(); nextScan = 0f;
            // runs before any Start(), so moved NPCs/objects begin the game in their new place
            if (!MapEditorSession.Active) MapPatcher.Apply(mapPatches.FindAll(p => p.scene == s.name), null, true);
        }

        private void Update()
        {
            if (!MapEditorSession.Active) Logic.Tick();
            if ((globalSprites.Count == 0 && entitySprites.Count == 0) || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 1f;
            spriteTargets.Clear(); imageTargets.Clear();
            foreach (var r in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var owner = r.GetComponentInParent<EntityId>(true);
                spriteTargets.Add(new SpriteTarget { R = r, Owner = owner != null ? owner.Id : null });
            }
            foreach (var i in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None)) imageTargets.Add(new ImageTarget { I = i });
        }

        // LateUpdate runs after Animators, so replaced sprites win every frame.
        private void LateUpdate()
        {
            for (int i = 0; i < spriteTargets.Count; i++)
            {
                var t = spriteTargets[i]; if (t.R == null) continue;
                var rep = Replace(t.R.sprite, t.Owner);
                if (rep != null) t.R.sprite = rep;
            }
            for (int i = 0; i < imageTargets.Count; i++)
            {
                var t = imageTargets[i]; if (t.I == null) continue;
                var rep = Replace(t.I.sprite, null);
                if (rep != null) t.I.sprite = rep;
            }
        }

        private Sprite Replace(Sprite original, string owner)
        {
            if (original == null || replacementSet.Contains(original)) return null;
            var key = (owner ?? "", original);
            if (replacements.TryGetValue(key, out var cached)) return cached;
            string path = null;
            if (owner != null && entitySprites.TryGetValue(owner, out var map)) map.TryGetValue(original.name, out path);
            if (path == null && !globalSprites.TryGetValue(original.name, out path)) { replacements[key] = null; return null; }
            if (!textures.TryGetValue(path, out var tex))
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = original.name };
                if (!tex.LoadImage(File.ReadAllBytes(path))) { Destroy(tex); replacements[key] = null; return null; }
                tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
                textures[path] = tex;
            }
            float ppu = original.pixelsPerUnit * tex.width / original.rect.width;     // same on-screen size at any resolution
            var pivot = new Vector2(original.pivot.x / original.rect.width, original.pivot.y / original.rect.height);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            sp.name = original.name;
            replacements[key] = sp; replacementSet.Add(sp);
            return sp;
        }
    }
}
