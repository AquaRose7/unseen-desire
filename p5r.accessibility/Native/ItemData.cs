using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Item DATA from the game's ITEM.TBL (battle/table/ITEM.TBL, parser FUN_140D76E70) — the numbers
/// the Equip screen draws — and the NEW marks (RE_FINDINGS §43f). Ten tables at fixed statics,
/// {record ptr, u16 count, record size}; the record index is the item id's low 12 bits:
///
///   type 0 melee   (0x30)  Attack u16 +0x10 · Accuracy u16 +0x12
///   type 8 ranged  (0x84)  Attack +0x10 · Accuracy +0x12 · Rounds +0x14
///   type 1 armor   (0x30)  Defense +0x0E · Evasion +0x10 · effect id +0x18 (slot-5 message "+Resist Sleep")
///   type 2 accessory (0x40) skill id +0x14 (NAME section 1: Garu, "+15% EXP")
///
/// Every value matched the drawn screen (Silver Dagger 58/98, Tkachev 50/92/8, Dark Undershirt 22/6,
/// Nightwatch Armor 55/7 "+Resist Sleep", Breeze Ring → Garu).
///
/// A CUSTOMIZED GUN (Iwai's Customize; Haru, 2026-11-09): the part fitted to a gun = byte 0x142869770 + (id &amp; 0xFFF), part + 1
/// (0 = none; the shop's Do it writes it, shop_states.out). The ranged record holds the gun's numbers WITH each of the 8 parts:
/// + 0x32 + part × 10 = {u16 offered, Attack, Accuracy, Rounds, effect} — Riot Police E bare 130/85/8, with Electric Camo (part 6)
/// 104/85/4 High Shock, as the game draws it everywhere (read live). Names fclCustomPartsName.ftd (*0x142900100, 0x30 a row),
/// descriptions datCustomPartsHelp.bmd (help slot 18). RE §45.
///
/// NEW: the game's list of 30 recent items at image+0x2855184, u32 each = item id | flags &lt;&lt; 16,
/// bit 16 = NEW (cleared by FUN_140C74860 when the cursor leaves the item).
/// </summary>
internal static unsafe class ItemData
{
    // item type → (record ptr, count u16, record size); -1 where the type has no table here
    private static readonly (int Ptr, int Count, int Size)[] Tables =
    {
        (0x28df2e8, 0x28df2f0, 0x30),   // 0 melee weapons
        (0x28df2b8, 0x28df2c0, 0x30),   // 1 armor
        (0x28df2b0, 0x28df2ac, 0x40),   // 2 accessories
        (0x28df2c8, 0x28df2c4, 0x30),   // 3 consumables
        (0x28df2d0, 0x28df2d8, 0x0C),   // 4 key items
        (0x28df2e0, 0x28df2dc, 0x2C),   // 5 treasure / materials
        (0x28df300, 0x28df308, 0x18),   // 6 skill cards
        (0x28df2f8, 0x28df2f4, 0x20),   // 7 outfits
        (0x28df310, 0x28df30c, 0x84),   // 8 ranged weapons
    };
    private const int EffectHelpSlot = 5, RecentItems = 0x2855184, RecentCount = 30;

    internal const int TypeMelee = 0, TypeArmor = 1, TypeAccessory = 2, TypeOutfit = 7, TypeRanged = 8;

    private static bool Record(int itemId, byte* rec, int want)
    {
        int type = (itemId >> 12) & 0xF;
        if (type >= Tables.Length) return false;
        var (ptr, cnt, size) = Tables[type];
        if (want > size) return false;
        nint table = 0;
        ushort count = 0;
        if (!TryReadRaw(BaseAddress + ptr, &table, 8) || table < 0x10000) return false;
        if (!TryReadRaw(BaseAddress + cnt, &count, 2) || (itemId & 0xFFF) >= count) return false;
        return TryReadRaw(table + (nint)(itemId & 0xFFF) * size, rec, want);
    }

