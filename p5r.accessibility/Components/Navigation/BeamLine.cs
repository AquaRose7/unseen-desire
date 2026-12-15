using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// DOES THIS WALK PASS AN INFRARED LASER? The walk map knows nothing of them: floor is floor. The auto walk's rail went straight into one in Madarame's Palace (the night of 2026-11-03): the
/// game's hit reaction began and the walk's end stood him over it, and he never moved again. The beam a walk would cross is where it ends, a meter short and turned across it; the game's
/// prompt comes, the player presses it, and the next press goes on. A beam the game offers no way through (<see cref="Wall"/>) is closed in the walk map instead (WalkMap.SetClosedDoors):
/// no route may ask for it. RE_FINDINGS §115. Pure (modtests).
/// </summary>
internal static class BeamLine
{
    /// <summary>What the beam's model is playing, as the game reads it to offer an action (FUN_1410ADCF0's caller): 1 Slide, 2 Jump, 3 neither.</summary>
    internal const int Slide = 1, Jump = 2, Wall = 3;

    /// <summary>FLDACTIONNAME's ids of the two ways through.</summary>
    internal const int SlideName = 5, JumpName = 4;

    /// <summary>The rectangle that hits: A, B along the beam, C, D the same on its other side. <paramref name="Y"/> its floor.</summary>
    internal readonly record struct Beam(Vector2 A, Vector2 B, Vector2 C, Vector2 D, float Y, int State)
    {
        internal bool CanPass => State is Slide or Jump;
        internal Vector2 Middle => (A + D) * 0.5f;
        internal int NameId => State == Jump ? JumpName : SlideName;
    }

    /// <summary>The first beam on a path: which, the legs walked whole before it, where to stop, the way across it. The stop is straight back from where the path comes in, and within the
    /// beam's width: the action is offered only there. A route that clipped its end stopped 10 cm outside it, and it said "Slide, here." with no prompt, over and over (153_2, a test run).
    /// And near its MIDDLE: at the end of 153_2's turned beam a painting's prompt covered the Slide, and the next press examined the painting again.</summary>
    internal readonly record struct Crossing(int Index, int WholeLegs, Vector3 Stop, Vector2 Way);

    internal const float StopBackCm = 100f, EndMarginCm = 40f, MiddleCm = 60f;
    private const float HeightCm = 150f;

    /// <summary>The first beam with a way through that the path goes into, or null. (A <see cref="Wall"/> is closed in the map: a route never asks for it.)</summary>
    internal static Crossing? First(Vector3 from, IReadOnlyList<Vector3> corners, IReadOnlyList<Beam> beams)
    {
        var a = from;
        for (int leg = 0; leg < corners.Count; leg++)
        {
            var b = corners[leg];
            var flatA = new Vector2(a.X, a.Z);
            var flatB = new Vector2(b.X, b.Z);
            float length = Vector2.Distance(flatA, flatB);
            int best = -1;
            float bestAt = float.MaxValue;
            for (int i = 0; i < beams.Count; i++)
            {
                if (!beams[i].CanPass || (MathF.Abs(a.Y - beams[i].Y) > HeightCm && MathF.Abs(b.Y - beams[i].Y) > HeightCm)) continue;
                if (Entry(flatA, flatB, beams[i]) is { } t && t < bestAt) (best, bestAt) = (i, t);
            }
            if (best >= 0)
            {
                var beam = beams[best];
                var depth = beam.C - beam.A;
                bool fromA = Vector2.Dot(depth, flatB - flatA) >= 0f;
                var across = depth.LengthSquared() > 0f ? Vector2.Normalize(fromA ? depth : -depth) : Vector2.Zero;
                var entry = Vector3.Lerp(a, b, bestAt);
                return new Crossing(best, leg, Stop(from, new(entry.X, entry.Z), entry.Y, beam, fromA ? beam.A : beam.C, across), across);
            }
            a = b;
        }
        return null;
    }

