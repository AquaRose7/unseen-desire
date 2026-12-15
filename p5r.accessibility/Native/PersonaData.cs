using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The protagonist's Persona stock and the game's Persona table (RE_FINDINGS §43g):
///
///   in use: u32 at image+0x2851D70 = stock slot
///   stock slot i: image+0x2851D74 + i * 0x30 — u16 flags · u16 PERSONA id · u16 level · u16 · u32 EXP ·
///                 u16 skills[8] (+0x0C) · u8 St Ma En Ag Lu (+0x1C)
///   PERSONA.TBL base record: image+0x2361AB0 + id * 0xE — u16 flags · u8 ARCANA (+2, NAME section 0) · u8 base level
///
/// Checked live: slot 0 = Cait Sith (436), Magician, level 6, Agi / Cleave / Tarukaja / Resist Sleep, 7 5 4 6 3.
/// </summary>
internal static unsafe class PersonaData
{
    private const int InUse = 0x2851D70, Stock = 0x2851D74, StockSize = 0x30, MaxStock = 32;
    private const int BaseTable = 0x2361AB0, BaseSize = 0xE, SectionArcana = 0;
    private static string[] StatNames => Components.ScreenWords.StatNames;

    internal record struct Entry(int Id, string Name, string? Arcana, int Level, int[] Skills, int[] Stats);

    internal static int SlotInUse()
    {
        uint slot = 0;
        return TryReadRaw(BaseAddress + InUse, &slot, 4) && slot < MaxStock ? (int)slot : -1;
    }

    internal static Entry? Get(int slot)
        => (uint)slot < MaxStock ? At(BaseAddress + Stock + (nint)slot * StockSize) : null;

    /// <summary>A stock Persona locked up in LOCKDOWN: flags bit 0x200 — the Electric Chair's own test (FUN_140E90710,
    /// C:\p5r_re\scripts\velvet_bits.out); Hua Po read 0x1201 after Detain and an incense, every other slot 0x0001 (2026-10-21).
    /// The Gallows draws it "N/A", its status page "JAILED".</summary>
    internal static bool InLockdown(int slot)
        => (uint)slot < MaxStock && InLockdownAt(BaseAddress + Stock + (nint)slot * StockSize);

    private const int Registry = 0x2855E40;                 // + id * 0x30: bit 0 = registered in the compendium

    /// <summary>Registered in the compendium (the registry byte's bit 0 — what CMB_GET_PBOOK_REGIST_RATE counts; a fusion
    /// result drawn NEW is one not registered: all 8 of Advanced Fusion's rows on slot 15, 2026-10-21).</summary>
    internal static bool Registered(int personaId)
    {
        byte reg = 0;
        return personaId is > 0 and < 0x1D0 && TryReadRaw(BaseAddress + Registry + (nint)personaId * 0x30, &reg, 1) && (reg & 1) != 0;
    }

    /// <summary>The Persona's base level (PERSONA.TBL + 3) — what a fusion's material list draws for one not owned.</summary>
    internal static int? BaseLevel(int personaId)
    {
        byte level = 0;
        return personaId > 0 && TryReadRaw(BaseAddress + BaseTable + (nint)personaId * BaseSize + 3, &level, 1) && level is > 0 and < 100
            ? level : null;
    }

    /// <summary>The stock in ONE read: Persona id → its level (empty when unreadable).</summary>
    internal static Dictionary<int, int> StockLevels()
    {
        var levels = new Dictionary<int, int>();
        var raw = new byte[MaxStock * StockSize];
        fixed (byte* p = raw)
            if (!TryReadRaw(BaseAddress + Stock, p, raw.Length)) return levels;
        for (int i = 0; i < MaxStock; i++)
        {
            int id = BitConverter.ToUInt16(raw, i * StockSize + 2), level = BitConverter.ToUInt16(raw, i * StockSize + 4);
            if (id != 0 && level is >= 1 and <= 99) levels.TryAdd(id, level);
        }
        return levels;
    }

