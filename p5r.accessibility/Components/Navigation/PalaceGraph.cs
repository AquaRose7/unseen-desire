namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A Palace's fields joined by their doors (palace_actions.txt: a door's script names the field it leads to; RE_FINDINGS §57d), for
/// the scanner's Palace list (Haru, 2026-11-01: "unlike p4 here you need to walk around the plaice to find your way"): from the field
/// Joker stands in, each field he may hear about and the door here that starts the shortest way there. Only KNOWN fields are walked
/// through, so a name is never learned from a field he has not seen; the field beyond a known one's door counts as listed, as the
/// scanner names that door anyway. Pure (modtests).
/// </summary>
internal static class PalaceGraph
{
    internal readonly record struct Door(int FromMajor, int FromMinor, float X, float Y, float Z, int ToMajor, int ToMinor);

    /// <param name="First">The door in the start field that begins the way.</param>
    /// <param name="Hops">How many doors it takes (1 = this door leads there).</param>
    internal readonly record struct Way(int Major, int Minor, int Hops, Door First);

    /// <summary>Breadth first over the DOORS, so each field gets its fewest doors. A field is not one place: the Central Hall's door to East
    /// Building 2F is on an upper floor, out of reach from its ground floor (live, 2026-11-01). <paramref name="start"/>: the doors Joker
    /// can reach now, in the caller's order (the nearest first gives the nearest door to a field with two). Through a door he arrives
    /// at the far field's door back (any of them, when it has several: the script's entrance is not known here), and goes on to
    /// what <paramref name="reach"/> says that door reaches; a far field with no door back: to all its doors.</summary>
    internal static List<Way> From(int major, int minor, IReadOnlyList<Door> start, IReadOnlyList<Door> all, Func<Door, Door, bool> reach, Func<int, int, bool> known)
    {
        var ways = new List<Way>();
        var listed = new HashSet<(int, int)> { (major, minor) };
        var from = new Dictionary<(int, int), List<Door>>();
        foreach (var d in all)
        {
            if (!from.TryGetValue((d.FromMajor, d.FromMinor), out var list)) from[(d.FromMajor, d.FromMinor)] = list = new();
            list.Add(d);
        }
        var seen = new HashSet<Door>();
        var queue = new Queue<(Door D, int Hops, Door First)>();
        foreach (var d in start) if (seen.Add(d)) queue.Enqueue((d, 1, d));
        while (queue.TryDequeue(out var at))
        {
            var d = at.D;
            if (listed.Add((d.ToMajor, d.ToMinor))) ways.Add(new Way(d.ToMajor, d.ToMinor, at.Hops, at.First));
            if (!known(d.ToMajor, d.ToMinor) || !from.TryGetValue((d.ToMajor, d.ToMinor), out var there)) continue;
            var back = there.Where(e => e.ToMajor == d.FromMajor && e.ToMinor == d.FromMinor).ToList();
            foreach (var e in there)
                if ((back.Count == 0 || back.Any(r => r == e || reach(r, e))) && seen.Add(e)) queue.Enqueue((e, at.Hops + 1, at.First));
        }
        return ways;
    }

    /// <summary>Nothing new lies behind this door: it leads to a field he has seen or to a safe room. Where next must not count it as a
    /// door not yet tried: the mod marks a door walked through only inside one field, so both sides of a door between two fields stayed
    /// "not tried" and sent Haru back and forth (2026-11-01). A door the data does not hold: false.</summary>
    internal static bool NothingNewBehind(IReadOnlyList<Door> doors, int major, int minor, float x, float z, Func<int, int, bool> known, int safeRoomMinor)
    {
        foreach (var d in doors)
            if (d.FromMajor == major && d.FromMinor == minor && (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) < SameDoorCm * SameDoorCm
                && (d.ToMinor >= safeRoomMinor || known(d.ToMajor, d.ToMinor))) return true;
        return false;
    }
    private const float SameDoorCm = 100f;

    /// <summary>The door at (x, z) of this field leads into a safe room.</summary>
    internal static bool LeadsToSafeRoom(IReadOnlyList<Door> doors, int major, int minor, float x, float z, int safeRoomMinor)
    {
        foreach (var d in doors)
            if (d.FromMajor == major && d.FromMinor == minor && d.ToMinor >= safeRoomMinor && (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) < SameDoorCm * SameDoorCm) return true;
        return false;
    }

    /// <summary>What a room's way out is called in the scanner, from the room line's words: "door to West Building 1F" -> "Door to
    /// West Building 1F", "wide open" -> "Wide way out", none -> "Way out"; a level stays after it ("Way out, on the upper level").</summary>
    internal static string WayName(string? what)
    {
        if (string.IsNullOrEmpty(what)) return "Way out";
        if (what.StartsWith("on the ")) return $"Way out, {what}";   // lang: mod text
        if (what.StartsWith("wide open")) return "Wide way out" + what["wide open".Length..];   // lang: mod text
        return char.ToUpperInvariant(what[0]) + what[1..];
    }
}
