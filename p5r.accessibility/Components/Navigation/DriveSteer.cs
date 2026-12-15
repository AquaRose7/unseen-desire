using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>How a stick-driven move steers: the car (<see cref="AutoDrive"/>) and Joker on foot (the stick walk) differ only in these numbers.
/// Distances in cm, the tilts in the stick's -1 … 1.</summary>
/// <param name="CornerCm">A corner this near: aim at the next one.</param>
/// <param name="ArriveCm">The route's end this near: arrived (on foot: a coast's length, the push ends and he coasts onto it).</param>
/// <param name="SlowCm">Within this of the end, or of a sharp turn, the car eases off / the walk's dash is dropped.</param>
/// <param name="SharpDeg">A turn this sharp counts as the end for <see cref="SlowCm"/>.</param>
/// <param name="MinTilt">The eased push.</param>
/// <param name="MaxTilt">The push on the way.</param>
/// <param name="LookaheadCm">The aim: a point on the leg this far past his place on it (<see cref="DriveSteer.Carrot"/>), never past the corner;
/// infinite = the corner itself (the car).</param>
/// <param name="PastCm">Past the end (beyond the line square to the last leg) this near also counts as arrived: a car coasts and must not turn
/// round; on foot he turns back to it (the same as the arrival distance).</param>
/// <param name="RepelCm">Lean away from open ground ending closer than this (<see cref="DriveSteer.Repel"/>); 0 = never.</param>
internal readonly record struct SteerProfile(float CornerCm, float ArriveCm, float SlowCm, float SharpDeg, float MinTilt, float MaxTilt, float LookaheadCm,
                                             float PastCm, float RepelCm)
{
    /// <summary>The car (plan `2026-11-09-auto-drive.md`, heard by Haru: 8 drives, 8 arrivals).</summary>
    internal static readonly SteerProfile Drive = new(250f, 200f, 600f, 60f, 0.45f, 1f, float.PositiveInfinity, 400f, 0f);

    /// <summary>On foot (measured 2026-11-12, the stick walk's ledger): 45 – 70 % walks at a steady ~3.2 m/s, under 40 % he does not move, he
    /// coasts 0.23 m after the push — so one push, 0.55, all the way, ended a coast before the end; the run is the dash on top. The aim 1.5 m
    /// along the leg (the night sweep's pilot, 2026-11-13: aimed at a corner 17 m away he drifted 1.3 m off the clear line into a wall).</summary>
    /// The arrival on the stop itself (40 cm past it was outside 151_6's door trigger) and a lean off walls within 40 cm: the route keeps one
    /// 20 cm cell off them, his body reaches 40 - 45 cm (151_6's Wooden Box 2, held beside a blocked cell; the night sweep, 2026-11-13).
    // the lean from 60 cm: near objects the game's collision reached 45 - 50 cm past the map's edge of them (151_11's two by the treasure
    // room's doors, 151_6's Wooden Box 2: held 40 - 50 cm off a blocked cell; the night sweep, 2026-11-13)
    internal static readonly SteerProfile Walk = new(50f, 25f, 250f, 60f, 0.55f, 0.55f, 150f, 25f, 60f);
}

/// <summary>
/// THE STEERING OF A STICK-DRIVEN MOVE (pure; <see cref="AutoDrive"/>, plan `2026-11-09-auto-drive.md`; the stick walk, plan `2026-11-12-stick-walk.md`):
/// which corner of the route to aim at, the push of the stick that points there against the CAMERA (the stick is the camera's, as the player's
/// is), and how hard to push — by a <see cref="SteerProfile"/>. Positions on the flat, (x, z) in cm; yaws in the game's degrees (0 = +Z, 90 = +X:
/// <c>Native\Bearing</c>'s frame).
/// </summary>
internal static class DriveSteer
{
    /// <summary>The corner to aim at from <paramref name="here"/>: <paramref name="current"/> or a later one. The next once this one is within
    /// the profile's corner distance, or PASSED — beyond the line through it square to its own leg, as a car swinging wide of a turn passes it.
    /// Never past the last: the end is <see cref="Arrived"/>'s.</summary>
    internal static int Aim(Vector2 here, IReadOnlyList<Vector2> corners, Vector2 start, int current, SteerProfile p)
    {
        while (current < corners.Count - 1)
        {
            var c = corners[current];
            var leg = c - (current == 0 ? start : corners[current - 1]);
            bool near = Vector2.Distance(here, c) < p.CornerCm;
            bool past = leg.LengthSquared() > 1f && Vector2.Dot(here - c, leg) > 0f;
            if (!near && !past) break;
            current++;
        }
        return current;
    }

