namespace p5r.accessibility.Native;

/// <summary>
/// The pure part of WHO CAN WIELD an item, as the Electric Chair draws it (RE_FINDINGS §51i; the reads: <see cref="ItemWielder"/>).
/// </summary>
internal static class WielderRules
{
    /// <summary>FUN_140EA2BE0 on the item's flags (its record + 0): 0 melee, 1 ranged, 2 armor, 3 accessory, 4 / 5 the rest. Below 3
    /// the game hides a result nobody who has joined can wield; below 4 its card draws who can (Blood Red Capote 0x100000 → 2,
    /// Graceful Harp 0x200000 → 3, Pawzooka 0x10000 → 1; live, 2026-11-05).</summary>
    internal static int Category(uint flags)
        => (flags & 0x1FF) != 0 ? 0
         : (flags & 0x7FC00) != 0 ? 1
         : ((flags >> 20) & 1) != 0 ? 2
         : ((flags >> 21) & 1) != 0 ? 3
         : (int)((~(flags >> 25) & 1) | 4);

    /// <summary>The stamp under the result card (FUN_140E9E680): the index of its label in the game's table — 0 "Women-only", 1
    /// "Men-only", 2 "Everyone", 3 "Unknown", 4 "M/F" — or -1 for the one wielder's own name. By the item's equip mask: 0x226 the men
    /// (Joker, Ryuji, Yusuke, Akechi), 0x5D0 the women, 0x6FE or all bits everyone, 0x7F6 everyone but Morgana; no wielder =
    /// "Unknown".</summary>
    internal static int StampIndex(uint mask, int wielder) => wielder == 0 ? 3 : mask switch
    {
        0x226 => 1,
        0x5D0 => 0,
        0x6FE or 0xFFFFFFFF => 2,
        0x7F6 => 4,
        _ => -1,
    };
}
