using System.Buffers.Binary;
using System.Numerics;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The game's MINIMAP of a Palace field, in world units (RE_FINDINGS §64; the offline twin is database\tools\roadmap.py):
///   <c>EN\FIELD\PANEL\ROADMAP\ROADMAP.TBL</c> a container: roadmap.bin = 16-byte FIELD ROWS {s16 major, u8 minor, u8 div,
///       s16 x, s16 y = the sheet pixel of the field's world ORIGIN, s16 group, …}; texpack.bin = 0x48-byte MAP RECORDS in
///       groups (first s16 &lt; 0 ends one; the game takes the LAST record whose flag + 0xC is -1 or set): s16 sheet major /
///       minor, s32 floors, f32 scale, s32 flag, f32[8] floor thresholds, s32, s16[10] texelem per floor; texelem.bin (s16
///       title @ +6); fld_texpack_title.ftd = the floors' own names ("Old Castle 1F").
///   <c>BASE\FIELD\PANEL\ROADMAP\PARTS_/ICON_%03d_%d.BIN</c> by SHEET: 0x48-byte records {s16 type, f32 w/h/x/y @ +0x0C..,
///       s32 flag @ +0x1C (-2 = end of a floor), s16 want @ +0x20}. PARTS 18 / 27 = FOG pieces: one flag = one explorable
///       AREA, hidden while the flag is clear; ICON = the map's marks, shown while flag == want.
/// px = row.x + X / (scale * 2/3), py = row.y + Z / (scale * 2/3) (north up); floor = the first threshold t with Y + 100 &lt; t.
/// Parsed once per field division; the fog / icon flags are read free (<see cref="GameFlags"/>) by whoever asks.
/// </summary>
internal static class PalaceMap
{
    /// <param name="Page">The map screen's page this floor is drawn on (its texelem: "Old Castle 2F" is floors 1 and 2 of 151_2 and
    /// floor 0 of 151_3).</param>
    internal sealed record Floor(float Low, float High, string Title, int Page = -1);

    /// <summary>One explorable AREA: its fog pieces as world rectangles (a quad piece by its bounding box).</summary>
    internal sealed record Area(uint Flag, int Floor, (float X0, float Z0, float X1, float Z1)[] Rects)
    {
        public bool Contains(float x, float z) => Rects.Any(r => x >= r.X0 && x < r.X1 && z >= r.Z0 && z < r.Z1);
        public float SquareMetres => Rects.Sum(r => (r.X1 - r.X0) * (r.Z1 - r.Z0)) / 10000f;
        public (float X0, float Z0, float X1, float Z1) Bounds
            => (Rects.Min(r => r.X0), Rects.Min(r => r.Z0), Rects.Max(r => r.X1), Rects.Max(r => r.Z1));
        public bool Revealed => GameFlags.IsSet(Flag) == true;
    }

    internal sealed record Icon(int Type, string Name, int Floor, float X, float Z, uint Flag, bool Want)
    {
        /// <summary>Drawn on the minimap right now (a flag that cannot be read = not shown).</summary>
        public bool Shown => Flag == 0xFFFFFFFF || GameFlags.IsSet(Flag) == Want;
    }

