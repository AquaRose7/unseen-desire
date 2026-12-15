using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>The MAP CURSOR's words (<see cref="MapCursor"/>): where it is from Joker, and the turn a held key follows. Pure
/// (modtests).</summary>
internal static class CursorWords
{
    private const float OnYouCm = 100f, LevelMinCm = 250f;
    internal const float LevelCm = 400f;   // one level of height (the map screen's floors count by it too)

    /// <summary>Comma in map mode: "13 meters north east of you, 15 meters to walk, one level up." / "On you."</summary>
    /// <param name="walkCm">The walk from Joker to it; null = no walking route.</param>
    internal static string Where(float dx, float dz, float dy, float? walkCm)
    {
        float flat = MathF.Sqrt(dx * dx + dz * dz);
        if (flat < OnYouCm && MathF.Abs(dy) < LevelMinCm) return ModWords.Get("nav.map.on_you", "On you.");
        var parts = new List<string> { ModWords.Fill("nav.cw.of_you", "{s1} {s2} of you", ("s1", Meters(flat)), ("s2", Compass.Toward(dx, dz))) };
        if (walkCm is { } w) parts.Add(ModWords.Fill("nav.cw.to_walk", "{s1} to walk", ("s1", Meters(w))));
        if (MathF.Abs(dy) >= LevelMinCm)
        {
            int n = Math.Max(1, (int)MathF.Round(MathF.Abs(dy) / LevelCm));
            parts.Add((dy > 0 ? ModWords.Plural("nav.cw.levels_up", n, "one level up", "{n} levels up")
                              : ModWords.Plural("nav.cw.levels_down", n, "one level down", "{n} levels down")).Replace("{n}", ModWords.Number(n)));   // lang: id (a slot)
        }
        if (walkCm == null) parts.Add(ModWords.Get("nav.cw.no_route", "no walking route"));
        return string.Join(", ", parts) + ".";
    }

    /// <summary>"Turns east." — a held key followed the way onto another compass point.</summary>
    internal static string Turns(Vector2 heading) => ModWords.Fill("nav.cw.turns", "Turns {s1}.", ("s1", Compass.Toward(heading.X, heading.Y)));

    /// <summary>THE TOP-DOWN CURSOR's turn words (north up: the PRESSED way is the reference, not the last step). A held cursor the floor takes more
    /// than <see cref="SlideDeg"/> off the pressed way says the compass point it turned onto, once; back within it, it says the pressed way again -
    /// "Turns east. Turns north." round a bend; a slide along a wall within it says nothing, the wall sounds tell it (live, 156_4: a diagonal held
    /// along a jagged wall said "Turns west. Turns south west. Turns west. Turns south west."). Returns the line, or null; <paramref name="said"/> is
    /// the way last said (the pressed way on a fresh press) and is updated.</summary>
    internal static string? TopDownTurn(Vector2 key, ref Vector2 said, Vector2 heading)
    {
        bool off = Angle(key, heading) > SlideDeg, wasOff = Angle(key, said) > SlideDeg;
        if (!off)
        {
            if (!wasOff) return null;
            said = key;
            return Turns(key);
        }
        if (wasOff && Compass.Toward(said.X, said.Y) == Compass.Toward(heading.X, heading.Y)) return null;
        said = heading;
        return Turns(heading);
    }
    internal const float SlideDeg = 50f;

    private static float Angle(Vector2 a, Vector2 b)
    {
        if (a.LengthSquared() <= 0f || b.LengthSquared() <= 0f) return 0f;
        float dot = Math.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f);
        return MathF.Acos(dot) * 180f / MathF.PI;
    }

    private static string Meters(float cm)
    {
        int m = Math.Max(1, (int)MathF.Round(cm / 100f));
        return ModWords.Meters(m, "0");
    }
}
