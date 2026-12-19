using System;

namespace Pepeyo.Modding
{
    /// <summary>mod.json at the root of a mod .zip. JSON + PNG only, never code.</summary>
    [Serializable]
    public class ModManifest
    {
        public string id;                 // [a-z0-9_-]{3,40}
        public string name;
        public string version = "1.0.0";
        public string author;
        public string description;
        public string[] dependencies = new string[0];
        public SpriteOverride[] spriteOverrides = new SpriteOverride[0];       // global: every entity using that sprite
        public PropertyOverride[] propertyOverrides = new PropertyOverride[0]; // on existing entities
        public EntityDef[] entities = new EntityDef[0];                        // new entities (duplicates of existing ones)
        public LogicRule[] logic = new LogicRule[0];                           // event -> conditions -> actions
        public MapPatch[] mapPatches = new MapPatch[0];                        // changes to the school map (Map Editor)
    }

    [Serializable]
    public class SpriteOverride
    {
        public string target;   // original sprite name, e.g. "Baldi_Slap0000"
        public string file;     // path inside the mod, e.g. "sprites/Baldi_Slap0000.png"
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
        public string key, value;         // set_property / log
        public bool hasPosition;          // true: use x,y,z
        public float x, y, z;
        public string atEntity;           // alternative to x,y,z: position of this entity
        public float offsetX, offsetY, offsetZ;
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

    /// <summary>Closed catalogs: what the Logic Creator offers and what the interpreter accepts.</summary>
    public static class LogicSchema
    {
        public static readonly string[] Events =
        {
            GameEvents.GameStart, GameEvents.EntitySpawned, GameEvents.EntityDespawned, GameEvents.NotebookCollected,
            GameEvents.SpoopMode, GameEvents.FinaleMode, GameEvents.ExitReached,
        };
        public const string CondNotebooks = "notebooks_at_least", CondChance = "chance", CondEntityExists = "entity_exists", CondProperty = "property_compare";
        public static readonly string[] Conditions = { CondNotebooks, CondChance, CondEntityExists, CondProperty };
        public const string ActSpawn = "spawn_entity", ActSetProperty = "set_property", ActTeleport = "teleport", ActDespawn = "despawn_entity", ActLog = "log";
        public static readonly string[] Actions = { ActSpawn, ActSetProperty, ActTeleport, ActDespawn, ActLog };
        public static readonly string[] Ops = { "==", "!=", ">=", "<=", ">", "<" };

        // Templates that exist in the school scene (ids from the Assign Entity IDs tool). Phase 4 replaces this with catalog.json.
        private static readonly string[] FallbackEntities = { "Baldi", "Playtime", "Principal", "Bully", "FirstPrize", "Crafters", "Sweep" };
        /// <summary>Characters that can be duplicated: from catalog.json when it exists, otherwise a built-in list.</summary>
        public static string[] BaseEntities => AssetCatalog.TemplateIds() ?? FallbackEntities;

        public static readonly string[] BaldiKeys =
        {
            "BaldiScript.speed", "BaldiScript.baseTime", "BaldiScript.baldiSpeedScale", "BaldiScript.angerRate",
            "BaldiScript.angerRateRate", "BaldiScript.angerFrequency", "BaldiScript.vibrationDistance",
        };

        public static string[] KeysFor(string entity)
        {
            var fromCatalog = AssetCatalog.KeysFor(entity);
            if (fromCatalog != null) return fromCatalog;
            return entity != null && entity.StartsWith("Baldi") ? BaldiKeys : new string[0];
        }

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
                case CondNotebooks: return "notebooks collected >=";
                case CondChance: return "random chance (%)";
                case CondEntityExists: return "entity exists";
                case CondProperty: return "property compare";
                case ActSpawn: return "spawn entity";
                case ActSetProperty: return "set property";
                case ActTeleport: return "teleport entity";
                case ActDespawn: return "despawn entity";
                case ActLog: return "write to log";
                default: return technical;
            }
        }
    }
}
