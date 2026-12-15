using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using p5r.accessibility.Components.Navigation;

// WT_LASERS="<a [Lasers] line from a play log>": a Palace field's infrared lasers as the game had them on (FieldNavigator.LogLasers), closed in
// that field's walk map as the mod closes them once the game has shown its lasers (every wall and laser line, and each beam with a way through),
// and each Slide / Jump beam's two route steps (BeamLine.Crossings) added to --plan's edges. Unset = no lasers, as before.
//   WT_LASERS="[Lasers] 153_2: 10 on: beam 0 slide A(-2552, -23) B(-2252, -23) C(-2552, 117) D(-2252, 117) y 1; ..."
internal static class Lasers
{
    internal static (int Major, int Minor) Field = (-1, -1);
    internal static readonly List<BeamLine.Beam> All = new();

    internal static void Load()
    {
        if (Environment.GetEnvironmentVariable("WT_LASERS") is not { Length: > 0 } text) return;
        var head = Regex.Match(text, @"(\d+)_(\d+):");
        if (!head.Success) { Console.WriteLine("WT_LASERS: no field in it"); return; }
        Field = (int.Parse(head.Groups[1].Value), int.Parse(head.Groups[2].Value));
        static Vector2 P(Match m, int g) => new(float.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture), float.Parse(m.Groups[g + 1].Value, CultureInfo.InvariantCulture));
        foreach (Match m in Regex.Matches(text, @"(beam|line) \d+ (slide|jump|wall) A\((-?\d+), (-?\d+)\) B\((-?\d+), (-?\d+)\) C\((-?\d+), (-?\d+)\) D\((-?\d+), (-?\d+)\) y (-?\d+)"))
        {
            int state = m.Groups[2].Value switch { "slide" => BeamLine.Slide, "jump" => BeamLine.Jump, _ => BeamLine.Wall };
            All.Add(new BeamLine.Beam(P(m, 3), P(m, 5), P(m, 7), P(m, 9), float.Parse(m.Groups[11].Value, CultureInfo.InvariantCulture), state));
        }
        // WT_DOORS="x y z nx nz; ...": the doors the game had locked then (the [WalkMap] line's "locked door(s)"; facing from palace_actions.txt)
        var doors = (Environment.GetEnvironmentVariable("WT_DOORS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(d => d.Trim().Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray())
            .Where(v => v.Length == 5).Select(v => (new Vector3(v[0], v[1], v[2]), v[3], v[4])).ToList();
        WalkMap.For(Field.Major, Field.Minor)?.SetClosedDoors(doors, All);
        Console.WriteLine($"WT_LASERS: {All.Count} lasers closed in {Field.Major}_{Field.Minor}, {Steps(Field.Major, Field.Minor).Count} steps through them");
    }

    /// <summary>The beams' Slide / Jump steps, both ways, for this field (none for another).</summary>
    internal static List<RoutePlanner.Edge> Steps(int major, int minor)
        => (major, minor) != Field ? new() : All.SelectMany(b => BeamLine.Crossings(b).Select(c => new RoutePlanner.Edge(b.State == BeamLine.Jump ? "Jump" : "Slide", c.From, c.To))).ToList();
}
