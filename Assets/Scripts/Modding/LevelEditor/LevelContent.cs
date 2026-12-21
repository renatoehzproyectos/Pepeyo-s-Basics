using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pepeyo.Modding
{
    public enum PlaceKind { Edge, Cell, Free, Spawn }

    /// <summary>One thing the editor can place (a "tool" in the top row of its category).</summary>
    public class ContentDef
    {
        public string id, category, code, name, sprite; public PlaceKind kind; public Color color = Color.gray; public Vector3 size = new Vector3(3, 5, 3);
        public int itemNumber;      // items: the number GameControllerScript.CollectItem expects
        public ContentDef(string cat, string id, string code, string name, PlaceKind k, Color c, string sprite = null, Vector3? size = null, int item = 0)
        { category = cat; this.id = id; this.code = code; this.name = name; kind = k; color = c; this.sprite = sprite; if (size.HasValue) this.size = size.Value; itemNumber = item; }
    }

    public static class LevelContent
    {
        // category ids = the tiles of the left column
        public static readonly string[] Categories = { "rooms", "doors", "items", "notebooks", "npcs", "objects" };
        public static string CategoryCode(string c) { switch (c) { case "rooms": return "RM"; case "doors": return "DR"; case "items": return "IT"; case "notebooks": return "NB"; case "npcs": return "NPC"; default: return "OBJ"; } }
        public static string CategoryName(string c) { switch (c) { case "rooms": return "Rooms"; case "doors": return "Doors"; case "items": return "Items"; case "notebooks": return "Notebooks"; case "npcs": return "Characters"; default: return "Objects"; } }

        public static readonly List<ContentDef> All = new List<ContentDef>
        {
            // doors: Edge = sits on the wall between two cells (or on the outer wall, for the exit)
            new ContentDef("doors", "door",        "D",   "Door",          PlaceKind.Edge, new Color(0.55f, 0.33f, 0.1f),  null, new Vector3(5, 10, 1)),
            new ContentDef("doors", "facultydoor", "FD",  "Faculty door",  PlaceKind.Edge, new Color(0.35f, 0.2f, 0.1f),   null, new Vector3(5, 10, 1)),
            new ContentDef("doors", "swingdoor",   "SW",  "Swinging door", PlaceKind.Edge, new Color(0.6f, 0.4f, 0.2f),    null, new Vector3(10, 10, 1)),
            new ContentDef("doors", "window",      "WN",  "Window",        PlaceKind.Edge, new Color(0.5f, 0.8f, 1f, 0.5f),null, new Vector3(10, 10, 1)),
            new ContentDef("doors", "exit",        "EX",  "Exit",          PlaceKind.Edge, new Color(0.1f, 0.8f, 0.2f),    "ExitSign", new Vector3(10, 10, 1)),
            new ContentDef("doors", "spawn",       "SP",  "Player start",  PlaceKind.Spawn,new Color(0.2f, 0.4f, 1f),      null, new Vector3(3, 6, 3)),
            // items (numbers = GameControllerScript item ids)
            new ContentDef("items", "Pickup_EnergyFlavoredZestyBar", "ZB", "Energy Zesty Bar", PlaceKind.Free, Color.yellow, "EnergyFlavoredZestyBar", null, 1),
            new ContentDef("items", "Pickup_YellowDoorLock", "YL", "Yellow Door Lock", PlaceKind.Free, Color.yellow, "YellowDoorLock", null, 2),
            new ContentDef("items", "Pickup_Key", "KY", "Key", PlaceKind.Free, Color.yellow, "Key", null, 3),
            new ContentDef("items", "Pickup_BSODA", "BS", "BSODA", PlaceKind.Free, Color.cyan, "BSODA", null, 4),
            new ContentDef("items", "Pickup_Quarter", "Q", "Quarter", PlaceKind.Free, Color.gray, "Quarter", null, 5),
            new ContentDef("items", "Pickup_Tape", "TP", "Tape", PlaceKind.Free, Color.gray, "Tape", null, 6),
            new ContentDef("items", "Pickup_AlarmClock", "AC", "Alarm Clock", PlaceKind.Free, Color.red, "AlarmClockItem", null, 7),
            new ContentDef("items", "Pickup_WD-3D", "WD", "WD-3D", PlaceKind.Free, Color.white, "wd_nosquee", null, 8),
            new ContentDef("items", "Pickup_SafetyScissors", "SC", "Safety Scissors", PlaceKind.Free, Color.red, "SafetyScissors", null, 9),
            new ContentDef("items", "Pickup_BigBoots", "BB", "Big Boots", PlaceKind.Free, Color.black, "BootsIcon", null, 10),
            new ContentDef("items", "Pickup_Teleporter", "TL", "Teleporter", PlaceKind.Free, Color.magenta, "TeleporterIcon", null, 11),
            new ContentDef("items", "random", "?", "Random item spot", PlaceKind.Free, Color.green, "Quarter"),
            // notebooks
            new ContentDef("notebooks", "notebook", "NB", "Notebook", PlaceKind.Cell, Color.green, "_nbGreen"),
            // characters (one of each: the game has exactly one)
            new ContentDef("npcs", "baldi",      "BA", "Baldi",          PlaceKind.Cell, Color.white, "Baldi_Wave0000"),
            new ContentDef("npcs", "principal",  "PR", "Principal",      PlaceKind.Cell, Color.gray,  "Principal"),
            new ContentDef("npcs", "playtime",   "PL", "Playtime",       PlaceKind.Cell, Color.magenta, null),
            new ContentDef("npcs", "crafters",   "AC", "Arts & Crafters",PlaceKind.Cell, Color.red,   "Crafters_Normal"),
            new ContentDef("npcs", "sweep",      "GS", "Gotta Sweep",    PlaceKind.Cell, Color.blue,  "Gotta Sweep Sprite"),
            new ContentDef("npcs", "firstprize", "1P", "1st Prize",      PlaceKind.Cell, Color.cyan,  "1PR_0"),
            new ContentDef("npcs", "bully",      "BU", "It's a Bully",   PlaceKind.Cell, Color.yellow,"bully_final"),
            // objects: copies of the School's own furniture (found by name when you press PLAY)
            new ContentDef("objects", "Locker",        "LK", "Locker",        PlaceKind.Free, new Color(0.3f, 0.5f, 0.8f),  null, new Vector3(3, 8, 3)),
            new ContentDef("objects", "Desk",          "DK", "Teacher desk",  PlaceKind.Free, new Color(0.6f, 0.4f, 0.2f),  null, new Vector3(6, 4, 3)),
            new ContentDef("objects", "StudentDesk",   "SD", "Student desk",  PlaceKind.Free, new Color(0.8f, 0.6f, 0.3f),  null, new Vector3(3, 3, 3)),
            new ContentDef("objects", "Chair",         "CH", "Chair",         PlaceKind.Free, new Color(0.5f, 0.3f, 0.1f),  null, new Vector3(2, 3, 2)),
            new ContentDef("objects", "LunchTable",    "LT", "Lunch table",   PlaceKind.Free, new Color(0.7f, 0.7f, 0.7f),  null, new Vector3(10, 3, 4)),
            new ContentDef("objects", "BSODAMachine",  "BM", "BSODA machine", PlaceKind.Free, new Color(0.2f, 0.4f, 0.9f),  null, new Vector3(4, 8, 3)),
            new ContentDef("objects", "ZestyMachine",  "ZM", "Zesty machine", PlaceKind.Free, new Color(0.9f, 0.5f, 0.1f),  null, new Vector3(4, 8, 3)),
        };

        /// <summary>Height of the object's centre above the floor, as in the School (lockers 4, chairs 1...).</summary>
        public static float BaseY(string id)
        {
            switch (id) { case "Locker": case "BSODAMachine": case "ZestyMachine": return 4f; case "Desk": case "LunchTable": return 1.5f; case "StudentDesk": return 2f; default: return 1f; }
        }

        /// <summary>Icon of the LevelStudio set (Resources/ModIcons/Studio) for a category or a thing; null = none.</summary>
        public static string CategoryIcon(string c)
        {
            switch (c) { case "rooms": return "room_hall"; case "doors": return "door_standard"; case "items": return "itemspawn"; case "notebooks": return "activity_notebook"; case "npcs": return "npc_baldi"; default: return "object_desk"; }
        }

        public static string IconName(ContentDef c)
        {
            switch (c.id)
            {
                case "door": return "door_standard"; case "facultydoor": return "structure_facultyonlydoor"; case "swingdoor": return "door_swinging"; case "window": return "window_standard";
                case "exit": return "exit_elevator"; case "spawn": return "spawnpoint_tool"; case "random": return "itemspawn"; case "notebook": return "activity_notebook";
                case "baldi": return "npc_baldi"; case "principal": return "npc_principal"; case "playtime": return "npc_playtime"; case "crafters": return "npc_crafters";
                case "sweep": return "npc_sweep"; case "firstprize": return "npc_prize"; case "bully": return "npc_bully";
                case "Locker": return "object_locker"; case "Desk": return "object_desk"; case "StudentDesk": return "bulkobject_chairdesk"; case "Chair": return "object_chair";
                case "LunchTable": return "object_cafeteriatable"; case "BSODAMachine": return "object_bsodamachine"; case "ZestyMachine": return "object_zestymachine";
            }
            return null;
        }

        public static ContentDef Get(string id) => All.FirstOrDefault(c => c.id == id);
        public static List<ContentDef> In(string category) => All.Where(c => c.category == category).ToList();

        // ---- sprites from the Asset Library (catalog + AssetLibraryData), with a null result when there is no art
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public static Sprite SpriteOf(ContentDef c)
        {
            if (c == null || string.IsNullOrEmpty(c.sprite)) return null;
            if (sprites.TryGetValue(c.sprite, out var s)) return s;
            int i = AssetCatalog.IndexOfSprite(c.sprite);
            return sprites[c.sprite] = i >= 0 ? AssetCatalog.SpriteAt(i) : null;
        }
    }
}
