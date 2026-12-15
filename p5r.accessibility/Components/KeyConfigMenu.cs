using System.Text;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Settings → Key Configuration. Not a flat list: a device tab (Q/E), a category tab (A/D) and
/// a scrolling row list whose contents change per category, each row showing a bound key.
///
/// Every offset below is from the screen's own draw function <c>FUN_140C3D950</c> and was
/// then checked against the drawn screen on 2026-09-17 (RE_FINDINGS §15): Keyboard/Common rows
/// 0-11, Keyboard/Event-Movie, Mouse/Event-Movie and Mouse/Common.
///
///   P        = the <c>ConfigKeyConfigMenu</c> task's work struct itself
///   device   = *(short*)(P + 0x96E8)      0 keyboard, 1 mouse, 2 gamepad
///   category = *(short*)(P + 0x97B0)      0 common, 1 event/movie, 2 field/dungeon, 3 battle
///   row      = *(short*)(P + 0x9878) + *(short*)(P + 0x9940)     window position + scroll
///   rows     = *(qword*)(P + 0x9958), count *(qword*)(P + 0x9960), 0x10 bytes each:
///              +0x00 int action id, +0x08 int NAME-TABLE index, +0x0C + device = 1 if the
///              row can be rebound on that device (0 = the game draws it greyed out)
///   keyboard = **(uint**)(P + 0x33A0 + action * 0x40)   low word = USB HID usage id
///   mouse    = action 0 → 1, action 1 → 2 (hard-coded by the game), else
///              *(short*)(P + 0x53A0 + action * 2); 0 = unbound. Drawn as "M1", "M2".
///
/// ⚠ The row cursor is a WINDOW position, exactly like the save-slot list: at the last of 12
/// rows it reads 6 with the scroll at 5. It was checked at the bottom of the list for that
/// reason.
///
/// Row NAMES are the game's own strings (<see cref="ConfigText.Name"/>), so nothing is
/// authored there. The tab captions are baked art and ARE authored, read off the screen.
/// Key names come from the USB HID usage table — a published standard the stored codes were
/// verified against (W S A D Space C Tab N Q E B H X F Alt all matched the drawn glyphs) —
/// plus the one game-specific code measured so far (0xF1, drawn "Shift").
///
///   gamepad  = *(ushort*)(P + 0x3288 + 0x18 + action * 2)   a BUTTON MASK (see PadButtons)
///   OK focus = *(byte*)(P + 0x82) &amp; 0x80    Confirm focuses OK, Back returns to the row
///
/// GAMEPAD. The lookup `thunk_FUN_1531672D0(P+0x3288, padType, action)` does decompile: it
/// reads the mask above and maps it to a glyph for the current controller style. The mask is
/// the classic PlayStation pad bit layout; 12 of its 16 bits were matched to the glyph drawn
/// (screenshots 102/103 against a direct read of the Field/Dungeon list): A B X Y, Menu, View,
/// RB, RT, right-stick click, D-pad up / down / whole. The other four (LB, LT, left-stick
/// click, D-pad left/right) are the mirror images in the same standard layout. Mask 0 is the
/// lookup's own special case: movement actions draw the left stick, camera actions the right.
/// ⚠ Buttons are named in XBOX terms, which is what the game draws with Button Display on
/// Auto Find and no controller attached. If Button Display is set to a PlayStation or Switch
/// style the glyphs change and these names do not follow — not handled yet.
///
/// OK. Found by comparing a snapshot taken ON the button with one taken on a row, then
/// confirmed by the draw code (`if (*(char*)(P+0x82) &lt; 0)` draws the highlight) and by Back
/// clearing it live (0x90 -> 0x02). ⚠ An earlier recorder watched only P+0x9400.. and
/// concluded "Confirm changes nothing" — the search window was wrong, not the screen.
///
/// The "press a key" prompt after Change is a system message panel and is read by
/// <see cref="MessagePanel"/>.
/// </summary>
internal unsafe class KeyConfigMenu
{
    private const string TaskName = "ConfigKeyConfigMenu";

