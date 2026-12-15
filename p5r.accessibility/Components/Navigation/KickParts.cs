namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A KICK DOWN THAT OPENS A WAY (Haru, 2026-11-14, 155_3: "a place that says no route but when I went there I was able to press something to make a
/// route"; RE_FINDINGS §131), pure (modtests). The Kick Down's scene drops a laid-out part into the way it opens (155_3: part 1605 falls across the gap,
/// animation 1) and sets a story bit (7602); the field's setup puts it there again once the bit is on. Until then the walk map had the part standing -
/// every place past it "no walking route". navmesh\kick_parts.txt (tools\kick_parts.py, from the game's scripts): "F155_003_00 24 1605 1 7602" = HTB
/// stem, the Kick Down's hit, the part (movable.bin id), the animation the kick leaves it in, the bit. While the bit is off the walk map takes the
/// part as kicked (MovingCollision: routes go across), and a walk whose way meets it ends at the Kick Down first (FieldNavigator.WalkToShutDoor), as
/// at a shut door: the player kicks it, and the next walk goes on.
/// </summary>
internal static class KickParts
{
    internal readonly record struct Part(string Stem, int Hit, int Res, int Anim, int Bit);

    internal static List<Part> Parse(IEnumerable<string> lines)
    {
        var parts = new List<Part>();
        foreach (string line in lines)
        {
            if (line.StartsWith('#')) continue;
            string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 5 || !int.TryParse(p[1], out int hit) || !int.TryParse(p[2], out int res) || !int.TryParse(p[3], out int anim)
                || !int.TryParse(p[4], out int bit)) continue;
            parts.Add(new Part(p[0], hit, res, anim, bit));
        }
        return parts;
    }

    /// <summary>The parts of one field (any division: the part's id is the field's own).</summary>
    internal static IEnumerable<Part> In(IEnumerable<Part> parts, int major, int minor)
    {
        string head = $"F{major:D3}_{minor:D3}_";
        return parts.Where(p => p.Stem.StartsWith(head, StringComparison.Ordinal));
    }

    /// <summary>The pose the walk map takes for the part: the kicked one while the bit is OFF (not kicked yet: routes may cross where it will lie);
    /// the game's own once kicked or when the bit cannot be read (null).</summary>
    internal static int? PlannedPose(Part p, bool? kicked) => kicked == false ? p.Anim : null;
}