    /// <summary>THE WAYS THROUGH a beam that has one, as route steps (Haru, 2026-11-04: past 153_2's lasers every route said "no walking route"; "yes I agree"): once the game has
    /// shown its lasers the beam is closed in the walk map like a ledge, and its Slide or Jump links the two sides as a Climb does — from where he stands for the prompt,
    /// <see cref="StopBackCm"/> back from its side, to past its other side (<see cref="LandCm"/>: a Slide carried him 3 m past it, a Jump 2.3 m), both ways. Empty for a wall.</summary>
    internal static (Vector3 From, Vector3 To)[] Crossings(Beam b)
    {
        var depth = b.C - b.A;
        float d = depth.Length();
        if (!b.CanPass || d <= 0f || Vector2.Distance(b.A, b.B) <= 0f) return Array.Empty<(Vector3, Vector3)>();
        var across = depth / d;
        Vector2 near = (b.A + b.B) * 0.5f, far = (b.C + b.D) * 0.5f;
        Vector3 At(Vector2 p) => new(p.X, b.Y, p.Y);
        return new[] { (At(near - across * StopBackCm), At(far + across * LandCm)), (At(far + across * StopBackCm), At(near - across * LandCm)) };
    }
    internal const float LandCm = 200f;

    /// <summary>THE MAP CURSOR ACROSS a beam with a way through (Haru, 2026-11-25: the top-down cursor, "the map version for a blind player"): from
    /// <paramref name="p"/>, pushed along <paramref name="key"/> - within <paramref name="reachCm"/> of the beam's rectangle on either side, pushing across
    /// it (within 60 degrees), anywhere along its length (<see cref="EndMarginCm"/> past its ends) - the point <see cref="PastCm"/> beyond its far
    /// side; null otherwise, and for a wall.</summary>
    internal static Vector2? Across(Beam b, Vector2 p, Vector2 key, float reachCm)
    {
        if (!b.CanPass || key.LengthSquared() <= 0f) return null;
        var depthV = b.C - b.A; var lengthV = b.B - b.A;
        float depth = depthV.Length(), length = lengthV.Length();
        if (depth <= 0f || length <= 0f) return null;
        var across = depthV / depth;
        float s = Vector2.Dot(p - b.A, across), a = Vector2.Dot(p - b.A, lengthV / length);
        if (a < -EndMarginCm || a > length + EndMarginCm) return null;
        bool nearSide = s < depth / 2f;
        if (Vector2.Dot(Vector2.Normalize(key), nearSide ? across : -across) < 0.5f) return null;
        if ((nearSide ? -s : s - depth) > reachCm) return null;
        return nearSide ? p + across * (depth - s + PastCm) : p - across * (s + PastCm);
    }
    internal const float PastCm = 100f;

    /// <summary>Does the step from <paramref name="a"/> to <paramref name="b"/> come within <paramref name="marginCm"/> of the beam's rectangle, having
    /// started outside that margin (a cursor already at it may step away)? Tested every 10 cm along the step.</summary>
    internal static bool Enters(Beam beam, Vector2 a, Vector2 b, float marginCm)
    {
        if (RectDistance(beam, a) <= marginCm) return false;
        float length = Vector2.Distance(a, b);
        int n = Math.Max(1, (int)MathF.Ceiling(length / 10f));
        for (int i = 1; i <= n; i++)
            if (RectDistance(beam, Vector2.Lerp(a, b, i / (float)n)) <= marginCm) return true;
        return false;
    }

