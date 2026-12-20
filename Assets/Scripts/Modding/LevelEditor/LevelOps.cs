using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Everything that reads/changes a LevelData grid. Mirrors the cell logic of LevelStudio's EditorLevelData.</summary>
    public static class LevelOps
    {
        public const float CellSize = 10f;            // same as the game and LevelStudio: 1 cell = 10 units
        public const int MinSize = 5, MaxSize = 100, MaxRooms = 255, MaxObjects = 2000;
        public static readonly LInt2[] DirVec = { new LInt2(0, 1), new LInt2(1, 0), new LInt2(0, -1), new LInt2(-1, 0), new LInt2(0, 0) };
        public static readonly LWall[] DirBit = { LWall.North, LWall.East, LWall.South, LWall.West, LWall.None };

        public static LevelData New(int sx = 50, int sz = 50)
        {
            var d = new LevelData();
            Resize(d, sx, sz, true);
            d.rooms.Add(new LRoom { roomType = "hall", name = "", textures = new LTextures("null", "null", "null") });   // room 1 = the hall, like LevelStudio's rooms[0]
            return d;
        }

        public static int Index(LevelData d, int x, int z) => x * d.sizeZ + z;
        public static bool InBounds(LevelData d, int x, int z) => x >= 0 && z >= 0 && x < d.sizeX && z < d.sizeZ;
        public static bool InBounds(LevelData d, LInt2 p) => InBounds(d, p.x, p.z);

        public static void Resize(LevelData d, int sx, int sz, bool fresh = false)
        {
            sx = Mathf.Clamp(sx, MinSize, MaxSize); sz = Mathf.Clamp(sz, MinSize, MaxSize);
            int n = sx * sz;
            var w = new byte[n]; var r = new ushort[n]; var c = new byte[n];
            var e = new bool[n]; var ev = new bool[n]; var s = new bool[n]; var ex = new bool[n];
            if (!fresh && d.walls != null)
                for (int x = 0; x < Mathf.Min(sx, d.sizeX); x++)
                    for (int z = 0; z < Mathf.Min(sz, d.sizeZ); z++)
                    {
                        int o = Index(d, x, z), q = x * sz + z;
                        w[q] = d.walls[o]; r[q] = d.roomIds[o]; c[q] = d.coverage[o];
                        e[q] = d.entitySafe[o]; ev[q] = d.eventSafe[o]; s[q] = d.secret[o]; ex[q] = d.excludedFromRoomGroup[o];
                    }
            d.sizeX = sx; d.sizeZ = sz;
            d.walls = w; d.roomIds = r; d.coverage = c; d.entitySafe = e; d.eventSafe = ev; d.secret = s; d.excludedFromRoomGroup = ex;
        }

        // ---- cells
        public static ushort RoomAt(LevelData d, LInt2 p) => InBounds(d, p) ? d.roomIds[Index(d, p.x, p.z)] : (ushort)0;
        public static bool HasCell(LevelData d, LInt2 p) => RoomAt(d, p) != 0;
        public static LWall WallsAt(LevelData d, LInt2 p) => InBounds(d, p) ? (LWall)d.walls[Index(d, p.x, p.z)] : LWall.None;
        public static LRoom Room(LevelData d, ushort id) => id >= 1 && id <= d.rooms.Count ? d.rooms[id - 1] : null;

        public static void SetCellRoom(LevelData d, LInt2 p, ushort roomId)
        {
            if (!InBounds(d, p)) return;
            d.roomIds[Index(d, p.x, p.z)] = roomId;
            RebuildWallsAround(d, p);
        }

        /// <summary>A wall exists on every side of a cell whose neighbour is a different room (or empty) - LevelStudio's UpdateCell.</summary>
        public static void RebuildWall(LevelData d, LInt2 p)
        {
            if (!InBounds(d, p)) return;
            int i = Index(d, p.x, p.z); ushort me = d.roomIds[i];
            if (me == 0) { d.walls[i] = 0; return; }
            byte w = 0;
            for (int k = 0; k < 4; k++)
                if (RoomAt(d, p + DirVec[k]) != me) w |= (byte)DirBit[k];
            d.walls[i] = w;
        }

        public static void RebuildWallsAround(LevelData d, LInt2 p)
        {
            RebuildWall(d, p);
            for (int k = 0; k < 4; k++) RebuildWall(d, p + DirVec[k]);
        }

        public static void RebuildAllWalls(LevelData d)
        {
            for (int x = 0; x < d.sizeX; x++) for (int z = 0; z < d.sizeZ; z++) RebuildWall(d, new LInt2(x, z));
        }

        /// <summary>Paint a rectangle with a room (the brush tool). Returns the cells changed.</summary>
        public static int PaintRect(LevelData d, LInt2 a, LInt2 b, ushort roomId)
        {
            int x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), z0 = Mathf.Min(a.z, b.z), z1 = Mathf.Max(a.z, b.z), n = 0;
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                if (InBounds(d, x, z)) { d.roomIds[Index(d, x, z)] = roomId; n++; }
            for (int x = x0 - 1; x <= x1 + 1; x++) for (int z = z0 - 1; z <= z1 + 1; z++) RebuildWall(d, new LInt2(x, z));
            return n;
        }

        public static int EraseRect(LevelData d, LInt2 a, LInt2 b)
        {
            int n = PaintRect(d, a, b, 0);
            RemoveOrphans(d);
            return n;
        }

        public static ushort AddRoom(LevelData d, LRoom r)
        {
            if (d.rooms.Count >= MaxRooms) return 0;
            d.rooms.Add(r); return (ushort)d.rooms.Count;
        }

        /// <summary>Delete a room (never the hall): its cells become empty and ids above it shift down, like LevelStudio.</summary>
        public static bool RemoveRoom(LevelData d, ushort id)
        {
            if (id <= 1 || id > d.rooms.Count) return false;
            for (int i = 0; i < d.roomIds.Length; i++)
            {
                if (d.roomIds[i] == id) d.roomIds[i] = 0;
                else if (d.roomIds[i] > id) d.roomIds[i]--;
            }
            d.rooms.RemoveAt(id - 1);
            d.items.RemoveAll(o => o.roomId == id); d.itemSpawns.RemoveAll(o => o.roomId == id); d.objects.RemoveAll(o => o.roomId == id);
            foreach (var l in new List<LItem>(d.items)) if (l.roomId > id) l.roomId--;
            foreach (var l in d.itemSpawns) if (l.roomId > id) l.roomId--;
            foreach (var l in d.objects) if (l.roomId > id) l.roomId--;
            foreach (var l in d.doors) { if (l.roomId == id) l.roomId = 0; else if (l.roomId > id) l.roomId--; }
            d.areas.RemoveAll(a => a.roomId == id); foreach (var a in d.areas) if (a.roomId > id) a.roomId--;
            RebuildAllWalls(d); RemoveOrphans(d);
            return true;
        }

        /// <summary>Drops rooms (never the hall) that no longer own a single cell, like LevelStudio does after a paint/erase.</summary>
        public static void PruneEmptyRooms(LevelData d)
        {
            var used = new bool[d.rooms.Count + 1];
            foreach (var r in d.roomIds) if (r < used.Length) used[r] = true;
            for (int id = d.rooms.Count; id >= 2; id--) if (!used[id]) RemoveRoom(d, (ushort)id);
        }

        /// <summary>Removes things that sit on cells that no longer exist.</summary>
        public static void RemoveOrphans(LevelData d)
        {
            d.doors.RemoveAll(o => !HasCell(d, o.position) && !HasCell(d, o.position + DirVec[(int)o.direction % 4]));
            d.windows.RemoveAll(o => !HasCell(d, o.position) && !HasCell(d, o.position + DirVec[(int)o.direction % 4]));
            d.lights.RemoveAll(o => !HasCell(d, o.position));
            d.npcs.RemoveAll(o => !HasCell(d, o.position));
            d.tileObjects.RemoveAll(o => !HasCell(d, o.position));
            d.posters.RemoveAll(o => !HasCell(d, o.position));
            d.exits.RemoveAll(o => !HasCell(d, o.position));
        }

        // ---- coordinates
        public static Vector3 CellCenter(LInt2 p) => new Vector3(p.x * CellSize + CellSize * 0.5f, 0f, p.z * CellSize + CellSize * 0.5f);
        public static LInt2 CellOf(Vector3 w) => new LInt2(Mathf.FloorToInt(w.x / CellSize), Mathf.FloorToInt(w.z / CellSize));

        public static Vector3 SpawnPoint(LevelData d)
        {
            for (int i = d.exits.Count - 1; i >= 0; i--)
                if (d.exits[i].isSpawn) return CellCenter(d.exits[i].position) + Vector3.up * 5f;
            return d.spawnPoint;
        }

        // ---- validation (used by Save and by the mod validator)
        public static string Validate(LevelData d)
        {
            if (d == null) return "Empty level.";
            if (d.sizeX < MinSize || d.sizeZ < MinSize || d.sizeX > MaxSize || d.sizeZ > MaxSize) return "Level size must be " + MinSize + "-" + MaxSize + ".";
            int n = d.sizeX * d.sizeZ;
            if (d.walls == null || d.walls.Length != n || d.roomIds == null || d.roomIds.Length != n || d.coverage == null || d.coverage.Length != n) return "Level grid is corrupt.";
            foreach (var a in new[] { d.entitySafe?.Length, d.eventSafe?.Length, d.secret?.Length, d.excludedFromRoomGroup?.Length }) if (a != n) return "Level grid is corrupt.";
            if (d.rooms == null || d.rooms.Count < 1 || d.rooms.Count > MaxRooms) return "A level needs 1-" + MaxRooms + " rooms (room 1 is the hall).";
            foreach (var r in d.roomIds) if (r > d.rooms.Count) return "A cell points at a room that does not exist.";
            int objs = d.items.Count + d.itemSpawns.Count + d.objects.Count + d.lights.Count + d.doors.Count + d.windows.Count + d.npcs.Count + d.tileObjects.Count + d.posters.Count;
            if (objs > MaxObjects) return "Too many objects in the level (max " + MaxObjects + ").";
            return null;
        }
    }
}