    private const int DeviceOffset = 0x96E8;
    private const int CategoryOffset = 0x97B0;
    private const int RowWindowOffset = 0x9878;
    private const int ScrollOffset = 0x9940;
    private const int RowListOffset = 0x9958;       // qword pointer, then qword count at +8
    private const int KeyboardBindings = 0x33A0;    // + action * 0x40 -> pointer -> uint code
    private const int MouseBindings = 0x53A0;       // + action * 2   -> short button
    private const int PadBindings = 0x3288 + 0x18;  // + action * 2   -> ushort button mask
    private const int OkFlagOffset = 0x82;          // byte; bit 7 = the OK button has focus
    private const int OkRow = -2;                   // _spoken.row marker: "OK" was announced
    private const int MaxActions = 0x80;            // (0x53A0 - 0x33A0) / 0x40
    private const int RowStride = 0x10;

    private static uint _lastUnmapped;     // Binding() runs every poll; log a code only once

    private static readonly string[] Devices = { "Keyboard", "Mouse", "Gamepad" };
    private static readonly string[] Categories = { "Common", "Event, Movie", "Field, Dungeon", "Battle" };

    // THE ROWS of every category, the game's own table (the menu filters it by category): 0x1418857C0, 0x10 a row {int action,
    // int category, int NAME index, byte per device: may be rebound} — 52 rows, Common 12, Event / Movie 5, Field / Dungeon 21,
    // Battle 14 (read from the disk exe 2026-10-26; the same rows the menu draws, keycfg_capture.txt). Ends where a row's
    // category leaves 0..3.
    private static readonly nint RowTable = unchecked((nint)0x1418857C0L);
    private const int MaxTableRows = 64;

    /// <summary>The Key Configuration's categories, each with its rows as the menu lists them: (action, the row's name). For the
    /// mod menu's help (the game's keys, read live from the bindings). Empty when the table does not read.</summary>
    internal static List<(string Category, List<(int Action, string Name)> Rows)> AllRows()
    {
        var result = Categories.Select(c => (c, new List<(int, string)>())).ToList();
        int* row = stackalloc int[4];
        for (int i = 0; i < MaxTableRows; i++)
        {
            if (!TryReadRaw(RowTable + i * RowStride, row, 16)) break;
            int action = row[0], category = row[1];
            if ((uint)category >= (uint)Categories.Length || (uint)action >= MaxActions) break;
            if (ConfigText.Name((uint)row[2]) is { Length: > 0 } name) result[category].Item2.Add((action, name));
        }
        return result.Where(c => c.Item2.Count > 0).ToList();
    }

    /// <summary>The screen as it opens (a burst from the camp, 2026-12-06; Haru: "the other stuf in the camp menu"): no room in it, so the
    /// same from the title.</summary>
    private const string Look =
        "A jagged black panel: Keyboard, Mouse and Gamepad as tabs on a slanted banner at the top, the open one red, and Common, Event / " +
        "Movie, Field / Dungeon and Battle below them; each action is listed in white with its key in a white box beside it, the chosen " +
        "one on a red slash, and a big OK sits on a torn white strip at the bottom.";

    private readonly Thread _thread;
    private nint _node;
    private (int device, int category, int row, int count) _candidate = (-1, -1, -1, -1);
    private (int device, int category, int row, int count) _spoken = (-1, -1, -1, -1);
    private string _spokenBinding = "";
    private bool _lookDone;   // the look said for this opening of the screen

    internal KeyConfigMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.KeyConfigMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* entry = stackalloc byte[RowStride];       // allocated once: this loop never returns

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                // Fresh every poll — never cache a node (a freed node keeps its name).
                nint node = TaskRegistry.FindNode(TaskName);
                if (node == 0) { _node = 0; _candidate = _spoken = (-1, -1, -1, -1); _lookDone = false; continue; }
                if (node != _node) { _node = node; _candidate = _spoken = (-1, -1, -1, -1); _lookDone = false; }

