using System.Globalization;
using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// DOOR THRESHOLDS (RE_FINDINGS §57h): a Palace room-model door's doorway can have NO floor in the collision mesh — a strip under
/// the threshold with no surface at all, so the two sides of the door were two islands. Kamoshida's 151_15: Door 3 (1950, 0,
/// -3225) cut the room's north part off — "Door 2, north, 25 meters, no walking route" and, once past it, "Door to Central Hall,
/// no walking route" back (Haru's run, 2026-10-28; 8 such splits over every Palace). Each door of
/// <c>navmesh\palace_actions.txt</c> (action 16, its position and facing, the game's own room models) lays floor at its height
/// across its doorway — only in cells with no ground within a step of that height: no second layer is ever added. Walls and
/// frames block as before (the blockers are the mesh's), and a LOCKED door closes the same doorway (<see cref="SetClosedDoors"/>).
/// </summary>
internal sealed partial class WalkMap
{
    private const float ThresholdHalfWidth = 120f, ThresholdHalfThick = 60f;   // cm: along the door's width / through it
    private const int OpenDoorAction = 16;

    private static Dictionary<(int, int), List<(Vector3 At, float NX, float NZ)>>? _thresholds;
    private static Dictionary<(int, int), List<(Vector3 At, float NX, float NZ, float Front)>>? _links;
    private static readonly object _thresholdsLock = new();