    /// <param name="Sheet">The minimap sheet this field draws (shared: 151_2, 151_3 and 151_14 all draw 151_2), its origin pixel and
    /// cm per pixel — where the map screen's drawing puts a world point (<see cref="Pixel"/>).</param>
    /// <param name="Marks">EVERY mark the sheet draws with a name (chests, Will Seeds, safe rooms, exits, stairs …) — the
    /// map-screen cursor names what the map shows; <paramref name="Icons"/> keeps the lists' smaller set.</param>
    /// <param name="Placed">The row's origin puts this field's world on the sheet (its flags' bit 0). A real-world row without it
    /// (Shujin's rooftop 2_5, flags 0x2) still has a drawing the map screen shows, but its origin is a stand-in ((225, 600) for
    /// unrelated fields): its walk map lies on its drawing at (246, 360), 0 % at the row's (2026-10-27, 36 real-world rows
    /// surveyed: every 0x3 row fits, 70 – 100 %) — no world point may be placed on it.</param>
    internal sealed record Map(int Major, int Minor, int Div, Floor[] Floors, Area[] Areas, Icon[] Icons,
                               (int Major, int Minor) Sheet = default, float Ox = 0, float Oy = 0, float Scale = 1, Icon[]? Marks = null,
                               int Group = -1, bool Placed = true)
    {
        public (float X, float Y) Pixel(float x, float z) => (Ox + x / Scale, Oy + z / Scale);
        public (float X, float Z) World(float px, float py) => ((px - Ox) * Scale, (py - Oy) * Scale);

        public int FloorOf(float y)
        {
            for (int f = 0; f < Floors.Length; f++) if (y < Floors[f].High) return f;
            return Floors.Length - 1;
        }
        public Area? AreaAt(float x, float y, float z) { int f = FloorOf(y); return Areas.FirstOrDefault(a => a.Floor == f && a.Contains(x, z)); }

        /// <summary>Under the minimap's fog: in an area whose flag is still clear (an unreadable flag = not hidden) and that Joker
        /// has not walked in (<see cref="Fogged"/>).</summary>
        public bool Hidden(float x, float y, float z) => AreaAt(x, y, z) is { } a && Fogged(a.Flag);

        /// <summary>Drawn on the map: the spot is not under the fog, or ground within <see cref="EdgeCm"/> of it lies in a REVEALED
        /// area — a door in the mouth of a revealed corridor shows while the room behind it is still hidden. A point in no area
        /// (a wall, a gap between areas) reveals nothing: a chest against a hidden room's wall was listed through it (review,
        /// 2026-10-25).</summary>
        public bool Shows(float x, float y, float z)
            => !Hidden(x, y, z) || Reveals(x + EdgeCm, y, z) || Reveals(x - EdgeCm, y, z) || Reveals(x, y, z + EdgeCm) || Reveals(x, y, z - EdgeCm);

        /// <summary>Any area over this point is already revealed: fog pieces of two flags can lie over one room, and the first alone (<see cref="AreaAt"/>) can say hidden.</summary>
        public bool RevealedAt(float x, float y, float z) { int f = FloorOf(y); return Areas.Any(a => a.Floor == f && a.Contains(x, z) && !Fogged(a.Flag)); }

        /// <summary>Every area over this point.</summary>
        public IEnumerable<Area> AreasAt(float x, float y, float z) { int f = FloorOf(y); return Areas.Where(a => a.Floor == f && a.Contains(x, z)); }

        /// <summary>In an area the minimap has revealed (an unreadable flag counts as revealed, as <see cref="Hidden"/> does).</summary>
        private bool Reveals(float x, float y, float z) => AreaAt(x, y, z) is { } a && !Fogged(a.Flag);
    }

    private const float EdgeCm = 100f;
    private const int MapsKept = 48;   // the Palace list reads each of a Palace's fields: 6 thrashed

    // ── areas Joker has WALKED in (Haru, 2026-10-28: "the mod keep saying unexplored area even when I go to it, and now the stuf
    // in the room aren't in the patfhinder like this chest"). The game reveals an area only at its own hidden hit spots: the
    // Central Tower's south-west quarter (0x200001B2) only through its south door (FHIT_151_007 minimap_03, the trigger at
    // (-92, 2201)) — come in by the west door, Joker stood at its chest under the fog, the game's minimap drawing it red. An
    // area he has stood in counts as revealed from then on, until a save is loaded (the load list opened: another play's walks).
    private static readonly HashSet<uint> Walked = new();
    private static int _walkedLoads;

    /// <summary>Joker stands in this area: from now on it counts as revealed (ZoneTracker).</summary>
    internal static void Walk(uint flag) { lock (Walked) { Fresh(); Walked.Add(flag); } }

