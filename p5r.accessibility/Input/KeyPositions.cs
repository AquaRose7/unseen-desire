namespace p5r.accessibility.Input;

/// <summary>
/// WHERE A KEY SITS (Haru, 2026-12-10: "let's make it yes by position not letter"). The game reads its keys by position - DirectInput's key
/// table, one byte per scan code (InputBlock, RE §52) - so a French or German player's W A S D are the keys printed Z Q S D and W Q S D. The
/// mod's keys are written as the US keyboard's virtual keys; this is the place each sits on a US keyboard (its scan code, set 1), so
/// <see cref="KeyLayout"/> can read the key at that place on the player's own keyboard. Only CHARACTER keys move between layouts (the
/// digits, the letters, the punctuation keys, the 102nd key); a named key (F2, Shift, Backspace, Home, the arrows ...) is the same on every
/// layout and has no entry here. Pure: the unit tests' own.
/// </summary>
internal static class KeyPositions
{
    // the US keyboard's rows, by scan code: the number row from 0x02, the top row from 0x10, the home row from 0x1E, the bottom row from 0x2C
    private static readonly (int Vk, int Scan)[] Table = BuildTable();

    private static (int, int)[] BuildTable()
    {
        var t = new List<(int, int)>();
        void Row(int scan, params int[] vks) { foreach (int vk in vks) t.Add((vk, scan++)); }
        Row(0x02, '1', '2', '3', '4', '5', '6', '7', '8', '9', '0', 0xBD, 0xBB);                 // ... 0 minus equals
        Row(0x10, 'Q', 'W', 'E', 'R', 'T', 'Y', 'U', 'I', 'O', 'P', 0xDB, 0xDD);                 // ... P [ ]
        Row(0x1E, 'A', 'S', 'D', 'F', 'G', 'H', 'J', 'K', 'L', 0xBA, 0xDE, 0xC0);                // ... L ; ' `
        Row(0x2B, 0xDC, 'Z', 'X', 'C', 'V', 'B', 'N', 'M', 0xBC, 0xBE, 0xBF);                    // \ Z ... M , . /
        Row(0x56, 0xE2);                                                                           // the 102nd key (beside left Shift)
        return t.ToArray();
    }

    /// <summary>Every US virtual key that is a character key.</summary>
    internal static IEnumerable<int> CharacterKeys => Table.Select(e => e.Vk);

    /// <summary>The scan code of the place a US virtual key's key sits on a US keyboard; 0 for a named key (the same on every layout).</summary>
    internal static int ScanOf(int usVk)
    {
        foreach (var (vk, scan) in Table) if (vk == usVk) return scan;
        return 0;
    }

    /// <summary>The US virtual key of a USB HID keyboard usage - the game's bindings (KeyBindings) are HID usages - or 0.</summary>
    internal static int UsVkOfHid(ushort usage) => usage switch
    {
        >= 0x04 and <= 0x1D => 0x41 + (usage - 0x04),      // A..Z
        >= 0x1E and <= 0x26 => 0x31 + (usage - 0x1E),      // 1..9
        0x27 => 0x30,                                        // 0
        0x28 => 0x0D, 0x29 => 0x1B, 0x2B => 0x09, 0x2C => 0x20,
        0x2D => 0xBD, 0x2E => 0xBB, 0x2F => 0xDB, 0x30 => 0xDD, 0x31 => 0xDC,   // minus, equals, the brackets, backslash
        0x33 => 0xBA, 0x34 => 0xDE, 0x35 => 0xC0, 0x36 => 0xBC, 0x37 => 0xBE, 0x38 => 0xBF,   // ; ' ` , . /
        0x64 => 0xE2,                                        // the 102nd key
        0x4F => 0x27, 0x50 => 0x25, 0x51 => 0x28, 0x52 => 0x26,   // arrows: right, left, down, up
        >= 0x59 and <= 0x61 => 0x61 + (usage - 0x59),      // keypad 1..9
        0x62 => 0x60,                                        // keypad 0
        0xE0 => 0xA2, 0xE1 => 0xA0, 0xE2 => 0xA4, 0xE4 => 0xA3, 0xE5 => 0xA1, 0xE6 => 0xA5,
        _ => 0,
    };
}
