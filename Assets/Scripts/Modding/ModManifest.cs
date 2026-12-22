using System;
using System.Collections.Generic;

namespace Pepeyo.Modding
{
    /// <summary>mod.json at the root of a mod .zip. JSON + PNG only, never code.</summary>
    [Serializable]
    public class ModManifest
    {
        public int formatVersion = 3;     // 3 = + levels. 1 = sprites/properties/entities/logic/map (old mods still load), 2 = + sounds, new events/conditions/actions
        public string id;                 // [a-z0-9_-]{3,40}
        public string name;
        public string version = "1.0.0";
        public string author;
        public string description;
        public string[] dependencies = new string[0];
        public SpriteOverride[] spriteOverrides = new SpriteOverride[0];       // global: every entity using that sprite
        public SoundOverride[] soundOverrides = new SoundOverride[0];          // global: every place that plays that clip (.wav only)
        public PropertyOverride[] propertyOverrides = new PropertyOverride[0]; // on existing entities, objects, the Player
        public EntityDef[] entities = new EntityDef[0];                        // new entities (duplicates of existing ones)
        public LogicRule[] logic = new LogicRule[0];                           // event -> conditions -> actions
        public MapPatch[] mapPatches = new MapPatch[0];                        // changes to the school map (Map Editor)
        public TweakOverride[] tweaks = new TweakOverride[0];                  // changes to anything in the game (Studio > GAME)
        public LevelData[] levels = new LevelData[0];                          // levels built from scratch (Level Editor, port of LevelStudio)
    }

    [Serializable]
    public class SpriteOverride
    {
        public string target;   // original sprite name, e.g. "Baldi_Slap0000"
        public string file;     // path inside the mod, e.g. "sprites/Baldi_Slap0000.png"
    }

    [Serializable]
    public class SoundOverride
    {
        public string target;   // original clip name, e.g. "BAL_Slap"
        public string file;     // path inside the mod, e.g. "sounds/BAL_Slap.wav"
    }

    [Serializable]
    public class PropertyOverride
    {
        public string entity;   // EntityId, e.g. "Baldi"
        public string key;      // e.g. "BaldiScript.baldiSpeedScale"
        public string value;
    }

    /// <summary>A new entity: a copy of an existing one with its own id, sprites and properties.</summary>
    [Serializable]
    public class EntityDef
    {
        public string id;                 // e.g. "BaldiClone"
        public string baseEntity;         // template EntityId, e.g. "Baldi"
        public SpriteOverride[] spriteOverrides = new SpriteOverride[0];       // only for this entity
        public SoundOverride[] soundOverrides = new SoundOverride[0];          // only for this entity (its voice, steps, ...)
        public PropertyOverride[] propertyOverrides = new PropertyOverride[0]; // entity field unused here
    }

    [Serializable]
    public class LogicRule
    {
        public string id;                 // unique inside the mod
        public string name;
        public bool enabled = true;
        public bool once;                 // run only the first time per game
        public string on;                 // event name (GameEvents)
        public string onEntity;           // optional: only when the event concerns this entity id
        public string param;              // key name / distance / signal / variable / projectile tag (depends on 'on')
        public float cooldown;            // seconds before the rule can run again
        public LogicCondition[] conditions = new LogicCondition[0];
        public LogicAction[] actions = new LogicAction[0];
    }

    [Serializable]
    public class LogicCondition
    {
        public string type;               // LogicSchema.Conditions
        public string entity, key, op, value;
    }

    [Serializable]
    public class LogicAction
    {
        public string type;               // LogicSchema.Actions
        public string entity;             // entity def id (spawn) / entity id (others)
        public string key, value;         // set_property (key/value) / log, show_message, play_sound, give_item (value)
        public float amount;              // show_message: seconds; play_sound: volume 0-1; lock_door: seconds; collect_notebook: how many
        public bool hasPosition;          // true: use x,y,z
        public float x, y, z;
        public string atEntity;           // alternative to x,y,z: position of this entity
        public float offsetX, offsetY, offsetZ;
        public string color;              // #RRGGBB (bar, tint)
        public string[] files;            // extra PNG frames (cutscene, projectile)
    }

