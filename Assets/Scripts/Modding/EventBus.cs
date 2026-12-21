using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Data carried by every event. Args hold optional extra values (e.g. "count").</summary>
    public struct GameEvent
    {
        public string Name;          // see GameEvents constants
        public string EntityId;      // stable id of the entity involved (may be null)
        public string Kind;          // entity kind, e.g. "Baldi"
        public Vector3 Position;     // world position, if relevant
        public Dictionary<string, object> Args;

        public GameEvent(string name, string entityId = null, string kind = null, Vector3 position = default, Dictionary<string, object> args = null)
        {
            Name = name; EntityId = entityId; Kind = kind; Position = position; Args = args;
        }
    }

    /// <summary>
    /// Central event hub. Gameplay scripts publish; the mod runtime, multiplayer and
    /// (later) the Logic Creator interpreter subscribe. Scripts never call each other for this.
    /// Handlers are isolated: one throwing never blocks the others.
    /// </summary>
    public static class EventBus
    {
        private static readonly Dictionary<string, List<Action<GameEvent>>> handlers = new Dictionary<string, List<Action<GameEvent>>>();
        private static readonly List<Action<GameEvent>> anyHandlers = new List<Action<GameEvent>>();

        /// <summary>Subscribe to one event name.</summary>
        public static void Subscribe(string eventName, Action<GameEvent> handler)
        {
            if (string.IsNullOrEmpty(eventName) || handler == null) return;
            if (!handlers.TryGetValue(eventName, out var list)) handlers[eventName] = list = new List<Action<GameEvent>>();
            if (!list.Contains(handler)) list.Add(handler);
        }

        public static void Unsubscribe(string eventName, Action<GameEvent> handler)
        {
            if (eventName != null && handlers.TryGetValue(eventName, out var list)) list.Remove(handler);
        }

        /// <summary>Subscribe to every event (logging, network replication, mod interpreter).</summary>
        public static void SubscribeAll(Action<GameEvent> handler)
        {
            if (handler != null && !anyHandlers.Contains(handler)) anyHandlers.Add(handler);
        }

        public static void UnsubscribeAll(Action<GameEvent> handler) => anyHandlers.Remove(handler);

        public static void Publish(GameEvent e)
        {
            if (string.IsNullOrEmpty(e.Name)) return;
            if (handlers.TryGetValue(e.Name, out var list))
            {
                // copy: handlers may (un)subscribe while running
                var snapshot = list.ToArray();
                for (int i = 0; i < snapshot.Length; i++) Invoke(snapshot[i], e);
            }
            if (anyHandlers.Count > 0)
            {
                var snapshot = anyHandlers.ToArray();
                for (int i = 0; i < snapshot.Length; i++) Invoke(snapshot[i], e);
            }
        }

        public static void Publish(string name, string entityId = null, string kind = null, Vector3 position = default)
            => Publish(new GameEvent(name, entityId, kind, position));

        private static void Invoke(Action<GameEvent> h, GameEvent e)
        {
            try { h(e); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>Drop every subscriber. Called on domain reload / scene reset.</summary>
        public static void Clear() { handlers.Clear(); anyHandlers.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();
    }

    /// <summary>Closed catalog of event names (the Logic Creator will list exactly these).</summary>
    public static class GameEvents
    {
        public const string GameStart = "game.start";                // the school scene finished loading
        public const string EntitySpawned = "entity.spawned";        // an EntityId became active
        public const string EntityDespawned = "entity.despawned";
        public const string NotebookCollected = "notebook.collected"; // Args["count"] = total
        public const string SpoopMode = "game.spoop_mode";            // Baldi & friends appear
        public const string FinaleMode = "game.finale_mode";
        public const string ExitReached = "game.exit_reached";
        public const string GameOver = "game.over";
        public const string PropertyChanged = "property.changed";     // Args["key"], Args["value"]
        public const string ItemCollected = "item.collected";         // Args["item"] = item id
        public const string DoorOpened = "door.opened";               // EntityId = the door
        public const string KeyPressed = "input.key";                 // rule param = key name
        public const string PlayerNear = "player.near";               // rule onEntity comes within rule param units
        public const string Signal = "signal";                        // sent by the send_signal action
        public const string VarChanged = "variable.changed";
        public const string ProjectileHit = "projectile.hit";         // EntityId = who was hit
        public const string ItemUsed = "item.used";                  // a mod item was used; rule param = item name
        public const string MenuOpened = "menu.opened";               // a scene without the school loaded
        public const string Timer = "game.timer";                     // every 5 s of play (published by the mod runtime)
    }
}