    /// <summary>The stats the Equip list shows for this item, as (label, value) pairs.</summary>
    internal static List<(string Label, int Value)> Stats(int itemId)
    {
        var list = new List<(string, int)>();
        byte* r = stackalloc byte[0x20];
        if (!Record(itemId, r, 0x20)) return list;
        switch ((itemId >> 12) & 0xF)
        {
            case TypeMelee:
                list.Add((Components.ScreenWords.Get("gear.attack", "Attack"), *(ushort*)(r + 0x10)));
                list.Add((Components.ScreenWords.Get("gear.accuracy", "Accuracy"), *(ushort*)(r + 0x12)));
                break;
            case TypeRanged:
            {
                // with the part fitted to it, as every screen draws the gun
                int part = FittedPart(itemId);
                byte* g = stackalloc byte[0x84];
                int at = part >= 0 && Record(itemId, g, 0x84) ? PartsAt + part * PartSize + 2 : -1;
                byte* s = at >= 0 ? g + at : r + 0x10;
                list.Add((Components.ScreenWords.Get("gear.attack", "Attack"), *(ushort*)s));
                list.Add((Components.ScreenWords.Get("gear.accuracy", "Accuracy"), *(ushort*)(s + 2)));
                list.Add((Components.ScreenWords.Get("gear.rounds", "Rounds"), *(ushort*)(s + 4)));
                break;
            }
            case TypeArmor:
                list.Add((Components.ScreenWords.Get("gear.defense", "Defense"), *(ushort*)(r + 0x0E)));
                list.Add((Components.ScreenWords.Get("gear.evasion", "Evasion"), *(ushort*)(r + 0x10)));
                break;
        }
        return list;
    }

    // Where each equipment record keeps its five stat bonuses (St Ma En Ag Lu, one byte each) and
    // its effect (a message of the slot-5 file, "Low Freeze", "+Resist Sleep"). Matched against the
    // items' own descriptions over the whole tables (Blizz Dagger → Low Freeze, Igniter → Low Burn,
    // Black Headband → St +5, Red String → Lu +10); the shop draws "St+1" for Iron Pipe. Accessories
    // have no effect message there (+0x1A does not match them) — their skill is at + 0x14.
    private static string[] BonusNames => Components.ScreenWords.StatNames;

    private static (int Bonus, int Effect) EffectFields(int type) => type switch
    {
        TypeMelee => (0x14, 0x1A),
        TypeRanged => (0x16, 0x1C),
        TypeArmor => (0x12, 0x18),
        TypeAccessory => (0x0E, -1),
        _ => (-1, -1),
    };

