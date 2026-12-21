using System.Collections.Generic;
using System.Linq;

namespace Pepeyo.Modding
{
    public class RoomTypeDef
    {
        public string id, code, name; public LTextures textures;
        public string icon => "room_" + id;      // Resources/ModIcons/Studio/room_*
        public RoomTypeDef(string id, string code, string name, string floor, string wall, string ceiling)
        { this.id = id; this.code = code; this.name = name; textures = new LTextures(floor, wall, ceiling); }
    }

    /// <summary>What the editor can place. Room ids and defaults follow LevelStudio (hall, class, faculty, office, closet, cafeteria, library),
    /// using the School's own materials (ids = Material/SchoolhouseMaterials file names).</summary>
    public static class LevelCatalog
    {
        public const string DefaultFloor = "TileFloor", DefaultWall = "WhiteBrickWall", DefaultCeiling = "Ceiling";

        public static readonly List<RoomTypeDef> Rooms = new List<RoomTypeDef>
        {
            new RoomTypeDef("hall",      "H",  "Hall",      "TileFloor",      "WhiteBrickWall",      "Ceiling"),
            new RoomTypeDef("class",     "C",  "Classroom", "Carpet",         "WhiteBrickWall",      "Ceiling"),
            new RoomTypeDef("faculty",   "F",  "Faculty",   "Carpet",         "WhiteBrickWall",      "Ceiling"),
            new RoomTypeDef("office",    "O",  "Office",    "Carpet",         "WhiteBrickWall",      "Ceiling"),
            new RoomTypeDef("closet",    "CL", "Closet",    "Dark_TileFloor", "Dark_WhiteBrickWall", "Dark_Ceiling"),
            new RoomTypeDef("cafeteria", "DR", "Cafeteria", "TileFloor",      "WhiteBrickWall",      "Ceiling"),
            new RoomTypeDef("library",   "LB", "Library",   "Carpet",         "WhiteBrickWall",      "Ceiling"),
        };

        public static RoomTypeDef Room(string id) => Rooms.FirstOrDefault(r => r.id == id) ?? Rooms[0];

        /// <summary>Texture id to draw: the room's own if set, else its type default.</summary>
        public static string Resolve(LRoom r, string kind)
        {
            var def = Room(r.roomType).textures;
            string v = kind == "floor" ? r.textures.floor : kind == "wall" ? r.textures.wall : r.textures.ceiling;
            string d = kind == "floor" ? def.floor : kind == "wall" ? def.wall : def.ceiling;
            return string.IsNullOrEmpty(v) || v == "null" ? d : v;
        }
    }
}
