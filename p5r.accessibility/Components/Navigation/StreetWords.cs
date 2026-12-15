namespace p5r.accessibility.Components.Navigation;

/// <summary>A real-world STREET in words, for slash outdoors (Haru's list, 2026-10-18: "streets described … full on
/// Shift + slash"): its name (ZoneTracker's), how long and which way it runs, the fixed places on it with their directions
/// from the listener, and its ways on. "Leblanc street, 40 meters, north to south. On it: Café Leblanc, east; Yongen-Jaya
/// Station, north. Ways on: north and south." Pure (modtests).</summary>
internal static class StreetWords
{
    internal readonly record struct Spot(string Name, float Dx, float Dz);

    private static string[] Axes => ModWords.List("nav.street.axis", "north to south", "north east to south west", "east to west", "north west to south east");
    private const float NamedOnlyM = 5f;

    /// <param name="axisDeg">The long axis as a compass bearing (folded to 0..180: 0 north–south, 90 east–west).</param>
    /// <param name="on">Fixed places on it, offsets from the listener (cm); a name said once (its nearest).</param>
    /// <param name="ways">The directions of its ways on, from its middle (cm).</param>
    internal static string Line(string name, float lengthM, float axisDeg, IReadOnlyList<Spot> on, IReadOnlyList<(float Dx, float Dz)> ways)
    {
        string head = name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : ModWords.Get("nav.street.street", "Street");
        var parts = new List<string>
        {
            lengthM >= NamedOnlyM
                ? ModWords.Fill("nav.street.head", "{s1}, {s2}, {s3}.", ("s1", head), ("s2", ModWords.Meters(MathF.Round(lengthM), "0")),
                    ("s3", Axes[(int)MathF.Round(((axisDeg % 180f + 180f) % 180f) / 45f) % 4]))
                : $"{head}."
        };
        var spots = on.GroupBy(s => s.Name).Select(g => g.MinBy(s => s.Dx * s.Dx + s.Dz * s.Dz)).ToList();
        if (spots.Count > 0)
            parts.Add(ModWords.Fill("nav.street.on_it", "On it: {s1}.", ("s1", string.Join("; ", spots.Select(s => $"{s.Name}, {Compass.Toward(s.Dx, s.Dz)}")))));
        var dirs = ways.OrderBy(w => Bearing(w.Dx, w.Dz)).Select(w => Compass.Toward(w.Dx, w.Dz)).Distinct().ToList();
        if (dirs.Count > 0 && lengthM >= NamedOnlyM)
            parts.Add(ModWords.Fill("nav.street.ways_on", "Ways on: {s1}.", ("s1", dirs.Count == 1 ? dirs[0]
                : string.Join(", ", dirs.Take(dirs.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + dirs[^1])));
        return string.Join(" ", parts);
    }

    private static float Bearing(float dx, float dz) => ((MathF.Atan2(dx, -dz) * 180f / MathF.PI) % 360f + 360f) % 360f;
}
