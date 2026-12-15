using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The flowscript COUNTS read straight from memory — the rule FLD_GET_ALERT_VALUE's own code inlines (FUN_1411715D0,
/// `C:\p5r_re\scripts\alert_builtins.out`; RE_FINDINGS §75):
///
///   2 special counts: pairs {u32 count, u32 index} at image+0x188E4D0 → int at image+0x28DF284 + index*4
///   any other:        int at image+0x2855840 + count*4   (MissionBanner reads COUNT[6] there)
///
/// A free read, so safe to poll — unlike a builtin through Flow.
/// </summary>
internal static unsafe class GameCounters
{
    private const int SpecialPairs = 0x188E4D0, SpecialValues = 0x28DF284, Counts = 0x2855840;

    /// <summary>COUNT[<paramref name="count"/>], or null when a read fails.</summary>
    internal static int? Get(int count)
    {
        if (count < 0 || count > 0x400) return null;
        uint* pairs = stackalloc uint[4];
        if (!TryReadRaw(BaseAddress + SpecialPairs, pairs, 16)) return null;
        int value = 0;
        for (int i = 0; i < 2; i++)
            if (pairs[i * 2] == (uint)count)
                return TryReadRaw(BaseAddress + SpecialValues + (nint)pairs[i * 2 + 1] * 4, &value, 4) ? value : null;
        return TryReadRaw(BaseAddress + Counts + (nint)count * 4, &value, 4) ? value : null;
    }

    /// <summary>The Palace's SECURITY LEVEL (0–100 %): COUNT[0x83], or COUNT[0x87] once flag 0x50000016 is set — the
    /// builtin's own choice. Null when unreadable or out of range (silence beats a wrong number).</summary>
    internal static int? SecurityLevel()
    {
        bool? second = GameFlags.IsSet(0x50000016);
        if (second is null) return null;
        return Get(second.Value ? 0x87 : 0x83) is int v and >= 0 and <= 100 ? v : null;
    }
}
