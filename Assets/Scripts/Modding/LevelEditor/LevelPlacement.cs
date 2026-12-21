using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    public enum RefKind { None, Door, Window, Exit, Item, ItemSpawn, Object, Notebook, Npc, Spawn }
    public struct PlacedRef { public RefKind kind; public int index; public bool Valid => kind != RefKind.None; public static PlacedRef None => default; }

    /// <summary>Placing, picking, moving, rotating and deleting everything that is not a room cell. Pure functions over LevelData
    /// (like LevelStudio's placement tools). Every method returns an error string, or null when it worked.</summary>
    public static class LevelPlacement
    {
        public static LDir Opposite(LDir d) => (LDir)(((int)d + 2) % 4);

        /// <summary>Nearest edge of the cell under a world point (the edge the tap is closest to).</summary>
        public static void EdgeAt(Vector3 w, out LInt2 cell, out LDir dir, out float distance)
        {
            cell = LevelOps.CellOf(w);
            float fx = w.x / LevelOps.CellSize - cell.x, fz = w.z / LevelOps.CellSize - cell.z;
            float n = 1f - fz, e = 1f - fx, s = fz, wv = fx, m = Mathf.Min(Mathf.Min(n, e), Mathf.Min(s, wv));
            dir = m == n ? LDir.North : m == e ? LDir.East : m == s ? LDir.South : LDir.West;
            distance = m * LevelOps.CellSize;
        }

        private static bool SameEdge(LInt2 a, LDir ad, LInt2 b, LDir bd)
        {
            if (ad == LDir.Null || bd == LDir.Null) return false;
            return (a == b && ad == bd) || (a + LevelOps.DirVec[(int)ad] == b && Opposite(ad) == bd);
        }

        private static void ClearEdge(LevelData d, LInt2 p, LDir dir)
        {
            d.doors.RemoveAll(o => SameEdge(o.position, o.direction, p, dir));
            d.windows.RemoveAll(o => SameEdge(o.position, o.direction, p, dir));
            d.exits.RemoveAll(o => SameEdge(o.position, o.direction, p, dir));
        }

        // ------------------------------------------------------------------ place
        public static string PlaceEdge(LevelData d, ContentDef c, LInt2 cell, LDir dir)
        {
            if (!LevelOps.HasCell(d, cell)) return "Place it on a room's wall.";
            var other = cell + LevelOps.DirVec[(int)dir]; bool otherHas = LevelOps.HasCell(d, other);
            if (c.id == "exit")
            {
                if (otherHas) return "An exit goes on the outer wall of the level.";
                if (LevelOps.RoomAt(d, cell) != 1) return "Exits must open from the hall.";
                ClearEdge(d, cell, dir); d.exits.Add(new LExit { type = "exit", position = cell, direction = dir }); return null;
            }
            if (!otherHas) return "Doors and windows go between two cells.";
            if (c.id == "window" && LevelOps.RoomAt(d, cell) == LevelOps.RoomAt(d, other)) return "A window needs a wall: put it between two rooms.";
            ClearEdge(d, cell, dir);
            if (c.id == "window") d.windows.Add(new LWindow { position = cell, direction = dir });
            else d.doors.Add(new LDoor { prefab = c.id, position = cell, direction = dir, roomId = LevelOps.RoomAt(d, cell) });
            return null;
        }

        public static string PlaceCell(LevelData d, ContentDef c, LInt2 cell)
        {
            if (!LevelOps.HasCell(d, cell)) return "Place it inside a room.";
            if (c.category == "notebooks")
            {
                if (d.tileObjects.Exists(o => o.prefab == "notebook" && o.position == cell)) return "There is already a notebook here.";
                d.tileObjects.Add(new LTileObject { prefab = "notebook", position = cell }); return null;
            }
            d.npcs.RemoveAll(n => n.npc == c.id);          // one of each, like the game
            d.npcs.Add(new LNpc { npc = c.id, position = cell }); return null;
        }

        public static string PlaceFree(LevelData d, ContentDef c, Vector3 w, float yaw)
        {
            var cell = LevelOps.CellOf(w); ushort room = LevelOps.RoomAt(d, cell);
            if (room == 0) return "Place it inside a room.";
            int count = d.items.Count + d.itemSpawns.Count + d.objects.Count;
            if (count >= LevelOps.MaxObjects / 2) return "Too many objects.";
            if (c.category == "items")
            {
                if (c.id == "random") d.itemSpawns.Add(new LItemSpawn { roomId = room, position = new Vector2(w.x, w.z), weight = 50 });
                else d.items.Add(new LItem { roomId = room, item = c.id, position = new Vector2(w.x, w.z) });
            }
            else d.objects.Add(new LObject { roomId = room, prefab = c.id, position = new Vector3(w.x, LevelContent.BaseY(c.id), w.z), rotation = Quaternion.Euler(0, yaw, 0) });
            return null;
        }

        public static string PlaceSpawn(LevelData d, LInt2 cell, LDir dir)
        {
            if (!LevelOps.HasCell(d, cell)) return "Place it inside a room.";
            d.spawnPoint = new Vector3(LevelOps.CellCenter(cell).x, 4f, LevelOps.CellCenter(cell).z); d.spawnDirection = dir == LDir.Null ? LDir.North : dir; return null;
        }

        // ------------------------------------------------------------------ pick
        public static PlacedRef Pick(LevelData d, Vector3 w)
        {
            var cell = LevelOps.CellOf(w); var best = PlacedRef.None; float bestD = float.MaxValue;
            void Try(RefKind k, int i, float dist, float radius) { if (dist <= radius && dist < bestD) { bestD = dist; best = new PlacedRef { kind = k, index = i }; } }
            float Dxz(Vector3 a) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(w.x, w.z));
            for (int i = 0; i < d.items.Count; i++) Try(RefKind.Item, i, Dxz(new Vector3(d.items[i].position.x, 0, d.items[i].position.y)), 4f);
            for (int i = 0; i < d.itemSpawns.Count; i++) Try(RefKind.ItemSpawn, i, Dxz(new Vector3(d.itemSpawns[i].position.x, 0, d.itemSpawns[i].position.y)), 4f);
            for (int i = 0; i < d.objects.Count; i++) { var def = LevelContent.Get(d.objects[i].prefab); Try(RefKind.Object, i, Dxz(d.objects[i].position), Mathf.Max(def != null ? Mathf.Max(def.size.x, def.size.z) * 0.5f : 2f, 2.5f)); }
            for (int i = 0; i < d.tileObjects.Count; i++) if (d.tileObjects[i].position == cell) Try(RefKind.Notebook, i, Dxz(LevelOps.CellCenter(cell)), 8f);
            for (int i = 0; i < d.npcs.Count; i++) if (d.npcs[i].position == cell) Try(RefKind.Npc, i, Dxz(LevelOps.CellCenter(cell)), 8f);
            if (LevelOps.CellOf(d.spawnPoint) == cell) Try(RefKind.Spawn, 0, Dxz(LevelOps.CellCenter(cell)) + 2f, 8f);
            if (best.Valid) return best;
            EdgeAt(w, out var ec, out var ed, out float dist);
            if (dist > 3.5f) return best;
            for (int i = 0; i < d.doors.Count; i++) if (SameEdge(d.doors[i].position, d.doors[i].direction, ec, ed)) return new PlacedRef { kind = RefKind.Door, index = i };
            for (int i = 0; i < d.windows.Count; i++) if (SameEdge(d.windows[i].position, d.windows[i].direction, ec, ed)) return new PlacedRef { kind = RefKind.Window, index = i };
            for (int i = 0; i < d.exits.Count; i++) if (SameEdge(d.exits[i].position, d.exits[i].direction, ec, ed)) return new PlacedRef { kind = RefKind.Exit, index = i };
            return best;
        }

        /// <summary>World position of a placed thing (for the selection box).</summary>
        public static Vector3 PositionOf(LevelData d, PlacedRef r)
        {
            switch (r.kind)
            {
                case RefKind.Door: return Edge(d.doors[r.index].position, d.doors[r.index].direction);
                case RefKind.Window: return Edge(d.windows[r.index].position, d.windows[r.index].direction);
                case RefKind.Exit: return Edge(d.exits[r.index].position, d.exits[r.index].direction);
                case RefKind.Item: return new Vector3(d.items[r.index].position.x, 0, d.items[r.index].position.y);
                case RefKind.ItemSpawn: return new Vector3(d.itemSpawns[r.index].position.x, 0, d.itemSpawns[r.index].position.y);
                case RefKind.Object: return new Vector3(d.objects[r.index].position.x, 0f, d.objects[r.index].position.z);
                case RefKind.Notebook: return LevelOps.CellCenter(d.tileObjects[r.index].position);
                case RefKind.Npc: return LevelOps.CellCenter(d.npcs[r.index].position);
                case RefKind.Spawn: return LevelOps.CellCenter(LevelOps.CellOf(d.spawnPoint));
            }
            return Vector3.zero;
        }

        public static Vector3 Edge(LInt2 cell, LDir dir)
        {
            var c = LevelOps.CellCenter(cell); var v = LevelOps.DirVec[(int)dir];
            return c + new Vector3(v.x, 0, v.z) * (LevelOps.CellSize * 0.5f);
        }

        // ------------------------------------------------------------------ delete / move / rotate
        public static bool Valid(LevelData d, PlacedRef r)
        {
            switch (r.kind)
            {
                case RefKind.Door: return r.index < d.doors.Count; case RefKind.Window: return r.index < d.windows.Count; case RefKind.Exit: return r.index < d.exits.Count;
                case RefKind.Item: return r.index < d.items.Count; case RefKind.ItemSpawn: return r.index < d.itemSpawns.Count; case RefKind.Object: return r.index < d.objects.Count;
                case RefKind.Notebook: return r.index < d.tileObjects.Count; case RefKind.Npc: return r.index < d.npcs.Count; case RefKind.Spawn: return true;
            }
            return false;
        }

        public static string Delete(LevelData d, PlacedRef r)
        {
            if (!Valid(d, r)) return "Nothing selected.";
            switch (r.kind)
            {
                case RefKind.Door: d.doors.RemoveAt(r.index); break; case RefKind.Window: d.windows.RemoveAt(r.index); break; case RefKind.Exit: d.exits.RemoveAt(r.index); break;
                case RefKind.Item: d.items.RemoveAt(r.index); break; case RefKind.ItemSpawn: d.itemSpawns.RemoveAt(r.index); break; case RefKind.Object: d.objects.RemoveAt(r.index); break;
                case RefKind.Notebook: d.tileObjects.RemoveAt(r.index); break; case RefKind.Npc: d.npcs.RemoveAt(r.index); break;
                case RefKind.Spawn: return "The player start can't be deleted, only moved.";
            }
            return null;
        }

        /// <summary>Moves a placed thing to a new world point. Returns the new ref (indices can change) or an error.</summary>
        public static string Move(LevelData d, ref PlacedRef r, Vector3 w)
        {
            if (!Valid(d, r)) return "Nothing selected.";
            var cell = LevelOps.CellOf(w); string err;
            switch (r.kind)
            {
                case RefKind.Item: case RefKind.ItemSpawn: case RefKind.Object:
                    {
                        ushort room = LevelOps.RoomAt(d, cell); if (room == 0) return "Move it inside a room.";
                        if (r.kind == RefKind.Item) { d.items[r.index].position = new Vector2(w.x, w.z); d.items[r.index].roomId = room; }
                        else if (r.kind == RefKind.ItemSpawn) { d.itemSpawns[r.index].position = new Vector2(w.x, w.z); d.itemSpawns[r.index].roomId = room; }
                        else { d.objects[r.index].position = new Vector3(w.x, d.objects[r.index].position.y, w.z); d.objects[r.index].roomId = room; }
                        return null;
                    }
                case RefKind.Notebook:
                    if (!LevelOps.HasCell(d, cell)) return "Move it inside a room.";
                    if (d.tileObjects.Exists(o => o.position == cell)) return "There is already a notebook here.";
                    d.tileObjects[r.index].position = cell; return null;
                case RefKind.Npc:
                    if (!LevelOps.HasCell(d, cell)) return "Move it inside a room."; d.npcs[r.index].position = cell; return null;
                case RefKind.Spawn: return PlaceSpawn(d, cell, d.spawnDirection);
                default:
                    {
                        EdgeAt(w, out var ec, out var ed, out _);
                        string id = r.kind == RefKind.Window ? "window" : r.kind == RefKind.Exit ? "exit" : d.doors[r.index].prefab;
                        var backup = JsonUtility.ToJson(d);
                        var oldDoor = r.kind == RefKind.Door ? d.doors[r.index] : null; var oldWin = r.kind == RefKind.Window ? d.windows[r.index] : null; var oldEx = r.kind == RefKind.Exit ? d.exits[r.index] : null;
                        if (oldDoor != null) d.doors.Remove(oldDoor); if (oldWin != null) d.windows.Remove(oldWin); if (oldEx != null) d.exits.Remove(oldEx);
                        err = PlaceEdge(d, LevelContent.Get(id), ec, ed);
                        if (err != null)
                        {
                            if (oldDoor != null) d.doors.Add(oldDoor); if (oldWin != null) d.windows.Add(oldWin); if (oldEx != null) d.exits.Add(oldEx);
                            return err;
                        }
                        r = r.kind == RefKind.Door ? new PlacedRef { kind = RefKind.Door, index = d.doors.Count - 1 } : r.kind == RefKind.Window ? new PlacedRef { kind = RefKind.Window, index = d.windows.Count - 1 } : new PlacedRef { kind = RefKind.Exit, index = d.exits.Count - 1 };
                        return null;
                    }
            }
        }

        public static string Rotate(LevelData d, PlacedRef r)
        {
            if (!Valid(d, r)) return "Nothing selected.";
            switch (r.kind)
            {
                case RefKind.Object: d.objects[r.index].rotation = d.objects[r.index].rotation * Quaternion.Euler(0, 90, 0); return null;
                case RefKind.Spawn: d.spawnDirection = (LDir)(((int)d.spawnDirection + 1) % 4); return null;
                default: return "This can't be rotated (move it to another wall instead).";
            }
        }

        /// <summary>Counts used by the play check and the status line.</summary>
        public static string PlayCheck(LevelData d)
        {
            if (d.exits.Count == 0) return "Place at least one exit (Doors > EX) on the outer wall of the hall.";
            if (!LevelOps.HasCell(d, LevelOps.CellOf(d.spawnPoint))) return "Place the player start (Doors > SP) inside a room.";
            return null;
        }
    }
}
