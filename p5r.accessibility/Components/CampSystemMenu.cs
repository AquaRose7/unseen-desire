using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The SMALL camp menu — what the menu button opens where the full camp menu is not available
/// (first met in the casino escape): Tutorial, Config, Load Data, Save Data, Return to Title.
/// Task <c>CMP_SYSTEM_SIMPLE</c>, update function FUN_140CF2AA0, setup FUN_140CF3490, draw
/// FUN_140CF3D70 (RE_FINDINGS §42d); confirmed live 2026-09-25 with driven Up/Down presses:
///
///   work + 0x04  short  mode     0 here; mode 1 drops Load and Save from the list - the THIEVES DEN's menu, whose row 4 the draw
///                                (FUN_140CF3D70: its labels by mode × 5 + id) writes "Return to Game", help "Exit Thieves Den"
///                                (seen live 2026-12-06: the mod said "Return to Title" there)
///   work + 0x06  byte   STATE    5 opening · **6 = taking input** · 7/8 a sub-screen (Config,
///                                Load…) · 9/10 the "Return to title?" box (MessagePanel reads
///                                it) · 0x11 closing
///   work + 0x08  short  CURSOR   row index
///   work + 0x0C  short[] row IDs  0 Tutorial · 1 Config · 2 Load Data · 3 Save Data · 4 Return to Title
///   work + 0x16  short  row count
///
/// ⚠ Names and help lines are ARTWORK — authored, copied off the screen. ⚠ Save Data is drawn
/// greyed when the game's own save check (FUN_1411B1DE0, called by the draw code every frame)
/// says no; that result is not stored anywhere readable, so "unavailable" is NOT spoken yet —
/// confirming it plays the game's error sound.
/// </summary>
internal unsafe class CampSystemMenu
{
    private const string TaskName = "CMP_SYSTEM_SIMPLE";
    private const int InputState = 6;

    private static readonly (string Name, string Help)[] Rows =
    {
        ("Tutorial", "View Tutorials"),
        ("Config", "Change Game Settings"),
        ("Load Data", "Load a Save File"),
        ("Save Data", "Save Progress"),
        ("Return to Title", "Return to the Title Screen"),
    };

    /// <summary>The menu's look (the looks recheck, night 2026-12-06: it had none; frame burst `den_menu`).</summary>
    private const string Look =
        "A black diagonal sweeps across the left half carrying a big black-and-white star; the commands stand beside it in ransom-note " +
        "letters, the room dimmed behind.";

    /// <summary>Out of the Den (frame burst `den_exit`): "Return to the game?" Yes, then the Den's own loading screen; said as the
    /// menu goes from that box (state 14 in the Den, read live) in the Den's mode (No returns to the list instead).</summary>
    private const string DenExitLook = "The screen goes black, the white half-mask turning slowly in the middle while the game loads.";

    private readonly Thread _thread;

    internal CampSystemMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampSystemMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x18];
        int spokenCursor = -1;
        bool fresh = true;   // the menu just opened: its look goes after the first row
        bool denBox = false; // the Den's "Return to the game?" box was up (mode 1, state 9 / 10)

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                // Leaving the input state (a sub-screen, a dialog) forgets the row, so coming
                // back re-announces where the cursor is.
                bool read = work != 0 && TryReadRaw(work, w, 0x18);
                if (!read || w[0x06] != InputState)
                {
                    spokenCursor = -1;
                    if (work == 0)
                    {
                        fresh = true;
                        if (denBox && Looks.Take("den.exit")) Speech.SayAsync(Describe.DescWords.Say(DenExitLook));   // gone from the box: Yes
                        denBox = false;
                    }
                    else if (read && w[0x06] is 9 or 10 or 14) denBox = *(short*)(w + 0x04) == 1;   // the Den's box is state 14 (read live 2026-12-06)
                    continue;
                }
                denBox = false;   // back on the list: No

                int cursor = *(short*)(w + 0x08);
                int count = *(short*)(w + 0x16);
                if (cursor == spokenCursor || count <= 0 || count > 5 || (uint)cursor >= (uint)count) continue;

                int id = *(short*)(w + 0x0C + cursor * 2);
                if ((uint)id >= (uint)Rows.Length) { LogDebug($"[CampSystem] unknown row id {id}"); continue; }

                spokenCursor = cursor;
                // the words in the game's language, off its own art (ScreenWords "system.*", RE §153); English the table's
                var (name, help) = *(short*)(w + 0x04) == 1 && id == 4
                    ? (ScreenWords.Get("system.den.name", "Return to Game"), ScreenWords.Get("system.den.help", "Exit Thieves Den"))
                    : (ScreenWords.Get($"system.name.{id}", Rows[id].Name), ScreenWords.Get($"system.help.{id}", Rows[id].Help));
                string line = $"{name}, {ModWords.Of(cursor + 1, count)}. {help}";
                if (fresh) { fresh = false; line = Looks.After(line, "camp.simple", Look); }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[CampSystem] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