    /// <summary>The room-model doors of a Palace field: where each stands and the way it faces (none outside the Palaces).</summary>
    private static IReadOnlyList<(Vector3 At, float NX, float NZ)> ThresholdDoors(int major, int minor)
    {
        lock (_thresholdsLock)
        {
            if (_thresholds == null)
            {
                var table = new Dictionary<(int, int), List<(Vector3, float, float)>>();
                try
                {
                    // and the doorways of models the game never opens as doors (navmesh\door_thresholds.txt, action_hits.py --write: no fldDoorObject, no
                    // destination - not listed since 2026-11-14): a gimmick door the script opens needs its threshold once open; the maps as before
                    foreach (string file in new[] { "palace_actions.txt", "door_thresholds.txt" })
                    {
                        string path = Path.Combine(ModDir, "navmesh", file);
                        if (!File.Exists(path)) continue;
                        foreach (string line in File.ReadLines(path))
                        {
                            string[] p = line.Split(' ');
                            if (p.Length < 8 || p[0].Length != 8 || p[1] != "16") continue;
                            var key = (int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)));
                            float F(int k) => float.Parse(p[k], CultureInfo.InvariantCulture);
                            if (!table.TryGetValue(key, out var rows)) table[key] = rows = new();
                            rows.Add((new Vector3(F(2), F(3), F(4)), F(6), F(7)));
                        }
                    }
                }
                catch (Exception ex) { LogError($"[WalkMap] palace_actions.txt doors: {ex.Message}"); }
                _thresholds = table;
            }
            return _thresholds.TryGetValue((major, minor), out var doors) ? doors : Array.Empty<(Vector3, float, float)>();
        }
    }

    /// <summary>The doors of a field whose script loads ANOTHER field (navmesh\link_doors.txt, tools\link_doors.py), each with the way to the side he stands on. Nothing walks through
    /// one in this field, whatever the mesh has behind it: Kamoshida's Door to Safe Room (962, -5634) has East Building 3F's corridor at its back, and every route to that corridor went
    /// through it (the rail did, clipping the shut door; a player on foot could not. A player run from slot 3, 2026-11-02).
    /// An optional seventh column: how deep the door's own BODY reaches into his side (cm, measured live). Kaneshiro's two bank doors (154_1 and 154_2)
    /// stop him 177 cm before their line; the walk map had that floor open, a walk to the door ended 46 cm from it and the game held Joker in a 26 cm
    /// slot inside the door (Haru, 2026-11-10: "am I inside the door?"). That depth is closed in front of the door too.</summary>
    private static IReadOnlyList<(Vector3 At, float NX, float NZ, float Front)> LinkDoors(int major, int minor)
    {
        lock (_thresholdsLock)
        {
            if (_links == null)
            {
                var table = new Dictionary<(int, int), List<(Vector3, float, float, float)>>();
                try
                {
                    string path = Path.Combine(ModDir, "navmesh", "link_doors.txt");
                    if (File.Exists(path))
                        foreach (string line in File.ReadLines(path))
                        {
                            string[] p = line.Split(' ');
                            if (p.Length is not (6 or 7) || p[0].Length != 8 || p[0][0] != 'F') continue;
                            var key = (int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)));
                            float F(int k) => float.Parse(p[k], CultureInfo.InvariantCulture);
                            if (!table.TryGetValue(key, out var rows)) table[key] = rows = new();
                            rows.Add((new Vector3(F(1), F(2), F(3)), F(4), F(5), p.Length == 7 ? F(6) : 0f));
                        }
                }
                catch (Exception ex) { LogError($"[WalkMap] link_doors.txt: {ex.Message}"); }
                _links = table;
            }
            return _links.TryGetValue((major, minor), out var doors) ? doors : Array.Empty<(Vector3, float, float, float)>();
        }
    }

    /// <summary>Where a door's BODY ends on his side: a link door with a measured Front depth (Kaneshiro's bank doors) by its front face, any other
    /// door where it stands. What measures a room's ways out from it (Describe) finds the floor next to the face, not 1.4 m of sealed body away.</summary>
    internal static Vector3 DoorFace(Vector3 at)
    {
        LinkDoors(0, 0);   // the table, loaded once
        lock (_thresholdsLock)
            foreach (var list in _links!.Values)
                foreach (var (door, nx, nz, front) in list)
                    if (front > 0f && MathF.Abs(door.X - at.X) < 30f && MathF.Abs(door.Z - at.Z) < 30f && MathF.Abs(door.Y - at.Y) < 200f)
                        return at + new Vector3(nx, 0f, nz) * front;
        return at;
    }

    /// <summary>Close the ground BEHIND each door (the door's own cell stays his), from its plane to <see cref="SealThick"/> back — and, for a door
    /// whose body reaches into his side (its Front depth), that much in front of it as well.</summary>
    private Dictionary<int, float>? SealedCells(IReadOnlyList<(Vector3 At, float NX, float NZ, float Front)> doors)
    {
        if (doors.Count == 0) return null;
        var cells = new Dictionary<int, float>();
        foreach (var (at, nx, nz, front) in doors)
        {
            float wx = -nz, wz = nx;
            for (float s = -ThresholdHalfWidth; s <= ThresholdHalfWidth; s += _cell * 0.5f)
                for (float t = front > 0f ? -front : _cell; t <= SealThick; t += _cell * 0.5f)
                {
                    int i = CellX(at.X + wx * s - nx * t), j = CellZ(at.Z + wz * s - nz * t);
                    if (i >= 0 && j >= 0 && i < _w && j < _h) cells[j * _w + i] = at.Y;
                }
        }
        return cells;
    }
    private const float SealThick = 60f;

    /// <summary>Floor across each door's doorway where the mesh has none near the door's height (see the class comment).</summary>
    private int FillThresholds(List<float>?[] surfaces, IReadOnlyList<(Vector3 At, float NX, float NZ)> doors)
    {
        int added = 0;
        foreach (var (at, nx, nz) in doors)
        {
            if (nx == 0 && nz == 0) continue;
            float wx = -nz, wz = nx;   // along the door's width
            // Only a GAP between two floors: ground at the door's height on BOTH sides, just past the strip — a door on a balcony's
            // or a ledge's edge laid floor over the drop, and a door node at its centre height a layer in the air (review, 2026-10-28)
            if (!GroundBeside(surfaces, at, nx, nz, wx, wz, 1f) || !GroundBeside(surfaces, at, nx, nz, wx, wz, -1f)) continue;
            for (float s = -ThresholdHalfWidth; s <= ThresholdHalfWidth; s += _cell * 0.5f)
                for (float t = -ThresholdHalfThick; t <= ThresholdHalfThick; t += _cell * 0.5f)
                {
                    int i = CellX(at.X + wx * s + nx * t), j = CellZ(at.Z + wz * s + nz * t);
                    if (i < 0 || j < 0 || i >= _w || j >= _h) continue;
                    var list = surfaces[j * _w + i];
                    if (list != null && (list.Count >= MaxLayers || list.Any(y => MathF.Abs(y - at.Y) < MaxStep))) continue;
                    (surfaces[j * _w + i] ??= new List<float>(1)).Add(at.Y);
                    added++;
                }
        }
        return added;
    }

    /// <summary>Ground within a step of the door's height on one SIDE of it (<paramref name="side"/> ±1 along its facing), from the
    /// strip's edge to <see cref="SideReachCm"/> beyond it, within <see cref="SideWidthCm"/> of the door's middle.</summary>
    private bool GroundBeside(List<float>?[] surfaces, Vector3 at, float nx, float nz, float wx, float wz, float side)
    {
        for (float t = ThresholdHalfThick; t <= ThresholdHalfThick + SideReachCm; t += _cell * 0.5f)
            for (float s = -SideWidthCm; s <= SideWidthCm; s += _cell * 0.5f)
            {
                int i = CellX(at.X + wx * s + nx * t * side), j = CellZ(at.Z + wz * s + nz * t * side);
                if (i >= 0 && j >= 0 && i < _w && j < _h && surfaces[j * _w + i] is { } list && list.Any(y => MathF.Abs(y - at.Y) < MaxStep))
                    return true;
            }
        return false;
    }

    private const float SideReachCm = 60f, SideWidthCm = 60f;
}
