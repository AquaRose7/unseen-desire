using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The game's BIT flags read straight from memory — the same test its own code inlines (the
/// Story list's "NEW" mark, FUN_140CE8960; the System menu's row check, FUN_140CF15B0):
///
///   16 special flags: pairs {u32 flag, u32 mask} at image+0x188E4E0 → (u32 @ image+0x28DF270 &amp; mask) != 0
///   any other:  section = *(u64*)(image+0x2511310 + (flag &gt;&gt; 28) * 16)
///               set     = (*(u32*)(section + ((flag &gt;&gt; 5) &amp; 0x7FFFFF) * 4) &gt;&gt; (flag &amp; 31)) &amp; 1
///
/// Verified 2026-09-25 against the Story list: a synopsis just read (0x18C) set, an unread one
/// (0x180) clear. A free read, so safe to poll — unlike <c>BIT_CHK</c> through Flow.
/// </summary>
internal static unsafe class GameFlags
{
    private const int SpecialPairs = 0x188E4E0, SpecialWord = 0x28DF270, Sections = 0x2511310;

    /// <summary>The flag's value, or null when a pointer hop fails.</summary>
    internal static bool? IsSet(uint flag)
    {
        uint* pairs = stackalloc uint[32];
        if (!TryReadRaw(BaseAddress + SpecialPairs, pairs, 128)) return null;
        for (int i = 0; i < 16; i++)
        {
            if (pairs[i * 2] != flag) continue;
            uint word = 0;
            return TryReadRaw(BaseAddress + SpecialWord, &word, 4) ? (word & pairs[i * 2 + 1]) != 0 : null;
        }

        nint section = 0;
        if (!TryReadRaw(BaseAddress + Sections + (nint)(flag >> 28) * 16, &section, 8) || section < 0x10000) return null;
        uint bits = 0;
        if (!TryReadRaw(section + (nint)((flag >> 5) & 0x7FFFFF) * 4, &bits, 4)) return null;
        return ((bits >> (int)(flag & 31)) & 1) != 0;
    }

    /// <summary>The flowscript's COUNT[n] (GET_COUNT / SET_COUNT): ints at 0x142855840 + n × 4 (COUNT[97] the crafting's "Left",
    /// CraftMenu; COUNT[6] the days left, MissionBanner). Null when it cannot be read.</summary>
    internal static int? Count(int n)
    {
        int value = 0;
        return (uint)n < 1024 && TryReadRaw(unchecked((nint)0x142855840L) + (nint)n * 4, &value, 4) ? value : null;
    }
}
