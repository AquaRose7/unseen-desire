using System.Numerics;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// Says WHERE YOU ARE as you move, the way a person would (Haru's design, 2026-09-19):
///   - the STREET you are on — "main street", "north east alley, dead end"; in a small indoor
///     space (under RoomM2) the ROOM instead, by the game's own place name;
///   - at a DOORWAY, the place it leads to — the exit's own name from the game ("Café Leblanc");
///   - in the square of a CROSSING, the ways out — "crossing: north east, south, west" — and
///     past it, whichever street you actually took.
/// Spoken once when the label changes — an event, not a stream — never over a route's own
/// guidance, and never cutting other speech off. The area's name (the game's own caption) is
/// said on every area / floor change. The mod menu's "Street names" turns the street labels on and off.
///
/// Street and crossing names are automatic (<see cref="WalkMap.Streets"/>); hand-made names per
/// field can replace them later. The earlier "Near [landmark]" labels were judged meaningless
/// for building a mental map and are gone from here ("Where am I" still names what is near).
/// </summary>
internal sealed class ZoneTracker
{
    internal const string StreetNamesKey = "street_names";
    /// <summary>The mod menu's "Street names" (was Numpad 9, a switch for the session; Haru, 2026-10-18, removed the numpad keys).</summary>
    internal static bool StreetNamesOn => ModSettings.GetBool(StreetNamesKey, Defaults.StreetNames);
    private (int, int, int) _field = (-1, -1, -1);
    private string _spoken = "", _candidate = "";
    private const float Doorway = 300f;   // cm from an exit's trigger: you are "at" that place (Palaces: forgotten past 4 m)
    // An indoor space smaller than this is ONE room, named by the game's own place name, not split
    // into streets: the street graph called Takemi's clinic "Backstreets passage, dead end" and
    // Untouchable "Central Street passage" (Haru). Measured offline: shop floors 3–9 m², the
    // classroom 42, the library 49 — the Underground Mall (588) keeps its corridors and crossings.
    private const float RoomM2 = 80f;

    /// <summary>The current label, for "Where am I".</summary>
    internal static string CurrentLabel { get; private set; } = "";

    /// <summary>The label, only once it is this field's: pressed just after arriving, the poll has not seen the new field yet and the label is still the old place's ("Café Leblanc, Inside. Shujin Academy, Classroom.", the night of 2026-11-03).</summary>
    internal static string LabelOf(int major, int minor, int div) => _labelField == (major, minor, div) ? CurrentLabel : "";
    private static (int, int, int) _labelField;

    // Outdoors, open ground and a street's name are the place's NAME ROW (PlaceKinds, its words in database\tools\outdoor_fields.py): the
    // English words tested on the name in the game's language left every place indoors in the other eight (2026-12-15).

    internal ZoneTracker()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ZoneTracker" }.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(60);   // was 250: a label arrived up to half a second after the border (Haru)
            try { Tick(); }
            catch (Exception ex) { LogError($"[Zones] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(2000); }
        }
    }

    private void Tick()
    {
        if (!GameHasFocus() || BattleState.InBattle || !Field.TryGetCurrent(out int major, out int minor, out int div)) return;

        var places = FieldNavigator.Places;
        if ((places.Major, places.Minor, places.Div) != (major, minor, div)
            || !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z))
        {
            FieldNavigator.RequestRefresh();   // idle-only and silent; a no-op once the list is current
            return;
        }
        if (Field.IsMetaverse(major)) DoorStates.Observe(major, minor, x, y, z, places.Spots);   // passed / locked doors
        if (_field != (major, minor, div) && ModTutorial.HoldsLines(major, minor)) return;   // the mod tutorial first, its name after
        if (_field != (major, minor, div))
        {
            // A new area (or floor): say its name — the game's own, the line it draws bottom-right.
            _field = _labelField = (major, minor, div); _spoken = _candidate = ""; CurrentLabel = "";   // live: Shibuya said the school's lane
            if (FieldNames.Of(major, minor, div) is { } name)
            {
                Speech.SayEventAsync(name + ".");
                _spoken = name;   // a small room's label is this very name: do not say it twice
            }
            Describe.PlaceDescriptions.Entered(major, minor, div);   // its description waits until Joker can move here
        }
        // The area's name is said at once (it says where a scene happens); the street labels are for a Joker who WALKS:
        // while a menu, a talk or a scene holds him they wait ("Hideout street, dead end" came mid rooftop meeting), and
        // the one he stands on is said once he can move.
        // and while an ACTION plays (a Climb, a Jump, the Grappling Hook's swing: JokerCanMove stays true through it) the floor titles, rooms
        // and labels wait too: the swing said "Chamber of Emptiness 1F" as it left (Haru, 2026-11-28: "silent the north south etc mid
        // animation") - where he lands is said once he has landed
        if (!Field.JokerCanMove() || Field.InAction()) { _candidate = ""; return; }
        Describe.PlaceDescriptions.CanMove(major, minor, div);   // the area's description, once, by the "Place descriptions" setting
        // a painting stepped into: its name and look - once he can move and has landed (the jump in is an action: review, 2026-11-28)
        if (Field.IsMetaverse(major)) PaintingNames.Observe(major, minor, div, x, y, z);
        var map = WalkMap.For(major, minor);
        if (map == null) { CurrentLabel = ""; return; }
        var here = new Vector3(x, y, z);

