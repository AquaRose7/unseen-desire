using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// DOES THIS WALK PASS A SHUT DOOR? The auto walk's rail has no collision, so it went straight through a Palace's closed doors: the door's prompt never came and its script never ran
/// (the Annex's door to the Will Seed: the rail went through, the mod marked it "walked through" and U never offered it again; a player run from slot 3, 2026-11-02). The door a rail
/// would cross is where the walk ends; the prompt comes, the player opens it, and the next press goes on. A door crosses a leg when the leg changes sides of its plane within the door's
/// width; with no facing known, when the leg passes close by its middle and goes on past it. Pure (modtests).
/// </summary>
internal static class DoorLine
{
    /// <param name="HalfWidth">Half the door's own width (its laid-out frame, DoorMatch.Doorway) with a margin; 0 = not known: <see cref="HalfWidthCm"/>.
    /// 153_7's door 1603 is 314 cm wide: a path through its doorway 140 cm off its middle passed the fixed 120 and the walk went on into it shut
    /// (Haru's walks, 2026-11-28).</param>
    internal readonly record struct Shut(Vector3 At, float NX, float NZ, float HalfWidth = 0f);

    private const float HalfWidthCm = 120f, HeightCm = 150f, CloseByCm = 80f, GoesOnCm = 50f;

    /// <summary>The index of the first door the path crosses, or -1.</summary>
    internal static int FirstCrossed(Vector3 from, IReadOnlyList<Vector3> corners, IReadOnlyList<Shut> doors)
    {
        var a = from;
        foreach (var b in corners)
        {
            int best = -1;
            float bestAt = float.MaxValue;
            for (int i = 0; i < doors.Count; i++)
            {
                if (MathF.Abs(a.Y - doors[i].At.Y) > HeightCm && MathF.Abs(b.Y - doors[i].At.Y) > HeightCm) continue;
                float at = Crossing(new(a.X, a.Z), new(b.X, b.Z), doors[i]);
                if (at >= 0f && at < bestAt) (best, bestAt) = (i, at);
            }
            if (best >= 0) return best;
            a = b;
        }
        return -1;
    }

    /// <summary>How far along the leg (0 - 1) it crosses the door; negative when it does not.</summary>
    private static float Crossing(Vector2 a, Vector2 b, Shut d)
    {
        var at = new Vector2(d.At.X, d.At.Z);
        var leg = b - a;
        float length = leg.Length();
        if (length < 1f) return -1f;
        if (d.NX != 0f || d.NZ != 0f)
        {
            var n = new Vector2(d.NX, d.NZ);
            float sa = Vector2.Dot(a - at, n), sb = Vector2.Dot(b - at, n);
            if (sa == 0f || sb == 0f || MathF.Sign(sa) == MathF.Sign(sb)) return -1f;
            float t = sa / (sa - sb);
            return Vector2.Distance(a + leg * t, at) <= (d.HalfWidth > 0f ? d.HalfWidth : HalfWidthCm) ? t : -1f;
        }
        float along = Math.Clamp(Vector2.Dot(at - a, leg) / (length * length), 0f, 1f);
        var near = a + leg * along;
        return Vector2.Distance(near, at) <= CloseByCm && Vector2.Distance(near, b) >= GoesOnCm ? along : -1f;
    }
}
