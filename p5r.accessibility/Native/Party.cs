using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Party members as the save-data block holds them (RE_FINDINGS §43d), found by the HP values the
/// Item screen draws (Haru 171, Ryuji 177, Morgana 144, Ann 154):
///
///   unit(id) = image + 0x2851D30 + (id - 1) * 0x2A0        id: 1 protagonist, 2 Ryuji, 3 Morgana, 4 Ann…
///   + 0x04 u32 1 · + 0x08 u32 id · + 0x0C u32 HP (current) · + 0x10 u32 SP · + 0x18 u32 level (protagonist
///   only) · + 0x1C u32 EXP · + 0x44 the Persona entry (0x30, same layout as the stock — level at + 0x48)
///
/// Names: NAME.TBL section 15 by id, except the protagonist, who is the name the player typed.
/// </summary>
internal static unsafe class Party
{
    private const int FirstUnit = 0x2851D30, UnitStride = 0x2A0, MaxId = 12;

    internal static string? Name(int id)
        => id == 1 ? PlayerName.Given ?? ItemText.Name(ItemText.SectionPartyGiven, 1) : ItemText.Name(ItemText.SectionPartyGiven, id);

    // The Phantom Thieves' CODENAMES by party id (Haru, 2026-09-27: battle lines "like the game — Joker, Mona").
    // The ids are the game's (NAME.TBL section 15: 2 Ryuji, 3 Morgana, 4 Ann, 5 Yusuke, 6 Makoto, 7 Haru,
    // 8 Futaba, 9 Akechi, 10 Kasumi); the spellings are the game's own (FIELD/FTD/FLDNPCNAME.FTD rows "Skull"
    // … "Crow"); that table has no row for Joker or Violet, whose codenames are fixed.
    private static string?[] Codenames => _codenames.Value;
    private static readonly Components.PerLanguage<string?[]> _codenames = new(() => new string?[] { null }.Concat(Components.ModWords.List("party.codename",
        "Joker", "Skull", "Mona", "Panther", "Fox", "Queen", "Noir", "Oracle", "Crow", "Violet")).ToArray());

    /// <summary>The name a party member goes by in battle: the codename once the story has given it, the real name before
    /// (Haru, 2026-10-22: the awakening battles and Joker's and Morgana's first fights "with the real names so we match the
    /// game"). The game itself shows no party names in battle; its name plates say "Morgana" even in a Palace — the codenames
    /// come in each one's codename SCENE (RE_FINDINGS §96), whose own gates the rule follows:
    ///   Joker, Skull, Mona  E161_601 on April 15, then COUNT 145 (Kamoshida's Palace) = 30000 (it only climbs after April 11)
    ///   Panther             E159_101 at the next visit, COUNT 145 = 40000 just before it
    ///   Fox                 E211_201, COUNT 146 (Madarame's) = 40000 just before it
    ///   Queen               E259_101, then entering Kaneshiro's Palace sets COUNT 147 = 30000 (FINI_154_001)
    ///   Noir                E341_001 right after her awakening fight: "Haru" only while the last scene is her awakening,
    ///                       E340_002 (the fight follows it; no save between)
    ///   Violet              E511_550, then flag 11832 (her joined flag; first set January 2) — "Kasumi" in her November fight
    ///   Oracle, Crow        never fight before their codenames
    /// The prologue (the protagonist still "Protagonist") keeps the codenames its casino uses. An unreadable count = the codename.</summary>
    internal static string? BattleName(int id) => CodenameKnown(id) ? Codename(id) ?? Name(id) : Name(id) ?? Codename(id);

    private static bool CodenameKnown(int id)
    {
        if (PlayerName.Given is null or "Protagonist") return true;
        return id switch
        {
            1 or 2 or 3 => !(GameCounters.Get(145) is int k && k < 30000),
            4 => !(GameCounters.Get(145) is int k && k < 40000),
            5 => !(GameCounters.Get(146) is int m && m < 40000),
            6 => !(GameCounters.Get(147) is int b && b < 30000),
            7 => Components.SequenceTracker.LastEvent is not { Major: 340, Minor: 2 },
            10 => GameFlags.IsSet(11832) != false,
            _ => true,
        };
    }

