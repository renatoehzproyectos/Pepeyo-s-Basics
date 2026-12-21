using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>One change made by the Studio's GAME page: "set this member of this component on this object to this value".
    /// Pure data (never code): the target is a scene path ("Player", "UIElements/Hud/Reticle"), "*Type" for every object with that script, or "@world".</summary>
    [Serializable]
    public class TweakOverride
    {
        public string target;      // "Player" | "UIElements/Hud/NotebookCount" | "*DoorScript" | "@world"
        public string component;   // "PlayerScript", "Camera", "RectTransform", "TMP_Text", "GameObject", "RenderSettings"...
        public string member;      // "walkSpeed", "fieldOfView", "anchoredPosition", "active"...
        public string value;       // "12.5", "true", "10, 0, 5", "#FF8800", "text"
    }

    public enum TweakKind { Float, Int, Bool, String, Vector2, Vector3, Color }

    public class TweakMember
    {
        public string Name, Label; public TweakKind Kind; public float Min = -1000000f, Max = 1000000f;
    }

    [Serializable]
    public class TweakTargetInfo
    {
        public string id, label, group, canvas; public string[] comps;
        public string[] defKeys, defVals;                    // original values ("PlayerScript.walkSpeed" -> "15")
        public bool hasRect;                                 // screen elements: where they sit on the 16:9 screen, in canvas units
        public float cw, ch, rx, ry, rw, rh, apx, apy, sdx, sdy, pvx, pvy;
        public bool IsCanvasRoot => hasRect && rx <= 0.01f && ry <= 0.01f && rw >= cw - 0.01f && rh >= ch - 0.01f;
        public string DefaultOf(string component, string member)
        {
            if (defKeys == null) return null;
            string k = component + "." + member;
            for (int i = 0; i < defKeys.Length && i < defVals.Length; i++) if (defKeys[i] == k) return defVals[i];
            return null;
        }
    }
    [Serializable] public class TweakCatalogData { public TweakTargetInfo[] targets; }

    /// <summary>Resources/TweakCatalog.json: every object of the game that the GAME page lists (built from the School scene).</summary>
    public static class TweakCatalog
    {
        private static TweakCatalogData data;
        public static TweakTargetInfo[] Targets
        {
            get
            {
                if (data == null)
                {
                    var t = Resources.Load<TextAsset>("TweakCatalog");
                    data = t != null ? JsonUtility.FromJson<TweakCatalogData>(t.text) : new TweakCatalogData();
                    if (data.targets == null) data.targets = new TweakTargetInfo[0];
                }
                return data.targets;
            }
        }
        public static TweakTargetInfo Find(string id) => Targets.FirstOrDefault(t => t.id == id);
        public static readonly string[] Groups = { "player", "game", "characters", "screen", "world", "sound", "things" };
        public static string GroupName(string g)
        {
            switch (g) { case "player": return "THE PLAYER"; case "game": return "GAME RULES"; case "characters": return "CHARACTERS"; case "screen": return "THE SCREEN"; case "world": return "WORLD & LIGHT"; case "sound": return "MUSIC & SOUND"; default: return "DOORS & ITEMS"; }
        }
        public static string GroupIcon(string g)
        {
            switch (g) { case "player": return "person"; case "game": return "gear"; case "characters": return "npc_baldi"; case "screen": return "picture"; case "world": return "light"; case "sound": return "speaker"; default: return "door_standard"; }
        }
    }

    /// <summary>
    /// Reads and writes members by reflection so that nearly everything in the game can be changed from the Studio without a line of code:
    /// every public number / switch / text / vector / colour of the game's own scripts, plus a safe list of members of Unity components
    /// (camera, lights, sounds, UI position / size / colour / text, character controller, navigation agent) and the world's fog and ambient light.
    /// </summary>
    public static class TweakEngine
    {
        public const int MaxTweaks = 2000, MaxText = 500;

        private static readonly Dictionary<string, Type> UnityTypes = new Dictionary<string, Type>
        {
            { "Transform", typeof(Transform) }, { "RectTransform", typeof(RectTransform) }, { "Camera", typeof(Camera) }, { "Light", typeof(Light) },
            { "AudioSource", typeof(AudioSource) }, { "CharacterController", typeof(CharacterController) }, { "NavMeshAgent", typeof(NavMeshAgent) },
            { "Image", typeof(Image) }, { "RawImage", typeof(RawImage) }, { "Slider", typeof(Slider) }, { "TMP_Text", typeof(TMPro.TMP_Text) },
            { "RenderSettings", typeof(RenderSettings) },
        };

        private static TweakMember M(string n, TweakKind k, string label = null, float min = -1000000f, float max = 1000000f) =>
            new TweakMember { Name = n, Label = label ?? Pretty(n), Kind = k, Min = min, Max = max };

        private static readonly Dictionary<string, TweakMember[]> UnityMembers = new Dictionary<string, TweakMember[]>
        {
            { "GameObject", new[] { M("active", TweakKind.Bool, "Visible / active") } },
            { "Transform", new[] { M("localPosition", TweakKind.Vector3, "Position"), M("localEulerAngles", TweakKind.Vector3, "Rotation"), M("localScale", TweakKind.Vector3, "Size") } },
            { "RectTransform", new[] { M("anchoredPosition", TweakKind.Vector2, "Position on screen"), M("sizeDelta", TweakKind.Vector2, "Size on screen"), M("localScale", TweakKind.Vector3, "Scale"), M("localEulerAngles", TweakKind.Vector3, "Rotation") } },
            { "Image", new[] { M("color", TweakKind.Color, "Colour"), M("enabled", TweakKind.Bool, "Shown") } },
            { "RawImage", new[] { M("color", TweakKind.Color, "Colour"), M("enabled", TweakKind.Bool, "Shown") } },
            { "Slider", new[] { M("value", TweakKind.Float, "Value") } },
            { "TMP_Text", new[] { M("text", TweakKind.String, "Text"), M("fontSize", TweakKind.Float, "Text size", 1f, 400f), M("color", TweakKind.Color, "Text colour"), M("enabled", TweakKind.Bool, "Shown") } },
            { "Camera", new[] { M("fieldOfView", TweakKind.Float, "Field of view", 5f, 170f), M("nearClipPlane", TweakKind.Float, "Near clip", 0.01f, 100f), M("farClipPlane", TweakKind.Float, "Far clip", 1f, 20000f), M("backgroundColor", TweakKind.Color, "Background colour") } },
            { "Light", new[] { M("intensity", TweakKind.Float, "Brightness", 0f, 20f), M("range", TweakKind.Float, "Range", 0f, 1000f), M("color", TweakKind.Color, "Colour"), M("enabled", TweakKind.Bool, "On") } },
            { "AudioSource", new[] { M("volume", TweakKind.Float, "Volume", 0f, 1f), M("pitch", TweakKind.Float, "Pitch", -3f, 3f), M("loop", TweakKind.Bool, "Loop"), M("mute", TweakKind.Bool, "Muted") } },
            { "CharacterController", new[] { M("height", TweakKind.Float, "Body height", 0.1f, 50f), M("radius", TweakKind.Float, "Body width", 0.05f, 20f), M("slopeLimit", TweakKind.Float, "Slope limit", 0f, 89f), M("stepOffset", TweakKind.Float, "Step height", 0f, 20f) } },
            { "NavMeshAgent", new[] { M("speed", TweakKind.Float, "Walking speed", 0f, 1000f), M("acceleration", TweakKind.Float, "Acceleration", 0f, 10000f), M("angularSpeed", TweakKind.Float, "Turn speed", 0f, 100000f), M("stoppingDistance", TweakKind.Float, "Stopping distance", 0f, 1000f) } },
            { "RenderSettings", new[] { M("fog", TweakKind.Bool, "Fog"), M("fogColor", TweakKind.Color, "Fog colour"), M("fogDensity", TweakKind.Float, "Fog thickness", 0f, 1f), M("fogStartDistance", TweakKind.Float, "Fog starts at", 0f, 10000f),
                                         M("fogEndDistance", TweakKind.Float, "Fog ends at", 0f, 10000f), M("ambientLight", TweakKind.Color, "Ambient light") } },
        };

        public static string Pretty(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(n[i - 1])) sb.Append(' ');
                sb.Append(i == 0 ? char.ToUpperInvariant(c) : c == '_' ? ' ' : c);
            }
            return sb.ToString();
        }

        private static readonly Dictionary<string, List<TweakMember>> gameCache = new Dictionary<string, List<TweakMember>>();
        private static readonly Type Anchor = typeof(GameControllerScript);

        public static Type TypeOf(string component)
        {
            if (string.IsNullOrEmpty(component) || component == "GameObject") return typeof(GameObject);
            if (UnityTypes.TryGetValue(component, out var u)) return u;
            var t = Anchor.Assembly.GetType(component);
            return t != null && typeof(MonoBehaviour).IsAssignableFrom(t) && t.Namespace != "Pepeyo.Modding" ? t : null;      // the game's own scripts, never the mod system itself
        }

        private static bool Supported(Type t, out TweakKind kind)
        {
            kind = TweakKind.Float;
            if (t == typeof(float)) { kind = TweakKind.Float; return true; }
            if (t == typeof(int)) { kind = TweakKind.Int; return true; }
            if (t == typeof(bool)) { kind = TweakKind.Bool; return true; }
            if (t == typeof(string)) { kind = TweakKind.String; return true; }
            if (t == typeof(Vector2)) { kind = TweakKind.Vector2; return true; }
            if (t == typeof(Vector3)) { kind = TweakKind.Vector3; return true; }
            if (t == typeof(Color)) { kind = TweakKind.Color; return true; }
            return false;
        }

        /// <summary>Everything the Studio may change on a component of that name.</summary>
        public static List<TweakMember> MembersOf(string component)
        {
            if (UnityMembers.TryGetValue(component, out var fixedList)) return fixedList.ToList();
            if (gameCache.TryGetValue(component, out var cached)) return cached;
            var list = new List<TweakMember>(); var type = TypeOf(component);
            if (type != null && type != typeof(GameObject))
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
                for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                {
                    foreach (var f in t.GetFields(F))
                        if (!f.IsInitOnly && !f.IsLiteral && Supported(f.FieldType, out var k) && !list.Any(x => x.Name == f.Name))
                            list.Add(FromAttr(f, f.Name, k));
                    foreach (var p in t.GetProperties(F))
                        if (p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && Supported(p.PropertyType, out var k) && !list.Any(x => x.Name == p.Name))
                            list.Add(FromAttr(p, p.Name, k));
                }
            }
            gameCache[component] = list; return list;
        }

        private static TweakMember FromAttr(MemberInfo mi, string name, TweakKind k)
        {
            var a = mi.GetCustomAttribute<ExposeAttribute>();
            var m = new TweakMember { Name = name, Kind = k, Label = a != null && !string.IsNullOrEmpty(a.Label) ? a.Label : Pretty(name) };
            if (a != null) { if (!float.IsInfinity(a.Min)) m.Min = a.Min; if (!float.IsInfinity(a.Max)) m.Max = a.Max; }
            return m;
        }

        public static TweakMember Member(string component, string member) => MembersOf(component).FirstOrDefault(m => m.Name == member);

        // ------------------------------------------------------------------ values as text
        public static bool TryParse(TweakMember m, string s, out object v)
        {
            v = null; s = (s ?? "").Trim();
            var ci = CultureInfo.InvariantCulture;
            try
            {
                switch (m.Kind)
                {
                    case TweakKind.Float: { if (!float.TryParse(s, NumberStyles.Float, ci, out var f) || float.IsNaN(f) || float.IsInfinity(f)) return false; v = Mathf.Clamp(f, m.Min, m.Max); return true; }
                    case TweakKind.Int: { if (!float.TryParse(s, NumberStyles.Float, ci, out var f) || float.IsNaN(f) || float.IsInfinity(f)) return false; v = Mathf.RoundToInt(Mathf.Clamp(f, m.Min, m.Max)); return true; }
                    case TweakKind.Bool:
                        { var l = s.ToLowerInvariant(); if (l == "true" || l == "1" || l == "yes" || l == "on") { v = true; return true; } if (l == "false" || l == "0" || l == "no" || l == "off") { v = false; return true; } return false; }
                    case TweakKind.String: v = s.Length > MaxText ? s.Substring(0, MaxText) : s; return true;
                    case TweakKind.Vector2: { var p = Split(s); if (p == null || p.Length != 2) return false; v = new Vector2(p[0], p[1]); return true; }
                    case TweakKind.Vector3: { var p = Split(s); if (p == null || p.Length != 3) return false; v = new Vector3(p[0], p[1], p[2]); return true; }
                    case TweakKind.Color: { if (!ColorUtility.TryParseHtmlString(s, out var c)) return false; v = c; return true; }
                }
            }
            catch { }
            return false;
        }

        private static float[] Split(string s)
        {
            var parts = s.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries); var r = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out r[i]) || float.IsNaN(r[i]) || float.IsInfinity(r[i]) || Mathf.Abs(r[i]) > 1000000f) return null;
            return r;
        }

        public static string Format(object v)
        {
            var ci = CultureInfo.InvariantCulture;
            switch (v)
            {
                case float f: return f.ToString("0.###", ci);
                case int i: return i.ToString(ci);
                case bool b: return b ? "true" : "false";
                case Vector2 a: return a.x.ToString("0.###", ci) + ", " + a.y.ToString("0.###", ci);
                case Vector3 a: return a.x.ToString("0.###", ci) + ", " + a.y.ToString("0.###", ci) + ", " + a.z.ToString("0.###", ci);
                case Color c: return "#" + ColorUtility.ToHtmlStringRGBA(c);
                default: return v == null ? "" : v.ToString();
            }
        }

        /// <summary>Null when the entry is acceptable (used by the mod validator so a downloaded mod can never carry anything but plain data).</summary>
        public static string Validate(TweakOverride t)
        {
            if (t == null || string.IsNullOrEmpty(t.target) || string.IsNullOrEmpty(t.component) || string.IsNullOrEmpty(t.member)) return "A tweak is incomplete.";
            if (t.target.Length > 200 || t.component.Length > 80 || t.member.Length > 80 || (t.value ?? "").Length > MaxText) return "A tweak is too long.";
            if (t.target != "@world" && t.target.Contains("..")) return "A tweak has a bad target.";
            var m = Member(t.component, t.member);
            if (m == null) return "Unknown setting " + t.component + "." + t.member + ".";
            return TryParse(m, t.value, out _) ? null : "Bad value for " + t.component + "." + t.member + ".";
        }

        // ------------------------------------------------------------------ finding objects
        private static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        private static List<Transform> SceneTransforms()
        {
            var all = Resources.FindObjectsOfTypeAll<Transform>();
            var list = new List<Transform>(all.Length);
            foreach (var t in all) if (t != null && t.gameObject.scene.IsValid() && t.gameObject.scene.isLoaded) list.Add(t);
            return list;
        }

        // ------------------------------------------------------------------ applying
        public static int Apply(IEnumerable<TweakOverride> tweaks)
        {
            var list = tweaks?.Where(t => t != null).ToList(); if (list == null || list.Count == 0) return 0;
            List<Transform> scene = null; Dictionary<string, List<Transform>> byPath = null;
            int applied = 0;
            foreach (var tw in list)
            {
                try
                {
                    var mem = Member(tw.component, tw.member); if (mem == null || !TryParse(mem, tw.value, out var val)) continue;
                    var targets = new List<GameObject>();
                    if (tw.target == "@world") { if (Set(null, tw.component, mem, val)) applied++; continue; }
                    if (tw.target.StartsWith("*"))
                    {
                        var type = TypeOf(tw.target.Substring(1)); if (type == null) continue;
                        foreach (var o in Resources.FindObjectsOfTypeAll(type)) { var c = o as Component; if (c != null && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded) targets.Add(c.gameObject); }
                    }
                    else
                    {
                        if (scene == null)
                        {
                            scene = SceneTransforms(); byPath = new Dictionary<string, List<Transform>>();
                            foreach (var t in scene) { var p = PathOf(t); if (!byPath.TryGetValue(p, out var l)) byPath[p] = l = new List<Transform>(); l.Add(t); }
                        }
                        if (byPath.TryGetValue(tw.target, out var found)) foreach (var t in found) targets.Add(t.gameObject);
                    }
                    foreach (var go in targets) if (Set(go, tw.component, mem, val)) applied++;
                }
                catch (Exception e) { Debug.LogWarning("[Tweaks] " + tw.target + "." + tw.member + ": " + e.Message); }
            }
            return applied;
        }

        private static bool Set(GameObject go, string component, TweakMember mem, object value)
        {
            if (component == "GameObject") { if (go == null) return false; go.SetActive((bool)value); return true; }
            var type = TypeOf(component); if (type == null) return false;
            object target = null;
            if (type == typeof(RenderSettings)) target = null;
            else { if (go == null) return false; target = go.GetComponent(type); if (target == null) return false; }
            const BindingFlags F = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            var f = type.GetField(mem.Name, F);
            if (f != null && !f.IsInitOnly && !f.IsLiteral) { f.SetValue(f.IsStatic ? null : target, value); return true; }
            var p = type.GetProperty(mem.Name, F);
            if (p != null && p.CanWrite) { p.SetValue(p.GetMethod != null && p.GetMethod.IsStatic ? null : target, value); return true; }
            return false;
        }
    }

    /// <summary>Applies the enabled mods' tweaks a moment after every scene has loaded (the game's own Start() calls run first).</summary>
    public class TweakRuntime : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded += (s, mode) => { if (!MapEditorSession.Active && mode == LoadSceneMode.Single) new GameObject("TweakRuntime").AddComponent<TweakRuntime>(); }; }

        private IEnumerator Start() { yield return null; yield return null; ApplyAll(); Destroy(gameObject); }

        public static int ApplyAll()
        {
            var list = new List<TweakOverride>();
            foreach (var mod in ModStore.List()) if (mod.Enabled && mod.Manifest.tweaks != null) list.AddRange(mod.Manifest.tweaks);
            int n = TweakEngine.Apply(list);
            if (n > 0) Debug.Log("[Tweaks] " + n + " change(s) applied.");
            return n;
        }
    }
}
