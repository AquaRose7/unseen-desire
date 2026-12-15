using System.Buffers.Binary;
using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// What the mod knows of the MEMENTOS floor Joker is on (RE_FINDINGS §101b–c; Haru, 2026-10-23: "we don't want to show
/// unexplore area, so we'll get doors also … item sounds turn on by defalte in mementos since you need to drive on them …
/// the quests will be on the boockmarks tab"). Published whole by <see cref="MementosTracker"/> (<see cref="Now"/>):
///   - the PIECES (<see cref="WalkMap.LiveFloor"/>) and which of them Joker has been on — EXPLORED. The game's own reveal is a
///     mask drawn into the minimap (not readable); a floor is new on every visit, so the mod's own record of where the car has
///     been is the same thing, and it stays true across battles;
///   - the PICKUPS (<c>Native\FloorPickups</c>): the chests and the items lying on the road, each TAKEN when its own model plays
///     animation 2 (the game's state); the chained GATES still shut;
///   - the CAR (M100 in the model table) and whether Joker is in it (the player handle is the car's).
/// From the pieces' own files: each tile's spots (<c>FIELD\DATA\D09N_nnn.FBN</c> block 12, in the tile's own frame — the
/// same frame as its walk-map tile: the dead end's chest slot (0, 0, 850) lands on the live chest) — the escalators.
/// And from the assembled walk map: a piece's SIDES that open onto road — the unexplored "doors".
/// </summary>
internal static class MementosFloor
{
    internal const int DownTile = 201, TargetTile = 209;
    internal const string WeakWallName = "Weak wall";   // the tutorial's words: "weak walls"
    internal const string DoorName = "Chained door";   // M190_201 … 209 (one per area), a gate of chains: the scanner's Doors and the wall sounds' door
    internal static bool IsStart(int tileMinor) => tileMinor is 200 or 202;
    // block 12: the escalator's spot (201: by escalator_down; 202: by the UP). Start tile 200 has none — only two 0x01020003
    // markers inside its escalator, which Joker could not ride (2026-10-23: stopped ~2.4 m short). ⚠ OPEN: a 202 start's UP on
    // Aiyatsbus 1 could not be ridden either (2026-10-26: on foot the railing stops Joker; in the car the track ends 1.6 m
    // short; no prompt) and the map offers "Go to a higher area" there — whether ANY generated floor's up escalator rides is
    // Haru's question (ledger).
    private const uint EscalatorSpot = 0x01020002;
    // block 12: on the TRACK beside a platform (local y 15; 200, 201, 202 — the start has one each side): where the car stops
    // and "Get Out of the Car" shows (14 m from the escalator; Haru got out there, 2026-10-23); its pair 0x03020083 on the
    // platform (y 120) is where Joker lands. The stamp's piece 204 marks its stop 0x02020003 (local (2, 0, 555); its landing
    // 0x03020005 at y 120): "Get Out of the Car" showed there and Actions listed only the station's, 240 m off (Haru, 2026-10-23)
    private const uint GetOutSpot = 0x02020083, StampStop = 0x02020003;
    internal const int GetOutName = 12, GetInName = 13;   // the check prompt's names (kind 1): "Get Out of the Car", "Get In the Car"

    /// <summary>What lies on a pickup's spot, by its model (the GMD's own node names): an item M091_200, a FLOWER M091_203
    /// ("DM_flower") — both taken by driving through them — a chest M390_*, a STAMP podium M091_202 ("stamp_base").</summary>
    internal enum PickupKind { Item, Flower, Chest, Stamp }

    internal readonly record struct Pickup(float X, float Y, float Z, PickupKind Kind, bool Taken)
    {
        /// <summary>Lying on the road, taken by driving through it: the items and the flowers.</summary>
        internal bool OnRoad => Kind is PickupKind.Item or PickupKind.Flower;
    }