    /// <summary>How far <paramref name="p"/> is from the beam's rectangle (0 inside it).</summary>
    internal static float RectDistance(Beam b, Vector2 p)
    {
        var depthV = b.C - b.A; var lengthV = b.B - b.A;
        float depth = depthV.Length(), length = lengthV.Length();
        if (depth <= 0f || length <= 0f) return Vector2.Distance(p, b.A);
        float s = Vector2.Dot(p - b.A, depthV / depth), a = Vector2.Dot(p - b.A, lengthV / length);
        float dx = MathF.Max(0f, MathF.Max(-a, a - length)), dy = MathF.Max(0f, MathF.Max(-s, s - depth));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>The beam's own line: down the middle of its rectangle, from end to end.</summary>
    internal static (Vector2 From, Vector2 To) Centre(Beam b) => ((b.A + b.C) * 0.5f, (b.B + b.D) * 0.5f);

    /// <summary>The point of the beam's line nearest to <paramref name="p"/>: where its sound comes from.</summary>
    internal static Vector2 NearestOnCentre(Beam b, Vector2 p)
    {
        var (a, c) = Centre(b);
        var d = c - a;
        float l2 = d.LengthSquared();
        return l2 <= 0f ? a : a + d * Math.Clamp(Vector2.Dot(p - a, d) / l2, 0f, 1f);
    }

    /// <summary>Points along the beam's line, <paramref name="stepCm"/> apart and both ends: what a long one is listed by (the nearest is the
    /// row's). Its middle alone for a step of 0.</summary>
    internal static List<Vector2> CentreSpots(Beam b, float stepCm)
    {
        var (a, c) = Centre(b);
        float length = Vector2.Distance(a, c);
        if (stepCm <= 0f || length <= stepCm) return new() { (a + c) * 0.5f };
        int n = (int)MathF.Ceiling(length / stepCm);
        var spots = new List<Vector2>(n + 1);
        for (int i = 0; i <= n; i++) spots.Add(Vector2.Lerp(a, c, i / (float)n));
        return spots;
    }

    /// <summary>Where along the leg (0 - 1) it comes into the rectangle: 0 when it starts inside. Null when it never does.</summary>
    private static float? Entry(Vector2 a, Vector2 b, Beam beam)
    {
        var u = beam.B - beam.A;
        var v = beam.C - beam.A;
        float uu = u.LengthSquared(), vv = v.LengthSquared();
        if (uu <= 0f || vv <= 0f) return null;
        // in the rectangle's own coordinates it is [0, 1] on both axes: the leg clipped to that
        float enter = 0f, leave = 1f;
        foreach (var (start, delta) in new[] { (Vector2.Dot(a - beam.A, u) / uu, Vector2.Dot(b - a, u) / uu), (Vector2.Dot(a - beam.A, v) / vv, Vector2.Dot(b - a, v) / vv) })
        {
            if (MathF.Abs(delta) < 1e-6f)
            {
                if (start < 0f || start > 1f) return null;
                continue;
            }
            float t0 = -start / delta, t1 = (1f - start) / delta;
            if (t0 > t1) (t0, t1) = (t1, t0);
            enter = MathF.Max(enter, t0);
            leave = MathF.Min(leave, t1);
            if (enter > leave) return null;
        }
        return enter;
    }

    /// <summary>A meter back across from <paramref name="entry"/>, kept off the beam's ends. Where he stands already when that close to it.</summary>
    /// <param name="near">The corner of the near edge the width is measured from.</param>
    private static Vector3 Stop(Vector3 from, Vector2 entry, float y, Beam beam, Vector2 near, Vector2 across)
    {
        var along = beam.B - beam.A;
        float width = along.Length();
        if (width <= 0f) return new(entry.X, y, entry.Y);
        along /= width;
        float half = width * 0.5f, reach = MathF.Max(0f, MathF.Min(MiddleCm, half - EndMarginCm));
        float Clamped(Vector2 p) => Math.Clamp(Vector2.Dot(p - near, along), half - reach, half + reach);
        var here = new Vector2(from.X, from.Z);
        float short_ = Vector2.Dot(near - here, across), side = Vector2.Dot(here - near, along);
        if (short_ is >= 0f and <= StopBackCm && MathF.Abs(side - half) <= reach) return from;
        var stop = near + along * Clamped(entry) - across * StopBackCm;
        return new(stop.X, y, stop.Y);
    }
}
