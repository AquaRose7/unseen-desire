using System.Text;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Names and descriptions of everything the game names — items, skills, Personas, party
/// members — read from its OWN loaded tables (RE_FINDINGS §43d):
///
/// NAME.TBL (battle/table/NAME.TBL, parser FUN_140D77D00) lives as 19 sections at fixed statics,
/// each {u16 offsets[], u16 count, char strings[]}; name = strings + offsets[index].
/// Sections: 0 arcana · 1/2 skills · 3 enemies · 4 Personas · 5 traits · 6 accessories · 7 armor ·
/// 8 consumables · 9 key items · 10 treasure/materials · 11 melee weapons · 12 battle commands ·
/// 13 outfits · 14 skill cards · 15/16/17 party given / family / other names · 18 ranged weapons.
///
/// An ITEM ID is a type nibble + index: 0x3002 = consumable 2 ("Recov-R: 50 mg"). Descriptions are
/// message <c>index</c> ("Item_%03X") of the type's help file, loaded at boot into a fixed message-
/// window slot; each slot's message count must equal its NAME section's count before it is used.
/// Verified live for types 3, 4, 5, 6 (Item screen, 2026-09-25); 0, 1, 2, 7, 8 are from the
/// section / slot counts and still to be confirmed on the Equip screen.
/// </summary>
internal static unsafe class ItemText
{
    // (offsets ptr, count u16, strings ptr), image offsets, in the parser's order
    private static readonly (int Offsets, int Count, int Strings)[] Sections =
    {
        (0x28e7a28, 0x28e7a38, 0x28e7a30), (0x28e7a40, 0x28e7a3c, 0x28e7a48),
        (0x28e7a50, 0x28e7a60, 0x28e7a58), (0x28e7a68, 0x28e7a64, 0x28e7a70),
        (0x28e7a78, 0x28e7a88, 0x28e7a80), (0x28e7aa0, 0x28e7ab0, 0x28e7aa8),
        (0x28e7ab8, 0x28e7ab4, 0x28e7ac0), (0x28e7ac8, 0x28e7ad8, 0x28e7ad0),
        (0x28e7ae0, 0x28e7adc, 0x28e7ae8), (0x28e7af0, 0x28e7b00, 0x28e7af8),
        (0x28e7b08, 0x28e7b04, 0x28e7b10), (0x28e7b18, 0x28e7b28, 0x28e7b20),
        (0x28e7a98, 0x28e7a8c, 0x28e7a90), (0x28e7b30, 0x28e7b2c, 0x28e7b38),
        (0x28e7b40, 0x28e7b50, 0x28e7b48), (0x28e7b58, 0x28e7b54, 0x28e7b60),
        (0x28e7b68, 0x28e7b78, 0x28e7b70), (0x28e7b80, 0x28e7b7c, 0x28e7b88),
        (0x28e7b90, 0x28e7ba0, 0x28e7b98),
    };

    internal const int SectionSkill = 1, SectionPersona = 4, SectionTrait = 5, SectionPartyGiven = 15;

    // item type nibble → NAME section, help-message slot
    private static readonly int[] TypeSection = { 11, 7, 6, 8, 9, 10, 14, 13, 18 };
    // The slot = the file's place in the game's own load table + 1 (0x14240D720, "fcl_init_read": 0x100-byte records, the name at
    // + 0x40 — datWeaponHelp, datGunHelp, datArmorHelp, datAccessoryHelp, datAddEffectHelp, datItemHelp, datEventItemHelp,
    // datSkillHelp, datMaterialHelp, datQuestHelp, datSkillCardHelp, datDressHelp, datItem2Help, datWeapon2Help, …; files in
    // EN\INIT\DATMSG.PAK). Every slot verified live fits it; RANGED took slot 14 = datWeapon2Help, Japanese placeholders of the
    // same length ("武器2 910" for the Tkachev) — the guns are datGunHelp, slot 2 ("Model gun typically seen in mafia films.").
    private static readonly int[] TypeHelpSlot = { 1, 3, 4, 6, 7, 9, 11, 12, 2 };

