using System.Numerics;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// ROOMS and CORRIDORS said as Joker walks into them, in a Palace (Haru, 2026-10-17: "yes we want the room description" — the
/// spiral-stair tower of West Building 2F "was circle and one way in it is open with the stairs in it"; 2026-10-18: "in
/// corridors saying corridor south north etc will be nice"): "Round room, 15 meters across, on two levels. Stairs up on the
/// east side. 2 ways out: south, on the upper level; south, door to West Building 1F." / "Corridor, north and east." The
/// spaces are WalkMap's room cut (WalkMap.Rooms.cs: rooms, corridor pieces, and the narrow corridors of passage between them);
/// the words <see cref="RoomRules"/>.
/// What is IN a room and where each way LEADS (Haru, 2026-10-18: "1 and 2 is good, but won't that make it spammy"): on
/// entry only the counts and an unexplored way ("… 2 ways out: north, door, unexplored; east. In it: 2 treasures, 1 Shadow,
/// 3 hiding spots."), the details — each thing with its direction, what lies beyond each way — on SLASH (or on entry
/// with the mod menu's "Room details: Full"); back in a room whose contents did not change: "L-shaped room again.".
/// Said on walking in (two polls in it, out of every doorway), queued, never interrupting; again only once Joker has been 4 m
/// from every cell of it (CorridorGuide's rule); quiet while a P route or an auto-walk runs; a corridor with no direction to
/// tell ("Corridor.") is not said. Where-am-I adds the short line. Mod menu: "Describe rooms and corridors", "Room details".
/// Runs on ZoneTracker's poll (its gates apply); publishes the cut for the scanner's Stairs list (<see cref="Map"/>).
/// </summary>
internal sealed class RoomGuide
{
    internal const string EnabledKey = "describe_rooms", DetailKey = "room_detail";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.DescribeRooms);
    internal static readonly string[] DetailNames = { "Short", "Full" };
    internal static bool FullOnEntry => ModSettings.GetInt(DetailKey, Defaults.RoomDetail) == 1;
    private const float RearmCm = 400f, InRoomCm = 100f;
    private const int None = int.MinValue;   // no space (passages have negative ids)
    /// <summary>Within this of a door Joker is in its DOORWAY, not in a room: a door to another field stands in front of
    /// space the walk map has behind it (West Building 1F's map holds the spiral-stair tower behind the door to 2F, and a
    /// teleport onto that door said "Round room, 16 meters across", live 2026-10-17) — he never walks in there.</summary>
    private const float DoorwayCm = 120f;

    /// <summary>The room or corridor Joker stands in now, with what its line needs (null = none, a doorway, a flight) —
    /// published whole for where-am-I (Flow worker) and slash (the key thread).</summary>
    internal static volatile Here? Current;
    internal sealed record Here(int Major, int Minor, int Div, WalkMap.Room Room, (Vector3 At, string Name)[] Doors, (Vector3 At, bool Up)[] Stairs,
                                (Vector3 At, string Name)[] Actions, WalkMap.RoomMap Rooms);

    /// <summary>The field's room cut and the space Joker stands in (any: a room, a corridor, a doorway) — the scanner lists
    /// only the stairs of that space (Haru, 2026-10-18: "the stairs make them only appear in the pathfinder in their rooms").</summary>
    internal static volatile Spaces? Map;
    internal sealed record Spaces(int Major, int Minor, WalkMap Walk, WalkMap.RoomMap Rooms, WalkMap.Room? Here);

    // Joker's position at the last poll, published WHOLE for the key thread (three floats written apart could be read half old:
    // one wrong direction word).
    private static volatile Position _at = new(default);
    private sealed record Position(Vector3 P);
    private static volatile bool _doorway;

    /// <summary>The space's line as seen from Joker at (x, y, z) (which level is "upper", where each thing lies): the shape and
    /// ways out, then — for a room — what is in it; <paramref name="full"/> = each thing and what lies beyond each way.</summary>
    internal static string LineFor(Here h, float x, float y, float z, bool full)
    {
        var pm = PalaceMap.For(h.Major, h.Minor, h.Div);
        Func<Vector3, bool>? unexplored = pm == null ? null : p => pm.AreaAt(p.X, p.Y, p.Z) is { } a && PalaceMap.Fogged(a.Flag);
        // only what the minimap draws, as the scanner lists (Haru, 2026-10-27: "some things are behind unexplored but we're
        // showing them, we don't want that" — the prison's 63 m hall said 16 ways out, the Safe Room's door and 12 hiding spots
        // with most of it still under the fog)
        Func<Vector3, bool>? shown = pm == null || MementosFloor.IsGenerated(h.Major, h.Minor) ? null : p => pm.Shows(p.X, p.Y, p.Z);
        var (outline, ways) = WalkMap.Describe(h.Room, h.Doors, h.Stairs, y, h.Rooms, unexplored, shown);
        string line = RoomRules.Line(outline, ways, full);
        if (!h.Room.Corridor && RoomRules.Contents(Things(h, x, z, shown), full, Native.GameLanguage.IsEnglish) is { Length: > 0 } inside) line += " " + inside;
        return line;
    }

    /// <summary>The space Joker stands in as a line needs it: the published one, else (a doorway, a stretch of passage it says
    /// nothing for) the cut's own space with this field's doors and stairs. Null off the cut.</summary>
    internal static Here? Space(int major, int minor, int div, FieldNavigator.PlaceSet places)
    {
        if (Current is { } h && h.Major == major && h.Minor == minor) return h;
        if (Map is not { } m || m.Major != major || m.Minor != minor || m.Here is not { } room) return null;
        var doors = places.Spots.Where(s => s.IsDoor || s.IsExit).Select(s => (At: new Vector3(s.X, s.Y, s.Z), s.Name)).ToArray();
        var stairs = CorridorGuide.Stairs;
        var steps = stairs.Major == major && stairs.Minor == minor ? stairs.Spots.Zip(stairs.Up).ToArray() : Array.Empty<(Vector3, bool)>();
        return new Here(major, minor, div, room, doors, steps, Array.Empty<(Vector3, string)>(), m.Rooms);
    }

    /// <summary>The ways out of a space, each where it leaves it (RoomRules' own list, in the world): a passage's are the rooms'
    /// openings into it. <c>Unexplored</c>: the game's map has not revealed what lies beyond.</summary>
    internal static List<(Vector3 At, string? What, bool Unexplored)> WaysOut(Here h, float y)
    {
        var pm = PalaceMap.For(h.Major, h.Minor, h.Div);
        Func<Vector3, bool>? unexplored = pm == null ? null : p => pm.AreaAt(p.X, p.Y, p.Z) is { } a && PalaceMap.Fogged(a.Flag);
        Func<Vector3, bool>? shown = pm == null || MementosFloor.IsGenerated(h.Major, h.Minor) ? null : p => pm.Shows(p.X, p.Y, p.Z);
        var list = new List<(Vector3, string?, bool)>();
        if (h.Room.Passage)
        {
            int part = -1 - h.Room.Id;
            foreach (var r in h.Rooms.Rooms)
                foreach (var o in r.Openings)
                    if (o.Passage == part && shown?.Invoke(o.At) != false)
                        list.Add((o.At, RoomRules.Brief(WalkMap.OutlineOf(r)), unexplored?.Invoke(r.Points.Length > 0 ? r.Centre : o.At) == true));
            return list;
        }
        var (_, ways) = WalkMap.Describe(h.Room, h.Doors, h.Stairs, y, h.Rooms, unexplored, shown);
        foreach (var w in ways)
            list.Add((new Vector3(h.Room.Centre.X + w.Dx, float.IsNaN(w.Y) ? y : w.Y, h.Room.Centre.Z + w.Dz), w.What, w.Unexplored));
        return list;
    }

    /// <summary>What lies in the room: the treasures still there (LootSpots, ChestSpots), the Shadows now (Shadows, with their
    /// facing), the hiding spots (CoverSpots) and the actions (climbs, jumps …) — each on its floor or within 1 m of its edge,
    /// and (but the Shadows, which keep the minimap's own rule, as in the scanner) where the minimap draws it.</summary>
    private static List<RoomRules.Thing> Things(Here h, float x, float z, Func<Vector3, bool>? shown)
    {
        var list = new List<RoomRules.Thing>();
        bool InRoom(float px, float py, float pz) => WalkMap.InOrBeside(h.Room, new Vector3(px, py, pz), InRoomCm);
        bool In(float px, float py, float pz) => InRoom(px, py, pz) && shown?.Invoke(new Vector3(px, py, pz)) != false;
        foreach (var l in LootSpots.For(h.Major, h.Minor, h.Div).Where(LootSpots.Available))
            if (In(l.X, l.Y, l.Z)) list.Add(new("treasure", l.Name, l.X - x, l.Z - z));
        foreach (var c in ChestSpots.For(h.Major, h.Minor, h.Div).Where(ChestSpots.Closed))
            if (In(c.X, c.Y, c.Z)) list.Add(new("treasure", c.Name, c.X - x, c.Z - z));
        var shadows = new List<Shadows.Symbol>();
        if (Shadows.TryGet(shadows))
            foreach (var s in shadows)
                if (InRoom(s.X, s.Y, s.Z))
                {
                    string kind = Describe.ShadowLooks.Kind(s);
                    list.Add(new(kind, kind, s.X - x, s.Z - z, ShadowFacing.Words(s.X, s.Z, s.FacingX, s.FacingZ, x, z)));
                }
        foreach (var cv in CoverSpots.For(h.Major, h.Minor, h.Div))
            if (In(cv.Stand.X, cv.Stand.Y, cv.Stand.Z)) list.Add(new("hiding spot", "hiding spot", cv.Stand.X - x, cv.Stand.Z - z));
        foreach (var (at, name) in h.Actions)
            if (In(at.X, at.Y, at.Z)) list.Add(new("action", name, at.X - x, at.Z - z));
        // the REAL WORLD (Haru's list, 2026-10-18): the people in the room and the things to examine there
        // — one thing checked from several spots (Leblanc's coffee siphon) is ONE thing, at its spot nearest Joker
        if (!Field.IsMetaverse(h.Major) && FieldNavigator.Places is { } ps && ps.Major == h.Major && ps.Minor == h.Minor)
            foreach (var p in ps.Spots.Where(p => !p.IsExit && !p.IsDoor && !p.IsAction && In(p.X, p.Y, p.Z))
                                      .GroupBy(p => p.Thing).Select(g => g.MinBy(p => (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)))
                                      .OrderBy(p => p.IsNpc ? 0 : 1))   // people first: "2 people, 4 things"
                list.Add(new(p.IsNpc ? "person" : "thing", p.Name, p.X - x, p.Z - z));
        return list;
    }

    internal RoomGuide()
    {
        Hotkeys.Register("describe this room", Hotkeys.VkSlash, () =>
        {
            // while Joker can walk or a dialogue is on screen; silent in menus and the title (Haru, 2026-10-19)
            if (!Field.JokerCanMove() && !DialogueReader.DialogueOnScreen) return;
            // a Mementos floor: the piece Joker is on, as the map cursor says it (Haru, 2026-10-23: "describe the plaice you are in
            // right now like strate north etc like how the g now")
            if (Field.TryGetCurrent(out int mm, out int mn2, out _) && MementosFloor.IsGenerated(mm, mn2) && MementosFloor.For(mm, mn2) is { } floor
                && WalkMap.For(mm, mn2) is { } fm && Field.TryGetDungeonPosition(out float fx, out _, out float fz)
                && MementosFloor.PieceAt(floor.Pieces, floor.Half, fx, fz) is var fp and >= 0)
            { Speech.SayAsync(MementosFloor.PieceLine(fm, floor, fp, you: false)); return; }
            var h = Current;
            bool here = h != null && Field.TryGetCurrent(out int major, out int minor, out _) && h.Major == major && h.Minor == minor;
            // outdoors in the real world: the street (Haru's list, 2026-10-18)
            if (!here && Field.TryGetCurrent(out int mj, out int mn, out int dv) && !Field.IsMetaverse(mj)
                && Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float px, out float py, out float pz)
                && WalkMap.For(mj, mn) is { } wm && !ZoneTracker.UsesRooms(wm, mj, mn, dv, FieldNavigator.Places, new Vector3(px, py, pz))
                && ZoneTracker.StreetLine(wm, mj, mn, dv, new Vector3(px, py, pz), new Vector3(px, py, pz)) is { } street)
            { Speech.SayAsync(street); return; }
            var at = _at.P;
            Speech.SayAsync(here ? LineFor(h!, at.X, at.Y, at.Z, full: true)
                            : _doorway ? ModWords.Get("nav.room.in_doorway", "In a doorway.") : ModWords.Get("nav.room.no_room", "No room here."));
        }, shift: false);   // slash alone (Haru, 2026-10-19); Shift + / is the dialogue reader
    }

    private string _field = "";
    private int _room = None, _candidate = None;
    private int _heldLook = None;   // the room whose look waited while the route guide or an auto walk ran (merge review, 2026-11-27)
    private WalkMap.RoomMap? _cut;                             // the room cut the ids below belong to
    private readonly Dictionary<int, WalkMap.Room> _said = new();
    private readonly Dictionary<int, string> _heard = new();   // a room's short line when it was last described

    /// <summary>One poll. True while Joker stands in a ROOM (not a corridor) — CorridorGuide leaves its junctions out there:
    /// inside an open room the street graph's crossings are not places.</summary>
    internal bool Tick(WalkMap map, int major, int minor, float x, float y, float z, FieldNavigator.PlaceSet places)
    {
        string key = $"{major}_{minor}";
        if (key != _field) { _field = key; _said.Clear(); _heard.Clear(); _room = _candidate = None; _cut = null; Current = null; Map = null; _doorway = false; }
        // the doors decide which pinches are doorways, and the things decide the counts: wait for this field's WHOLE list
        if (places.Major != major || places.Minor != minor || !places.Complete) return false;
        if (ModTutorial.HoldsLines(major, minor)) return false;   // the mod tutorial first, the room's line after it
        var here = new Vector3(x, y, z);
        if (_at.P != here) _at = new Position(here);
        var doors = places.Spots.Where(s => s.IsDoor || s.IsExit).Select(s => (At: new Vector3(s.X, s.Y, s.Z), s.Name)).ToArray();
        var rooms = map.Rooms(here, doors.Select(d => d.At).ToArray());
        if (rooms == null) { _room = _candidate = None; Current = null; return false; }
        var space = map.SpaceAt(rooms, here);
        // Another CUT — a rebuild after a door was learned locked, or another walkable island of the field — numbers its rooms
        // anew: the old ids mean other rooms now. Forget what was said; only when he still stands in the room he was in (a
        // rebuild around him) is it kept as said, so it does not come again as if walked into.
        if (!ReferenceEquals(rooms, _cut))
        {
            if (_cut != null)
            {
                bool stillThere = space != null && Current is { } was && WalkMap.InOrBeside(was.Room, here, InRoomCm);
                _said.Clear(); _heard.Clear(); _candidate = None;
                _room = stillThere ? space!.Id : None;
                if (stillThere) _said[space!.Id] = space!;
            }
            _cut = rooms;
        }
        Rearm(here);
        if (Map is not { } m || !ReferenceEquals(m.Rooms, rooms) || !ReferenceEquals(m.Here, space)) Map = new Spaces(major, minor, map, rooms, space);

        bool doorway = doors.Any(d => (d.At.X - x) * (d.At.X - x) + (d.At.Z - z) * (d.At.Z - z) < DoorwayCm * DoorwayCm && MathF.Abs(d.At.Y - y) < 200f);
        _doorway = doorway;
        if (space == null || doorway || (space.Passage && !space.Describable)) { _room = _candidate = None; Current = null; return false; }
        bool inRoom = !space.Corridor;

        var stairs = CorridorGuide.Stairs;
        var steps = stairs.Major == major && stairs.Minor == minor ? stairs.Spots.Zip(stairs.Up).ToArray() : Array.Empty<(Vector3, bool)>();
        var h = Current;
        if (h is null || !ReferenceEquals(h.Room, space) || h.Stairs.Length != steps.Length)
        {
            // not a climb onto moving collision that is away now (the Castle Gate's shut shortcut, RE_FINDINGS §82)
            var actions = places.Spots.Where(s => s.IsAction && !s.IsDoor && !s.IsExit && !FieldNavigator.LandsNowhere(map, s.Pair)).Select(s => (At: new Vector3(s.X, s.Y, s.Z), s.Name)).ToArray();
            Current = h = new Here(major, minor, places.Div, space, doors, steps, actions, rooms);
        }
        if (space.Id == _room)
        {
            // the look held while walking on: said once the walk or the guide ends with Joker still in the room
            if (_heldLook == space.Id && !(FieldNavigator.Guiding || FieldNavigator.AutoWalking))
            {
                _heldLook = None;
                Describe.PlaceDescriptions.RoomEntered(major, minor, map, rooms, space);
            }
            return inRoom;
        }
        if (space.Id != _candidate) { _candidate = space.Id; return inRoom; }   // two polls in it: walked in, not brushed
        _room = space.Id; _candidate = None; _heldLook = None;
        // the room's LOOK (place_looks.txt, a line anchored in it) follows the room's own line, once by the "Place descriptions" setting
        bool walkingOn = FieldNavigator.Guiding || FieldNavigator.AutoWalking;
        if (!Enabled || walkingOn || _said.ContainsKey(space.Id))
        {
            if (!walkingOn) Describe.PlaceDescriptions.RoomEntered(major, minor, map, rooms, space);
            else _heldLook = space.Id;
            return inRoom;
        }
        _said[space.Id] = space;
        // back in a room whose short line did not change: the shape alone (Haru: "won't that make it spammy") — the whole short
        // line, not only its counts: the ways the minimap has drawn since are news (2026-10-27)
        string heard = LineFor(h, x, y, z, full: false);
        string line = !space.Corridor && _heard.TryGetValue(space.Id, out var before) && before == heard
                      ? RoomRules.Again(WalkMap.OutlineOf(space)) : FullOnEntry ? LineFor(h, x, y, z, full: true) : heard;
        _heard[space.Id] = heard;
        if (line != ModWords.Get("nav.room.corridor", "Corridor.")) Speech.SayEventAsync(line);   // a bare corridor: nothing to tell; lang: mod text
        Describe.PlaceDescriptions.RoomEntered(major, minor, map, rooms, space);
        if (line == ModWords.Get("nav.room.corridor", "Corridor.")) return inRoom;   // lang: mod text
        LogDebug($"[Rooms] {key} {(space.Passage ? "passage" : space.Corridor ? "corridor" : "room")} {space.Id} ({space.AreaM2:F0} m2, peak {space.PeakCm:F0}, levels {space.Levels}): {line}");
        return inRoom;
    }

    /// <summary>A space Joker is now 4 m from every cell of comes back.</summary>
    private void Rearm(Vector3 here)
    {
        if (_said.Count == 0) return;
        foreach (var (id, r) in _said.ToList())
        {
            bool far = here.X < r.Bounds.X0 - RearmCm || here.X > r.Bounds.X1 + RearmCm || here.Z < r.Bounds.Z0 - RearmCm || here.Z > r.Bounds.Z1 + RearmCm
                       || r.Points.All(c => Vector3.DistanceSquared(c, here) > RearmCm * RearmCm);
            if (far) _said.Remove(id);
        }
    }
}
