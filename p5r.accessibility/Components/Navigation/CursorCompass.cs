using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE TOP-DOWN CURSOR'S EIGHT WAYS (Haru, 2026-11-25: "if you play a top down game, where you can move in 8 directions"; "always north"): I north,
/// L east, K south, J west - whatever the game's camera does - and a key held beside the one pressed makes the diagonal (I with L held: north east), as
/// does the pad's right stick pushed between two ways. Pure (modtests).
/// </summary>
internal static class CursorCompass
{
    /// <summary>The way a cursor key moves, as a unit (x, z) on the ground (north = -z, east = +x).</summary>
    /// <param name="keyDeg">The pressed key's own bearing, clockwise from north: I 0, L 90, K 180, J -90 (or 270).</param>
    /// <param name="north">I is held (and the same for K, J, L): a key across the pressed one turns it half way toward itself; both across, or none, keep it.</param>
    /// <param name="stick">The pad's right stick (x right, y up) when it pressed the key, else null: its own angle to the nearest 45 degrees, when that
    /// is within 45 degrees of the key it pressed.</param>
    internal static Vector2 Way(float keyDeg, bool north, bool south, bool west, bool east, (float X, float Y)? stick = null)
    {
        float key = Norm(keyDeg), bearing = key;
        if (stick is { } s && s.X * s.X + s.Y * s.Y >= StickMin * StickMin)
        {
            float b = Norm(MathF.Round(MathF.Atan2(s.X, s.Y) * 180f / MathF.PI / 45f) * 45f);
            if (Off(b, key) <= 45f) bearing = b;
        }
        else if (key is 0f or 180f)
        {
            // I or K: east or west held beside it
            if (east != west) bearing = Norm(key + (key == 0f ? (east ? 45f : -45f) : (east ? -45f : 45f)));
        }
        else if (north != south) bearing = Norm(key + (key == 90f ? (north ? -45f : 45f) : (north ? 45f : -45f)));
        return Unit(bearing);
    }

    /// <summary>A diagonal way (north east, south west ...), not one of the four keys' own.</summary>
    internal static bool IsDiagonal(Vector2 way) => MathF.Abs(way.X) > 0.1f && MathF.Abs(way.Y) > 0.1f;

    /// <summary>The unit (x, z) of a bearing clockwise from north; the tiny parts of a right angle made exactly 0.</summary>
    internal static Vector2 Unit(float bearingDeg)
    {
        float b = bearingDeg * MathF.PI / 180f, x = MathF.Sin(b), z = -MathF.Cos(b);
        return new Vector2(MathF.Abs(x) < 1e-4f ? 0f : x, MathF.Abs(z) < 1e-4f ? 0f : z);
    }

    internal const float StickMin = 0.5f;   // of full: a stick pushed less is the keys' own way

    private static float Norm(float deg) => (deg % 360f + 360f) % 360f;
    private static float Off(float a, float b) => MathF.Abs((a - b + 540f) % 360f - 180f);
}