    /// <summary>Entry <paramref name="index"/> of NAME.TBL section <paramref name="section"/>, or null.</summary>
    internal static string? Name(int section, int index)
    {
        if ((uint)section >= (uint)Sections.Length || index < 0) return null;
        var (offs, cnt, strs) = Sections[section];
        ushort count = 0, off = 0;
        nint offsets = 0, strings = 0;
        if (!TryReadRaw(BaseAddress + cnt, &count, 2) || index >= count) return null;
        if (!TryReadRaw(BaseAddress + offs, &offsets, 8) || offsets < 0x10000) return null;
        if (!TryReadRaw(BaseAddress + strs, &strings, 8) || strings < 0x10000) return null;
        if (!TryReadRaw(offsets + index * 2, &off, 2)) return null;
        return Decode(strings + off, 0x40);
    }

    private static int SectionCount(int section)
    {
        ushort count = 0;
        return (uint)section < (uint)Sections.Length && TryReadRaw(BaseAddress + Sections[section].Count, &count, 2) ? count : -1;
    }

    /// <summary>The item's name ("Recov-R: 50 mg"), or null — null for 0 (the game's empty slot) and for the table's own
    /// "BLANK" placeholders (NAME.TBL: item 0 is "BLANK", as is entry 0 of most types): the Electric Chair's empty cell said it.</summary>
    internal static string? ItemName(int itemId)
    {
        if (itemId <= 0) return null;
        int type = (itemId >> 12) & 0xF;
        string? name = type < TypeSection.Length ? Name(TypeSection[type], itemId & 0xFFF) : null;
        return name != null && name.StartsWith("BLANK", StringComparison.Ordinal) ? null : name;   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
    }

    /// <summary>The item's description, or null when its help file is not where it is expected.</summary>
    internal static string? ItemDescription(int itemId)
    {
        int type = (itemId >> 12) & 0xF;
        if (type >= TypeSection.Length) return null;
        int slot = TypeHelpSlot[type];
        if (Components.MessagePanel.MessageCount(slot) != SectionCount(TypeSection[type])) return null;
        // A Japanese placeholder is not the description the game shows (the Tkachev read "武器2 910" where the screen draws "Model
        // gun typically seen in mafia films.", 2026-10-20 — the right source for some ranged weapons is still open): silence.
        // In a Japanese or Chinese game every real description is in kana / kanji: there only the placeholder's own shape is dropped
        // (a short word, a number, a space, a number: "武器2 910"); elsewhere any Japanese text is a placeholder (review, 2026-12-11:
        // the old test silenced every description in Japanese and Chinese).
        if (Components.MessagePanel.ReadMessage(slot, itemId & 0xFFF) is not { } text) return null;
        bool cjk = GameLanguage.Code is "JP" or "SC" or "TC";   // lang: id
        return cjk ? (Placeholder.IsMatch(text) ? null : text) : (text.Any(c => c is >= '぀' and <= 'ヿ' or >= '一' and <= '鿿') ? null : text);
    }

    private static readonly System.Text.RegularExpressions.Regex Placeholder = new(@"^\S{1,6}\d+\s+\d+$");

    /// <summary>A NUL-terminated string in the game's encoding (ASCII + 2-byte glyphs).</summary>
    internal static string? Decode(nint addr, int max)
    {
        byte* buf = stackalloc byte[0x80];
        if (max > 0x80) max = 0x80;
        if (!TryReadRaw(addr, buf, max)) return null;
        var sb = new StringBuilder();
        for (int i = 0; i < max && buf[i] != 0;)
        {
            byte b = buf[i];
            if (b < 0x80) { sb.Append((char)b); i++; }
            else { if (i + 1 < max) sb.Append(GameText.Glyph(b, buf[i + 1])); i += 2; }
        }
        string s = sb.ToString().Trim();
        return s.Length == 0 ? null : s;
    }
}
