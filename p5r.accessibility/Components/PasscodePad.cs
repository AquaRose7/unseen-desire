using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE PIN PAD — Kaneshiro's vaults (154_5's "PIN Entry Panel"; RE_FINDINGS §125). Haru, 2026-11-11: "we have here a panel that doesn't
/// read, the one where you enter the password". The field script's FLD_GMC_TENKEY_START (FUN_141164940) opens the task
/// "field script passcode" (update FUN_141366AD0); its work, 0x550 bytes:
///
///   + 0x000 u32  state: 10 = input; 0x11 the PIN accepted; 0x15 - 0x18 a wrong one (0x17: the display says ERROR, the pad turns red)
///   + 0x52C 4 x s8  the digits entered: -1 empty, 1 - 9, 10 = 0
///   + 0x530 s32  the cursor, 0 - 11 on a three-column pad: 1 2 3 / 4 5 6 / 7 8 9 / C 0 Enter (C clears every digit, Enter checks)
///
/// + 0x528 holds the PIN itself: never read. The cursor follows the mouse too (a pointer over the window moves it). Checked live on Haru's
/// game (passcode_watch.py, 2026-11-11): one move right = cursor 0 -> 1, a press on 2 = digit 2, a wrong check = state 23, the digits
/// cleared, then 24 (the party's hint, read as dialogue) and 10 again with the cursor on 1.
/// </summary>
internal unsafe class PasscodePad
{
    private const string Task = "field script passcode";
    private const uint Input = 10, Error = 0x17;
    private readonly Thread _thread;

    internal PasscodePad()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PasscodePad" };
        _thread.Start();
    }

    /// <summary>The key a cursor stands on, as the pad draws it (a C, the digits, an Enter arrow).</summary>
    internal static string KeyName(int cursor) => cursor switch
    {
        >= 0 and <= 8 => (cursor + 1).ToString(),
        9 => ModWords.Get("pin.clear", "Clear"),
        10 => "0",
        11 => ModWords.Get("pin.enter", "Enter"),
        _ => "",
    };

    /// <summary>The digits entered, as the display shows them ("0, 1"), or null when there is none.</summary>
    internal static string? Entered(ReadOnlySpan<sbyte> digits)
    {
        var said = new List<string>();
        foreach (sbyte d in digits)
            if (d is >= 1 and <= 10) said.Add(d == 10 ? "0" : d.ToString());
        return said.Count == 0 ? null : string.Join(", ", said);
    }

    private void Poll()
    {
        bool open = false;
        uint lastState = 0;
        int lastCursor = -1;
        long lastDigits = -1;
        var digits = new sbyte[4];
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task));
                uint state = 0;
                if (work == 0 || !TryReadRaw(work, &state, 4))
                {
                    if (work == 0) (open, lastState, lastCursor, lastDigits) = (false, 0, -1, -1);
                    continue;
                }
                ulong raw = 0;   // the four digits, then the cursor
                if (!TryReadRaw(work + 0x52C, &raw, 8)) continue;
                int cursor = (int)(raw >> 32);
                long now = (long)(raw & 0xFFFFFFFF);
                for (int i = 0; i < 4; i++) digits[i] = (sbyte)(raw >> (i * 8));
                if (state == Error && lastState != Error) Speech.SayAsync(ModWords.Get("pin.error", "Error."));
                bool wasInput = lastState == Input;
                lastState = state;
                if (state != Input || (uint)cursor > 11)
                {
                    lastDigits = now;   // the game clears them after a wrong PIN: not a press
                    continue;
                }
                if (!open)
                {
                    open = true;
                    (lastCursor, lastDigits) = (cursor, now);
                    string? have = Entered(digits);
                    Speech.SayAsync(ModWords.Fill("pin.open", "PIN pad. {s1}.", ("s1", KeyName(cursor))) + (have != null ? ModWords.Fill("pin.entered", " Entered: {s1}.", ("s1", have)) : ""));
                    continue;
                }
                if (now != lastDigits && wasInput)
                {
                    lastDigits = now;
                    lastCursor = cursor;
                    Speech.SayAsync(Entered(digits) ?? ModWords.Get("pin.cleared", "Cleared."));
                    continue;
                }
                lastDigits = now;
                if (cursor != lastCursor)
                {
                    lastCursor = cursor;
                    Speech.SayAsync(KeyName(cursor));
                }
            }
            catch (Exception ex)
            {
                LogError($"[PasscodePad] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