    /// <summary>At the route's end: within the profile's arrival distance of it, or past it (beyond the line through it square to the last leg)
    /// and within twice that — a car coasts, and one passing beside the end must not turn round for it.</summary>
    internal static bool Arrived(Vector2 here, IReadOnlyList<Vector2> corners, Vector2 start, SteerProfile p)
    {
        if (corners.Count == 0) return true;
        var end = corners[^1];
        float d = Vector2.Distance(here, end);
        if (d < p.ArriveCm) return true;
        var leg = end - (corners.Count > 1 ? corners[^2] : start);
        return d < p.PastCm && leg.LengthSquared() > 1f && Vector2.Dot(here - end, leg) > 0f;
    }

    /// <summary>Where to aim on the way to corner <paramref name="aim"/>: his place on the leg (the nearest point of it) moved the profile's
    /// lookahead along it, never past the corner — off the line he is pulled back onto it, the clear way the route found, instead of cutting
    /// straight at a far corner. An infinite lookahead is the corner itself.</summary>
    internal static Vector2 Carrot(Vector2 here, IReadOnlyList<Vector2> corners, Vector2 start, int aim, SteerProfile p)
    {
        var corner = corners[aim];
        if (float.IsInfinity(p.LookaheadCm)) return corner;
        var from = aim == 0 ? start : corners[aim - 1];
        var leg = corner - from;
        float len = leg.Length();
        if (len < 1f) return corner;
        var dir = leg / len;
        float along = Math.Clamp(Vector2.Dot(here - from, dir), 0f, len);
        return from + dir * MathF.Min(along + p.LookaheadCm, len);
    }

    /// <summary>The lean off walls: for each of eight ways, open ground ending under <paramref name="repelCm"/> along it
    /// (<paramref name="clearAlong"/>: cm of walkable ground that way) pushes back the other way in proportion. Two walls of a corridor cancel;
    /// zero in the open. Added to the aim's unit direction.</summary>
    internal static Vector2 Repel(Func<Vector2, float> clearAlong, float repelCm)
    {
        if (repelCm <= 0f) return Vector2.Zero;
        var sum = Vector2.Zero;
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.PI / 4f;
            var dir = new Vector2(MathF.Sin(a), MathF.Cos(a));
            float clear = clearAlong(dir);
            if (clear < repelCm) sum -= dir * ((repelCm - clear) / repelCm);
        }
        return sum.LengthSquared() < 1e-8f ? Vector2.Zero : sum;
    }

    /// <summary>The push (right, ahead; -1 … 1) toward the world direction (dx, dz), against the camera's yaw, at <paramref name="tilt"/>.</summary>
    internal static (float Right, float Ahead) Push(float dx, float dz, float cameraYawDeg, float tilt)
    {
        float len = MathF.Sqrt(dx * dx + dz * dz);
        if (len < 1f) return (0f, 0f);
        float yaw = cameraYawDeg * MathF.PI / 180f, s = MathF.Sin(yaw), c = MathF.Cos(yaw);
        float ahead = (dx * s + dz * c) / len, right = (dx * -c + dz * s) / len;
        return (right * tilt, ahead * tilt);
    }

    /// <summary>The turn at <paramref name="b"/> between the legs a → b and b → c: 0 (straight on) … 180 degrees (back the way it came).</summary>
    internal static float TurnDeg(Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 u = b - a, v = c - b;
        if (u.LengthSquared() < 1f || v.LengthSquared() < 1f) return 0f;
        float cos = Math.Clamp(Vector2.Dot(Vector2.Normalize(u), Vector2.Normalize(v)), -1f, 1f);
        return MathF.Acos(cos) * 180f / MathF.PI;
    }

    /// <summary>How hard to push: the profile's full tilt on the way; over the last slow distance before the end, or before a sharp turn, down
    /// to its eased tilt (the walk's two are the same: on foot there is no slower walk to ease into).</summary>
    internal static float Tilt(float toCorner, bool last, float turnDeg, SteerProfile p)
    {
        if (!last && turnDeg < p.SharpDeg) return p.MaxTilt;
        return Math.Clamp(toCorner / p.SlowCm * p.MaxTilt, p.MinTilt, p.MaxTilt);
    }

    /// <summary>The walk's run: the game's dash held with the push while the player holds their run key, except over the last slow distance
    /// before the end or a sharp turn — he walks into them, and stops a coast short.</summary>
    internal static bool Dash(float toCorner, bool last, float turnDeg, SteerProfile p, bool run)
        => run && ((!last && turnDeg < p.SharpDeg) || toCorner > p.SlowCm);
}