        // 1. a doorway: the nearest exit within reach names the spot
        string label = "";
        float nearest = float.MaxValue;
        foreach (var spot in places.Spots)
        {
            if (!spot.IsExit || MathF.Abs(spot.Y - y) > 150f) continue;
            float d = MathF.Sqrt((spot.X - x) * (spot.X - x) + (spot.Z - z) * (spot.Z - z));
            if (d < nearest) { nearest = d; if (d < Doorway) label = NavNames.Say(spot.Name); }   // the spot's English data name, said in the language ("Door": "Porte")
        }

        // IN A PALACE only the doorways are named (2026-09-28). The street graph has no landmarks to name Palace halls
        // after: offline it called them "south corridor 5" and "crossing: main corridor west and east, east corridor west
        // and east, south east corridor …" — noise, not places. Palace ROOMS are their own design (NAVIGATION_PREP §9).
        // With no street label to take over, a doorway is forgotten once Joker is clearly away from every exit, so
        // coming back to it names it again.
        bool metaverse = Field.IsMetaverse(major);
        string area = metaverse ? PalaceAreas(major, minor, div, x, y, z) : "";
        // A SMALL indoor space in the real world (a classroom, a café, a shop; Haru's list, 2026-10-18): its rooms are said as in
        // a Palace (RoomGuide, CorridorGuide) instead of street labels; doorways are still named. A big building keeps the
        // street graph (UsesRooms)
        bool indoors = !metaverse && UsesRooms(map, major, minor, div, places, new Vector3(x, y, z));
        // objects by name everywhere (Haru's list, 2026-10-18: the real world too — navmesh\palace_objects.txt holds 726 of
        // its chairs, desks, counters, shelves, monitors …; not its poles and trees)
        _objects.Tick(major, minor, x, y, z);
        // Not on a MEMENTOS floor (its map assembled from the track pieces, WalkMap.Floor): the room cut made the whole tunnel
        // net one "Open area, about 264 by 156 meters" (the floor's size, before it is explored) and the corridor lines called
        // its slopes stairs (walktest, Qimranut Area 1, 2026-10-23) — the pieces' own shapes speak there instead (PieceGuide).
        if (metaverse && !MementosFloor.IsGenerated(major, minor))
        {
            bool inRoom = _rooms.Tick(map, major, minor, x, y, z, places);
            _corridors.Tick(map, major, minor, x, y, z, inRoom);
        }
        else if (metaverse) _pieces.Tick(map, major, minor);
        if (indoors) _corridors.Tick(map, major, minor, x, y, z, _rooms.Tick(map, major, minor, x, y, z, places));   // + junctions and stairs, as in a Palace
        if (indoors && label == "")
        {
            CurrentLabel = FieldNames.Of(major, minor, div) ?? "";
            if (nearest > Doorway + 100f) _spoken = _candidate = "";
            return;
        }
        if (metaverse && label == "")
        {
            CurrentLabel = area;
            if (nearest > Doorway + 100f) _spoken = _candidate = "";
            return;
        }

        // 2. otherwise the street or the crossing under the player's feet — named by the field's landmarks, so not before the
        // WHOLE list is in (Shibuya's platform, 2026-10-19: "west corridor, dead end." on arrival, then "Ride Train corridor."
        // standing still, once the exits had come in)
        if (label == "" && !(places.Major == major && places.Minor == minor && places.Complete)) { CurrentLabel = ""; return; }
        if (label == "")
        {
            bool outdoors = IsOutdoors(major, minor, div);
            var streets = StreetsAt(map, major, minor, div, places, here);
            if (streets != null && !outdoors && streets.AreaM2 < RoomM2)
                label = FieldNames.Of(major, minor, div) ?? "";           // one room: its real name
            else
                label = streets == null ? "" : map.RegionAt(streets, here) is { } reg ? (reg.Said.Length > 0 ? reg.Said : reg.Name) : "";   // said in the game's language
        }
        CurrentLabel = label;
        if (!StreetNamesOn || FieldNavigator.Guiding || label == "" || label == _spoken) { _candidate = ""; return; }