    /// <summary>The effect line the shops draw as EFFECT INFO: stat bonuses ("Strength +1"), the
    /// effect ("Low Freeze", "+Resist Sleep") and an accessory's skill ("Skill: Garu"); null if none.</summary>
    internal static string? Effect(int itemId)
    {
        byte* r = stackalloc byte[0x20];
        if (!Record(itemId, r, 0x20)) return null;
        int type = (itemId >> 12) & 0xF;
        var (bonus, effect) = EffectFields(type);
        var parts = new List<string>();
        if (bonus >= 0)
            for (int i = 0; i < 5; i++)
                if (r[bonus + i] != 0) parts.Add($"{BonusNames[i]} +{r[bonus + i]}");
        int effectId = effect >= 0 ? *(ushort*)(r + effect) : 0;
        // a gun's effect comes with the part fitted to it (Electric Camo: High Shock)
        if (type == TypeRanged && FittedPart(itemId) is var part and >= 0 && PartResult(itemId, part) is { } fitted) effectId = fitted.Effect;
        if (EffectName(effectId) is { } text) parts.Add(text);
        if (type == TypeAccessory && *(ushort*)(r + 0x14) is var skill and > 0
            && ItemText.Name(ItemText.SectionSkill, skill) is { } s)
            parts.Add(Components.ModWords.Fill("item.skill", "Skill: {s1}", ("s1", s)));
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>An effect's name ("High Shock", "+Resist Sleep": the slot-5 messages), null for none.</summary>
    internal static string? EffectName(int effectId)
        => effectId > 0 && Components.MessagePanel.ReadMessage(EffectHelpSlot, effectId) is { Length: > 0 } text && text.Trim() is var t && t != "None"   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
            ? t : null;

    // ---- a gun's custom parts (Iwai's Customize) ----

    private const int PartsAt = 0x32, PartSize = 10, PartCount = 8, PartsHelpSlot = 18;
    private static readonly nint FittedParts = unchecked((nint)0x142869770L), PartNames = unchecked((nint)0x142900100L);

    /// <summary>The part fitted to a gun (0 – 7), or -1: none, not a gun, unreadable.</summary>
    internal static int FittedPart(int itemId)
    {
        byte b = 0;
        if (((itemId >> 12) & 0xF) != TypeRanged || !TryReadRaw(FittedParts + (itemId & 0xFFF), &b, 1)) return -1;
        return b is >= 1 and <= PartCount ? b - 1 : -1;
    }

    /// <summary>The gun's numbers with a part (its record's own row), or null.</summary>
    internal static (int Attack, int Accuracy, int Rounds, int Effect)? PartResult(int itemId, int part)
    {
        if (((itemId >> 12) & 0xF) != TypeRanged || (uint)part >= PartCount) return null;
        byte* g = stackalloc byte[0x84];
        if (!Record(itemId, g, 0x84)) return null;
        ushort* p = (ushort*)(g + PartsAt + part * PartSize);
        return (p[1], p[2], p[3], p[4]);
    }

    /// <summary>"Long Barrel [LB]" — fclCustomPartsName.ftd, or null.</summary>
    internal static string? PartName(int part) => (uint)part < PartCount ? FtdTable.Text(PartNames, (uint)part, 0x30) : null;

    /// <summary>"Custom part that increases accuracy." — datCustomPartsHelp.bmd (help slot 18, eight messages), or null.</summary>
    internal static string? PartDescription(int part)
        => (uint)part < PartCount && Components.MessagePanel.MessageCount(PartsHelpSlot) == PartCount
            ? Components.MessagePanel.ReadMessage(PartsHelpSlot, part) : null;

    /// <summary>The SKILL an accessory grants (its record + 0x14, u16: the Breeze Ring's Garu, the Team Glasses' +15% EXP), 0 for none —
    /// the equip list's Details (Shift) shows that skill's description.</summary>
    internal static int AccessorySkill(int itemId)
    {
        byte* r = stackalloc byte[0x20];
        return ((itemId >> 12) & 0xF) == TypeAccessory && Record(itemId, r, 0x20) && *(ushort*)(r + 0x14) is var s and > 0 and < 1100 ? s : 0;
    }

    /// <summary>The item's FLAGS, its record + 0 (FUN_140D680C0, one reader per type), or null — the kind bits
    /// <see cref="WielderRules.Category"/> reads.</summary>
    internal static uint? Flags(int itemId)
    {
        byte* r = stackalloc byte[4];
        return Record(itemId, r, 4) ? *(uint*)r : null;
    }

    /// <summary>WHO CAN EQUIP it: its record + 8 (FUN_140D681B0: melee, armor, accessory, outfit and ranged alike), bit n = the member
    /// whose unit + 8 is n (1 Joker, 2 Ryuji … 10 Kasumi); null for any other type or unreadable.</summary>
    internal static uint? EquipMask(int itemId)
    {
        if (((itemId >> 12) & 0xF) is not (TypeMelee or TypeArmor or TypeAccessory or TypeOutfit or TypeRanged)) return null;
        byte* r = stackalloc byte[0x0C];
        return Record(itemId, r, 0x0C) ? *(uint*)(r + 8) : null;
    }

    private const int TypeConsumable = 3;

    /// <summary>The SKILL a consumable casts (its record + 0x0C, u16): Air Cannon → 541 (Wind), Stun Gun → 543 (Elec), Dry Ice → 540
    /// (Ice), Soul Drop → 510 (a heal) — checked against SKILL.TBL's elements and the same-named skills (offline, 2026-10-20). An
    /// attack item's target is marked WEAK / TECHNICAL by it. 0 for anything else.</summary>
    internal static int Skill(int itemId)
    {
        byte* r = stackalloc byte[0x10];
        return ((itemId >> 12) & 0xF) == TypeConsumable && Record(itemId, r, 0x10) && *(ushort*)(r + 0x0C) is var s and > 0 and < 1000 ? s : 0;
    }

    // The inventory: one count byte per item, an array per type — GET_ITEM_NUM → FUN_140D68720
    // jumps to a one-line reader per type (consumables through a thunk at 0x14BF74110).
    // (Each array runs up to the next one: accessories and outfits 0x200 long, key items 0x100.)
    private static readonly (int Array, int Length)[] Owned_ =
    {
        (0x2853784, 0x400), (0x2853B84, 0x400), (0x2853F84, 0x200), (0x2854184, 0x400), (0x2854584, 0x100),
        (0x2854684, 0x400), (0x2854A84, 0x400), (0x2854E84, 0x200), (0x2855084, 0x400),
    };

    /// <summary>How many of this item the player has (the shops' "Have"), or -1.</summary>
    internal static int Owned(int itemId)
    {
        int type = (itemId >> 12) & 0xF, index = itemId & 0xFFF;
        byte count = 0;
        if (type >= Owned_.Length || index >= Owned_[type].Length) return -1;
        return TryReadRaw(BaseAddress + Owned_[type].Array + index, &count, 1) ? count : -1;
    }

    // The buy price per type — FUN_140D683C0 jumps to one reader per type (key items have none).
    // Matched against the shops: consumables + 0x10 (Recov-R 800, Castella 1,500), melee + 0x24
    // (Iron Pipe 2,600).
    private static readonly int[] PriceOffsets = { 0x24, 0x24, 0x20, 0x10, -1, 0x0C, 0x10, 0x14, 0x28 };

    /// <summary>The item's own buy price, or 0.</summary>
    internal static int Price(int itemId)
    {
        int type = (itemId >> 12) & 0xF;
        if (type >= PriceOffsets.Length || PriceOffsets[type] < 0) return 0;
        byte* r = stackalloc byte[0x30];
        int want = PriceOffsets[type] + 4;
        return Record(itemId, r, want) ? *(int*)(r + PriceOffsets[type]) : 0;
    }

    /// <summary>A sold-out shop row's label is "Bought" for this item, not "Sold Out": the row painter FUN_140F3B8F0 (RE_FINDINGS
    /// §45c) takes the item's flags (its record + 0, FUN_140D680C0): bit 23 → "Bought"; else bit 29 without bit 22, a consumable,
    /// its u16 at + 0x0A (FUN_140D68150) & 0x308, and not 0x3047 – 0x3049, 0x30F7, 0x32AD → "Bought". The books, the dolls, the
    /// rods, the tickets; Castella stays "Sold Out".</summary>
    internal static bool SoldOutAsBought(int itemId)
    {
        byte* r = stackalloc byte[0x0C];
        if (!Record(itemId, r, 0x0C)) return false;
        uint flags = *(uint*)r;
        if ((flags & (1u << 23)) != 0) return true;
        if ((flags & (1u << 22)) != 0 || (flags & (1u << 29)) == 0 || ((itemId >> 12) & 0xF) != TypeConsumable) return false;
        return (*(ushort*)(r + 0x0A) & 0x308) != 0
            && (ushort)(itemId - 0x3047) >= 3 && itemId != 0x30F7 && itemId != 0x32AD;
    }

    /// <summary>True when the game marks this item NEW (its recent-items list, bit 16).</summary>
    internal static bool IsNew(int itemId)
    {
        uint* recent = stackalloc uint[RecentCount];
        if (!TryReadRaw(BaseAddress + RecentItems, recent, RecentCount * 4)) return false;
        for (int i = 0; i < RecentCount; i++)
            if ((recent[i] & 0xFFFF) == (uint)itemId) return (recent[i] & 0x10000) != 0;
        return false;
    }
}