    /// <summary>A change to one object of the map, found by its hierarchy path (see MapPath). Values are world-space.</summary>
    [Serializable]
    public class MapPatch
    {
        public string scene = "School";
        public string path;               // e.g. "Environment/Objects/Locker#3"
        public bool move; public float x, y, z;
        public bool rotate; public float rx, ry, rz;
        public int active = -1;           // -1 untouched, 0 hide, 1 show
        public bool blockAI;              // add a carving NavMeshObstacle so Baldi and co. path around it
    }

    public class InstalledMod
    {
        public ModManifest Manifest;
        public string Folder;
        public bool Enabled;
    }

    /// <summary>What the Logic Creator offers and what the interpreter accepts (closed catalogs, data only).</summary>
    public static class LogicSchema
    {
        public static readonly string[] Events =
        {
            GameEvents.GameStart, GameEvents.EntitySpawned, GameEvents.EntityDespawned, GameEvents.NotebookCollected,
            GameEvents.SpoopMode, GameEvents.FinaleMode, GameEvents.ExitReached,
            GameEvents.ItemCollected, GameEvents.DoorOpened, GameEvents.Timer,
            GameEvents.KeyPressed, GameEvents.PlayerNear, GameEvents.Signal, GameEvents.VarChanged, GameEvents.ProjectileHit,
            GameEvents.ItemUsed, GameEvents.MenuOpened,
        };
        public const string CondNotebooks = "notebooks_at_least", CondChance = "chance", CondEntityExists = "entity_exists", CondProperty = "property_compare",
            CondItem = "has_item", CondSeconds = "seconds_at_least",
            CondVariable = "variable_compare", CondDistance = "distance_below", CondPressed = "pressed_recently", CondModItem = "has_mod_item";
        public const string ActJump = "jump", ActDrive = "drive", ActBar = "show_bar", ActButton = "show_button", ActGiveModItem = "give_mod_item",
            ActPickup = "place_pickup", ActCutscene = "play_cutscene", ActScreen = "screen_effect", ActCatch = "set_catch";
        public const string ActWait = "wait", ActSetVar = "set_variable", ActAddVar = "add_variable", ActSignal = "send_signal", ActText = "show_text",
            ActImage = "show_image", ActHide = "hide_hud", ActFlash = "screen_flash", ActShake = "camera_shake", ActZoom = "camera_zoom", ActFog = "set_fog",
            ActMusic = "play_music", ActStopMusic = "stop_music", ActTween = "animate_entity", ActPush = "push", ActFreeze = "freeze", ActShoot = "shoot", ActEndGame = "end_game";
        public static readonly string[] Tweens = { "scale", "spin", "bob" };
        public static readonly string[] Conditions = { CondNotebooks, CondChance, CondEntityExists, CondProperty, CondItem, CondSeconds, CondVariable, CondDistance, CondPressed, CondModItem };
        public const string ActSpawn = "spawn_entity", ActSetProperty = "set_property", ActTeleport = "teleport", ActDespawn = "despawn_entity", ActLog = "log",
            ActMessage = "show_message", ActSound = "play_sound", ActItem = "give_item", ActNotebook = "collect_notebook", ActLock = "lock_door", ActUnlock = "unlock_door";
        public static readonly string[] Actions = { ActSpawn, ActSetProperty, ActTeleport, ActDespawn, ActMessage, ActSound, ActItem, ActNotebook, ActLock, ActUnlock, ActLog,
            ActWait, ActSetVar, ActAddVar, ActSignal, ActText, ActImage, ActHide, ActFlash, ActShake, ActZoom, ActFog, ActMusic, ActStopMusic, ActTween, ActPush, ActFreeze, ActShoot, ActEndGame,
            ActJump, ActDrive, ActBar, ActButton, ActGiveModItem, ActPickup, ActCutscene, ActScreen, ActCatch };
        public static readonly string[] Ops = { "==", "!=", ">=", "<=", ">", "<" };

