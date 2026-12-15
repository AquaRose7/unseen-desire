using p5r.accessibility.Components;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The player's LIVE keyboard bindings — what each game action is bound to right now, so a
/// screen can say "Tab: Confidants" with the keys this player actually uses (RE_FINDINGS §50c).
///
///   input manager = *(0x142959770)
///   binding object = manager + 0x1A0 (the same layout FUN_1413C2970 builds for Key Configuration
///                    at its P + 0x3288): + 0x18 + action*2 = pad mask,
///                    + 0x118 + action*0x40 = { u32* codes, u64 count } keyboard codes
///                    (high word 2, low word = USB HID usage, <see cref="KeyConfigMenu.KeyName"/>)
///
/// Action ids are the Key Configuration rows' own (rows of 0x10 {action, 2, name index, flags};
/// the "Assist: Everyone's Activity Log" row is at 0x1418859A0): 0 Confirm (Space / Enter),
/// 1 Cancel (C / Escape), 2 Menu (Tab), 37 Assist Menu (Alt), 38 Assist: Activity Log (G),
/// 39 Assist: Social Stats (Space), 40 Assist: Confidants (Tab), 41 Assist: Hideout (N) — matched
/// live on 2026-09-27 against the pad masks (A, B, Y, View, D-pad, A, Y, X).
/// </summary>
internal static unsafe class KeyBindings
{
    private static readonly nint InputManager = unchecked((nint)0x142959770L);
    private const int Bindings = 0x1A0, KeyLists = 0x118, ListStride = 0x40, MaxActions = 0x60;

    internal const int Confirm = 0, Cancel = 1;
    private const int PadMasks = 0x18;          // binding object + 0x18 + action * 2 = the pad's button mask

    // THE DEVICE the game shows its buttons for — the input manager's + 0x20, the game's own test all over its UI code
    // (`*(int*)(DAT_142959770 + 0x20) == 4` = the keyboard; its HUD pieces cache it and redraw on a change): 4 after a key, 3
    // after a pad button, and back (three snapshots around one key and one button, the hints redrawn each time, 2026-10-26).
    // (The message glyphs' "+ 0x4C38 == 2" of the glyph manager stayed 2 on both: not the switch.)
    private const int DeviceOffset = 0x20, KeyboardDevice = 4, PadDevice = 3;
    // Only the two values measured count; any other (before the first input, a mouse — not seen) keeps the last of them, the
    // keyboard first: a keyboard player never hears pad buttons on a guess (review, 2026-10-26).
    private static volatile int _device = KeyboardDevice;

    /// <summary>The player's last input was the PAD: lines name its buttons. Taken from the player's own hands first — the last
    /// pad input against the last key the game read (<see cref="Input.InputBlock.PadUsedAt"/>): the game's flag was still 4 when
    /// the mod's first tutorial page opened on a field load, after pad play (Haru, 2026-10-26: "the first page loads the
    /// keyboard"). The game's flag only before either has been seen.</summary>
    internal static bool PadInUse
    {
        get
        {
            long pad = Input.InputBlock.PadUsedAt, keys = Input.InputBlock.KeysUsedAt;
            if (pad != 0 || keys != 0) return pad > keys;
            nint manager = 0;
            int device = 0;
            if (TryReadRaw(InputManager, &manager, 8) && manager >= 0x10000 && TryReadRaw(manager + DeviceOffset, &device, 4)
                && device is KeyboardDevice or PadDevice) _device = device;
            return _device == PadDevice;
        }
    }

    /// <summary>The keys — or, while a pad is in use, the pad's buttons ("A", "LB") — bound to <paramref name="action"/>, as
    /// the game draws them right now; null when none can be read.</summary>
    internal static string? Keys(int action) => PadInUse ? Buttons(action) : KeyboardKeys(action);

    /// <summary>The game's own mask of the pad buttons bound to <paramref name="action"/> (KeyConfigMenu.PadButtons' bits), 0 when none or unreadable.</summary>
    internal static ushort PadMask(int action)
    {
        if ((uint)action >= MaxActions) return 0;
        nint manager = 0;
        ushort mask = 0;
        if (!TryReadRaw(InputManager, &manager, 8) || manager < 0x10000
            || !TryReadRaw(manager + Bindings + PadMasks + (nint)action * 2, &mask, 2)) return 0;
        return mask;
    }

