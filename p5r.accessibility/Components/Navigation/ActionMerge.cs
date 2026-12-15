namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// WHEN TWO ACTION SPOTS OF ONE NAME ARE ONE ENTRY (pure; <c>FieldNavigator.AddSpot</c>). They merged when their spots and their landings lay
/// within 2 m of each other on the map - in x and z only, so ledges one floor apart became one entry, its way the first one's: 155_2's Jump
/// Down at y 5000 faces east to its landing, the one at 6000 north to its own; the walk went to the 6000 spot turned east and the game offered
/// nothing (the actions sweep, 2026-11-14: the game had offered it at the spot before the turn). 71 such pairs over the Palaces; a two-way jump
/// across a narrow gap merged its two ends too. Now one entry only when they also face the same way.
/// </summary>
internal static class ActionMerge
{
    /// <summary>Two ways within this angle are the same way.</summary>
    internal const float SameWayDeg = 30f;

    /// <summary>Do two action spots face the same way? Both without a way: yes; one without: no.</summary>
    internal static bool SameWay((float X, float Z)? a, (float X, float Z)? b)
    {
        if (a is not { } u || b is not { } v) return a == null && b == null;
        float lu = MathF.Sqrt(u.X * u.X + u.Z * u.Z), lv = MathF.Sqrt(v.X * v.X + v.Z * v.Z);
        if (lu < 1e-4f || lv < 1e-4f) return lu < 1e-4f && lv < 1e-4f;
        return (u.X * v.X + u.Z * v.Z) / (lu * lv) >= MathF.Cos(SameWayDeg * MathF.PI / 180f);
    }
}
