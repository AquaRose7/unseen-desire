using System.Text;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// DARTS — the "RANK UP!!" banner after a darts game: a partner's Baton Pass rank and what it gives (found silent by Haru,
/// 2026-10-21, RE_FINDINGS §90). Task <c>darts_baton_touch</c> (update FUN_1413E9960, `C:\p5r_re\scripts\darts_baton_touch.out`).
/// Its work:
///   + 0x00 int state (7 = drawn, waiting for OK) · + 0x10 int the PARTY id (2 Ryuji …) · + 0x14 int the new rank (1 … 3, 3 is
///   drawn "MAX") · + 0x18 int the first text row, (3 × id − 1 + rank) × 3 · + 0x1C int how many rows · + 0x48 int the rows in
///   all · + 0x50 → the rows: minigame/darts/darts_text.bin in the game's language, 0x80 bytes each ("Damage up", "HP
///   recover", "SP recover") · + 0x58 → int per row: the up ARROWS drawn after it (how many lower ranks had the line already).
/// Speech: "Rank up! Ryuji, Baton Pass rank 3, max. Damage up, 2 arrows up. HP recover, 1 arrow up. SP recover."
/// The PLAYER's own banner follows the partner's (+ 0x10 = 1): it was silent, the partners' names cover 2 … 10 (Haru, 2026-11-11).
/// Each banner is said once: by its work, member and rank, in case one task draws both.
/// </summary>
internal sealed unsafe class DartsRankUp
{
    private const string TaskName = "darts_baton_touch";
    private const int StateShown = 7, RowSize = 0x80, MaxRank = 3;

    private readonly byte[] _row = new byte[RowSize];

    internal DartsRankUp()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DartsRankUp" }.Start();
    }

    private void Poll()
    {
        nint spokenWork = 0;
        int spokenMember = 0, spokenRank = 0;
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                int state = 0;
                if (work == 0 || !TryReadRaw(work, &state, 4)) { spokenWork = 0; continue; }
                int member = 0, rank = 0;
                if (state != StateShown || !TryReadRaw(work + 0x10, &member, 4) || !TryReadRaw(work + 0x14, &rank, 4)) continue;
                if (work == spokenWork && member == spokenMember && rank == spokenRank) continue;
                if (Line(work) is not { } line) continue;
                Speech.SayAsync(line);
                (spokenWork, spokenMember, spokenRank) = (work, member, rank);
            }
            catch (Exception ex)
            {
                LogError($"[DartsRankUp] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private string? Line(nint work)
    {
        int member = 0, rank = 0, first = 0, lines = 0, total = 0;
        nint rows = 0, arrows = 0;
        if (!TryReadRaw(work + 0x10, &member, 4) || !TryReadRaw(work + 0x14, &rank, 4) || !TryReadRaw(work + 0x18, &first, 4)
            || !TryReadRaw(work + 0x1C, &lines, 4) || !TryReadRaw(work + 0x48, &total, 4)
            || !TryReadRaw(work + 0x50, &rows, 8) || !TryReadRaw(work + 0x58, &arrows, 8)) return null;
        if (rank is < 1 or > MaxRank || lines is < 1 or > 3 || first < 0 || first + lines > total || rows < 0x10000 || arrows < 0x10000)
            return null;
        if ((member == 1 ? Party.Name(1) : DartsPartners.MemberName(member)) is not { } name) return null;

        var line = new StringBuilder(rank == MaxRank ? ModWords.Fill("darts.rankup_max", "Rank up! {s1}, Baton Pass rank {s2}, max.", ("s1", name), ("s2", rank))
                                                  : ModWords.Fill("darts.rankup", "Rank up! {s1}, Baton Pass rank {s2}.", ("s1", name), ("s2", rank)));
        for (int r = first; r < first + lines; r++)
        {
            int up = 0;
            fixed (byte* p = _row) if (!TryReadRaw(rows + r * RowSize, p, RowSize)) return null;
            TryReadRaw(arrows + r * 4, &up, 4);
            int end = Array.IndexOf(_row, (byte)0);
            string text = Encoding.UTF8.GetString(_row, 0, end < 0 ? RowSize : end).Trim();
            if (text.Length == 0) continue;
            line.Append(' ').Append(text).Append(up >= 1 ? ModWords.Plural("darts.arrows_up", up, ", {n} arrow up.", ", {n} arrows up.").Replace("{n}", ModWords.Number(up)) : ".");   // lang: id (a slot)
        }
        return line.ToString();
    }
}
