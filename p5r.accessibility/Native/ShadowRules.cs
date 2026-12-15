using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// THE GAME'S SIGHT AND AMBUSH VALUES, read live from its own tables (RE_FINDINGS 138; the rules are <see cref="ShadowSight"/>'s). Free reads.
///   · A Shadow's FIVE ZONES: its kind's table (field FTD list: 16 fldEmyNormalAction, 32 Relief, 14 Strong (Savage), 15 Rare, 33 Extra, 59
///     Death), the row FUN_141016430 picks (row 1 for symbol models 900 / 901 ...), the SET by the security (count 131, 135 under flag
///     0x50000016: A 1 - 79 %, B 80 %+, C 0 %; A outside a Palace), each zone {u16 distance, u16 full angle, u16 height, 0}, then the
///     Shadow's own scales (symbol + 0x60C angle, + 0x610 distance) and FUN_1410162B0's (× 1.5 dashing without Stealth Dash, × 0.5 a group
///     10+ levels below Joker) and 0x142851D44 bit 22's (unknown: × 1/3, zone 3 × 1/2).
///   · The CONTEXT: the security, Joker dashing (field + 0x28FC = 4), the abilities (Stealth Dash 283, Legendary Scoop 289, Chaînés Hook 254),
///     the ambush wedge (fldEmyCmnAction + 0x24, 270; − 30 off a Palace's ground), the dash factor (+ 0x50, 150), the hook's band and width
///     (fldPlayerParam + 0x72 / + 0x74 / + 0x70: 400 / 1500 / 200).
/// A value outside its sane range = unreadable (false): the hunt then speaks only what the game's own states say.
/// </summary>
internal static unsafe class ShadowRules
{
    private const long CmnAction = 0x1429008C8, PlayerParam = 0x1429008D8, NormalAction = 0x1429008F0, StrongAction = 0x1429008E0,
        RareAction = 0x1429008E8, ReliefAction = 0x142900970, ExtraAction = 0x142900978, DeathAction = 0x142900A48, ThirdWord = 0x142851D44;
    internal const int StealthDash = 283, LegendaryScoop = 289, ChainesHook = 254;
    private const int SecurityCount = 131, SecurityCountAlt = 135;
    private const uint SecurityAltFlag = 0x50000016, NoPalaceRulesFlag = 0x20000023;
    private const int OffMoveState = 0x28FC, OffSpecial = 0x1FE, MoveDash = 4;
    private const int SymbolTable = 0x69C0, SymbolStride = 0x700, OffAngleScale = 0x60C, OffDistScale = 0x610;

    internal readonly record struct Context(int Security, bool Palace, bool Dashing, bool StealthDash, bool LegendaryScoop, bool ChainesHook,
                                            bool Third, float DashPercent, float WedgeDeg, float HookMinCm, float HookMaxCm, float HookWidthCm,
                                            int JokerLevel, int WeakGap)
    {
        /// <summary>A strike on an unaware Shadow ambushes from any side (FUN_141092880 skips its angle): a Palace at 0 %, or Legendary Scoop.</summary>
        internal bool AnySide => Palace && (Security == 0 || LegendaryScoop);
    }

    internal static bool TryContext(out Context c)
    {
        c = default;
        if (!Field.TryGetCurrent(out int major, out int minor, out _)) return false;
        nint work = Field.Work();
        short move = 0, special = 0;
        if (work == 0 || !TryReadRaw(work + OffMoveState, &move, 2) || !TryReadRaw(work + OffSpecial, &special, 2)) return false;
        bool palace = major is >= 100 and < 200 && !(major == 190 && minor == 1) && special == 0 && GameFlags.IsSet(NoPalaceRulesFlag) != true;
        int security = GameFlags.Count(GameFlags.IsSet(SecurityAltFlag) == true ? SecurityCountAlt : SecurityCount) ?? -1;
        if (security is < 0 or > 100) return false;
        if (!U16(CmnAction, 0x50, out int dash) || dash is < 50 or > 400) return false;
        if (!U16(CmnAction, 0x24, out int wedge) || wedge is < 30 or > 360) return false;
        U16(PlayerParam, 0x72, out int hookMin);
        U16(PlayerParam, 0x74, out int hookMax);
        U16(PlayerParam, 0x70, out int hookWidth);
        uint third = 0;
        TryReadRaw(unchecked((nint)ThirdWord), &third, 4);
        var eye = Shadows.EyeContext();
        c = new Context(security, palace, move == MoveDash, ConfidantAbility.Active(StealthDash) == true, ConfidantAbility.Active(LegendaryScoop) == true,
                        ConfidantAbility.Active(ChainesHook) == true, (third & (1u << 22)) != 0, dash, special != 0 ? wedge - 30 : wedge,
                        hookMin is > 0 and < 5000 ? hookMin : 0, hookMax is > 0 and < 5000 ? hookMax : 0, hookWidth is > 0 and < 2000 ? hookWidth : 0,
                        eye?.Joker ?? 0, eye?.Gap ?? 10);
        return true;
    }

