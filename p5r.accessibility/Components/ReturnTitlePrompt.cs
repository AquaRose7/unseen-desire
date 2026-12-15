using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// "Return to the title screen?" — the camp's System → Return to Title box (Haru, 2026-10-19: "the confirm pop up doesn't
/// read"). Its own task <c>CMP_RETURN_TITLE_PROC</c> (update FUN_140CA7F10, `C:\p5r_re\scripts\return_title.out`), not a
/// message panel: work + 0x00 byte, bit 0 = finished; + 0x14 int the CURSOR, 0 Yes / 1 No (opens on No; measured by one Up
/// and one Down, 2026-10-19); + 0x18 the previous one. The words are drawn text, copied off the screen (screenshot
/// 1556_return_title.png).
/// </summary>
internal sealed unsafe class ReturnTitlePrompt
{
    private const string TaskName = "CMP_RETURN_TITLE_PROC";
    private const string Question = "Return to the title screen?";

    internal ReturnTitlePrompt()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ReturnTitle" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0, seenWork = 0;
        int spoken = -1, seen = -1;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                byte flags = 0;
                int cursor = -1;
                if (work == 0 || !TryReadRaw(work, &flags, 1) || (flags & 1) != 0 || !TryReadRaw(work + 0x14, &cursor, 4)
                    || cursor is not (0 or 1))
                { openWork = seenWork = 0; spoken = seen = -1; continue; }
                // a value counts once it reads the same on two polls running: a new box's cursor could read 0 (Yes) for the
                // moment before the game sets it to No (review, 2026-10-19)
                bool stable = work == seenWork && cursor == seen;
                (seenWork, seen) = (work, cursor);
                if (!stable || (work == openWork && cursor == spoken)) continue;
                // in the game's language: the question is the camp's own message system_camp_config_return (INIT\CMPTABLE.BIN),
                // Yes / No the camp's (ScreenWords, RE §153)
                string answer = cursor == 0 ? ScreenWords.Get("camp.yes", "Yes") : ScreenWords.Get("camp.no", "No");
                Speech.SayAsync(work != openWork ? $"{ScreenWords.Get("camp.returntitle", Question)} {answer}" : answer);
                openWork = work;
                spoken = cursor;
            }
            catch (Exception ex)
            {
                LogError($"[ReturnTitle] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
