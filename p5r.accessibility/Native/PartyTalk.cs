namespace p5r.accessibility.Native;

/// <summary>
/// THE GAME'S PARTY TALK - the friends walking with Joker in the real world (Hawaii's beach: Ryuji, Yusuke), drawn as party models like
/// Joker's own (kind 2), not in the people list. The prompt handler FUN_141136130 (handler 13 of 0x1418A8050) asks FUN_1410FD3D0 which
/// of the field's four party SLOTS is talkable (C:\p5r_re\scripts\party_talk_1215.out; RE_FINDINGS §57f):
///   field-wide: never in fields 100 - 199 (the Metaverse), the field work's + 0x2C54 bits 5 and 16 clear, the byte at 0x142900C10's
///               bit 3 clear (and passing moments: Joker's own state, another object's talk - not the list's business);
///   a slot    : field work + 0x35A0 + n × 0x680 its model; + 0x3838 its flags, bit 58 on; + 0x3BE0 its state (short), not 8;
///               + 0x3960 its place (the game's own test reads it: within 200 cm, ± 200 cm up or down, Joker facing it within 45°).
/// The prompt's name: the table at *0x1429009C8 (+ its u32 at + 0x10): rows of 12 bytes after + 0x10 (count at + 8) - short major,
/// short minor (0 = any), int condition (0 = none), u16 name id; the model head's (short)(head >> 20) and head & 0xFFF match, the first
/// row wins; the name is the check prompt's kind 5 (CheckPrompt.NameOf). Pure here; read by Field.TryGetPartyWalkers.
/// Haru, 2026-12-15: list them "only if they have talk prompt - in like the Palaces it'll be odd to see them but you can't talk anyway".
/// </summary>
internal static class PartyTalk
{
    internal const int Slots = 4, SlotSize = 0x680, OffModel = 0x35A0, OffFlags = 0x3838, OffState = 0x3BE0, OffPlace = 0x3960, OffFieldFlags = 0x2C54;
    internal const int GlobalSwitch = 0x2900C10;   // image-relative
    internal const int NameTable = 0x29009C8;      // image-relative: the pointer to the name table
    internal const int PromptKind = 5;             // "Talk", the kind its prompt carries

    internal static bool FieldOffers(int major, uint fieldFlags, ulong globalSwitch)
        => (ushort)(major - 100) >= 100 && (fieldFlags & 0x20) == 0 && (fieldFlags & 0x10000) == 0 && (globalSwitch & 0x8) == 0;

    /// <param name="hidden">The model's own hidden bit (+ 0x18 bit 3): the game's pick does not test it; a member it hides is nobody to list.</param>
    internal static bool SlotOffers(bool hasModel, ulong slotFlags, short state, bool hidden)
        => hasModel && (slotFlags >> 58 & 1) != 0 && state != 8 && !hidden;

    /// <summary>The name id of the model with this <paramref name="head"/>, -1 for none - or for a row with a condition the mod cannot ask
    /// (FUN_140D65730): silence beats a wrong name.</summary>
    internal static int NameIdOf(IReadOnlyList<(short Major, short Minor, int Condition, int NameId)> rows, ulong head)
    {
        short major = unchecked((short)(head >> 20));
        int minor = (int)(head & 0xFFF);
        foreach (var r in rows)
            if ((r.Major == 0 || r.Major == major) && (r.Minor == 0 || r.Minor == minor))
                return r.Condition == 0 ? r.NameId : -1;
        return -1;
    }
}
