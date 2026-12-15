using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The FRIEND LIST — "…What should I do?" with the friends to invite, SELECT_FRIEND (FUN_140C81350; the jazz club, FHIT_005_001
/// SUB_InviteMember, is its only caller in the scripts). 2026-10-22, RE_FINDINGS §95; `C:\p5r_re\scripts\select_friend*.out`.
/// Task <c>CMP_FRIEND_SELECT_PROC</c> (update FUN_140C81780, input FUN_140C81CB0), its list drawn by GENERIC_SELECT_DRAW:
///   work + 0x02 short state  3 = taking input (2 opening; 4 / 5 the X key's page; 6 … 9 closing)
///   work + 0x0C short × n    the member ids listed (2 Ryuji … 10 Kasumi; the free ones and the line-up's, FUN_140C814E0)
///   work + 0x20 short n · + 0x22 short the cursor in the 9-row window · + 0x24 short the first row drawn (row = both)
///   work + 0x28 int  the CALLER's message window slot · + 0x2C int its selection message (the jazz club's 147,
///                    SEL_SELECT_FRIEND): each row draws ENTRY [member id] of it ("Ryuji", "Morgana", "Ann" …; the row draw
///                    FUN_140C821C0) — so the names are the script's own (<see cref="GenericSelect.EntryText"/>).
/// "…What should I do?" is artwork. Seen live only empty and nameless (F9 `friend 147` has no caller's message file; slot 7 in
/// April has nobody to invite): the names come from the jazz club's own message.
/// </summary>
internal sealed unsafe class FriendSelect
{
    private const string TaskName = "CMP_FRIEND_SELECT_PROC";
    private const int Function = 0xC81780, StateInput = 3, MaxRows = 10;   // + 0x0C … + 0x1F: ten ids, then the count

    internal FriendSelect()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.FriendSelect" }.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x30];
        nint spokenWork = 0;
        int spokenRow = -1;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, Function));
                if (work == 0 || !TryReadRaw(work, w, 0x30)) { spokenWork = 0; spokenRow = -1; continue; }
                // a break in the input state (the X key's page, a closing) is a new opening when input comes back
                if (*(short*)(w + 0x02) != StateInput) { spokenRow = -1; continue; }
                int count = *(short*)(w + 0x20), row = *(short*)(w + 0x22) + *(short*)(w + 0x24);
                bool opening = work != spokenWork || spokenRow < 0;
                if (count == 0)
                {
                    if (opening) Speech.SayAsync($"{ScreenWords.Get("select.do", "What should I do?")} {ModWords.Get("select.nobody", "Nobody to invite.")}");
                    spokenWork = work;
                    spokenRow = 0;
                    continue;
                }
                if (count is < 0 or > MaxRows || (uint)row >= (uint)count || (!opening && row == spokenRow)) continue;
                int member = *(short*)(w + 0x0C + row * 2), slot = *(int*)(w + 0x28), message = *(int*)(w + 0x2C);
                // the entry is the script's; Kasumi's is a name code the decoder does not read yet: silence beats a guess
                string name = GenericSelect.EntryText(slot, message, member) ?? "A friend";
                string line = $"{name}, {ModWords.Of(row + 1, count)}.";
                Speech.SayAsync(opening ? $"{ScreenWords.Get("select.do", "What should I do?")} {line}" : line);
                spokenWork = work;
                spokenRow = row;
            }
            catch (Exception ex)
            {
                LogError($"[Friends] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
