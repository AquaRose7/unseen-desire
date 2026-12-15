using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// WHO CAN WIELD an item, as the Electric Chair decides it (RE_FINDINGS §51i; Haru, 2026-11-05: Itemize's Verify card said "becomes
/// Pawzooka" where the game draws "?????", "Cannot be created. No known wielder." and an "Unknown" stamp, and the list "UNKNOWN"):
///
///   FUN_140E732A0(item) = the first member, Joker and then round the JOIN RING, who has joined and can equip it, else 0. The ring:
///   9 u16 unit ids at 0x141897180 (1 2 3 4 5 6 7 9 10: no Futaba), each with its join flag (u32 at 0x141897198; 0xFFFFFFFF =
///   always; 2 Ryuji 0x40000030 … 10 Kasumi 0x40000038). A member counts when his unit (0x142851A90 + id × 0x2A0) + 4 (u16) is 1
///   and the item's equip mask (<see cref="ItemData.EquipMask"/>) has the bit his unit + 8 names.
///   HIDDEN (FUN_140EA3D20, the list's and the Compendium's row drawers FUN_140E88080 / FUN_140E619B0, the card FUN_140E94650):
///   <see cref="WielderRules.Category"/> below 3 (weapons and armor) and no wielder.
///   The STAMP (FUN_140E9E680): <see cref="WielderRules.StampIndex"/> → the game's labels, *(0x1428FFDA0)'s FTD rows of 0x30
///   ("Women-only", "Men-only", "Everyone", "Unknown", "M/F"), or the one wielder's given name (FUN_140D6E720).
///
/// Checked live 2026-11-05 (Joker, Ryuji, Morgana, Ann and Yusuke joined): the 16 hidden results of the whole table are exactly the
/// weapons of Makoto, Haru, Akechi and Kasumi (masks 0x40, 0x80, 0x200, 0x400); Nekomata's Pawzooka hidden, Matador's Blood Red
/// Capote "Men-only", Orpheus's Graceful Harp "Everyone", as drawn.
/// </summary>
internal static unsafe class ItemWielder
{
    private const int Ring = 0x1897180, RingFlags = 0x1897198, RingSize = 9, Units = 0x2851A90, UnitStride = 0x2A0, NoFlag = -1;
    private static readonly nint StampLabels = unchecked((nint)0x1428FFDA0L);

    /// <summary>The first joined member who can equip the item (1 = Joker), 0 = no known wielder (anything but equipment: the game's
    /// type test fails for every member), null = unreadable.</summary>
    internal static int? Of(int itemId)
    {
        if (((itemId >> 12) & 0xF) is not (ItemData.TypeMelee or ItemData.TypeArmor or ItemData.TypeAccessory or ItemData.TypeOutfit
            or ItemData.TypeRanged)) return 0;
        if (ItemData.EquipMask(itemId) is not { } mask) return null;
        ushort* ring = stackalloc ushort[RingSize];
        int* flags = stackalloc int[RingSize];
        if (!TryReadRaw(BaseAddress + Ring, ring, RingSize * 2) || !TryReadRaw(BaseAddress + RingFlags, flags, RingSize * 4)) return null;
        int unit = 1;
        for (int step = 0; step <= RingSize; step++)
        {
            ushort joined = 0;
            uint bit = 0;
            nint record = BaseAddress + Units + (nint)unit * UnitStride;
            if (!TryReadRaw(record + 4, &joined, 2) || !TryReadRaw(record + 8, &bit, 4)) return null;
            if (joined == 1 && ((mask >> (int)(bit & 31)) & 1) != 0) return unit;
            // on round the ring: the next member whose join flag is set
            int at = 0;
            for (int k = 0; k < RingSize; k++) if (ring[k] == unit) { at = k; break; }
            int next = -1;
            for (int k = 0; k < RingSize && next < 0; k++)
            {
                at = (at + 1) % RingSize;
                if (flags[at] == NoFlag) next = at;
                else if (GameFlags.IsSet(unchecked((uint)flags[at])) is not { } set) return null;
                else if (set) next = at;
            }
            if (next < 0) return 0;
            unit = ring[next];
            if (unit == 1) return 0;
        }
        return 0;
    }

    /// <summary>False when the game hides this result ("UNKNOWN", "?????"): its kind bits say weapon or armor (category below 3) and no
    /// member who has joined can wield it — as the game tests it, an item of another type with those bits would be hidden too (none
    /// is: the skill cards read fine); true otherwise; null when unreadable (the caller then names nothing).</summary>
    internal static bool? Known(int itemId)
    {
        if (ItemData.Flags(itemId) is not { } flags) return null;
        if (WielderRules.Category(flags) >= 3) return true;
        return Of(itemId) is { } wielder ? wielder != 0 : null;
    }

    /// <summary>The stamp under an equipment result ("Men-only", "Everyone", "Ryuji"), or null: not equipment (the card draws no
    /// stamp for a skill card) or unreadable.</summary>
    internal static string? Stamp(int itemId)
    {
        if (ItemData.Flags(itemId) is not { } flags || WielderRules.Category(flags) >= 4 || ItemData.EquipMask(itemId) is not { } mask
            || Of(itemId) is not { } wielder) return null;
        int index = WielderRules.StampIndex(mask, wielder);
        return index >= 0 ? FtdTable.Text(StampLabels, (uint)index, 0x30) : GivenName(wielder);
    }

    /// <summary>FUN_140D6E720: NAME.TBL section 15 by id, 10 → entry 32 ("Sumire") once flag 0x849 is set; the protagonist's typed
    /// name (<see cref="Party.Name"/>).</summary>
    private static string? GivenName(int unit)
        => unit == 10 && GameFlags.IsSet(0x849) == true ? ItemText.Name(ItemText.SectionPartyGiven, 32) : Party.Name(unit);
}
