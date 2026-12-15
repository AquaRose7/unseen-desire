using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THIEF ASSIST — the Palace quick menu (N / pad X in a Palace; RE_FINDINGS §51h), checked 2026-09-27 at
/// Kamoshida's Castle Gate. The field script <c>dng_square_menu</c> builds it; task <c>SEL_HERO_PROC</c>
/// (update FUN_1415F3FA0, name referenced only by FUN_1415FF840 + its own helpers):
///
///   work + 0x04 int  state: 3 opening, 4 = input (80 ms after the task appears)
///   work + 0x18 int  the cursor's place in the WINDOW of drawn rows (wraps)
///   work + 0x1C int  the window's first row: the list SCROLLS once it holds more items than the fan draws - the row chosen is
///                    + 0x18 + + 0x1C (Haru, 2026-11-14: "the cursor is broken now since I got new items to use": six rows, the mod
///                    named the row above from the scroll on and never reached Calming Aroma; measured live, Down x 7: (1,0) (2,0) (3,0)
///                    (3,1) (4,1) (0,0), the white row on screen Goho-M at (3,1), Calming Aroma at (4,1))
///   work + 0x38 ptr  rows of 0x10 {u32 item, u32 count, f32 x, f32 y}; item 0 = Auto-Recover
///   work + 0x40 int  rows
///
/// Joker's caption is artwork: "Should we heal up...?" on Auto-Recover, "Should we use this...?" on an
/// item. Auto-Recover's "Would you like to perform an Auto-Recover?" is the message box (MessagePanel).
/// After "No" the menu comes back as a NEW task at the SAME work address — so a missing task resets.
/// </summary>
internal unsafe class ThiefAssist
{
    private const string Look =
        "Joker's masked face slides in on the right, the Palace still showing beside it; the choices fan out toward him as " +
        "torn arrows, the chosen one white, the rest black, each item with how many you have.";

    private readonly Thread _thread;

    internal ThiefAssist()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ThiefAssist" };
        _thread.Start();
    }

    private void Poll()
    {
        int spokenRow = -1;
        bool? spokenRecover = null;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("SEL_HERO_PROC"));
                int state = 0, cursor = 0, top = 0, count = 0;
                nint rows = 0;
                if (work == 0 || !TryReadRaw(work + 0x04, &state, 4) || state != 4)
                {
                    if (work == 0) { spokenRow = -1; spokenRecover = null; }
                    continue;
                }
                if (!TryReadRaw(work + 0x18, &cursor, 4) || !TryReadRaw(work + 0x1C, &top, 4) || !TryReadRaw(work + 0x40, &count, 4)
                    || !TryReadRaw(work + 0x38, &rows, 8) || rows < 0x10000) continue;
                cursor += top;                                    // the window's place + its first row = the row chosen
                if (count is <= 0 or > 16 || top < 0 || (uint)cursor >= (uint)count || cursor == spokenRow) continue;

                ulong row = 0;                                    // u32 item, u32 count
                if (!TryReadRaw(rows + (nint)cursor * 0x10, &row, 8)) continue;
                int item = (int)(uint)row, have = (int)(row >> 32);
                bool recover = item == 0;
                // the row and Joker's question in the game's language: Auto-Recover is DUNGEON.BF's SHORTCUT_SEL, the question
                // FONT\SELECT\SELECT_HELP.SPD 1 2 (ScreenWords "thief.*", RE §153)
                string what = recover ? ScreenWords.Get("thief.recover", "Auto-Recover") : ModWords.Fill("thief.item_have", "{s1}, have {s2}", ("s1", ItemText.ItemName(item) ?? $"item {item:X4}"), ("s2", have));
                string line = $"{what}. {ModWords.Of(cursor + 1, count)}.";
                if (spokenRecover != recover)
                    line = (recover ? ScreenWords.Get("thief.heal", "Should we heal up?") : ScreenWords.Get("thief.use", "Should we use this?")) + " " + line;
                if (spokenRow < 0)
                {
                    line = Looks.After(ScreenWords.Get("mod.thiefassist", "Thief Assist") + ". " + line, "thief.assist", Look);
                }
                spokenRow = cursor;
                spokenRecover = recover;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[ThiefAssist] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