    /// <param name="Explored">Indexes into <paramref name="Pieces"/> (WalkMap.LiveFloor's order) Joker has been on.</param>
    /// <param name="ClosedGates">The chained gates still shut (M190_201 at animation 0) — Examine opens one.</param>
    /// <param name="Car">The car's position (null: not found); <paramref name="InCar"/>: the player handle is the car's.</param>
    /// <param name="Jose">Jose's stand (M091_051, "DM_shop"), when he is on this floor.</param>
    /// <param name="WeakWalls">The weak walls that really block the road, still standing (Morgana's tutorial: "sometimes the road
    /// will be unnaturally blocked … press [the button] to destroy weak walls"; the game's prompt "Break Wall"). Only the REAL
    /// ones: the model M091_100 stands at every dead end's mouth and the car drives through most (RE_FINDINGS §101g).</param>
    internal sealed record State(int Major, int Minor, string FloorKey, IReadOnlyList<WalkMap.FloorPart> Pieces,
        IReadOnlySet<int> Explored, IReadOnlyList<Pickup> Pickups, IReadOnlyList<Vector3> ClosedGates, Vector3? Car, bool InCar, float Half,
        Vector3? Jose, IReadOnlyList<Vector3> WeakWalls);

    internal static volatile State? Now;

    private static readonly Dictionary<(int, int), bool> _generated = new();