    /// <summary>The five zones of the Shadow in <paramref name="slot"/>, as it sees now (kind, set, its scales, the range factors).</summary>
    internal static bool TryZones(int slot, int kind, int maxLevel, in Context c, Span<SightZone> into)
    {
        if (into.Length < ShadowSight.ZoneCount || (uint)slot >= 20) return false;
        nint work = Field.Work();
        if (work == 0) return false;
        nint symbol = work + SymbolTable + slot * SymbolStride;
        nint model = 0;
        float angleScale = 0, distScale = 0;
        if (!TryReadRaw(symbol, &model, 8) || !TryReadRaw(symbol + OffAngleScale, &angleScale, 4) || !TryReadRaw(symbol + OffDistScale, &distScale, 4)) return false;
        if (!float.IsFinite(angleScale) || !float.IsFinite(distScale) || angleScale is <= 0.05f or > 20f || distScale is <= 0.05f or > 20f) return false;
        ulong handle = 0;
        if (model != 0) TryReadRaw(model, &handle, 8);
        int modelId = (int)((handle >> 20) & 0xFFFF);
        bool alt = model != 0 && (uint)(modelId - 900) < 2;
        short special = 0;
        TryReadRaw(work + OffSpecial, &special, 2);
        (long table, int row) = kind switch
        {
            0 => (NormalAction, alt ? 0xB8 : 0x10),
            1 => (ReliefAction, 0x10),
            2 or 6 => (StrongAction, alt ? 0xBA : 0x10),
            3 => (RareAction, special != 0 ? 0x28 : 0x10),
            4 => (ExtraAction, model != 0 && (short)(handle >> 20) == 0x1FF ? 0xA4 : 0x10),
            5 => (DeathAction, 0x10),
            _ => (0L, 0),
        };
        if (table == 0) return false;
        int set = !c.Palace ? 0x10 : c.Security >= 80 ? 0x38 : c.Security == 0 ? 0x60 : 0x10;
        float range = ShadowSight.Range(c.Dashing, c.StealthDash, c.DashPercent, c.JokerLevel, maxLevel, c.WeakGap);
        for (int z = 0; z < ShadowSight.ZoneCount; z++)
        {
            int at = row + set + z * 8;
            if (!U16(table, at, out int dist) || !U16(table, at + 2, out int angle) || !U16(table, at + 4, out int height))
                return false;
            if (dist is < 10 or > 20000 || angle is < 1 or > 360 || height is < 1 or > 5000) return false;
            float third = c.Third ? (z == 3 ? 0.5f : 1f / 3f) : 1f;
            into[z] = ShadowSight.Scaled(new SightZone(dist, angle, height), angleScale, distScale, range * third);
        }
        return true;
    }

    /// <summary>A u16 of a loaded field table: *(table) + its data offset (+ 0x10) + <paramref name="x"/> - the code's own reach
    /// (<c>*(uint*)(t + 0x10) + x + t</c>; a zone's x = the row FUN_141016430 picks + the set + 8 × the zone).</summary>
    private static bool U16(long pointer, int x, out int value)
    {
        value = 0;
        nint table = 0;
        uint off = 0;
        ushort v = 0;
        if (!TryReadRaw(unchecked((nint)pointer), &table, 8) || table < 0x10000 || !TryReadRaw(table + 0x10, &off, 4) || off > 0x1000) return false;
        if (!TryReadRaw(table + (nint)off + x, &v, 2)) return false;
        value = v;
        return true;
    }
}
