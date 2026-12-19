using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pepeyo.Modding;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pepeyo.Editor.Modding
{
    /// <summary>
    /// Pepeyo > Modding > Export Asset Catalog. Scans the whole project (sprites, sounds, prefabs) and every
    /// scene in Build Settings (entities and map objects with EntityId, their [Expose]d properties and the
    /// sprites/sounds they use). Run "Assign Entity IDs" on the scenes first.
    /// </summary>
    public static class AssetCatalogExporter
    {
        private const float NoLimit = 1e9f;
        private static readonly string[] SkipFolders = { "/Editor/", "/Plugins/", "/TextMesh Pro/", "/Resources/" };

        [MenuItem("Pepeyo/Modding/Export Asset Catalog (with previews)")]
        public static void WithPreviews() => Export(true);

        [MenuItem("Pepeyo/Modding/Export Asset Catalog (metadata only)")]
        public static void MetadataOnly() => Export(false);

        private static void Export(bool withRefs)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var data = new CatalogData { generated = DateTime.UtcNow.ToString("o"), gameVersion = Application.version };
            var spriteObjs = new List<Sprite>(); var soundObjs = new List<AudioClip>();
            try
            {
                EditorUtility.DisplayProgressBar("Asset catalog", "Sprites", 0.1f);
                var sprites = new List<CatalogSprite>();
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Skip(path)) continue;
                    foreach (var sp in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                    {
                        sprites.Add(new CatalogSprite
                        {
                            name = sp.name, path = path, group = Group(path, "Assets/Texture2D/"), w = (int)sp.rect.width, h = (int)sp.rect.height,
                            ppu = sp.pixelsPerUnit, pivotX = sp.pivot.x / sp.rect.width, pivotY = sp.pivot.y / sp.rect.height
                        });
                        spriteObjs.Add(sp);
                    }
                }
                data.sprites = sprites.ToArray();

                EditorUtility.DisplayProgressBar("Asset catalog", "Sounds", 0.3f);
                var sounds = new List<CatalogSound>();
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Skip(path)) continue;
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path); if (clip == null) continue;
                    sounds.Add(new CatalogSound { name = clip.name, path = path, group = Group(path, "Assets/AudioClip/"), length = clip.length, channels = clip.channels });
                    soundObjs.Add(clip);
                }
                data.sounds = sounds.ToArray();

                data.prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !Skip(p)).Select(p => new CatalogPrefab { name = Path.GetFileNameWithoutExtension(p), path = p }).ToArray();

                EditorUtility.DisplayProgressBar("Asset catalog", "Scenes and entities", 0.5f);
                var entities = new Dictionary<string, CatalogEntity>();
                foreach (var sc in EditorBuildSettings.scenes.Where(s => s.enabled))
                {
                    var scene = EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);
                    foreach (var eid in Resources.FindObjectsOfTypeAll<EntityId>().Where(e => e.gameObject.scene == scene && !string.IsNullOrEmpty(e.Id)))
                    {
                        if (entities.ContainsKey(eid.Id)) continue;
                        entities[eid.Id] = Describe(eid, scene.name);
                    }
                }
                data.entities = entities.Values.OrderBy(e => !e.isEntity).ThenBy(e => e.id).ToArray();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }

            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText("Assets/Resources/catalog.json", JsonUtility.ToJson(data, true));
            if (withRefs)
            {
                var path = "Assets/Resources/AssetLibraryData.asset";
                var lib = AssetDatabase.LoadAssetAtPath<AssetLibraryData>(path);
                if (lib == null) { lib = ScriptableObject.CreateInstance<AssetLibraryData>(); AssetDatabase.CreateAsset(lib, path); }
                lib.sprites = spriteObjs.ToArray(); lib.sounds = soundObjs.ToArray();
                EditorUtility.SetDirty(lib);
            }
            else
            {
                var path = "Assets/Resources/AssetLibraryData.asset";
                if (AssetDatabase.LoadAssetAtPath<AssetLibraryData>(path) != null) AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[Catalog] " + data.sprites.Length + " sprites, " + data.sounds.Length + " sounds, " + data.prefabs.Length + " prefabs, " + data.entities.Length + " entities/objects exported" + (withRefs ? " (with previews)." : "."));
        }

        private static CatalogEntity Describe(EntityId eid, string scene)
        {
            var go = eid.gameObject;
            var sprites = new HashSet<string>(); var sounds = new HashSet<string>();
            foreach (var comp in go.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;
                var so = new SerializedObject(comp); var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var o = it.objectReferenceValue;
                    if (o is Sprite s) sprites.Add(s.name); else if (o is AudioClip c) sounds.Add(c.name);
                }
                var anim = comp as Animator;
                if (anim != null && anim.runtimeAnimatorController != null)
                    foreach (var clip in anim.runtimeAnimatorController.animationClips)
                        foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                        {
                            var curve = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                            if (curve != null) foreach (var k in curve) if (k.value is Sprite ks) sprites.Add(ks.name);
                        }
            }
            var props = ExposedProperties.List(go).Select(p =>
            {
                ExposedProperties.TryGet(go, p.Key, out var v);
                return new CatalogProperty
                {
                    key = p.Key, label = p.Label, group = p.Group, type = TypeName(p.Type), value = Convert(v),
                    min = float.IsInfinity(p.Min) ? -NoLimit : p.Min, max = float.IsInfinity(p.Max) ? NoLimit : p.Max, hostEditableInGame = p.HostEditableInGame
                };
            }).ToArray();
            var pos = go.transform.position;
            return new CatalogEntity
            {
                id = eid.Id, kind = eid.Kind, scene = scene, isEntity = eid.IsEntity, x = pos.x, y = pos.y, z = pos.z,
                components = go.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).ToArray(),
                sprites = sprites.OrderBy(x => x).ToArray(), sounds = sounds.OrderBy(x => x).ToArray(), properties = props
            };
        }

        private static string TypeName(Type t) =>
            t == typeof(float) ? "float" : t == typeof(int) ? "int" : t == typeof(bool) ? "bool" : t == typeof(string) ? "string" : t == typeof(Vector3) ? "vector3" : t == typeof(Color) ? "color" : t.Name;

        private static string Convert(object v)
        {
            if (v == null) return "";
            if (v is float f) return AssetCatalog.Format(f);
            if (v is bool b) return b ? "true" : "false";
            if (v is Vector3 vec) return AssetCatalog.Format(vec.x) + "," + AssetCatalog.Format(vec.y) + "," + AssetCatalog.Format(vec.z);
            return v.ToString();
        }

        private static bool Skip(string path) { foreach (var s in SkipFolders) if (path.Contains(s)) return true; return false; }

        private static string Group(string path, string root)
        {
            var dir = Path.GetDirectoryName(path).Replace('\\', '/');
            return dir.StartsWith(root) ? dir.Substring(root.Length) : dir;
        }
    }
}
