using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The TUTORIAL VIEWER — one engine behind Camp → System → Story (chapter synopses), Tutorial,
/// and every tutorial the game pops up. Task <c>TUTORIAL_MAIN</c>, FUN_14172D4C0, opened by
/// FUN_14172E410(owner, category, entry) (RE_FINDINGS §43b). It runs the entry's own script
/// (<c>tutorial/script/…</c>), and the script draws each PAGE through the normal message path —
/// so <see cref="DialogueReader"/> already reads the text. This supplies what it cannot know:
///
///   work + 0x00  ushort state (4 = the script runs) · +0x02 category · +0x04 entry
///   int at image + 0x196D350 + category * 4  → table index; the tables are qwords at
///      0x1429596A0: [idx] ttrDataTable, [idx+1] ttrSortTable, [idx+2] ttrTitleName (0x40 stride)
///      Categories 0..6 = BATTLE, COMBINE, DAILY, DUNGEON, SYSTEM, STORY, MYPALACE.
///   int 0x142959748 = current PAGE (1-based) · int 0x14295974C = page COUNT
///
/// ⚠ The viewer's message file stores the entry TITLE in its speaker slot, cut to 24 letters
/// ("The End of the Phantom T"), so the dialogue reader must not treat it as a speaker.
/// ⚠ The title tables hold EVERY entry, future chapters included — only ever look up the entry
/// the game itself opened.
/// </summary>
internal static unsafe class TutorialText
{
    private const string TaskName = "TUTORIAL_MAIN";
    private const int RunningState = 4;
    private const int CategoryToTable = 0x196D350;
    private const int TableBlock = 0x29596A0;
    private const int PageAddress = 0x2959748, CountAddress = 0x295974C;
    private const int TitleStride = 0x40;

    private static long _upAt = long.MinValue / 2;
    private static int _up;

    /// <summary>Is a tutorial up? For the minigames' timing loops (10–15 ms polls): the task walk at most every 250 ms — it ran
    /// on every poll while the cues' timing mattered (full review, 2026-10-26); a tutorial opens slowly, and the check only keeps
    /// the cues off its pages.</summary>
    internal static bool Showing()
    {
        long now = Environment.TickCount64;
        if (now - Volatile.Read(ref _upAt) >= 250)
        {
            Volatile.Write(ref _up, TaskRegistry.FindNode(TaskName) != 0 ? 1 : 0);
            Volatile.Write(ref _upAt, now);
        }
        return Volatile.Read(ref _up) == 1;
    }

    /// <summary>The title of a tutorial entry — only for entries the game itself lists or opened.</summary>
    internal static string? Title(int category, int entry)
    {
        if ((uint)category > 6 || entry < 0) return null;
        uint table = 0;
        if (!TryReadRaw(BaseAddress + CategoryToTable + category * 4, &table, 4) || table >= 0x40) return null;
        return FtdTable.Text(BaseAddress + TableBlock + (nint)(table + 2) * 8, (uint)entry, TitleStride);
    }

    /// <summary>The page the viewer shows right now, or false when no tutorial is open.</summary>
    internal static bool TryCurrent(out (int Category, int Entry) key, out string? title, out int page, out int count)
    {
        key = default; title = null; page = count = 0;

        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
        ushort* w = stackalloc ushort[3];
        if (work == 0 || !TryReadRaw(work, w, 6) || w[0] != RunningState) return false;

        key = ((short)w[1], (short)w[2]);
        if ((uint)key.Category > 6 || key.Entry < 0) return false;

        title = Title(key.Category, key.Entry);

        int p = 0, c = 0;
        if (TryReadRaw(BaseAddress + PageAddress, &p, 4) && TryReadRaw(BaseAddress + CountAddress, &c, 4)
            && c > 0 && c <= 99 && p >= 1 && p <= c)
        {
            page = p;
            count = c;
        }
        return true;
    }
}