    /// <summary>In the protagonist's stock now.</summary>
    internal static bool InStock(int personaId) => StockLevels().ContainsKey(personaId);

    internal static bool InLockdownAt(nint entry)
    {
        ushort flags = 0;
        return TryReadRaw(entry, &flags, 2) && (flags & 0x200) != 0;
    }

    /// <summary>A Persona entry anywhere it is kept in this 0x30 layout — a stock slot, or a party
    /// member's own Persona at unit + 0x44 (Ryuji: Captain Kidd 202, level 11, as drawn).</summary>
    internal static Entry? At(nint entry)
    {
        byte* e = stackalloc byte[StockSize];
        if (!TryReadRaw(entry, e, StockSize)) return null;
        int id = *(ushort*)(e + 2), level = *(ushort*)(e + 4);
        if (id == 0 || level < 1 || level > 99) return null;
        string? name = ItemText.Name(ItemText.SectionPersona, id);
        if (name is null) return null;

        var skills = new List<int>();
        for (int i = 0; i < 8; i++)
            if (*(ushort*)(e + 0x0C + i * 2) is var s and > 0) skills.Add(s);
        var stats = new int[5];
        for (int i = 0; i < 5; i++) stats[i] = e[0x1C + i];
        return new Entry(id, name, Arcana(id), level, skills.ToArray(), stats);
    }

    internal static string? Arcana(int personaId)
    {
        byte arcana = 0;
        return personaId > 0 && TryReadRaw(BaseAddress + BaseTable + (nint)personaId * BaseSize + 2, &arcana, 1)
            ? ItemText.Name(SectionArcana, arcana) : null;
    }

    // THE TRAIT (Royal; RE_FINDINGS §43g): "Izanagi-no-Okami · Country Maker" beside the name on every Persona page, with its description while the skills are browsed; found
    // missing the night of 2026-11-03. It opens with the Velvet Room's talk about Traits: the game's own test is flag 0x856 (FUN_140AD7480, FUN_140A79690), before it the page shows no trait.
    // Its name: NAME.TBL section 5. Its description: message <trait> of the file in slot 20 (specific_NNN: 194 "Increases Attack/Defense based on Inmate Registry completion.").
    private const uint TraitsOpen = 0x856;
    private const int TraitHelpSlot = 20, TraitKind = 3;
    private const string TraitBlank = "RESERVE";

    /// <summary>"Trait: Country Maker. Increases Attack/Defense based on Inmate Registry completion." Null while the game does not show Traits, or for no trait.</summary>
    internal static string? TraitLine(int trait)
        => TraitOfId(trait) is { } t ? t.Help is { } help ? Components.ModWords.Fill("persona.trait_help", "Trait: {s1}. {s2}", ("s1", t.Name), ("s2", help))
                                                      : Components.ModWords.Fill("persona.trait", "Trait: {s1}.", ("s1", t.Name)) : null;

    /// <summary>A trait's name and description, or null while the game does not show Traits, or for no trait.</summary>
    internal static (string Name, string? Help)? TraitOfId(int trait)
    {
        if (trait <= 0 || GameFlags.IsSet(TraitsOpen) != true || ItemText.Name(ItemText.SectionTrait, trait) is not { Length: > 0 } name || name == TraitBlank) return null;
        return (name, Components.MessagePanel.MessageCount(TraitHelpSlot) > trait && Components.MessagePanel.ReadMessage(TraitHelpSlot, trait)?.Trim() is { Length: > 0 } help ? help : null);
    }

