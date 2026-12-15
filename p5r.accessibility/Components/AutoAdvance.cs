using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The dialogue's AUTO mode, said when the player turns it on or off (Haru, 2026-10-27: "there is auto appear on screen,
/// that's for auto reading, we want when we press the key the text change as shown in screen"). The game's Auto key (Key
/// Configuration action 21: X on the keyboard and on the pad) flips it while a dialogue is up; the corner of the window reads
/// "Auto" while it is off and "Auto OFF" with a turning arrow while it is on (the key's next effect).
/// The state = bit 0x40 of the byte at 0x142855212 — the message system's static block at 0x142855200 (0x640 bytes; `lea` of
/// it at 0x140D61193 / 0x140D63842): 0x80 off, 0xC0 on, through eight presses (snapshots of the exe's globals around each
/// press, 2026-10-27; RE_FINDINGS §109). A free read every 50 ms; the change is said only while a dialogue window is up
/// (<see cref="DialogueReader.DialogueOnScreen"/>) and right after the player pressed a key or a pad button
/// (<see cref="Input.InputBlock"/>'s timestamps of the input the game reads) — a load brings the save's own state in under
/// "File finished loading." 3 s after its last press, and "Auto on." came unasked (live). Queued behind the line being read:
/// the key is pressed as lines come, and cutting the line would lose it.
/// ANY key was not enough (Haru, 2026-11-24: "it read in weird places sometimes like when I load a save, when ... a panel open mid dialog
/// ... we want to read it when the player change it really"): a load or a panel flips the flag a moment after the press that opened it. Said
/// now only after the game's OWN Auto key or button went down (the key configuration's action 21, read live: KeyBindings.Usages / PadMask;
/// InputBlock's per-key times). Its keys unreadable: not said (logged).
/// </summary>
internal sealed unsafe class AutoAdvance
{
    private static readonly nint Flags = unchecked((nint)0x142855212L);
    private const byte AutoBit = 0x40;
    private const long PressedMs = 1000;   // the flag flips a frame after the key: a change this soon after a press is the press

    internal AutoAdvance()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.AutoAdvance" }.Start();
    }

    private static void Run()
    {
        int last = -1;
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                byte b = 0;
                if (!TryReadRaw(Flags, &b, 1)) { last = -1; continue; }
                int now = (b & AutoBit) != 0 ? 1 : 0;
                if (last >= 0 && now != last)
                {
                    long pressed = Environment.TickCount64 - AutoKeyDownAt();
                    bool say = DialogueReader.DialogueOnScreen && pressed < PressedMs;
                    if (say) Speech.SayEventAsync(now == 1 ? ModWords.Get("dlg.auto_on", "Auto on.") : ModWords.Get("dlg.auto_off", "Auto off."));
                    Log($"[Auto] {(now == 1 ? "on" : "off")} (flags {b:X2}, last press {pressed} ms ago){(say ? "" : ": not said")}");
                }
                last = now;
            }
            catch (Exception ex) { LogError($"[Auto] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    /// <summary>When the game's Auto key (any keyboard key bound to it) or Auto button last went down; 0 when its keys cannot be read.</summary>
    private static long AutoKeyDownAt()
    {
        long last = 0;
        foreach (ushort usage in Native.KeyBindings.Usages(Native.KeyBindings.AutoAction))
            if (Input.StickFeed.DikOfHid(usage) is int dik and > 0) last = Math.Max(last, Input.InputBlock.KeyDownAt(dik));
        ushort pad = Input.GamePadBits.ToXInput(Native.KeyBindings.PadMask(Native.KeyBindings.AutoAction));
        if (pad != 0) last = Math.Max(last, Input.InputBlock.PadDownAt(pad));
        return last;
    }
}
