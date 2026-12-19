using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Stable identity for an entity or map object. Id is assigned once by the editor tool
    /// (Pepeyo/Modding/Assign Entity IDs) and then saved in the scene/prefab; it never changes at runtime.
    /// Spawned mod entities (e.g. "BaldiClone") get their id from the mod definition.
    /// </summary>
    [DisallowMultipleComponent]
    public class EntityId : MonoBehaviour
    {
        [SerializeField] private string id;      // unique instance id, e.g. "Baldi", "Notebook_03"
        [SerializeField] private string kind;    // type/prefab id, e.g. "Baldi", "Notebook"
        [SerializeField] private bool isEntity;  // true = NPC/character, false = static map object

        public string Id => id;
        public string Kind => string.IsNullOrEmpty(kind) ? id : kind;
        public bool IsEntity => isEntity;

        private static readonly Dictionary<string, EntityId> registry = new Dictionary<string, EntityId>();
        public static IEnumerable<EntityId> All => registry.Values;

        public static EntityId Find(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return null;
            registry.TryGetValue(entityId, out var e);
            return e != null ? e : null;
        }

        /// <summary>Used by the mod runtime when it spawns an entity.</summary>
        public void Configure(string newId, string newKind, bool entity)
        {
            if (isActiveAndEnabled) Unregister();
            id = newId; kind = newKind; isEntity = entity;
            if (isActiveAndEnabled) Register();
        }

        private void OnEnable() => Register();
        private void OnDisable() => Unregister();

        private void Register()
        {
            if (string.IsNullOrEmpty(id)) return;
            if (registry.TryGetValue(id, out var other) && other != null && other != this)
            {
                Debug.LogWarning("[Modding] Duplicate EntityId '" + id + "' on " + name + " and " + other.name);
                return;
            }
            registry[id] = this;
            EventBus.Publish(GameEvents.EntitySpawned, id, Kind, transform.position);
        }

        private void Unregister()
        {
            if (string.IsNullOrEmpty(id)) return;
            if (registry.TryGetValue(id, out var cur) && cur == this)
            {
                registry.Remove(id);
                EventBus.Publish(GameEvents.EntityDespawned, id, Kind, transform.position);
            }
        }

        public void EditorSetup(string newId, string newKind, bool entity) { id = newId; kind = newKind; isEntity = entity; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => registry.Clear();
    }
}