    /// <summary>The Persona's trait from the table <see cref="NextSkill"/> reads (kind 3), 0 when none reads: Akechi's differ by Persona, as there.</summary>
    internal static int TraitOf(int personaId, int member = 1)
    {
        if (member == 1)
        {
            byte* row = stackalloc byte[0x46];
            if (!TryReadRaw(BaseAddress + 0x2363410 + (nint)personaId * 0x46, row, 0x46)) return 0;
            for (int i = 0; i < 16; i++)
                if (row[6 + i * 4 + 1] == TraitKind) return *(ushort*)(row + 6 + i * 4 + 2);
            return 0;
        }
        if (member is < 2 or > 10 || member == 9) return 0;
        byte* party = stackalloc byte[0x26E];
        for (int r = 0; r < 64; r++)
        {
            if (!TryReadRaw(BaseAddress + 0x236B2F0 + (nint)r * 0x26E, party, 0x26E)) return 0;
            if (*(ushort*)party != member) continue;
            for (int i = 0; i < 32; i++)
                if (party[4 + i * 4 + 1] == TraitKind) return *(ushort*)(party + 4 + i * 4 + 2);
            return 0;
        }
        return 0;
    }

    /// <summary>
    /// The next skill a Persona learns, as its Stats page draws "NEXT SKILL LV n" (checked: Cait Sith
    /// level 6 → Sukukaja at 7; Zorro 11 → Lucky Punch at 13; Captain Kidd 11 → Adverse Resolve at 14).
    ///   the protagonist's Personas: PERSONA.TBL segment 1 row at image+0x2363410 + id * 0x46 — 6 bytes of
    ///       stat growth, then 16 × {u8 levels after the base level, u8 kind, u16 skill}; kind 1 = a skill
    ///       (kind 3 = the Royal trait); learn level = base level (base record + 3) + the first byte.
    ///   a party member's own Persona (<paramref name="member"/> 2..10): the party table at
    ///       image+0x236B2F0, records of 0x26E = u16 member id, u16 99, 32 × {u8 LEVEL, u8 kind, u16 skill};
    ///       the first record with that member id. Every tier's record is identical for ids 2–8 and 10;
    ///       Akechi's (9) differ by Persona, so he gets nothing — silence beats a wrong skill.
    /// Returns (learn level, name, skill id).
    /// </summary>
    internal static (int Level, string Name, int Skill)? NextSkill(int personaId, int level, int member = 1)
    {
        if (member == 1)
        {
            byte* row = stackalloc byte[0x46];
            byte baseLevel = 0;
            if (!TryReadRaw(BaseAddress + BaseTable + (nint)personaId * BaseSize + 3, &baseLevel, 1)
                || !TryReadRaw(BaseAddress + 0x2363410 + (nint)personaId * 0x46, row, 0x46)) return null;
            for (int i = 0; i < 16; i++)
            {
                byte* e = row + 6 + i * 4;
                int learn = baseLevel + e[0];
                if (e[1] == 1 && learn > level && *(ushort*)(e + 2) is var s and > 0)
                    return ItemText.Name(ItemText.SectionSkill, s) is { } n ? (learn, n, s) : null;
            }
            return null;
        }
        if (member is < 2 or > 10 || member == 9) return null;
        byte* r = stackalloc byte[0x84];
        for (int rec = 0; rec < 49; rec++)
        {
            if (!TryReadRaw(BaseAddress + 0x236B2F0 + (nint)rec * 0x26E, r, 0x84)) return null;
            if (*(ushort*)r != member) continue;
            for (int i = 0; i < 32; i++)
            {
                byte* e = r + 4 + i * 4;
                if (e[1] == 1 && e[0] > level && *(ushort*)(e + 2) is var s and > 0)
                    return ItemText.Name(ItemText.SectionSkill, s) is { } n ? (e[0], n, s) : null;
            }
            return null;
        }
        return null;
    }

    /// <summary>"Strength 7, Magic 5, Endurance 4, Agility 6, Luck 3."</summary>
    internal static string StatLine(int[] stats)
        => string.Join(", ", stats.Select((v, i) => $"{StatNames[i]} {v}")) + ".";

    /// <summary>"Skills: Agi, Cleave, Tarukaja, Resist Sleep."</summary>
    internal static string SkillLine(int[] skills)
    {
        var names = skills.Select(s => ItemText.Name(ItemText.SectionSkill, s)).Where(n => n != null);
        return Components.ModWords.Fill("persona.skills", "Skills: {s1}.", ("s1", string.Join(", ", names)));
    }
}