        /// <summary>Item ids of GameControllerScript.CollectItem (index = id; 0 = empty slot).</summary>
        public static readonly string[] Items =
        {
            "(empty)", "Energy Zesty Bar", "Yellow Door Lock", "Key", "BSODA", "Quarter", "Tape", "Alarm Clock", "WD-3D", "Safety Scissors", "Big Boots", "Teleporter",
        };
        public static string ItemName(string idOrName)
        {
            if (int.TryParse(idOrName, out var i) && i > 0 && i < Items.Length) return Items[i];
            return string.IsNullOrEmpty(idOrName) ? "(none)" : idOrName;
        }

        // Templates that exist in the school scene (ids from the Assign Entity IDs tool). catalog.json replaces this list when present.
        private static readonly string[] FallbackEntities = { "Baldi", "Playtime", "Principal", "Bully", "FirstPrize", "Crafters", "Sweep" };
        private static readonly string[] AgentKinds = { "Baldi", "Playtime", "FirstPrize", "Sweep", "Bully", "Principal" };
        public const string PlayerId = "Player";

        /// <summary>Characters that can be duplicated: from catalog.json when it exists, otherwise a built-in list.</summary>
        public static string[] BaseEntities => AssetCatalog.TemplateIds() ?? FallbackEntities;

        /// <summary>Ids a mod can target (set a property, teleport, ...). Characters, map objects and the player.</summary>
        public static string[] TargetIds(bool characters, bool objects)
        {
            var list = new List<string>();
            if (characters) list.Add(PlayerId);
            var d = AssetCatalog.Data;
            if (AssetCatalog.Loaded)
                foreach (var e in d.entities) if ((e.isEntity && characters) || (!e.isEntity && objects)) if (!list.Contains(e.id)) list.Add(e.id);
            if (!AssetCatalog.Loaded && characters) foreach (var f in FallbackEntities) if (!list.Contains(f)) list.Add(f);
            return list.ToArray();
        }

        public static bool IsObject(string entityId) { var e = AssetCatalog.Entity(entityId); return e != null && !e.isEntity; }

        public struct PropMeta { public string Key, Label, Group, Type, Value; public float Min, Max; public bool Limited => Min > -1e8f || Max < 1e8f; }

        /// <summary>Everything one entity can be tuned with: catalog data first, then live reflection (so an old catalog never hides new properties).</summary>
        public static List<PropMeta> PropertiesOf(string entityId)
        {
            var list = new List<PropMeta>(); var seen = new HashSet<string>();
            var ce = AssetCatalog.Entity(entityId);
            string kind = ce != null ? ce.kind : entityId;
            if (ce != null)
                foreach (var p in ce.properties)
                    if (seen.Add(p.key)) list.Add(new PropMeta { Key = p.key, Label = p.label, Group = p.group, Type = p.type, Value = p.value, Min = p.min, Max = p.max });
            foreach (var p in ExposedProperties.ListForKind(kind))
                if (seen.Add(p.Key))
                    list.Add(new PropMeta { Key = p.Key, Label = p.Label, Group = p.Group, Type = TypeName(p.Type), Value = "", Min = float.IsInfinity(p.Min) ? -1e9f : p.Min, Max = float.IsInfinity(p.Max) ? 1e9f : p.Max });
            bool agent = ce != null ? Array.IndexOf(ce.components ?? new string[0], "NavMeshAgent") >= 0 : Array.IndexOf(AgentKinds, kind) >= 0;
            if (agent && seen.Add(ModSpeedScale.Key))
                list.Add(new PropMeta { Key = ModSpeedScale.Key, Label = "Speed multiplier", Group = "Movement", Type = "float", Value = "1", Min = 0f, Max = 10f });
            return list;
        }