    /// <summary>"Joker", "Mona" … or null for an id without one.</summary>
    internal static string? Codename(int id)
    {
        // The prologue (before the protagonist is named; his name is still the placeholder "Protagonist") has id 10 fighting
        // beside Joker as the game's "Mysterious Girl" — her codename is not known yet (spoiler rule; casino, 2026-10-18).
        if (id == 10 && PlayerName.Given is null or "Protagonist") return Components.ModWords.Get("party.mysterious_girl", "Mysterious Girl");
        return (uint)id < (uint)Codenames.Length ? Codenames[id] : null;
    }

    private const int LineUpAt = 0x2853770;

    /// <summary>The party's LINE-UP — the fighting members' ids, u16 × 4 at image + 0x2853770, in the battle party panel's order
    /// (read 1, 3, 2, 4 = Joker, Mona, Skull, Panther in a Palace, 2026-10-20). 0 = an empty place.</summary>
    internal static List<int> LineUp()
    {
        var ids = new List<int>(4);
        ushort* l = stackalloc ushort[4];
        if (!TryReadRaw(BaseAddress + LineUpAt, l, 8)) return ids;
        for (int i = 0; i < 4; i++)
            if (l[i] is > 0 and <= MaxId && !ids.Contains(l[i])) ids.Add(l[i]);
        return ids;
    }

    /// <summary>The member has JOINED: the game's flag 0x4000002E + id (FUN_1409627B0 tests FUN_140D65730(id + 0x4000002E); the join ring's
    /// flags at 0x141897198 are the same, 2 Ryuji 0x40000030 ... 10 Kasumi 0x40000038; Futaba 8 = 0x40000036). Joker always. (The unit's
    /// + 4 read 1 for all ten on May 18: not it.)</summary>
    internal static bool Joined(int id) => id == 1 || id is > 1 and <= MaxId && GameFlags.IsSet(0x4000002Eu + (uint)id) == true;

    /// <summary>A party member's ailment bits (unit + 0x14; BattleText words them), 0 when unreadable.</summary>
    internal static uint Ailments(int id)
    {
        uint a = 0;
        return id is >= 1 and <= MaxId && TryReadRaw(BaseAddress + FirstUnit + (nint)(id - 1) * UnitStride + 0x14, &a, 4) ? a : 0;
    }

    /// <summary>(level, HP, SP) of a party member, or null when the unit does not read back as that id.
    /// ⚠ Only the protagonist uses the unit's level (+0x18); for everyone else it reads 1 and their
    /// level is their Persona's, the u16 at unit+0x48 (Ryuji: Persona 202, level 11 — as drawn).</summary>
    internal static (int Level, int Hp, int Sp)? Stats(int id)
    {
        if (id < 1 || id > MaxId) return null;
        uint* u = stackalloc uint[0x14];
        if (!TryReadRaw(BaseAddress + FirstUnit + (nint)(id - 1) * UnitStride, u, 0x50)) return null;
        if (u[2] != (uint)id) return null;
        int level = id == 1 ? (int)u[6] : *(ushort*)((byte*)u + 0x48);
        if (level < 1 || level > 99) return null;
        return (level, (int)u[3], (int)u[4]);
    }

    /// <summary>
    /// (total EXP, EXP still needed for the next level — null at level 99). The protagonist's EXP is
    /// the unit's (+0x1C); everyone else's is their Persona's (u32 unit + 0x4C). Thresholds = total
    /// EXP to REACH a level, as the camp's level-up code reads them (FUN_140CC4610):
    ///   protagonist  u32 at 0x14234CECC + level * 4                     (level 12 = 2,427)
    ///   party id 2+  u32 at 0x14234E170 + (id - 2) * 0x188 + (level - 2) * 4, PERSONA.TBL's nine
    ///                growth tables as FUN_140D79B80 loads them (level 12 = 2,429; they differ only
    ///                at levels 2 and 5). Checked against the drawn "NEXT LEVEL": Haru 417, Ryuji 478,
    ///                Morgana 441.
    /// </summary>
    internal static (uint Total, uint? ToNext)? Exp(int id)
    {
        if (Stats(id) is not { } s) return null;
        nint unit = BaseAddress + FirstUnit + (nint)(id - 1) * UnitStride;
        uint total = 0, next = 0;
        if (!TryReadRaw(unit + (id == 1 ? 0x1C : 0x4C), &total, 4)) return null;
        if (s.Level >= 99 || id > 10) return (total, null);
        nint at = id == 1
            ? unchecked((nint)0x14234CECCL) + (s.Level + 1) * 4
            : unchecked((nint)0x14234E170L) + (id - 2) * 0x188 + (s.Level - 1) * 4;
        if (!TryReadRaw(at, &next, 4) || next < total) return (total, null);
        return (total, next - total);
    }

