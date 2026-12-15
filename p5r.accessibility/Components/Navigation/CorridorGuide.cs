using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// JUNCTIONS, STAIRS and DEAD ENDS in a Palace, said as Joker walks into them, in COMPASS words (Haru, 2026-09-28: "let's made
/// it based on the real direction, mean north … because north will always be right unlike left or right"; the example: West
/// Building 2F's ground level, "there is stairs but a blind player can easily move around without finding the way to go up
/// while it's small space"). From the walk map's street graph (<see cref="WalkMap.Streets"/> — the overworld's streets and
/// crossings; its automatic NAMES stay off in Palaces, the shapes are sound). RE_FINDINGS §64g; the rules: <see cref="CorridorRules"/>.
///   a junction (3+ real ways out)     "Junction: north, east, stairs up west."
///   a space a flight of stairs leads from   "Stairs up, east, 2 meters."   (pointed at the flight's first step)
///   a real corridor with no way on    "Dead end."   (not while the wall sounds are on: the wall ahead tells it)
/// Plain corridors and open rooms say nothing. A place is said on walking into it (two polls) and again only once Joker has
/// been 4 m away from it (Haru, 2026-10-17: no timer — "if you walked on it then you went back after 5 seconds and you don't
/// hear anything it'll be worse"); queued, never interrupting; quiet while a P route or an auto-walk runs (they take the
/// turns themselves). Mod menu: "Say junctions and stairs". Runs on ZoneTracker's poll (its gates apply).
/// It also publishes the island's STAIRS spots for <see cref="WallTones"/>, which plays the door sound from them (Haru:
/// "let them have the same sound, the mod will tell you stairs") — whatever the speech setting — and for the scanner's
/// Stairs category (<see cref="FieldNavigator"/>: walk or be guided to them).
/// </summary>
internal sealed class CorridorGuide
{
    internal const string EnabledKey = "junctions_stairs";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.JunctionsAndStairs);

    /// <summary>The stairs spots of the island Joker is on (published whole, never mutated) — for the wall sounds' thread.</summary>
    internal static volatile StairSet Stairs = new(-1, -1, Array.Empty<Vector3>(), Array.Empty<bool>());
    /// <param name="Up">Per spot: the foot of a flight going up (else the top of one going down).</param>
    internal sealed record StairSet(int Major, int Minor, Vector3[] Spots, bool[] Up);

    private string _field = "";
    private WalkMap.StreetMap? _streets;
    private List<CorridorRules.StairSpot> _spots = new();
    private readonly Dictionary<WalkMap.StreetMap, List<CorridorRules.StairSpot>> _spotsOf = new();
    private int _region = -1, _candidate = -1, _island = -1;
    private readonly Dictionary<int, float> _height = new();
    private readonly CorridorRules.Rearm _rearm = new();

    /// <param name="inRoom">Joker stands in a ROOM (RoomGuide): its line already gave the ways out, and the street graph's
    /// crossings inside an open room are not places — no junction lines there; stairs lines stay (they say how far).</param>
    internal void Tick(WalkMap map, int major, int minor, float x, float y, float z, bool inRoom)
    {
        string key = $"{major}_{minor}";
        if (key != _field) { _field = key; _streets = null; _island = -1; _spotsOf.Clear(); Forget(); Stairs = new(major, minor, Array.Empty<Vector3>(), Array.Empty<bool>()); }
        var here = new Vector3(x, y, z);
        // Keep the island's street map while Joker stays on that island: asking WalkMap.Streets from a floor cell its regions
        // leave out builds a NEW map each time — every rebuild forgot what had been said, and the spiral stair repeated
        // "Stairs up" on the way up (live, 2026-10-17).
        int island = map.IslandOf(here);
        var sm = _streets;
        if (sm == null || (island >= 0 && island != _island))
        {
            sm = map.Streets(here, false, Array.Empty<WalkMap.Landmark>());
            if (sm == null) return;
            _island = island;
        }
        if (!ReferenceEquals(sm, _streets))   // another island
        {
            // kept per island: finding the flights inside regions takes up to 0.3 s (offline sweep), and a jump back and forth
            // between two islands asked again each time — found BEFORE the island is taken, so a throw is tried again
            if (!_spotsOf.TryGetValue(sm, out var spots)) _spotsOf[sm] = spots = CorridorRules.StairSpots(map, sm, r => Height(map, r));
            _streets = sm;
            Forget();
            _spots = spots;
            Stairs = new(major, minor, _spots.Select(s => s.At).ToArray(), _spots.Select(s => s.Up).ToArray());
            LogDebug($"[Corridor] {key}: {sm.Regions.Count} regions, {_spots.Count} stairs spots");
        }
        _rearm.Update(here);
        if (!Enabled) return;
        var r = map.RegionAt(sm, here);
        if (r == null || r.Id == _region) { _candidate = -1; return; }
        if (r.Id != _candidate) { _candidate = r.Id; return; }                 // two polls in it: crossed, not brushed
        _region = r.Id; _candidate = -1;
        if (FieldNavigator.Guiding || FieldNavigator.AutoWalking) return;
        if (CorridorRules.Line(map, sm, r, here, WallTones.Enabled, o => Height(map, o), _spots) is { } line
            && !(inRoom && line.StartsWith("Junction")) && _rearm.Enter(map, r))   // lang: mod text
        {
            Speech.SayEventAsync(line);
            LogDebug($"[Corridor] region {r.Id} ({r.Kind}, {r.AreaM2:F0} m2): {line}");
        }
    }

    private void Forget() { _height.Clear(); _rearm.Clear(); _region = _candidate = -1; }

    private float Height(WalkMap map, WalkMap.Region r)
        => _height.TryGetValue(r.Id, out float h) ? h : _height[r.Id] = map.AverageHeight(r);
}