    /// <summary>Still under the fog: the area's flag is clear (an unreadable flag = not) and Joker has not walked in it.</summary>
    internal static bool Fogged(uint flag)
    {
        if (GameFlags.IsSet(flag) != false) return false;
        lock (Walked) { Fresh(); return !Walked.Contains(flag); }
    }

    private static void Fresh()   // under the lock: a load forgets the walks
    {
        int loads = SaveLoadMenu.LoadOpenings;
        if (loads != _walkedLoads) { _walkedLoads = loads; Walked.Clear(); }
    }

    /// <summary>The map marks worth listing, named from the developers' own sprite comments (P5MINIMAP_01.SPD).</summary>
    private static readonly Dictionary<int, string> IconNames = new()
    {
        [5] = "Objective", [6] = "Suspicious Spot", [7] = "Treasure Point", [10] = "Locked Door", [11] = "Locked Door",
        [12] = "Sealed Door", [20] = "Velvet Room", [21] = "Save Point", [29] = "Stairs Up", [30] = "Stairs Down",
        // left out: chests / Will Seeds (ChestSpots has them exactly), the arrows, pins and player marks (map furniture), the
        // safe rooms and entrances (already Exits), 31 中ボス "mid-boss" (not seen yet — name it once seen)
    };

    /// <summary>Every mark the map screen draws, by the same sprite comments (the arrows, the player mark and the travel pins
    /// left out: map furniture).</summary>
    private static readonly Dictionary<int, string> MarkNames = new()
    {
        [3] = "Entrance", [4] = "Safe Room", [5] = "Objective", [6] = "Suspicious Spot", [7] = "Treasure Point",
        [9] = "Key", [10] = "Locked Door", [11] = "Locked Door", [12] = "Sealed Door", [17] = "Chest", [20] = "Velvet Room",
        [21] = "Save Point", [22] = "Opened Chest", [23] = "Treasure", [24] = "Exit", [25] = "Exit", [26] = "Locked Chest",
        [29] = "Stairs Up", [30] = "Stairs Down", [97] = "Will Seed",
    };

    private static readonly object _lock = new();
    // a few fields' maps: the field Joker is in, and the pages of the map screen (MapScreen) — each Load reads two sheet files
    private static readonly Dictionary<(int, int, int), Map?> _maps = new();

    /// <param name="realWorld">Also a REAL-WORLD field's minimap: the same sheets carry the main quests' Objective marks, each
    /// shown while its story flag is set (Shujin's 2_0 has ten; 32 on eight real-world sheets) — for the scanner's Bookmarks
    /// only (Haru, 2026-10-26: "in real world is really needed for the varyas main quests"). Every other reader of this map is a
    /// Palace's, and keeps getting none there.</param>
    internal static Map? For(int major, int minor, int div, bool realWorld = false)
    {
        if (!realWorld && !Field.IsMetaverse(major)) return null;
        lock (_lock)
        {
            if (_maps.TryGetValue((major, minor, div), out var known)) return known;
            Map? map;
            try { map = Load(major, minor, div, realWorld && !Field.IsMetaverse(major)); }
            catch (Exception ex) { LogError($"[PalaceMap] {major}_{minor}: {ex.GetType().Name}: {ex.Message}"); return null; }   // not kept: tried again
            if (_maps.Count >= MapsKept) _maps.Clear();
            return _maps[(major, minor, div)] = map;
        }
    }

    /// <summary>A Palace field's own minimap TITLE when all its floors share one ("Tower: Middle Level"), else null.</summary>
    internal static string? Title(int major, int minor)
    {
        if (For(major, minor, 0) is not { Floors.Length: > 0 } m) return null;
        var titles = m.Floors.Select(f => f.Title).Distinct().ToArray();
        return titles.Length == 1 && titles[0] != "" ? titles[0] : null;
    }

