using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Pepeyo.Modding
{
    public struct PropertyInfoEntry
    {
        public string Key;      // "BaldiScript.speed"
        public string Label;
        public string Group;
        public Type Type;
        public float Min, Max;
        public bool HostEditableInGame;
    }

    /// <summary>
    /// Reflection-based access to [Expose] members. One API for the Studio inspector,
    /// the mod interpreter (SetProperty) and the room settings panel.
    /// Keys are "ComponentType.member". Needs link.xml (Assets/link.xml) so IL2CPP/WebGL keeps them.
    /// </summary>
    public static class ExposedProperties
    {
        private class Member
        {
            public MemberInfo Info; public Type Type; public ExposeAttribute Attr; public string Key;
        }

        private static readonly Dictionary<Type, List<Member>> cache = new Dictionary<Type, List<Member>>();
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static List<Member> MembersOf(Type t)
        {
            if (cache.TryGetValue(t, out var list)) return list;
            list = new List<Member>();
            foreach (var f in t.GetFields(Flags))
            {
                var a = f.GetCustomAttribute<ExposeAttribute>();
                if (a != null) list.Add(new Member { Info = f, Type = f.FieldType, Attr = a, Key = t.Name + "." + f.Name });
            }
            foreach (var p in t.GetProperties(Flags))
            {
                var a = p.GetCustomAttribute<ExposeAttribute>();
                if (a != null && p.CanRead && p.CanWrite) list.Add(new Member { Info = p, Type = p.PropertyType, Attr = a, Key = t.Name + "." + p.Name });
            }
            cache[t] = list;
            return list;
        }

        /// <summary>Lists every exposed property on all components of the object.</summary>
        public static List<PropertyInfoEntry> List(GameObject go)
        {
            var result = new List<PropertyInfoEntry>();
            foreach (var c in go.GetComponents<MonoBehaviour>())
                if (c != null) AddType(result, c.GetType());
            return result;
        }

        /// <summary>
        /// Exposed properties of the script that drives an entity kind ("Baldi" -> BaldiScript), without needing an instance.
        /// The Studio uses it so a stale catalog.json never hides properties added later.
        /// </summary>
        public static List<PropertyInfoEntry> ListForKind(string kind)
        {
            var result = new List<PropertyInfoEntry>();
            if (string.IsNullOrEmpty(kind)) return result;
            try
            {
                var t = typeof(ExposedProperties).Assembly.GetType(kind + "Script");
                if (t != null) AddType(result, t);
            }
            catch (Exception e) { Debug.LogWarning("[Modding] " + e.Message); }
            return result;
        }

        private static void AddType(List<PropertyInfoEntry> result, Type type)
        {
            foreach (var m in MembersOf(type))
                result.Add(new PropertyInfoEntry
                {
                    Key = m.Key, Label = m.Attr.Label ?? m.Info.Name, Group = m.Attr.Group ?? type.Name,
                    Type = m.Type, Min = m.Attr.Min, Max = m.Attr.Max, HostEditableInGame = m.Attr.HostEditableInGame
                });
        }

        public static bool TryGet(GameObject go, string key, out object value)
        {
            value = null;
            if (!Find(go, key, out var comp, out var m)) return false;
            value = m.Info is FieldInfo f ? f.GetValue(comp) : ((PropertyInfo)m.Info).GetValue(comp);
            return true;
        }

        /// <summary>Sets a value, converting from JSON-friendly types (double, long, string, bool).</summary>
        public static bool TrySet(GameObject go, string key, object value)
        {
            if (!Find(go, key, out var comp, out var m)) return false;
            if (!Convert(value, m.Type, m.Attr, out var converted)) return false;
            if (m.Info is FieldInfo f) f.SetValue(comp, converted); else ((PropertyInfo)m.Info).SetValue(comp, converted);
            var id = go.GetComponent<EntityId>();
            EventBus.Publish(new GameEvent(GameEvents.PropertyChanged, id != null ? id.Id : null, id != null ? id.Kind : null, go.transform.position,
                new Dictionary<string, object> { { "key", key }, { "value", converted } }));
            return true;
        }

        private static bool Find(GameObject go, string key, out MonoBehaviour comp, out Member member)
        {
            comp = null; member = null;
            if (go == null || string.IsNullOrEmpty(key)) return false;
            foreach (var c in go.GetComponents<MonoBehaviour>())
            {
                if (c == null) continue;
                foreach (var m in MembersOf(c.GetType()))
                    if (m.Key == key) { comp = c; member = m; return true; }
            }
            return false;
        }

        private static bool Convert(object v, Type target, ExposeAttribute a, out object result)
        {
            result = null;
            try
            {
                if (target == typeof(float)) result = Mathf.Clamp(System.Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture), a.Min, a.Max);
                else if (target == typeof(int)) result = (int)Mathf.Clamp(System.Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture), a.Min, a.Max);
                else if (target == typeof(bool)) result = System.Convert.ToBoolean(v);
                else if (target == typeof(string)) result = System.Convert.ToString(v);
                else if (target == typeof(Vector3) && v is Vector3 vec) result = vec;
                else if (target == typeof(Color) && v is Color col) result = col;
                else return false;
                return true;
            }
            catch { return false; }
        }
    }
}