    /// <summary>The level a member's EXP has already reached. A battle's EXP is added at victory, but a teammate's new level is
    /// written only as the result pages end (Skull's EXP 2,377 → 2,459 at victory, his level 11 → 12 at the last page, 41 s
    /// later) — the "LevelUp!" page in between is worded from the same thresholds <see cref="Exp"/> reads.</summary>
    internal static int? LevelByExp(int id)
    {
        if (Stats(id) is not { } s || id > 10) return null;
        nint unit = BaseAddress + FirstUnit + (nint)(id - 1) * UnitStride;
        uint total = 0;
        if (!TryReadRaw(unit + (id == 1 ? 0x1C : 0x4C), &total, 4)) return null;
        int level = s.Level;
        while (level < 99)
        {
            uint need = 0;
            nint at = id == 1
                ? unchecked((nint)0x14234CECCL) + (level + 1) * 4
                : unchecked((nint)0x14234E170L) + (id - 2) * 0x188 + (level - 1) * 4;
            if (!TryReadRaw(at, &need, 4) || need == 0 || total < need) break;
            level++;
        }
        return level;
    }

    /// <summary>Equipment slots in the Equip screen's order — melee, ranged, protector, accessory,
    /// outfit — and where each sits in the unit (u16 item ids, matched against the drawn slots).</summary>
    internal static string[] SlotNames => _slotNames.Value;
    private static readonly Components.PerLanguage<string[]> _slotNames = new(() => Components.ModWords.List("party.slot", "Melee weapon", "Ranged weapon", "Protector", "Accessory", "Outfit"));
    private static readonly int[] SlotOffset = { 0x284, 0x28C, 0x286, 0x288, 0x28A };

    /// <summary>The item id equipped in a slot (0..4, screen order), or -1.</summary>
    internal static int Equipped(int id, int slot)
    {
        if (id < 1 || id > MaxId || (uint)slot >= (uint)SlotOffset.Length) return -1;
        nint unit = BaseAddress + FirstUnit + (nint)(id - 1) * UnitStride;
        uint check = 0;
        ushort item = 0;
        if (!TryReadRaw(unit + 8, &check, 4) || check != (uint)id) return -1;
        return TryReadRaw(unit + SlotOffset[slot], &item, 2) ? item : -1;
    }

    /// <summary>" Accessory skill: +15% EXP." — the box a Persona page draws above the skills is the
    /// skill of the member's equipped ACCESSORY (every member wore Team Glasses, and every Persona
    /// page showed "+15% EXP" — Cait Sith, Koropokguru, Zorro, Captain Kidd alike). Empty when none.</summary>
    internal static string AccessorySkill(int id)
    {
        int acc = Equipped(id, 3);
        return acc > 0 && ItemData.Effect(acc) is { } e && e.StartsWith("Skill: ")   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
            ? " " + Components.ModWords.Fill("bat.pan.accessory_skill", "Accessory skill: {s1}", ("s1", e.Substring(7))) + "." : "";
    }

    /// <summary>"Haru, level 11, HP 171 of 186, SP 82 of 91" (the maximum once the game has said it: <see cref="PartyMaxHp"/>) — or just the name when the stats do not check out.</summary>
    internal static string? Describe(int id)
    {
        string? name = Name(id);
        if (name is null) return null;
        return Stats(id) is { } s ? $"{name}, {Components.ScreenWords.Level} {s.Level}, {Components.ScreenWords.Hp} {s.Hp}{PartyMaxHp.OfHp(id, s.Hp)}, {Components.ScreenWords.Sp} {s.Sp}{PartyMaxHp.OfSp(id, s.Sp)}" : name;
    }
}