                nint p = TaskRegistry.WorkOf(node);
                if (p == 0) continue;

                short device = 0, category = 0, window = 0, scroll = 0;
                nint list = 0; long count = 0;
                if (!TryReadRaw(p + DeviceOffset, &device, 2) ||
                    !TryReadRaw(p + CategoryOffset, &category, 2) ||
                    !TryReadRaw(p + RowWindowOffset, &window, 2) ||
                    !TryReadRaw(p + ScrollOffset, &scroll, 2) ||
                    !TryReadRaw(p + RowListOffset, &list, 8) ||
                    !TryReadRaw(p + RowListOffset + 8, &count, 8)) continue;

                // The OK button (Confirm focuses it, Back returns to the row).
                byte okFlag = 0;
                if (TryReadRaw(p + OkFlagOffset, &okFlag, 1) && (okFlag & 0x80) != 0)
                {
                    if (_spoken.row != OkRow)
                    {
                        // Keep device/category so returning re-announces only the row.
                        _spoken = (_spoken.device, _spoken.category, OkRow, _spoken.count);
                        _candidate = (-1, -1, -1, -1);
                        Speech.SayAsync("OK");
                    }
                    continue;
                }

                int row = window + scroll;
                if ((uint)device >= Devices.Length || (uint)category >= Categories.Length) continue;
                if (window < 0 || scroll < 0 || count <= 0 || count > 200 || row >= count || list < 0x10000) continue;

                // Changing category rewrites the list, the count and both cursor fields in
                // separate writes, so accept a reading only when two consecutive polls agree.
                var now = ((int)device, (int)category, row, (int)count);
                if (now != _candidate) { _candidate = now; continue; }

                if (!TryReadRaw(list + row * RowStride, entry, RowStride)) continue;
                int action = *(int*)entry;
                uint nameIndex = *(uint*)(entry + 8);
                bool changeable = entry[0xC + device] != 0;

                string? name = ConfigText.Name(nameIndex);
                if (name is null) continue;                 // silence beats a wrong name

                string binding = Binding(p, device, action);

                if (now == _spoken)
                {
                    // Same row: only a REBOUND key is news. Say the new key alone.
                    if (binding != _spokenBinding && binding.Length > 0)
                    {
                        _spokenBinding = binding;
                        Speech.SayAsync(binding);
                    }
                    continue;
                }

                // Say only what changed above the row, then the row — all in ONE utterance,
                // because SayAsync interrupts.
                var sb = new StringBuilder();
                if (device != _spoken.device) sb.Append(ScreenWords.Get($"keyconfig.device.{device}", Devices[device])).Append(". ");   // INIT\CONFIG\CONFIG_00.SPD 4-6, 7-10 (RE §153)
                if (device != _spoken.device || category != _spoken.category)
                    sb.Append(ScreenWords.Get($"keyconfig.tab.{category}", Categories[category])).Append(". ");

                sb.Append(name);
                if (binding.Length > 0) sb.Append(", ").Append(binding);
                if (!changeable) sb.Append(ModWords.Get("key.locked", ", locked"));
                sb.Append($", {ModWords.Of(row + 1, count)}");

