using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// MEMENTOS' STORY WALLS (Haru, 2026-11-03: "I was able to auto walk inside a door and broke the game, then I can go to lower area where I shouldn't"):
/// the wall at a path's end ("...I didn't expect this wall to still be here.") is a laid-out model, M191_001, whose collision the area's start script
/// switches off only once the story opens it (BIT_CHK(flag) == 1 -> FLD_OBJ_MODEL_COLLIS(…, 0)). The walk map holds only the floor pieces: the
/// minimap's "Locked Door" stood inside the wall, Backspace put Joker there, and he went down to the next area. Each wall is closed in the walk map
/// while its flag is off: its box from the game's files (navmesh\mementos_gates.txt, tools\mementos_gates.py), turned and placed with the live floor
/// piece it stands in (<see cref="Place"/>). RE_FINDINGS §116. The flag test is passed in: pure (modtests).
/// </summary>
internal static class MementosGates
{
    /// <summary>One wall: its field, the script flag that opens it, the room model it stands in, its box in that model's space.</summary>
    internal readonly record struct Gate(int Major, int Minor, int Flag, int ModelMajor, int ModelMinor, float X0, float Z0, float X1, float Z1, float Y0);

    private static Dictionary<(int, int), List<Gate>>? _gates;

    /// <summary>The walls of the field still shut, as rectangles in the world (none when its floor is not up yet).</summary>
    /// <summary>A floor piece as the game laid it (WalkMap.FloorPart's fields): its room model, quarter turns, position.</summary>
    internal readonly record struct Piece(int ModelMajor, int ModelMinor, int Turns, float X, float Y, float Z);

    /// <summary>A point of the room model where the game put the piece: WalkMap.Place's own turn (kept here so the tests need no walk map).</summary>
    internal static Vector3 Place(Vector3 v, Piece p)
    {
        (int c, int s) = (p.Turns & 3) switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
        return new Vector3(v.X * c + v.Z * s + p.X, v.Y + p.Y, -v.X * s + v.Z * c + p.Z);
    }

    internal static List<BeamLine.Beam> Shut(int major, int minor, IEnumerable<Piece> parts, Func<uint, bool?> isSet)
    {
        var walls = new List<BeamLine.Beam>();
        if (!Gates().TryGetValue((major, minor), out var gates)) return walls;
        foreach (var g in gates)
        {
            if (isSet(FullId(g.Flag)) == true) continue;
            foreach (var p in parts)
            {
                if (p.ModelMajor != g.ModelMajor || p.ModelMinor != g.ModelMinor) continue;
                Vector2 At(float x, float z) { var w = Place(new Vector3(x, g.Y0, z), p); return new(w.X, w.Z); }
                walls.Add(new BeamLine.Beam(At(g.X0, g.Z0), At(g.X1, g.Z0), At(g.X0, g.Z1), At(g.X1, g.Z1), p.Y + g.Y0, BeamLine.Wall));
            }
        }
        return walls;
    }

    /// <summary>A script's flag number as the game's own id: 3072, 3072, 5120 then 512-flag sections, each at its own top nibble (6745 = 0x20000259).</summary>
    internal static uint FullId(int script)
    {
        int[] sizes = { 3072, 3072, 5120, 512, 512, 512 };
        int n = script;
        for (int s = 0; s < sizes.Length; s++)
        {
            if (n < sizes[s]) return ((uint)s << 28) | (uint)n;
            n -= sizes[s];
        }
        return uint.MaxValue;
    }

    internal static Gate? Parse(string line)
    {
        string[] p = line.Split(' ');
        if (p.Length < 9 || p[0].Length != 8 || p[0][0] != 'F' || p[2].Length != 8 || p[2][0] != 'F') return null;
        float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
        return new Gate(int.Parse(p[0].AsSpan(1, 3)), int.Parse(p[0].AsSpan(5, 3)), int.Parse(p[1]), int.Parse(p[2].AsSpan(1, 3)), int.Parse(p[2].AsSpan(5, 3)),
                        F(3), F(4), F(5), F(6), F(7));
    }

    private static Dictionary<(int, int), List<Gate>> Gates()
    {
        if (_gates != null) return _gates;
        var table = new Dictionary<(int, int), List<Gate>>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "mementos_gates.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                    if (!line.StartsWith('#') && Parse(line) is { } g)
                    {
                        if (!table.TryGetValue((g.Major, g.Minor), out var list)) table[(g.Major, g.Minor)] = list = new();
                        list.Add(g);
                    }
        }
        catch (Exception ex) { LogError($"[MementosGates] {ex.Message}"); }
        return _gates = table;
    }
}
