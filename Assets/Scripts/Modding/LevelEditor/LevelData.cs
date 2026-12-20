using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    // Port of LevelStudio's EditorLevelData / PlusStudioLevelFormat, reshaped so Unity's JsonUtility can store it
    // (no 2D arrays, no dictionaries, no polymorphism). Everything is plain data: JSON only, never code.

    public enum LDir { North = 0, East = 1, South = 2, West = 3, Null = 4 }

    [Flags] public enum LWall { None = 0, North = 1, East = 2, South = 4, West = 8 }

    [Serializable] public struct LInt2 
    {
        public int x, z;
        public LInt2(int x, int z) { this.x = x; this.z = z; }
        public static LInt2 operator +(LInt2 a, LInt2 b) => new LInt2(a.x + b.x, a.z + b.z);
        public static LInt2 operator -(LInt2 a, LInt2 b) => new LInt2(a.x - b.x, a.z - b.z);
        public static bool operator ==(LInt2 a, LInt2 b) => a.x == b.x && a.z == b.z;
        public static bool operator !=(LInt2 a, LInt2 b) => !(a == b);
        public override bool Equals(object o) => o is LInt2 v && v == this;
        public override int GetHashCode() => x * 73856093 ^ z * 19349663;
        public override string ToString() => x + "," + z;
    }

    [Serializable] public class LTextures { public string floor = "null", wall = "null", ceiling = "null"; 
        public LTextures() { }
        public LTextures(LTextures o) { floor = o.floor; wall = o.wall; ceiling = o.ceiling; }
        public LTextures(string f, string w, string c) { floor = f; wall = w; ceiling = c; } }

    [Serializable] public class LActivity { public string type; public Vector3 position; public LDir direction = LDir.North; }

    [Serializable] public class LRoom
    {
        public string roomType = "hall";      // hall, class, faculty, office, closet, library, lightbulb room ... (see LevelCatalog)
        public string name = "";
        public LTextures textures = new LTextures();
        public LActivity activity;            // null = none
        public int minItemValue, maxItemValue;
    }

    [Serializable] public class LItem { public ushort roomId; public string item; public Vector2 position; }
    [Serializable] public class LItemSpawn { public ushort roomId; public Vector2 position; public int weight = 50; }
    [Serializable] public class LObject { public ushort roomId; public string prefab; public Vector3 position; public Quaternion rotation = Quaternion.identity; }
    [Serializable] public class LLight { public string prefab = "light"; public LInt2 position; public Color color = Color.white; public int strength = 10; public int group; }
    [Serializable] public class LDoor { public string prefab = "door"; public LInt2 position; public LDir direction = LDir.North; public ushort roomId; }
    [Serializable] public class LWindow { public string prefab = "window"; public LInt2 position; public LDir direction = LDir.North; }
    [Serializable] public class LWallDecor { public string prefab; public LInt2 position; public LDir direction = LDir.North; }   // posters, wall objects
    [Serializable] public class LTileObject { public string prefab; public LInt2 position; public LDir direction = LDir.Null; }
    [Serializable] public class LExit { public string type = "elevator"; public LInt2 position; public LDir direction = LDir.North; public bool isSpawn; }
    [Serializable] public class LNpc { public string npc; public LInt2 position; }
    [Serializable] public class LStructureData { public string prefab = ""; public LInt2 position; public LDir direction = LDir.Null; public int data; }
    [Serializable] public class LStructure { public string type; public List<LStructureData> data = new List<LStructureData>(); }
    [Serializable] public class LWeighted { public string id; public int weight = 50; }

    /// <summary>A rectangular painted area (what the room brush creates). Cells are the source of truth; areas remember the rect for handles.</summary>
    [Serializable] public class LArea { public string type = "rect"; public LInt2 origin; public LInt2 size; public ushort roomId; }

    [Serializable]
    public class LevelData
    {
        public int version = 1;
        public string id = "level1";
        public string title = "WIP";

        // grid: flat arrays, index = x * sizeZ + z (same order as LevelStudio's files)
        public int sizeX = 50, sizeZ = 50;
        public byte[] walls;              // LWall bits (what LevelStudio calls Cell.walls)
        public ushort[] roomIds;          // 0 = empty (outside), 1+ = index into rooms + 1
        public byte[] coverage;           // PlusCellCoverage bits
        public bool[] entitySafe, eventSafe, secret, excludedFromRoomGroup;

        public List<LRoom> rooms = new List<LRoom>();
        public List<LArea> areas = new List<LArea>();
        public List<LLight> lights = new List<LLight>();
        public List<LDoor> doors = new List<LDoor>();
        public List<LWindow> windows = new List<LWindow>();
        public List<LExit> exits = new List<LExit>();
        public List<LItem> items = new List<LItem>();
        public List<LItemSpawn> itemSpawns = new List<LItemSpawn>();
        public List<LObject> objects = new List<LObject>();
        public List<LTileObject> tileObjects = new List<LTileObject>();
        public List<LWallDecor> posters = new List<LWallDecor>();
        public List<LStructure> structures = new List<LStructure>();
        public List<LNpc> npcs = new List<LNpc>();

        public Vector3 spawnPoint = new Vector3(5f, 5f, 5f);
        public LDir spawnDirection = LDir.North;
        public float timeLimit;
        public int seed;
        public bool usesMap = true;
        public Color minLightColor = Color.black;
        public int lightMode = 2;         // 0 additive, 1 greatest, 2 cumulative
        public float initialRandomEventGap = 30f, minRandomEventGap = 45f, maxRandomEventGap = 180f;
        public List<string> randomEvents = new List<string>();
    }
}