                // the screen's first ROW line, once a screen (review 31: an OK said first left device at -1 and the look came twice)
                bool opening = !_lookDone;
                _lookDone = true;
                _spoken = now;
                _spokenBinding = binding;
                Speech.SayAsync(opening ? Looks.After(sb.ToString(), "key.config", Look) : sb.ToString());
            }
            catch (Exception ex)
            {
                LogError($"[KeyConfig] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string Binding(nint p, int device, int action)
    {
        if ((uint)action >= MaxActions) return "";

        if (device == 0)
        {
            nint slot = 0; uint code = 0;
            if (!TryReadRaw(p + KeyboardBindings + action * 0x40, &slot, 8) || slot < 0x10000) return "";
            if (!TryReadRaw(slot, &code, 4)) return "";
            return KeyName(code);
        }

        if (device == 1)
        {
            // The game hard-codes these two (FUN_140C3D950) and draws them "M1" / "M2".
            short button = action == 0 ? (short)1 : action == 1 ? (short)2 : (short)0;
            if (action > 1 && !TryReadRaw(p + MouseBindings + action * 2, &button, 2)) return "";
            return button > 0 ? ModWords.Fill("key.mouse_button", "mouse button {s1}", ("s1", (int)button)) : "";
        }

        ushort mask = 0;
        if (!TryReadRaw(p + PadBindings + action * 2, &mask, 2)) return "";
        return PadButtons(mask, action);
    }

    /// <summary>Button mask → Xbox-style names. Bit layout verified against the drawn glyphs
    /// (see the class comment).</summary>
    internal static string PadButtons(ushort mask, int action)
    {
        if (mask == 0)
        {
            // The lookup's own special cases (FUN_1531672D0): these actions have no button and
            // draw a stick instead.
            return action switch
            {
                4 or 5 or 6 or 7 or 8 or 0x2C or 0x55 or 0x56 => ModWords.Get("pad.left_stick", "left stick"),
                0x1B or 0x1C or 0x1D or 0x1E or 0x1F or 0x2D or 0x53 or 0x54 => ModWords.Get("pad.right_stick", "right stick"),
                _ => "",
            };
        }

        if ((mask & 0x00F0) == 0x00F0 && (mask & ~0x00F0) == 0) return ModWords.Get("pad.dpad", "D-pad");

        var parts = new List<string>(2);
        void Add(int bit, string name) { if ((mask & bit) != 0) parts.Add(name); }
        Add(0x4000, "A"); Add(0x2000, "B"); Add(0x8000, "X"); Add(0x1000, "Y");
        Add(0x0400, "LB"); Add(0x0800, "RB"); Add(0x0100, "LT"); Add(0x0200, "RT");
        Add(0x0010, ModWords.Get("pad.dpad_up", "D-pad up")); Add(0x0040, ModWords.Get("pad.dpad_down", "D-pad down"));
        Add(0x0080, ModWords.Get("pad.dpad_left", "D-pad left")); Add(0x0020, ModWords.Get("pad.dpad_right", "D-pad right"));
        Add(0x0002, ModWords.Get("pad.left_click", "left stick click")); Add(0x0004, ModWords.Get("pad.right_click", "right stick click"));
        Add(0x0008, "Start"); Add(0x0001, "View");   // the Xbox pictures say Menu / View; blind players know Start (Haru, 2026-12-06: "what is menu key, shouldn't it say start")
        return Input.PadWords.Say(string.Join(ModWords.Get("key.plus", " plus "), parts));
    }

    /// <summary>USB HID keyboard usage id → spoken name. The high word (2) marks a keyboard
    /// code and is ignored.</summary>
    internal static string KeyName(uint code)
    {
        uint usage = code & 0xFFFF;
        if (usage == 0) return "";
        // a character key that prints something else on the player's keyboard is named by it (keys by place, 2026-12-10: the game reads
        // the key at this place, so on a French keyboard its Q is the key printed A)
        if (Input.KeyLayout.MovedName(Input.KeyPositions.UsVkOfHid((ushort)usage)) is { } moved) return char.ToUpperInvariant(moved[0]) + moved.Substring(1);
        if (usage is >= 0x04 and <= 0x1D) return ((char)('A' + (usage - 0x04))).ToString();
        if (usage is >= 0x1E and <= 0x26) return ((char)('1' + (usage - 0x1E))).ToString();
        if (usage is >= 0x3A and <= 0x45) return $"F{usage - 0x3A + 1}";
        if (usage is >= 0x59 and <= 0x61) return ModWords.Fill("key.numpad_n", "Numpad {s1}", ("s1", (int)(usage - 0x59 + 1)));

        string? known = usage switch
        {
            0x27 => "0", 0x28 => ModWords.Get("key.enter", "Enter"), 0x29 => ModWords.Get("key.escape", "Escape"), 0x2A => ModWords.Get("key.backspace", "Backspace"), 0x2B => ModWords.Get("key.tab", "Tab"),
            0x2C => ModWords.Get("key.space", "Space"), 0x2D => ModWords.Get("key.minus", "Minus"), 0x2E => ModWords.Get("key.equals", "Equals"), 0x2F => ModWords.Get("key.left_bracket", "Left Bracket"),
            0x30 => ModWords.Get("key.right_bracket", "Right Bracket"), 0x31 => ModWords.Get("key.backslash", "Backslash"), 0x33 => ModWords.Get("key.semicolon", "Semicolon"), 0x34 => ModWords.Get("key.apostrophe", "Apostrophe"),
            0x35 => ModWords.Get("key.grave", "Grave"), 0x36 => ModWords.Get("key.comma", "Comma"), 0x37 => ModWords.Get("key.period", "Period"), 0x38 => ModWords.Get("key.slash", "Slash"), 0x39 => ModWords.Get("key.caps_lock", "Caps Lock"),
            0x46 => ModWords.Get("key.print_screen", "Print Screen"), 0x47 => ModWords.Get("key.scroll_lock", "Scroll Lock"), 0x48 => ModWords.Get("key.pause", "Pause"), 0x49 => ModWords.Get("key.insert", "Insert"),
            0x4A => ModWords.Get("key.home", "Home"), 0x4B => ModWords.Get("key.page_up", "Page Up"), 0x4C => ModWords.Get("key.delete", "Delete"), 0x4D => ModWords.Get("key.end", "End"), 0x4E => ModWords.Get("key.page_down", "Page Down"),
            0x4F => ModWords.Get("key.right_arrow", "Right Arrow"), 0x50 => ModWords.Get("key.left_arrow", "Left Arrow"), 0x51 => ModWords.Get("key.down_arrow", "Down Arrow"), 0x52 => ModWords.Get("key.up_arrow", "Up Arrow"),
            0x53 => ModWords.Get("key.num_lock", "Num Lock"), 0x54 => ModWords.Get("key.numpad_divide", "Numpad Divide"), 0x55 => ModWords.Get("key.numpad_multiply", "Numpad Multiply"),
            0x56 => ModWords.Get("key.numpad_minus", "Numpad Minus"), 0x57 => ModWords.Get("key.numpad_plus", "Numpad Plus"), 0x58 => ModWords.Get("key.numpad_enter", "Numpad Enter"),
            0x62 => ModWords.Get("key.numpad_0", "Numpad 0"), 0x63 => ModWords.Get("key.numpad_period", "Numpad Period"),
            0xE0 => ModWords.Get("key.left_control", "Left Control"), 0xE1 => ModWords.Get("key.left_shift", "Left Shift"), 0xE2 => ModWords.Get("key.alt", "Alt"), 0xE3 => ModWords.Get("key.left_windows", "Left Windows"),
            0xE4 => ModWords.Get("key.right_control", "Right Control"), 0xE5 => ModWords.Get("key.right_shift", "Right Shift"), 0xE6 => ModWords.Get("key.right_alt", "Right Alt"), 0xE7 => ModWords.Get("key.right_windows", "Right Windows"),
            0xF0 => ModWords.Get("key.ctrl", "Ctrl"),         // game-specific, MEASURED: drawn "Ctrl" (Tycoon's help strip, "Ctrl Rules"; 2026-10-22)
            0xF1 => ModWords.Get("key.shift", "Shift"),        // game-specific, MEASURED: drawn "Shift" (Send Message)
            _ => null,
        };
        if (known is not null) return known;

        // Not in the standard and not measured: say so rather than guess, and log the code so
        // one look at the screen settles it.
        if (code != _lastUnmapped)
        {
            _lastUnmapped = code;
            LogDebug($"[KeyConfig] unmapped key code 0x{code:X}");
        }
        return ModWords.Get("key.unknown", "unknown key");
    }
}
