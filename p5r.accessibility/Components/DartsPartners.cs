using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// DARTS — "…Who should I invite?", the partner list of Kichijoji's darts bar (flowscript CALL_DARTS_MEMB_LIST, FINI_005_002's
/// "Let's call someone."; 2026-10-21, RE_FINDINGS §89). Task <c>DARTS_MEMB_LIST_DRAW</c> (update FUN_14140E7F0, setup
/// FUN_14140EAA0; `C:\p5r_re\scripts\darts_memb_list.out`, `darts_memb_setup.out`) with DARTS_MEMB_LIST_SELECT_DRAW for the
/// window. Its work:
///   + 0x9C4 int state (3 = taking input) · + 0x9C8 int the members' count · + 0x9CC short the cursor · + 0x9D4 u16[] their
///   PARTY ids (2 Ryuji … 10 Kasumi — only those whose darts flag 0x40000030 + n is set) · + 0x9E8 int Joker's Baton Pass rank
///   and + 0x9EC int[] each member's, as FUN_141417040 works them out (0 = rank 1; the screen tops out at 3, "MAX").
/// The header and the rank legend on the right are artwork (the look). Read live: "Haru · RANK 1", Ryuji, Morgana, Ann, rank 1.
/// </summary>
internal sealed unsafe class DartsPartners
{
    private const string TaskName = "DARTS_MEMB_LIST_DRAW";
    private const int StateInput = 3, MaxMembers = 9;

    private const string Look =
        "The partners are listed on a jagged black card in the middle, each with their Baton Pass rank, the chosen one in " +
        "red; on the right, what each rank gives: rank 1, damage up; rank 2, more damage and HP recovery; rank 3, the " +
        "maximum, still more damage, more HP recovery and SP recovery.";

    internal DartsPartners()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DartsPartners" }.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x60];
        nint spokenWork = 0;
        int spokenRow = -1;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work + 0x9C4, w, 0x50)) { spokenWork = 0; spokenRow = -1; continue; }
                if (*(int*)w != StateInput) { spokenRow = -1; continue; }
                int count = *(int*)(w + 0x04), row = *(short*)(w + 0x08);
                if (count is < 1 or > MaxMembers || (uint)row >= (uint)count) continue;
                if (work == spokenWork && row == spokenRow) continue;

                int member = *(ushort*)(w + 0x10 + row * 2), rank = *(int*)(w + 0x28 + row * 4);
                if (MemberName(member) is not { } name || rank is < 0 or > 2) continue;
                string spoken = ModWords.Fill("darts.baton_rank", "{s1}, Baton Pass rank {s2}, {s3}.", ("s1", name), ("s2", rank + 1), ("s3", ModWords.Of(row + 1, count)));
                if (work != spokenWork)
                {
                    int own = *(int*)(w + 0x24);
                    string? player = Party.Name(1);
                    string intro = ScreenWords.Get("select.invite", "Who should I invite?") + (player != null && own is >= 0 and <= 2 ? " " + ModWords.Fill("darts.own_rank", "{s1}, Baton Pass rank {s2}.", ("s1", player), ("s2", own + 1)) : "");
                    spoken = Looks.After($"{intro} {spoken}", "darts.partners", Look);
                }
                Speech.SayAsync(spoken);
                spokenWork = work;
                spokenRow = row;
            }
            catch (Exception ex)
            {
                LogError($"[Darts] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The member's given name; Kasumi's follows the reveal, as the field's name tags do (flag 0x849, FieldMap).</summary>
    internal static string? MemberName(int id)
        => id == 10 ? ItemText.Name(ItemText.SectionPartyGiven, GameFlags.IsSet(0x849) == true ? 32 : 10)
         : id is >= 2 and <= 9 ? Party.Name(id) : null;
}
