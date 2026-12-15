namespace p5r.accessibility.Components.Navigation;

/// <summary>One of a Shadow's five sight ZONES as the game keeps it (RE_FINDINGS 138): a flat distance, a FULL angle around its forward
/// (360 = all round) and a height (it sees that far above itself, twice that below).</summary>
internal readonly record struct SightZone(float DistCm, float AngleDeg, float HeightCm);


/// <summary>
/// THE GAME'S OWN SIGHT AND AMBUSH RULES (RE_FINDINGS 138, checked live 2026-11-25), pure. Positions in cm, the Shadow's forward its
/// rotation applied to (0, 0, 1) (Shadows.Symbol.Facing: the model's, the same within a degree). The zones:
///   0 the narrow beam ahead (normal: 11 m, 15°)      -> FOUND at once
///   1 the wider cone (16.8 m, 45°)                   -> SUSPICIOUS (found at once while Joker dashes without Stealth Dash)
///   2 close in front (2.5 m, the front half)          -> FOUND
///   3 close all round but straight behind (5 m, 320°) -> SUSPICIOUS (as zone 1)
///   4 all round (45 m) - the chase's reach, no notice
/// A strike AMBUSHES when the Shadow has not noticed Joker and, above 0 % security without Legendary Scoop, comes from the wedge straight
/// behind it: more than half the game's 270° off its forward (FUN_141092880). CHAÎNÉS HOOK (Kasumi, rank 4) reaches an unaware Shadow
/// straight ahead of Joker's facing, inside a band and a width, that does not face him (FUN_141091DC0).
/// </summary>
internal static class ShadowSight
{
    internal const int ZoneCount = 5;

    /// <summary>A zone as one Shadow sees it: the angle × its own angle scale (symbol + 0x60C, at most 360), the distance × its distance
    /// scale (+ 0x610), then the distance and the height × <paramref name="range"/> (FUN_1410162B0's dash and weak-Shadow factors, and the
    /// unknown flag's third).</summary>
    internal static SightZone Scaled(SightZone z, float angleScale, float distScale, float range)
        => new(z.DistCm * distScale * range, MathF.Min(360f, z.AngleDeg * angleScale), z.HeightCm * range);

    /// <summary>FUN_1410162B0: 1.5 while Joker dashes without Stealth Dash (the common table's 150 %), × 0.5 for a Shadow whose group's
    /// highest level is <paramref name="weakGap"/>+ below his.</summary>
    internal static float Range(bool dashing, bool stealthDash, float dashPercent, int jokerLevel, int maxLevel, int weakGap)
        => (dashing && !stealthDash ? dashPercent / 100f : 1f) * (jokerLevel > 0 && maxLevel > 0 && jokerLevel - maxLevel >= weakGap ? 0.5f : 1f);

    /// <summary>Degrees between the Shadow's forward and the line from it to Joker: 0 = straight ahead of it, 180 = straight behind.</summary>
    internal static float AngleOff(float fx, float fz, float dx, float dz)
    {
        float fl = MathF.Sqrt(fx * fx + fz * fz), dl = MathF.Sqrt(dx * dx + dz * dz);
        if (fl < 1e-6f || dl < 1e-6f) return float.NaN;
        return MathF.Acos(Math.Clamp((fx * dx + fz * dz) / (fl * dl), -1f, 1f)) * 180f / MathF.PI;
    }

    /// <summary>A strike on an UNAWARE Shadow ambushes: from any side at 0 % security or with Legendary Scoop, else only from the wedge
    /// straight behind it (more than half of <paramref name="wedgeDeg"/> off its forward - the game's 270, so 45° either side of behind).</summary>
    internal static bool StrikeAmbushes(float fx, float fz, float dx, float dz, float wedgeDeg, bool anySide)
        => anySide || AngleOff(fx, fz, dx, dz) > wedgeDeg / 2f;

    /// <summary>CHAÎNÉS HOOK's reach (FUN_141091DC0): the Shadow (sx, sy, sz = it minus Joker) straight ahead of Joker's facing (jfx, jfz,
    /// a unit vector) between <paramref name="minCm"/> and <paramref name="maxCm"/> along it, within <paramref name="widthCm"/> of that line and
    /// 2 m up or down, and NOT facing him: the line from Joker to it within half of <paramref name="wedgeDeg"/> of its own forward. Unaware,
    /// a clear line and the ability are the caller's.</summary>
    internal static bool HookReach(float jfx, float jfz, float sx, float sy, float sz, float shadowFx, float shadowFz,
                                   float minCm, float maxCm, float widthCm, float wedgeDeg)
    {
        if (sy < -HookHeightCm || sy > HookHeightCm) return false;
        float along = jfx * sx + jfz * sz;
        if (along <= minCm || along >= maxCm) return false;
        float lx = sx - jfx * along, lz = sz - jfz * along;
        if (lx * lx + lz * lz >= widthCm * widthCm) return false;
        return AngleOff(shadowFx, shadowFz, sx, sz) <= wedgeDeg / 2f;
    }
    internal const float HookHeightCm = 200f;   // DAT_1419A22EC / DAT_14199FE2C
}