    /// <summary>The dialogue's Auto (Key Configuration action 21: X on the keyboard and on the pad; RE_FINDINGS §109).</summary>
    internal const int AutoAction = 21;

    /// <summary>The pad's buttons bound to <paramref name="action"/> ("A", "D-pad", "left stick" for movement), or null.</summary>
    internal static string? Buttons(int action)
    {
        if ((uint)action >= MaxActions) return null;
        nint manager = 0;
        ushort mask = 0;
        if (!TryReadRaw(InputManager, &manager, 8) || manager < 0x10000
            || !TryReadRaw(manager + Bindings + PadMasks + (nint)action * 2, &mask, 2)) return null;
        string name = KeyConfigMenu.PadButtons(mask, action);
        return name.Length > 0 ? name : null;
    }

    /// <summary>"Space or Enter" — the KEYBOARD keys bound to <paramref name="action"/>, or null.</summary>
    internal static string? KeyboardKeys(int action)
    {
        if ((uint)action >= MaxActions) return null;
        nint manager = 0, codes = 0;
        long count = 0;
        if (!TryReadRaw(InputManager, &manager, 8) || manager < 0x10000) return null;
        nint list = manager + Bindings + KeyLists + (nint)action * ListStride;
        if (!TryReadRaw(list, &codes, 8) || codes < 0x10000 || !TryReadRaw(list + 8, &count, 8)) return null;
        if (count is <= 0 or > 6) return null;

        var names = new List<string>((int)count);
        for (int k = 0; k < count; k++)
        {
            uint code = 0;
            if (!TryReadRaw(codes + k * 4, &code, 4) || code >> 16 != 2) continue;
            string name = KeyConfigMenu.KeyName(code);
            if (name.Length > 0 && name != Components.ModWords.Get("key.unknown", "unknown key")) names.Add(name);
        }
        return names.Count > 0 ? string.Join(Components.ModWords.Get("craft.or", " or "), names) : null;
    }

    /// <summary>The keys a text's button glyph means: the action's own, or for a generic one (move, the camera) the keys of the
    /// actions it stands for, "W, A, S, D" (ButtonGlyphs.PartsOf). Null when none can be read.</summary>
    internal static string? GlyphKeys(int action)
    {
        if (Keys(action) is { } own) return own;
        var parts = ButtonGlyphs.PartsOf(action).Select(Keys).Where(k => k != null).ToList();
        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }

    /// <summary>Move forward / back / left / right (W S A D by default; read live, 2026-10-17 — the camera's are 0x1C..0x1F, I K J L).</summary>
    internal const int MoveForward = 5, MoveBack = 6, MoveLeft = 7, MoveRight = 8;

    /// <summary>Every keyboard key bound to the four move actions, as DirectInput codes (the player's own move during a walk:
    /// <see cref="Input.PlayerMove"/>); W S A D when none can be read.</summary>
    internal static int[] MoveDiks()
    {
        var diks = new[] { MoveForward, MoveBack, MoveLeft, MoveRight }.SelectMany(Usages).Select(u => Input.StickFeed.DikOfHid(u)).Where(d => d > 0).Distinct().ToArray();
        return diks.Length > 0 ? diks : new[] { 0x11, 0x1F, 0x1E, 0x20 };
    }

    /// <summary>The USB HID usages of the keyboard keys bound to <paramref name="action"/> (empty when none or unreadable).</summary>
    internal static ushort[] Usages(int action)
    {
        if ((uint)action >= MaxActions) return Array.Empty<ushort>();
        nint manager = 0, codes = 0;
        long count = 0;
        if (!TryReadRaw(InputManager, &manager, 8) || manager < 0x10000) return Array.Empty<ushort>();
        nint list = manager + Bindings + KeyLists + (nint)action * ListStride;
        if (!TryReadRaw(list, &codes, 8) || codes < 0x10000 || !TryReadRaw(list + 8, &count, 8)) return Array.Empty<ushort>();
        if (count is <= 0 or > 6) return Array.Empty<ushort>();
        var usages = new List<ushort>((int)count);
        for (int k = 0; k < count; k++)
        {
            uint code = 0;
            if (TryReadRaw(codes + k * 4, &code, 4) && code >> 16 == 2) usages.Add((ushort)code);
        }
        return usages.ToArray();
    }
}
