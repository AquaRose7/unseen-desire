using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A PALACE's SCRIPTED BARRIERS (the night of 2026-11-11, RE_FINDINGS §122): placed objects too big for the walk map (the puzzles' moving parts)
/// whose collision a field script takes away and, in the same block, sets a flag. Kaneshiro's vault (154_9) rings the Golden Pig with an electric
/// fence of eight 540 cm panels (M200_008): D03_09_ELEC_OFF_01 / 02 lower the outer four and set 10912, then the inner four and set 10913, and the
/// field loads them lowered by those flags. The walk map had the fence open — the scanner said "Golden Pig 2, east, 5.9 meters", Backspace railed
/// Joker through the fence, and inside every way out was the fence (live). Each panel is closed in the walk map while its flag is clear: its
/// footprint from the game's files (navmesh\fences.txt, tools\fences.py). Some barriers stand only once an event RAISES them: 154_3's guard-room
/// panels go up with its trap (FSCR0154_003_160 sets 7260) and down when both camera boxes are cut (7265, 7266) — a row's Up flag (0: up from
/// the start). The flag test is passed in: pure (modtests).
/// </summary>
internal static class Fences
{
    /// <summary>One panel: its field, the script flag that takes it away, its corners (A-B one long side, C-D the other), its floor, and the flag
    /// that raises it (0: standing from the start).</summary>
    internal readonly record struct Panel(int Major, int Minor, int Flag, Vector2 A, Vector2 B, Vector2 C, Vector2 D, float Y, int Up = 0, int Gone = 0);

    private static Dictionary<(int, int), List<Panel>>? _panels;

    /// <summary>The field's panels still standing: walls (<see cref="BeamLine.Wall"/>). A flag that cannot be read keeps its panel up — a wall
    /// too many is "no walking route"; one too few walks him into the fence.</summary>
    internal static List<BeamLine.Beam> Standing(int major, int minor, Func<uint, bool?> isSet)
        => Panels().TryGetValue((major, minor), out var panels) ? Standing(panels, isSet) : new List<BeamLine.Beam>();

    internal static List<BeamLine.Beam> Standing(IEnumerable<Panel> panels, Func<uint, bool?> isSet)
        => panels.Where(p => (p.Up == 0 || isSet(MementosGates.FullId(p.Up)) != false) && isSet(MementosGates.FullId(p.Flag)) != true
                             && (p.Gone == 0 || isSet(MementosGates.FullId(p.Gone)) != true))
                 .Select(p => new BeamLine.Beam(p.A, p.B, p.C, p.D, p.Y, BeamLine.Wall)).ToList();

    /// <summary>"F154_009 10913 501 -7556 1041 -7556 501 -7515 1041 -7515 -200" (and a raising flag after: " 7260"; then, a turn-back line's, one
    /// more flag that takes it away: its hit's own presence slot - 155_7's trap triggers go once BIT 7544 is set: " 0 7544"), or null for a comment
    /// or a line that does not read whole.</summary>
    internal static Panel? Parse(string line)
    {
        if (line.StartsWith('#')) return null;
        string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length is not (11 or 12 or 13) || p[0].Length != 8 || p[0][0] != 'F') return null;
        if (!int.TryParse(p[0].AsSpan(1, 3), out int major) || !int.TryParse(p[0].AsSpan(5, 3), out int minor) || !int.TryParse(p[1], out int flag)) return null;
        var v = new float[9];
        for (int i = 0; i < 9; i++)
            if (!float.TryParse(p[i + 2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i])) return null;
        int up = 0, gone = 0;
        if (p.Length >= 12 && !int.TryParse(p[11], out up)) return null;
        if (p.Length == 13 && !int.TryParse(p[12], out gone)) return null;
        return new Panel(major, minor, flag, new(v[0], v[1]), new(v[2], v[3]), new(v[4], v[5]), new(v[6], v[7]), v[8], up, gone);
    }

    private static Dictionary<(int, int), List<Panel>> Panels()
    {
        if (_panels != null) return _panels;
        var table = new Dictionary<(int, int), List<Panel>>();
        try
        {
            // and the TURN-BACK lines (navmesh\turnbacks.txt, tools\turnbacks.py; RE_FINDINGS §129): a walk-in whose scene steps Joker back is a wall while
            // it does - 155_11's gatekeeper ("We should retreat for now, Joker") until the way out is secured (Haru, 2026-11-14: "there is a place the game
            // telling me to not go to but all the routes lead to it")
            foreach (string file in new[] { "fences.txt", "turnbacks.txt" })
            {
                string path = Path.Combine(ModDir, "navmesh", file);
                if (!File.Exists(path)) continue;
                foreach (string line in File.ReadLines(path))
                    if (Parse(line) is { } p)
                    {
                        if (!table.TryGetValue((p.Major, p.Minor), out var list)) table[(p.Major, p.Minor)] = list = new();
                        list.Add(p);
                    }
            }
        }
        catch (Exception ex) { LogError($"[Fences] {ex.Message}"); }
        return _panels = table;
    }
}
