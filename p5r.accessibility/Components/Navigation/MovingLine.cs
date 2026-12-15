using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A MOVING PART OF UNKNOWN STATE ON THE WAY (a tester, 2026-11-09): 153_7's shutters (moving model 3273, closed at the floor, open 3 m
/// up) were not found live yet as he came into the field ("[Moving] … live none found": the room's layout loads near him), so the walk
/// map left them out and its route ran through their doorway; the rail, which has no collision, took Joker through the closed shutters
/// into the room behind them, a shut door on its other side. A walk now ends a meter before any pose of such a part that would stand in a
/// walker's way — its box over the body's height (+ 20 … + 180 cm over the path) — as it ends at a shut door; there the room is loaded,
/// and the next walk plans with the part's real pose. Pure: tested in modtests.
/// </summary>
internal static class MovingLine
{
    /// <summary>One pose of a moving part: its box (cm).</summary>
    internal readonly record struct Box(int Res, float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ);

    /// <summary>The first such part along the way: which, how far along the way (cm) it is met, and where the walk stops.</summary>
    internal readonly record struct Hit(int Res, float Along, Vector3 Stop);

    internal const float MarginCm = 30f, BackCm = 100f, BodyFromCm = 20f, BodyToCm = 180f;

    /// <summary>The boxes of a part's poses (each pose's triangle corners).</summary>
    internal static IEnumerable<Box> Boxes(int res, IEnumerable<Vector3[]> poses)
    {
        foreach (var v in poses)
        {
            if (v.Length == 0) continue;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in v)
            {
                minX = MathF.Min(minX, p.X); maxX = MathF.Max(maxX, p.X);
                minY = MathF.Min(minY, p.Y); maxY = MathF.Max(maxY, p.Y);
                minZ = MathF.Min(minZ, p.Z); maxZ = MathF.Max(maxZ, p.Z);
            }
            yield return new Box(res, minX, maxX, minY, maxY, minZ, maxZ);
        }
    }

    /// <summary>The first box the way from <paramref name="from"/> through <paramref name="corners"/> runs into (in x / z, the box widened by
    /// <see cref="MarginCm"/>, at a height where it stands in a walker's way), and the stop <see cref="BackCm"/> before it on that leg (never
    /// behind the leg's start); null when none.</summary>
    internal static Hit? First(Vector3 from, IReadOnlyList<Vector3> corners, IReadOnlyList<Box> boxes)
    {
        if (boxes.Count == 0) return null;
        var a = from;
        float done = 0f;
        foreach (var b in corners)
        {
            float len = Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
            float bestT = float.MaxValue;
            int bestRes = -1;
            foreach (var box in boxes)
            {
                if (Enter(a, b, box) is not { } t || t >= bestT) continue;
                float y = a.Y + (b.Y - a.Y) * t;
                if (box.MaxY < y + BodyFromCm || box.MinY > y + BodyToCm) continue;   // over his head or under his feet
                (bestT, bestRes) = (t, box.Res);
            }
            if (bestRes >= 0)
            {
                float at = len * bestT, back = MathF.Max(0f, at - BackCm);
                var stop = len > 0f ? Vector3.Lerp(a, b, back / len) : a;
                return new Hit(bestRes, done + at, stop);
            }
            done += len;
            a = b;
        }
        return null;
    }

    /// <summary>How far along the way (cm) it comes closest to <paramref name="point"/> (in x / z).</summary>
    internal static float AlongTo(Vector3 from, IReadOnlyList<Vector3> corners, Vector3 point)
    {
        var a = from;
        float done = 0f, best = float.MaxValue, bestAlong = 0f;
        var p = new Vector2(point.X, point.Z);
        foreach (var b in corners)
        {
            var a2 = new Vector2(a.X, a.Z);
            var d = new Vector2(b.X, b.Z) - a2;
            float len = d.Length(), t = len > 0f ? Math.Clamp(Vector2.Dot(p - a2, d) / (len * len), 0f, 1f) : 0f;
            float dist = Vector2.Distance(a2 + d * t, p);
            if (dist < best) (best, bestAlong) = (dist, done + len * t);
            done += len;
            a = b;
        }
        return bestAlong;
    }

    /// <summary>Where (0 – 1) the leg a → b enters the box widened by <see cref="MarginCm"/> in x / z; 0 when it starts inside; null when it
    /// misses it.</summary>
    private static float? Enter(Vector3 a, Vector3 b, Box box)
    {
        float t0 = 0f, t1 = 1f;
        if (!Slab(a.X, b.X - a.X, box.MinX - MarginCm, box.MaxX + MarginCm, ref t0, ref t1)) return null;
        if (!Slab(a.Z, b.Z - a.Z, box.MinZ - MarginCm, box.MaxZ + MarginCm, ref t0, ref t1)) return null;
        return t0;
    }

    private static bool Slab(float start, float delta, float min, float max, ref float t0, ref float t1)
    {
        if (MathF.Abs(delta) < 1e-6f) return start >= min && start <= max;
        float u0 = (min - start) / delta, u1 = (max - start) / delta;
        if (u0 > u1) (u0, u1) = (u1, u0);
        t0 = MathF.Max(t0, u0);
        t1 = MathF.Min(t1, u1);
        return t0 <= t1;
    }
}