        public static string[] KeysFor(string entity)
        {
            var l = PropertiesOf(entity); var r = new string[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = l[i].Key;
            return r;
        }

        public static PropMeta? Meta(string entity, string key)
        {
            foreach (var p in PropertiesOf(entity)) if (p.Key == key) return p;
            return null;
        }

        private static string TypeName(Type t) =>
            t == typeof(float) ? "float" : t == typeof(int) ? "int" : t == typeof(bool) ? "bool" : t == typeof(string) ? "string" : t == typeof(UnityEngine.Vector3) ? "vector3" : t == typeof(UnityEngine.Color) ? "color" : t.Name;

        public static string Label(string technical)
        {
            switch (technical)
            {
                case GameEvents.GameStart: return "the game starts";
                case GameEvents.EntitySpawned: return "an entity appears";
                case GameEvents.EntityDespawned: return "an entity disappears";
                case GameEvents.NotebookCollected: return "a notebook is collected";
                case GameEvents.SpoopMode: return "Baldi's chase begins";
                case GameEvents.FinaleMode: return "the finale begins";
                case GameEvents.ExitReached: return "an exit is reached";
                case GameEvents.ItemCollected: return "an item is picked up";
                case GameEvents.DoorOpened: return "a door opens";
                case GameEvents.Timer: return "every 5 seconds";
                case CondNotebooks: return "notebooks collected >=";
                case CondChance: return "random chance (%)";
                case CondEntityExists: return "entity exists";
                case CondProperty: return "property compare";
                case CondItem: return "player holds item";
                case CondSeconds: return "seconds since start >=";
                case ActSpawn: return "spawn entity";
                case ActSetProperty: return "set property";
                case ActTeleport: return "teleport entity";
                case ActDespawn: return "despawn entity";
                case ActMessage: return "show message";
                case ActSound: return "play sound";
                case ActItem: return "give item";
                case ActNotebook: return "collect notebook";
                case ActLock: return "lock door";
                case ActUnlock: return "unlock door";
                case ActLog: return "write to log";
                case GameEvents.KeyPressed: return "a key is pressed";
                case GameEvents.PlayerNear: return "the player gets close";
                case GameEvents.Signal: return "a signal is received";
                case GameEvents.VarChanged: return "a variable changes";
                case GameEvents.ProjectileHit: return "a projectile hits someone";
                case CondVariable: return "variable compare";
                case CondDistance: return "distance is below";
                case ActWait: return "wait";
                case ActSetVar: return "set variable";
                case ActAddVar: return "add to variable";
                case ActSignal: return "send signal";
                case ActText: return "show permanent text";
                case ActImage: return "show image";
                case ActHide: return "hide text or image";
                case ActFlash: return "screen flash";
                case ActShake: return "camera shake";
                case ActZoom: return "camera zoom";
                case ActFog: return "set fog";
                case ActMusic: return "play looping music";
                case ActStopMusic: return "stop music";
                case ActTween: return "animate entity";
                case ActPush: return "push / dash";
                case ActFreeze: return "freeze character";
                case ActShoot: return "shoot projectile";
                case ActEndGame: return "end the game";
                case GameEvents.ItemUsed: return "a mod item is used";
                case GameEvents.MenuOpened: return "a menu opens";
                case CondPressed: return "key pressed just now";
                case CondModItem: return "player holds mod item";
                case ActJump: return "jump";
                case ActDrive: return "drive like a car";
                case ActBar: return "show bar";
                case ActButton: return "show touch button";
                case ActGiveModItem: return "give mod item";
                case ActPickup: return "place mod item";
                case ActCutscene: return "play cutscene";
                case ActScreen: return "screen shader";
                case ActCatch: return "Baldi catch on/off";
                default: return technical;
            }
        }

        /// <summary>One-line explanation used by the in-game guide.</summary>
        public static string Help(string technical)
        {
            switch (technical)
            {
                case GameEvents.GameStart: return "Fires once when the school scene is ready.";
                case GameEvents.EntitySpawned: return "Fires when a character or object becomes active. Filter with 'only for entity'.";
                case GameEvents.EntityDespawned: return "Fires when a character or object is switched off or removed.";
                case GameEvents.NotebookCollected: return "Fires every time the player takes a notebook.";
                case GameEvents.SpoopMode: return "Fires when Baldi starts the chase (after the first notebook).";
                case GameEvents.FinaleMode: return "Fires when the escape sequence starts.";
                case GameEvents.ExitReached: return "Fires when the player reaches an exit.";
                case GameEvents.ItemCollected: return "Fires when the player picks up an item.";
                case GameEvents.DoorOpened: return "Fires when a door opens. Filter with 'only for entity' (Door_01...).";
                case GameEvents.Timer: return "Fires every 5 seconds of play. Combine with 'random chance' for random events.";
                case CondNotebooks: return "True when the player has at least N notebooks.";
                case CondChance: return "True N% of the time.";
                case CondEntityExists: return "True while that entity is active in the school.";
                case CondProperty: return "Compares a property of an entity (for example Baldi's speed).";
                case CondItem: return "True when the player carries that item in any slot.";
                case CondSeconds: return "True once the game has run for N seconds.";
                case ActSpawn: return "Creates one of this mod's copy characters.";
                case ActSetProperty: return "Changes a property of any character, object or the player.";
                case ActTeleport: return "Moves an entity to coordinates or to another entity.";
                case ActDespawn: return "Removes a character this mod created.";
                case ActMessage: return "Shows text on screen for a few seconds.";
                case ActSound: return "Plays a game sound or a .wav from this mod.";
                case ActItem: return "Puts an item in the player's inventory.";
                case ActNotebook: return "Counts a notebook as collected (events and HUD update).";
                case ActLock: return "Locks a door for some seconds.";
                case ActUnlock: return "Unlocks a door.";
                case ActLog: return "Writes a line to the log (debugging).";
                case GameEvents.KeyPressed: return "Fires when the player presses the chosen keyboard key.";
                case GameEvents.PlayerNear: return "Fires when the player comes within a distance of the chosen entity.";
                case GameEvents.Signal: return "Fires when any rule sends this signal. Use it to chain rules.";
                case GameEvents.VarChanged: return "Fires when a variable gets a new value.";
                case GameEvents.ProjectileHit: return "Fires when something shot by a rule hits a character.";
                case CondVariable: return "Compares one of your variables with a number.";
                case CondDistance: return "True when two entities are closer than N units.";
                case ActWait: return "Delays the actions that come after it.";
                case ActSetVar: return "Stores a number (health, coins, phase...).";
                case ActAddVar: return "Adds to a number. Use a negative value to subtract.";
                case ActSignal: return "Runs the rules that wait for this signal.";
                case ActText: return "Text that stays on screen. {name} shows a variable.";
                case ActImage: return "Shows a PNG from this mod on screen.";
                case ActHide: return "Removes a text or image by its id.";
                case ActFlash: return "Flashes the screen with a color that fades out.";
                case ActShake: return "Shakes the camera.";
                case ActZoom: return "Changes the field of view (negative zooms in).";
                case ActFog: return "Turns on colored fog, or off.";
                case ActMusic: return "Loops a game sound or mod .wav.";
                case ActStopMusic: return "Stops the looping music started by a rule.";
                case ActTween: return "Resizes, spins or bounces a sprite. Value 0 stops it.";
                case ActPush: return "Moves an entity quickly away from someone, or forward.";
                case ActFreeze: return "Stops a walking character for some seconds.";
                case ActShoot: return "Throws a PNG forward (player) or at the player (others).";
                case ActEndGame: return "Triggers the game over.";
                case GameEvents.ItemUsed: return "Fires when the player uses an item you created.";
                case GameEvents.MenuOpened: return "Fires on the main menu and other non-school screens.";
                case CondPressed: return "True if the key was pressed in the last N seconds (timing windows).";
                case CondModItem: return "True when the player carries your item.";
                case ActJump: return "Makes the player or a character hop.";
                case ActDrive: return "Accelerates and turns toward a target. Speed 0 stops. Sends the signal wall_bump.";
                case ActBar: return "A bar that follows a variable (health, energy...).";
                case ActButton: return "A screen button that counts as pressing a key.";
                case ActGiveModItem: return "Creates your item (name and icon) in the inventory.";
                case ActPickup: return "Puts your item in the world to be picked up.";
                case ActCutscene: return "Full-screen PNG frames with sound. Enter skips. Sends the signal cutscene_end.";
                case ActScreen: return "Grayscale, invert, glitch, bloom, posterize, pixelate or tint. Strength 0 stops.";
                case ActCatch: return "Off: touching Baldi no longer ends the game (for health systems).";
                default: return "";
            }
        }
    }
}
