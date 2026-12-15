namespace p5r.accessibility.Native;

/// <summary>
/// A BUTTON GLYPH in the game's text — <c>F2 2A n 01</c> (func_1_10, "by pressing [V]"; RE_FINDINGS §48a): its handler
/// FUN_141637B50 (message function table 0x142386DA0, group 1 entry 10) turns n - 1 into a Key Configuration ACTION with
/// FUN_14163E160 and draws that action's key. This is that switch, transcribed from its decompilation
/// (C:\p5r_re\scripts\glyph_action.out); the key's name then comes from the player's live bindings (KeyBindings.Keys).
/// Checked on the Assist tutorial's four glyphs: 24 Status → 39, 29 Confidants → 40, 37 Hideout → 41, 42 Network → 38.
/// Pure (modtests).
/// </summary>
internal static class ButtonGlyphs
{
    /// <summary>The Key Configuration action a glyph (n - 1) draws, or -1.</summary>
    internal static int ActionOf(int glyph) => glyph switch
    {
        0 or 0x3E or 0x4A => 0x13,
        1 or 0x41 or 0x42 => 0x25,
        2 => 9,
        3 => 0xC,
        4 => 0xF,
        5 => 10,
        6 => 0xB,
        7 => 0xE,
        8 => 0xD,
        9 or 0x15 or 0x16 or 0x36 or 0x45 => 0,
        10 or 0x26 or 0x46 => 1,
        0xB or 0xC or 0x19 or 0x1B or 0x1C or 0x1F => 2,
        0xD or 0x2F => 0x10,
        0xE or 0x31 or 0x33 => 0x21,
        0xF or 0x2C => 0x12,
        0x10 or 0x30 => 0x11,
        0x11 or 0x38 or 0x3A => 0x23,
        0x12 or 0x3B => 0x24,
        0x13 or 0x2B => 4,
        0x14 or 0x2D => 0x1B,
        0x17 => 0x42,
        0x18 => 0x27,
        0x1A => 0x44,
        0x1D => 0x28,
        0x1E => 0x2E,
        0x20 => 0x45,
        0x21 or 0x22 => 3,
        0x23 => 0x2A,
        0x24 => 0x20,
        0x25 => 0x29,
        0x27 => 0x43,
        0x28 => 0x3D,
        0x29 => 0x3E,
        0x2A => 0x26,
        0x2E => 0x30,
        0x32 => 0x47,
        0x34 => 0x48,
        0x35 or 0x3D => 0x22,
        0x37 => 0x49,
        0x39 => 0x32,
        0x3C => 0x4A,
        0x3F => 0x3B,
        0x40 => 0x4B,
        0x43 => 0x39,
        0x44 => 0x35,
        0x47 => 0x2C,
        0x48 => 0x2D,
        0x49 => 0x33,
        0x4B => 0x4D,
        0x4C => 0x4E,
        0x4D => 0x4F,
        0x4E => 0x50,
        0x4F => 0x51,
        0x50 => 0x52,
        0x51 => 0x55,
        0x52 => 0x56,
        _ => -1,
    };

    /// <summary>The actions whose keys a GENERIC action stands for, in the order a player names them, or empty: the stick glyphs
    /// have no keyboard key of their own (Haru, 2026-10-22: the camera tutorial read "If you use  you will be able to rotate the
    /// camera" — glyph 0x2D → action 0x1B, the camera; the tutorials' move glyph → action 4). Move = forward, left, back, right
    /// (W A S D by default; KeyBindings 5 7 6 8); the camera = 0x1C … 0x1F (I J K L). The keyboard variants of the minigame
    /// tutorials draw ONE axis of the stick: 0x55 up / down (glyph 0x51, the batting cage's bat angle: W S), 0x56 left / right
    /// (glyph 0x52, the fishing bobber and the darts direction: A D) — SCRIPTTUTORIAL_DAILY_032 / 081 / 034.</summary>
    internal static int[] PartsOf(int action) => action switch
    {
        4 => new[] { 5, 7, 6, 8 },
        0x55 => new[] { 5, 6 },
        0x56 => new[] { 7, 8 },
        0x1B => new[] { 0x1C, 0x1E, 0x1D, 0x1F },
        // choosing a target (glyph 0x29 → action 0x3E, no key of its own): Select Target Left, Right (A, D) - the Gun Attacks tutorial read
        // "change targets between shots with ." (2026-12-06)
        0x3E => new[] { 0x3F, 0x40 },
        _ => Array.Empty<int>(),
    };
}
