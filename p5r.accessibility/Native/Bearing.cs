namespace p5r.accessibility.Native;

/// <summary>
/// Where a world offset lies for the LISTENER — the camera (it is the frame every sound is placed in, RE_FINDINGS §24):
/// azimuth CLOCKWISE from the camera's forward on the ground, elevation up. Pure (modtests checks it); the live yaw comes from
/// <see cref="Camera.Direction"/>.
/// Elevation is from the WORLD's up, not the camera's tilt (the third-person camera looks down at Joker: following its tilt
/// would put everything "below"), and the first metre of height counts as level, softly — a step or a ramp near Joker must
/// not swing a sound up and down, and crossing a hard threshold would jump it by ten degrees.
/// </summary>
internal static class Bearing
{
    private const float LevelBandCm = 100f, LowestDeg = -60f;

    /// <param name="gameYawDeg">The camera's yaw (0 = looking along +Z, 90 = along +X; north = 180).</param>
    internal static (float azimuthDeg, float elevationDeg) Of(float gameYawDeg, float dx, float dy, float dz)
    {
        float yaw = gameYawDeg * MathF.PI / 180f;
        float s = MathF.Sin(yaw), c = MathF.Cos(yaw);
        float ahead = dx * s + dz * c, right = dx * -c + dz * s;           // Camera.Axes: forward (s, c), right (-c, s)
        float az = MathF.Atan2(right, ahead) * 180f / MathF.PI;
        if (az < 0f) az += 360f;
        float rise = MathF.Sign(dy) * MathF.Max(0f, MathF.Abs(dy) - LevelBandCm);
        float el = rise == 0f ? 0f : MathF.Atan2(rise, MathF.Sqrt(dx * dx + dz * dz)) * 180f / MathF.PI;
        return (az, MathF.Max(el, LowestDeg));
    }

    /// <summary>darkvision-wotr's two cues (plans\2026-11-26-big-jobs-research.md), always on: Haru, 2026-11-27, "soo good ... make it
    /// the default, remove the old settings" - the near glide and the sharper centre are how every sound from a place is placed.</summary>
    internal const float NearWidthCm = 150f, CentreExponent = 0.82f;

    /// <summary><see cref="Of"/> for a sound that comes from a PLACE (a spot, a beacon, a Shadow), shaped by <see cref="Shape"/>
    /// (the near glide and the sharper centre). A direction only (a wall's quarter, a slope) keeps <see cref="Of"/>.</summary>
    internal static (float azimuthDeg, float elevationDeg) Source(float gameYawDeg, float dx, float dy, float dz)
    {
        var (az, el) = Of(gameYawDeg, dx, dy, dz);
        return (Shape(az, MathF.Sqrt(dx * dx + dz * dz), near: true, sharp: true), el);
    }

    /// <summary>The azimuth's SIDEWAYS part reshaped, its half (ahead / behind) kept. <paramref name="near"/>: inside
    /// <see cref="NearWidthCm"/> the sideways part follows the offset in centimetres, not the angle (r / width instead of r / d),
    /// so a spot passed at arm's length glides across instead of jumping from one ear to the other. <paramref name="sharp"/>:
    /// |sideways| ^ <see cref="CentreExponent"/>, so a small offset from straight ahead is already heard to one side (lining up
    /// on a beacon); 0 and 90 degrees stay where they are.</summary>
    internal static float Shape(float azimuthDeg, float distCm, bool near, bool sharp)
    {
        if (!float.IsFinite(azimuthDeg) || (!near && !sharp)) return azimuthDeg;
        float rad = azimuthDeg * MathF.PI / 180f;
        float side = MathF.Sin(rad), ahead = MathF.Cos(rad);
        if (near && distCm < NearWidthCm) side *= MathF.Max(distCm, 0f) / NearWidthCm;
        if (sharp && side != 0f) side = MathF.Sign(side) * MathF.Pow(MathF.Abs(side), CentreExponent);
        float deg = MathF.Asin(Math.Clamp(side, -1f, 1f)) * 180f / MathF.PI;   // -90 .. 90
        float az = ahead >= 0f ? deg : 180f - deg;
        return az < 0f ? az + 360f : az >= 360f ? az - 360f : az;
    }

    /// <summary>How far ahead (+1) / behind (-1) and right (+1) / left (-1) a world offset lies for a listener facing
    /// <paramref name="gameYawDeg"/> (<see cref="Camera.Relative"/> for the camera's own yaw).</summary>
    internal static (float ahead, float right) Relative(float gameYawDeg, float dx, float dz)
    {
        float len = MathF.Max(MathF.Sqrt(dx * dx + dz * dz), 1f);
        float yaw = gameYawDeg * MathF.PI / 180f, s = MathF.Sin(yaw), c = MathF.Cos(yaw);
        return ((dx * s + dz * c) / len, (dx * -c + dz * s) / len);
    }

    /// <summary>The listener's forward and right on the ground, as (x, z) (<see cref="Camera.Axes"/> for the camera's own yaw).</summary>
    internal static ((float x, float z) forward, (float x, float z) right) Axes(float gameYawDeg)
    {
        float yaw = gameYawDeg * MathF.PI / 180f, s = MathF.Sin(yaw), c = MathF.Cos(yaw);
        return ((s, c), (-c, s));
    }

    /// <summary>The game's yaw that looks NORTH (-z): the top-down map cursor's frame (<see cref="Camera.GameYawOf"/> of quarter 0).</summary>
    internal const float NorthYaw = 180f;
}