    /// <summary>One PAGE of the map screen (Q / E step through them: "Old Castle 1F", "Hidden Chamber", "Roof" …): its map group,
    /// its title, and a field that draws it (the first field row of that group with a sheet of its own).</summary>
    internal sealed record Page(int Elem, int Group, string Title, int Major, int Minor, int Div);

    /// <summary>The map screen's page <paramref name="index"/> (road map work + 0xE8): an index into the Palace's own page list
    /// (texlist.bin, 24 texelem rows per Palace) — the row that holds the page of <paramref name="myGroup"/>, Joker's field's
    /// group. Checked live in Kamoshida's Palace (2026-10-27): 5 Old Castle 1F, 6 2F, 7 Hidden Chamber, 8 3F, 9 Roof, 11 Tower:
    /// Lower Level. Null when unknown.</summary>
    internal static Page? PageAt(int index, int myGroup)
    {
        lock (_lock)
        {
            var tbl = Table();
            byte[] list = tbl["texlist.bin"], elems = tbl["texelem.bin"], rows = tbl["roadmap.bin"];
            short Elem(int i, int at) => i > 0 && i * 16 + at + 2 <= elems.Length ? BinaryPrimitives.ReadInt16LittleEndian(elems.AsSpan(i * 16 + at)) : (short)-1;
            for (int r = 0; r + 48 <= list.Length; r += 48)
            {
                bool mine = false;
                for (int k = 0; k < 24 && !mine; k++) mine = Elem(BinaryPrimitives.ReadInt16LittleEndian(list.AsSpan(r + k * 2)), 0) == myGroup;
                if (!mine) continue;
                if ((uint)index >= 24) return null;
                int elem = BinaryPrimitives.ReadInt16LittleEndian(list.AsSpan(r + index * 2));
                int group = Elem(elem, 0), title = Elem(elem, 6);
                if (group < 0) return null;
                for (int o = 0; o + 16 <= rows.Length; o += 16)
                {
                    if (BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o)) < 0) break;
                    if (BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o + 8)) != group || (BinaryPrimitives.ReadUInt32LittleEndian(rows.AsSpan(o + 12)) & 1) == 0) continue;
                    string name = title >= 0 && title < _titles.Length ? _titles[title] : "";
                    return new Page(elem, group, name, BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o)), rows[o + 2], rows[o + 3]);
                }
                return null;
            }
            return null;
        }
    }

    // ---- ROADMAP.TBL -------------------------------------------------------------------------------------------------
    private static Dictionary<string, byte[]>? _tbl;
    private static string[] _titles = Array.Empty<string>();

    private static Dictionary<string, byte[]> Table()
    {
        if (_tbl != null) return _tbl;
        byte[] d = File.ReadAllBytes(Path.Combine(Native.GameDataFiles.LanguageFolder(Config.ExtractedDataRoot), "FIELD", "PANEL", "ROADMAP", "ROADMAP.TBL"));   // the game's language
        var sec = new Dictionary<string, byte[]>();
        int n = BinaryPrimitives.ReadInt32BigEndian(d), o = 4;
        for (int i = 0; i < n && o + 36 <= d.Length; i++)
        {
            string name = System.Text.Encoding.ASCII.GetString(d, o, 32).Split('\0')[0];
            int size = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(o + 32));
            sec[name] = d.AsSpan(o + 36, size).ToArray(); o += 36 + size;
        }
        if (sec.TryGetValue("fld_texpack_title.ftd", out var t))
        {
            int count = BinaryPrimitives.ReadInt32BigEndian(t.AsSpan(0x0C));
            _titles = new string[count];
            for (int i = 0; i < count; i++)
            {
                int off = BinaryPrimitives.ReadInt32BigEndian(t.AsSpan(0x10 + i * 4)), len = BinaryPrimitives.ReadInt32BigEndian(t.AsSpan(off + 4));
                _titles[i] = Native.GameText.Decode(t.AsSpan(off + 0x10, len));   // the language's own letters (Latin1 read EFIGS glyphs wrong)
            }
        }
        return _tbl = sec;
    }

    /// <param name="street">A real-world field: a row with bit 1 (the minimap shows) and not bit 0 loads too — Shujin's rooftop
    /// (2_5, 0x2) has a drawing the map screen shows (screenshot 2490) — <see cref="Map.Placed"/> false.</param>
    private static Map? Load(int major, int minor, int div, bool street = false)
    {
        var tbl = Table();
        byte[] rows = tbl["roadmap.bin"], pack = tbl["texpack.bin"], elems = tbl["texelem.bin"];
        int ox = 0, oy = 0, group = -1;
        bool placed = true;
        for (int o = 0; o + 16 <= rows.Length; o += 16)
        {
            short maj = BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o));
            if (maj < 0) break;
            if (maj == major && rows[o + 2] == minor && rows[o + 3] == div)
            {
                // flags bit 0 = the field has its own minimap sheet (every Palace field: 3); a safe room's row (2) points at the
                // whole-Palace overview instead — no areas or marks of its own
                uint flags = BinaryPrimitives.ReadUInt32LittleEndian(rows.AsSpan(o + 12));
                if ((flags & (street ? 3u : 1u)) == 0) return null;
                placed = (flags & 1) != 0;
                ox = BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o + 4)); oy = BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o + 6));
                group = BinaryPrimitives.ReadInt16LittleEndian(rows.AsSpan(o + 8)); break;
            }
        }
        if (group < 0) return null;

        // the group's records; the game takes the LAST one whose flag is -1 or set (FUN_1412ACD30)
        int g = 0, rec = -1;
        for (int o = 0; o + 0x48 <= pack.Length; o += 0x48)
        {
            if (BinaryPrimitives.ReadInt16LittleEndian(pack.AsSpan(o)) < 0) { if (++g > group) break; continue; }
            if (g != group) continue;
            uint flag = BinaryPrimitives.ReadUInt32LittleEndian(pack.AsSpan(o + 0x0C));
            if (flag == 0xFFFFFFFF || GameFlags.IsSet(flag) == true)
            {
                rec = o;
                // the real world's one group of two (Shujin, 154: 2_0's three floors, then the rooftop 2_5 behind its story flag)
                // draws BOTH on the map screen (screenshot 2491, Classroom Building 3F): the second is laid over, not swapped
                // in — the base sheet holds the building's floors (the last one put 3F on the rooftop's drawing, 2026-10-27)
                if (street) break;
            }
        }
        if (rec < 0) return null;
        int sheetMajor = BinaryPrimitives.ReadInt16LittleEndian(pack.AsSpan(rec)), sheetMinor = BinaryPrimitives.ReadInt16LittleEndian(pack.AsSpan(rec + 2));
        int floorCount = Math.Clamp(BinaryPrimitives.ReadInt32LittleEndian(pack.AsSpan(rec + 4)), 1, 8);
        float scale = BinaryPrimitives.ReadSingleLittleEndian(pack.AsSpan(rec + 8)) * 2f / 3f;
        var floors = new Floor[floorCount];
        for (int f = 0; f < floorCount; f++)
        {
            float low = f == 0 ? float.NegativeInfinity : BinaryPrimitives.ReadSingleLittleEndian(pack.AsSpan(rec + 0x10 + (f - 1) * 4)) - 100f;
            float high = f == floorCount - 1 ? float.PositiveInfinity : BinaryPrimitives.ReadSingleLittleEndian(pack.AsSpan(rec + 0x10 + f * 4)) - 100f;
            int elem = BinaryPrimitives.ReadInt16LittleEndian(pack.AsSpan(rec + 0x34 + f * 2)), title = -1;
            if (elem > 0 && elem * 16 + 16 <= elems.Length) title = BinaryPrimitives.ReadInt16LittleEndian(elems.AsSpan(elem * 16 + 6));
            floors[f] = new Floor(low, high, title >= 0 && title < _titles.Length && _titles[title] != "NULL" ? _titles[title] : "", elem);   // lang: id
        }

        (float X, float Z) World(float px, float py) => ((px - ox) * scale, (py - oy) * scale);
        string dir = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "PANEL", "ROADMAP");
        var pieces = new Dictionary<(int, uint), List<(float, float, float, float)>>();
        var icons = new List<Icon>();
        var marks = new List<Icon>();
        foreach (var (kind, isIcon) in new[] { ("PARTS", false), ("ICON", true) })
        {
            string path = Path.Combine(dir, $"{kind}_{sheetMajor:D3}_{sheetMinor}.BIN");
            if (!File.Exists(path)) continue;
            byte[] d = File.ReadAllBytes(path);
            int floor = 0;
            for (int o = 0; o + 0x48 <= d.Length; o += 0x48)
            {
                short type = BinaryPrimitives.ReadInt16LittleEndian(d.AsSpan(o));
                int flag = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(o + 0x1C));
                if (flag == -2) { floor++; continue; }
                float w = BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 0x0C)), h = BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 0x10));
                float x = BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 0x14)), y = BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 0x18));
                bool want = BinaryPrimitives.ReadInt16LittleEndian(d.AsSpan(o + 0x20)) != 0;
                if (!isIcon && type is 18 or 27 && flag != -1)
                {
                    var (x0, z0) = World(x, y); var (x1, z1) = World(x + w, y + h);
                    if (!pieces.TryGetValue((floor, (uint)flag), out var list)) pieces[(floor, (uint)flag)] = list = new();
                    list.Add((x0, z0, x1, z1));
                }
                else if (isIcon)
                {
                    var (wx, wz) = World(x, y);
                    if (IconNames.TryGetValue(type, out var name)) icons.Add(new Icon(type, name, floor, wx, wz, (uint)flag, want));
                    if (MarkNames.TryGetValue(type, out var mark)) marks.Add(new Icon(type, mark, floor, wx, wz, (uint)flag, want));
                }
            }
        }
        var areas = pieces.Select(p => new Area(p.Key.Item2, p.Key.Item1, p.Value.ToArray())).Where(a => a.Floor < floorCount).ToArray();
        var map = new Map(major, minor, div, floors, areas, icons.Where(i => i.Floor < floorCount).ToArray(),
                          (sheetMajor, sheetMinor), ox, oy, scale, marks.Where(i => i.Floor < floorCount).ToArray(), group, placed);
        Log($"[PalaceMap] F{major:D3}_{minor:D3}_{div:D2}: sheet {sheetMajor}_{sheetMinor}, origin ({ox}, {oy}){(placed ? "" : " (a stand-in: not placed)")}, {scale:F3} cm/px, floors "
            + string.Join(" / ", floors.Select(f => f.Title)) + $", {areas.Length} areas, {map.Icons.Length} marks");
        return map;
    }

    /// <summary>Walkable sample points of an area on its own floor (every ~1.5 m of its pieces, on the walk map's open
    /// ground), for the Unexplored list: the scanner keeps the one Joker can walk to soonest.</summary>
    internal static List<Vector3> Samples(Map m, Area a, WalkMap walk, int max = 80)
    {
        var f = m.Floors[a.Floor];
        var pts = new List<Vector3>();
        foreach (var r in a.Rects)
            for (float x = r.X0 + 75f; x < r.X1; x += 150f)
                for (float z = r.Z0 + 75f; z < r.Z1; z += 150f)
                    pts.AddRange(walk.OpenPointsAt(x, z, f.Low, f.High));
        if (pts.Count <= max) return pts;
        int step = (pts.Count + max - 1) / max;
        return pts.Where((_, i) => i % step == 0).ToList();
    }
}