    /// <summary>A GENERATED floor (191_001 …): assembled from pieces and with no spot file of its own — the entrance (190_001)
    /// and the fixed floors (rest stops, the area ends, a target's floor) ship their FBN and keep the ordinary lists (the
    /// first build gave the entrance "Nothing here." in every category).</summary>
    internal static bool IsGenerated(int major, int minor)
    {
        if (!WalkMap.IsAssembled(major)) return false;
        lock (_lock)
        {
            if (!_generated.TryGetValue((major, minor), out bool g))
                _generated[(major, minor)] = g = !File.Exists(Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "DATA", $"F{major:D3}_{minor:D3}_00.FBN"));
            return g;
        }
    }

    /// <summary>The state for this field, or null (another field, nothing read yet).</summary>
    internal static State? For(int major, int minor) => Now is { } s && s.Major == major && s.Minor == minor ? s : null;

    /// <summary>Half a piece's side (cm): half the smallest step between two pieces' centres (3200-unit tiles: 1600).</summary>
    internal static float HalfOf(IReadOnlyList<WalkMap.FloorPart> pieces)
    {
        float step = float.MaxValue;
        for (int i = 0; i < pieces.Count; i++)
            for (int j = i + 1; j < pieces.Count; j++)
            {
                float dx = MathF.Abs(pieces[i].X - pieces[j].X), dz = MathF.Abs(pieces[i].Z - pieces[j].Z);
                if (dx > 1f && dx < step) step = dx;
                if (dz > 1f && dz < step) step = dz;
            }
        return step == float.MaxValue ? 1600f : step / 2f;
    }

    /// <summary>The piece under (x, z): the one whose square holds it, -1 when none.</summary>
    internal static int PieceAt(IReadOnlyList<WalkMap.FloorPart> pieces, float half, float x, float z)
    {
        for (int i = 0; i < pieces.Count; i++)
            if (MathF.Abs(x - pieces[i].X) <= half && MathF.Abs(z - pieces[i].Z) <= half) return i;
        return -1;
    }

    /// <summary>The point <paramref name="cm"/> from <paramref name="from"/> toward the middle of <paramref name="piece"/>, on the flat.</summary>
    internal static Vector3 Toward(Vector3 from, WalkMap.FloorPart piece, float cm)
    {
        float dx = piece.X - from.X, dz = piece.Z - from.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        return d < 1f ? from : new Vector3(from.X + dx / d * cm, from.Y, from.Z + dz / d * cm);
    }

    // ── the tiles' own spots ─────────────────────────────────────────────────────────────────────────────────

    private static readonly object _lock = new();
    private static readonly Dictionary<(int, int), List<(uint Type, Vector3 Local)>> _spots = new();

    /// <summary>A tile's spots (FBN block 12: 100-byte BE entries, + 4 u32 type, + 8 the position), read once per tile.</summary>
    internal static IReadOnlyList<(uint Type, Vector3 Local)> SpotsOf(int major, int minor)
    {
        lock (_lock)
        {
            if (_spots.TryGetValue((major, minor), out var known)) return known;
            var list = new List<(uint, Vector3)>();
            try
            {
                string path = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "DATA", $"D{major:D3}_{minor:D3}.FBN");
                if (File.Exists(path)) list = ParseSpots(File.ReadAllBytes(path));
            }
            catch (Exception ex) { LogError($"[Mementos] D{major:D3}_{minor:D3}.FBN: {ex.GetType().Name}: {ex.Message}"); }
            _spots[(major, minor)] = list;
            return list;
        }
    }

    internal static List<(uint Type, Vector3 Local)> ParseSpots(byte[] d)
    {
        var list = new List<(uint, Vector3)>();
        int o = 0;
        while (o + 16 <= d.Length)
        {
            uint type = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(o)), size = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(o + 8));
            if (size < 16 || o + size > d.Length) break;
            if (type == 12 && size >= 32)
            {
                int n = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(o + 16));
                for (int i = 0; i < n && o + 32 + (i + 1) * 100 <= o + size; i++)
                {
                    var e = d.AsSpan(o + 32 + i * 100);
                    list.Add((BinaryPrimitives.ReadUInt32BigEndian(e[4..]), new Vector3(
                        BinaryPrimitives.ReadSingleBigEndian(e[8..]), BinaryPrimitives.ReadSingleBigEndian(e[12..]), BinaryPrimitives.ReadSingleBigEndian(e[16..]))));
                }
            }
            o += (int)size;
        }
        return list;
    }

    /// <summary>Where the car can be left on the pieces Joker has been on: each tile's get-out spots, placed.</summary>
    internal static List<Vector3> GetOutSpots(State s)
    {
        var list = new List<Vector3>();
        foreach (int i in s.Explored)
            foreach (var spot in SpotsOf(s.Pieces[i].ModelMajor, s.Pieces[i].ModelMinor))
                if (spot.Type is GetOutSpot or StampStop) list.Add(WalkMap.Place(spot.Local, s.Pieces[i]));
        return list;
    }

    /// <summary>The escalators of the pieces Joker has been on: (down?, where).</summary>
    internal static List<(bool Down, Vector3 At)> Escalators(State s)
    {
        var list = new List<(bool, Vector3)>();
        foreach (int i in s.Explored)
        {
            var piece = s.Pieces[i];
            bool down = piece.ModelMinor == DownTile;
            if ((down || IsStart(piece.ModelMinor)) && Escalator(piece) is { } e) list.Add((down, e));
        }
        return list;
    }

    /// <summary>The escalator of a piece (the start's up, the way down's down), where the game put it; null when the tile has none.</summary>
    internal static Vector3? Escalator(WalkMap.FloorPart p)
    {
        var spots = SpotsOf(p.ModelMajor, p.ModelMinor);
        foreach (var s in spots)
            if (s.Type == EscalatorSpot) return WalkMap.Place(s.Local, p);
        return null;
    }

    // ── the unexplored "doors" ───────────────────────────────────────────────────────────────────────────────

    private static readonly (float X, float Z)[] Sides = { (0, -1), (1, 0), (0, 1), (-1, 0) };   // north (−z), east, south, west
    private const float EdgeInset = 150f;   // cm inside a side's middle, where the road is tested
    private const float ShutWithinCm = 300f;   // a door or a weak wall this near a side's middle shuts that side (PieceLine's rule)

    /// <summary>The sides of piece <paramref name="i"/> (north, east, south, west) the road crosses into another piece — road at
    /// the side's middle, as <see cref="Openings"/> tests it, and a piece beyond (the start's track runs on to its west edge with
    /// nothing there: "Straight: east, west" was said of a dead end, 2026-10-23).</summary>
    internal static bool[] Ways(WalkMap map, State s, int i)
    {
        var p = s.Pieces[i];
        var ways = new bool[4];
        for (int k = 0; k < 4; k++)
        {
            var (sx, sz) = Sides[k];
            ways[k] = PieceAt(s.Pieces, s.Half, p.X + sx * s.Half * 2f, p.Z + sz * s.Half * 2f) >= 0
                      && map.OpenPointsAt(p.X + sx * (s.Half - EdgeInset), p.Z + sz * (s.Half - EdgeInset), p.Y - 800f, p.Y + 1200f).Any();
        }
        return ways;
    }

    internal static readonly string[] SideNames = { "north", "east", "south", "west" };

    /// <summary>A side's unit step on the ground (north = −z), for side index 0..3.</summary>
    internal static (float X, float Z) Side(int k) => Sides[k];

    /// <summary>"Dead end: north." / "Straight: north, south." / "Bend: west, south." / "Junction: …" / "Crossing: …" — the
    /// piece's shape by the ways out of it (Haru, 2026-10-23, the map cursor in Mementos).</summary>
    internal static string Shape(bool[] ways)
    {
        var open = Enumerable.Range(0, 4).Where(k => ways[k]).ToList();
        string list = string.Join(", ", open.Select(k => Compass.Say(SideNames[k])));
        return open.Count switch
        {
            0 => ModWords.Get("nav.mem.no_way_out", "No way out."),
            1 => ModWords.Fill("nav.mem.dead_end", "Dead end: {s1}.", ("s1", list)),
            2 => (open[1] - open[0]) == 2 ? ModWords.Fill("nav.mem.straight", "Straight: {s1}.", ("s1", list)) : ModWords.Fill("nav.mem.bend", "Bend: {s1}.", ("s1", list)),
            3 => ModWords.Fill("nav.mem.junction", "Junction: {s1}.", ("s1", list)),
            _ => ModWords.Fill("nav.mem.crossing", "Crossing: {s1}.", ("s1", list)),
        };
    }

    /// <summary>"Bend: west, south. Escalator down. Flower, 2 Items, Chained door north. You." — or "Unexplored." for a piece
    /// Joker has not been on (Haru: "we don't want to show unexplore area"). The map cursor's piece, and slash's (Haru,
    /// 2026-10-23: "describe the plaice you are in right now like strate north etc like how the g now").</summary>
    internal static string PieceLine(WalkMap map, State s, int i, bool you)
    {
        var p = s.Pieces[i];
        bool joker = you && Native.Field.TryGetDungeonPosition(out float jx, out _, out float jz) && PieceAt(s.Pieces, s.Half, jx, jz) == i;
        if (!s.Explored.Contains(i)) return joker ? ModWords.Get("nav.mem.unexplored_you", "Unexplored. You.") : ModWords.Get("nav.cur.unexplored", "Unexplored.");
        var parts = new List<string> { Shape(Ways(map, s, i)) };
        if (p.ModelMinor == DownTile) parts.Add(ModWords.Get("nav.mem.escalator_down", "Escalator down."));
        else if (IsStart(p.ModelMinor) && Escalator(p) != null) parts.Add(ModWords.Get("nav.mem.escalator_up", "Escalator up."));   // a first floor's start has no ridable one
        bool On(float x, float z) => MathF.Abs(x - p.X) <= s.Half && MathF.Abs(z - p.Z) <= s.Half;
        var things = new List<string>();
        foreach (var t in s.Pickups.Where(t => !t.Taken && On(t.X, t.Z))) things.Add(PickupName(t.Kind));
        if (s.Jose is { } jose && On(jose.X, jose.Z) && JoseName() is { } name) things.Add(name);
        if (!s.InCar && s.Car is { } car && On(car.X, car.Z)) things.Add("Car");
        var shadows = new List<Native.Shadows.Symbol>();
        if (Native.Shadows.TryGet(shadows)) things.AddRange(shadows.Where(sh => On(sh.X, sh.Z)).Select(Describe.ShadowLooks.Kind));
        var counted = things.GroupBy(t => t).Select(g => CountOf(g.Count(), g.Key)).ToList();
        // the chained doors still shut on its sides (they stand on the boundaries) and the real weak walls by its mouths (1 m inside)
        foreach (var (at, what) in s.ClosedGates.Select(g => (g, DoorName)).Concat(s.WeakWalls.Select(w => (w, WeakWallName))))
            for (int k = 0; k < 4; k++)
            {
                var (sx, sz) = Sides[k];
                if (MathF.Abs(at.X - (p.X + sx * s.Half)) < 300f && MathF.Abs(at.Z - (p.Z + sz * s.Half)) < 300f)
                    counted.Add(ModWords.Fill("nav.mem.thing_side", "{s1} {s2}", ("s1", NavNames.Say(what)), ("s2", Compass.Say(SideNames[k]))));
            }
        if (counted.Count > 0) parts.Add(string.Join(", ", counted) + ".");
        if (joker) parts.Add(ModWords.Get("nav.cur.you", "You."));
        return string.Join(" ", parts);
    }

    /// <summary>"Flower" / "2 Items": a name of the lists said in the game's language, counted (MapScreen too).</summary>
    internal static string CountOf(int n, string name)
        => n == 1 ? NavNames.Say(name) : ModWords.Fill("nav.count_of", "{n} {s1}s", ("n", n), ("s1", NavNames.Say(name)));

    internal static string PickupName(PickupKind kind) => kind switch
    {
        PickupKind.Flower => "Flower",
        PickupKind.Stamp => "Stamp podium",
        PickupKind.Chest => "Chest",
        _ => "Item",
    };

    /// <summary>Jose's name as his talk prompt gives it (kind 5, id 291), or null.</summary>
    internal static string? JoseName() => CheckPrompt.NameOf(CheckPrompt.TalkKind, 291) is { Length: > 0 } n ? n : null;

    /// <summary>The road point nearest piece <paramref name="p"/>'s middle (within 12 m), or null.</summary>
    internal static Vector3? RoadNear(WalkMap map, WalkMap.FloorPart p)
    {
        const float Step = 100f, Reach = 1200f;
        Vector3? best = null;
        float bestD = float.MaxValue;
        for (float dz = -Reach; dz <= Reach; dz += Step)
            for (float dx = -Reach; dx <= Reach; dx += Step)
            {
                float d = dx * dx + dz * dz;
                if (d >= bestD) continue;
                foreach (var o in map.OpenPointsAt(p.X + dx, p.Z + dz, p.Y - 800f, p.Y + 1200f)) { best = o; bestD = d; break; }
            }
        return best;
    }

    /// <summary>The ways from the explored pieces into unexplored ones: an explored piece's side with road at its middle and
    /// an unexplored piece beyond — the road point just past that side, on the piece beyond: a piece counts once he has been on it, and a walk that
    /// stopped inside the side showed nothing new ("Unexplored area, here, 0.0 meters", the night of 2026-11-03). Just inside it when a chained door or a weak wall shuts the way: he goes up to that.</summary>
    internal static List<Vector3> Openings(WalkMap map, State s)
    {
        var list = new List<Vector3>();
        foreach (int i in s.Explored)
        {
            var p = s.Pieces[i];
            foreach (var (sx, sz) in Sides)
            {
                int beyond = PieceAt(s.Pieces, s.Half, p.X + sx * s.Half * 2f, p.Z + sz * s.Half * 2f);
                if (beyond < 0 || s.Explored.Contains(beyond)) continue;
                float x = p.X + sx * (s.Half - EdgeInset), z = p.Z + sz * (s.Half - EdgeInset);
                // the road there, at the piece's height (a slope piece climbs up to ~9 m across)
                var at = map.OpenPointsAt(x, z, p.Y - 800f, p.Y + 1200f).Cast<Vector3?>().FirstOrDefault();
                if (at is not { } a) continue;
                float sideX = p.X + sx * s.Half, sideZ = p.Z + sz * s.Half, next = s.Pieces[beyond].Y;
                bool shut = s.ClosedGates.Concat(s.WeakWalls).Any(g => MathF.Abs(g.X - sideX) < ShutWithinCm && MathF.Abs(g.Z - sideZ) < ShutWithinCm);
                var past = shut ? null : map.OpenPointsAt(sideX + sx * EdgeInset, sideZ + sz * EdgeInset, next - 800f, next + 1200f).Cast<Vector3?>().FirstOrDefault();
                list.Add(past ?? a);
            }
        }
        return list;
    }

    /// <summary>The ground Joker can reach nearest a thing on ANOTHER island, within <paramref name="reach"/>: the car waits on
    /// the track beside the platform ("Get In the Car" showed at its edge, 6.7 m away); an escalator stands on the platform
    /// while the car runs on the track. A thing on his own ground answers with itself, give or take a cell.</summary>
    internal static Vector3? StandNear(WalkMap map, WalkMap.DistanceField field, Vector3 at, float reach)
    {
        const float Step = 40f;
        Vector3? best = null;
        float bestD = float.MaxValue;
        for (float dz = -reach; dz <= reach; dz += Step)
            for (float dx = -reach; dx <= reach; dx += Step)
            {
                float d = dx * dx + dz * dz;
                if (d > reach * reach || d >= bestD) continue;
                foreach (var p in map.OpenPointsAt(at.X + dx, at.Z + dz, at.Y - 600f, at.Y + 600f))
                    if (map.WalkDistance(field, p, Step) != null) { best = p; bestD = d; break; }
            }
        return best;
    }
}