        // Two polls (~120 ms) on the same new label before it is said: crossed, not brushed.
        if (label != _candidate) { _candidate = label; return; }
        _spoken = label; _candidate = "";
        Speech.SayEventAsync(label + ".");
    }

    /// <summary>The street graph a real-world field is named by (the map cursor asks the same one, so it says the same
    /// names): fixed places only lend their names — exits and buildings, never people.</summary>
    internal static WalkMap.StreetMap? StreetsAt(WalkMap map, int major, int minor, int div, FieldNavigator.PlaceSet places, Vector3 here)
    {
        var landmarks = places.Major == major && places.Minor == minor
            ? places.Spots.Where(sp => sp.IsExit)
                .Select(sp => new WalkMap.Landmark(sp.Name, new Vector3(sp.X, sp.Y, sp.Z), sp.Name.EndsWith(" Station") || sp.Name.Contains("Gate") ? 0 : 1))   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
                .GroupBy(l => l.Name).Select(grp => grp.First()).ToList()
            : new List<WalkMap.Landmark>();
        // the field's own place name when it names a STREET ("Shibuya, Central Street" -> "Central Street")
        string? place = FieldNames.Of(major, minor, div) is { } full ? full[(full.LastIndexOf(',') + 1)..].Trim() : null;
        bool street = place != null && PlaceKinds.NamesStreet(FieldNames.NameIds(major, minor, div).Last);
        return map.Streets(here, IsOutdoors(major, minor, div), landmarks, street ? place : null, IsOpenGround(major, minor, div));
    }

    /// <summary>Slash OUTDOORS (Haru's list, 2026-10-18): the street or crossing at <paramref name="at"/> in words —
    /// its name, length and way, the fixed places on it (directions from <paramref name="from"/>), its ways on; null off
    /// the map.</summary>
    internal static string? StreetLine(WalkMap map, int major, int minor, int div, Vector3 at, Vector3 from)
    {
        var places = FieldNavigator.Places;
        if (StreetsAt(map, major, minor, div, places, at) is not { } sm || map.RegionAt(sm, at) is not { } r) return null;
        var (axis, ways) = map.StreetShape(sm, r);
        var on = places.Major == major && places.Minor == minor
            ? places.Spots.Where(p => p.IsExit && MathF.Abs(p.Y - at.Y) < 300f && map.RegionAt(sm, new Vector3(p.X, p.Y, p.Z)) is { } pr && pr.Id == r.Id)
                          .Select(p => new StreetWords.Spot(p.Name, p.X - from.X, p.Z - from.Z)).ToList()
            : new List<StreetWords.Spot>();
        return StreetWords.Line(r.Said.Length > 0 ? r.Said : r.Name, r.LengthM, axis, on, ways);
    }

    /// <summary>The real world's indoor spaces up to this are ROOMS (RoomGuide); bigger ones keep the street graph — the
    /// school's floors (one field: three floors of hallways, 1,488 m2) came out as ONE "Odd-shaped room, about 53 by 32
    /// meters, on 3 levels" with 16 ways out (live, 2026-10-18); a classroom is 46 m2, the Underground Mall 588.</summary>
    internal const float IndoorRoomsM2 = 400f;

    /// <summary>Rooms here (RoomGuide, the cursor's rooms) — a Palace, or a SMALL indoor real-world space — else streets
    /// (ZoneTracker's labels, the street line, the cursor along streets).</summary>
    internal static bool UsesRooms(WalkMap map, int major, int minor, int div, FieldNavigator.PlaceSet places, Vector3 here)
        => Field.IsMetaverse(major)
           || !IsOutdoors(major, minor, div) && StreetsAt(map, major, minor, div, places, here) is { } sm && sm.AreaM2 <= IndoorRoomsM2;

    /// <summary>A real-world field OUTSIDE (by the game's own place name: a street, a square, a courtyard …) — streets
    /// there; inside, rooms.</summary>
    internal static bool IsOutdoors(int major, int minor, int div)
    {
        var (area, place, _) = FieldNames.NameIds(major, minor, div);
        return PlaceKinds.Outdoor(area, place);
    }

    /// <summary>Open ground outdoors - a beach, a park, the school's courtyard and rooftop: the street graph's strips are PATHS there (Haru,
    /// 2026-12-15: "it says main street on the beach which is weird").</summary>
    internal static bool IsOpenGround(int major, int minor, int div)
    {
        var (area, place, _) = FieldNames.NameIds(major, minor, div);
        return PlaceKinds.Paths(area, place);
    }

    // ---- Palace floors and areas (the game's own minimap, PalaceMap; RE_FINDINGS §64) --------------------------------------
    // Haru (2026-09-28 night): "name the floor like the map" — the minimap's floor TITLE when Joker changes floor inside a field
    // ("Old Castle 2F"); and "Unexplored area" when he walks into an area the game has not revealed yet (its fog flag still
    // clear, or set by the game in the last few seconds as he entered). An area is the game's REVEAL unit — a room with its
    // corridors, not one room (offline: "36 by 28 meters" spans three spaces) — so explored areas are not described by shape;
    // naming them by what is in them (objects, doors, stairs) is the next step.
    private readonly NearbyObjects _objects = new();
    private readonly CorridorGuide _corridors = new();
    private readonly RoomGuide _rooms = new();
    private readonly PieceGuide _pieces = new();
    private (int, int, int) _mapField = (-1, -1, -1);
    private int _floor = -1, _floorCandidate = -1;
    private long _floorSince;
    private ulong _area = ulong.MaxValue, _areaCandidate = ulong.MaxValue;
    private long _areaSince;
    private readonly HashSet<ulong> _seenHidden = new();
    private readonly Dictionary<ulong, long> _revealedAt = new();
    private const int SettleMs = 300;   // the new floor / area must hold this long: crossed, not brushed along a border
    private const float FloorMarginCm = 40f;

    /// <summary>Says the floor title and "Unexplored area" as they come; returns the floor title for "where am I".</summary>
    private string PalaceAreas(int major, int minor, int div, float x, float y, float z)
    {
        if (PalaceMap.For(major, minor, div) is not { } m) return "";
        long now = Environment.TickCount64;
        if (_mapField != (major, minor, div))
        {
            _mapField = (major, minor, div); _floor = _floorCandidate = -1; _area = _areaCandidate = ulong.MaxValue;
            _seenHidden.Clear(); _revealedAt.Clear();
        }

        int f = m.FloorOf(y);
        // A floor ends at a HEIGHT, and a stair landing can sit right on it: shuffling on West Building 2F's spiral landing
        // (336 / 368 cm) said "Old Castle 2F." / "Old Castle 1F." eight times in 11 s (2026-10-17). Leave the floor Joker is on
        // only once he is FloorMarginCm past its edge.
        if (_floor >= 0 && _floor < m.Floors.Length && f != _floor
            && y >= m.Floors[_floor].Low - FloorMarginCm && y < m.Floors[_floor].High + FloorMarginCm)
            f = _floor;
        // the game reveals an area as Joker walks in (a hidden hit spot sets its flag): remember when each one turned set
        foreach (var a in m.Areas)
        {
            if (a.Floor != f) continue;
            ulong key = Key(a);
            bool? set = GameFlags.IsSet(a.Flag);
            if (set == false) _seenHidden.Add(key);
            else if (set == true && _seenHidden.Remove(key)) _revealedAt[key] = now;
        }

        // FLOOR: said only on a change inside the field (entering, the area name has just been said), and only when its title
        // differs from the last floor's ("Old Castle 2F" for floors 1 and 2 is one floor to the player)
        if (f != _floor)
        {
            if (f != _floorCandidate) { _floorCandidate = f; _floorSince = now; }
            else if (now - _floorSince >= SettleMs)
            {
                string before = _floor >= 0 ? m.Floors[_floor].Title : "";
                _floor = f;
                string title = m.Floors[f].Title;
                if (before != "" && title != "" && title != before) Speech.SayEventAsync(title + ".");
            }
        }

        // AREA: "Unexplored area" on walking into one the game had not revealed
        var here = m.AreaAt(x, y, z);
        ulong inArea = here == null ? ulong.MaxValue - 1 : Key(here);
        if (inArea != _area)
        {
            if (inArea != _areaCandidate) { _areaCandidate = inArea; _areaSince = now; }
            else if (now - _areaSince >= SettleMs)
            {
                _area = inArea;
                if (here != null && StreetNamesOn && (PalaceMap.Fogged(here.Flag) || (_revealedAt.TryGetValue(inArea, out long at) && now - at < 5000)))
                    Speech.SayEventAsync(ModWords.Get("nav.zone.unexplored_area", "Unexplored area."));
                // walked in = explored, whether or not the game's own reveal spot was crossed (PalaceMap.Walk): said once
                if (here != null)
                    foreach (var over in m.AreasAt(x, y, z).Where(a => GameFlags.IsSet(a.Flag) == false).ToList()) PalaceMap.Walk(over.Flag);
            }
        }
        return m.Floors[f].Title;
    }

    private static ulong Key(PalaceMap.Area a) => ((ulong)(uint)a.Floor << 32) | a.Flag;
}
