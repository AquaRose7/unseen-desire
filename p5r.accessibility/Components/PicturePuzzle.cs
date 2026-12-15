using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// FUTABA'S PICTURE PUZZLES, read (the words: <see cref="PicturePuzzleRules"/>). The game's task "field script puzzle" (update FUN_1413625A0,
/// `C:\p5r_re\scripts\puzzle_task_1114.out`, RE §130), its work: + 0x00 the state (10 choosing, 12 holding, 0x13 solved), + 0x08 the puzzle id
/// (the mural: 10 is the Great Corridor's first), + 0x7C0 the strip count, + 0x7C4 the cursor's slot; the piece records from + 0x220, 0x90 bytes
/// each, record r = the strip whose home is slot r: + 0x00 flags (bit 0 under the cursor, bit 1 held), + 0x40 the slot it is in now, + 0x50 its
/// turn, a quaternion (x, y, z, w): the game's solve test takes its angle about the screen axis, atan2(2 (z w + y x), 1 - 2 (z z + y y)), and
/// wants it under one radian - read the same way, in quarters (- 90 degrees = a quarter to the RIGHT: the third mural's top-right tile at - 90
/// showed its right-hand border along its bottom). Measured live (2026-11-14): D moved + 0x7C4 0 -> 1 -> 2 -> 3, Space set the cursor's record
/// to 3 and the state to 12, D while holding swapped the two records' slots; the second and third murals (puzzle 11, 12) on Claude's test game:
/// E - 90 a press, Q + 90. Read only; a value counts once two polls agree.
/// </summary>
internal sealed unsafe class PicturePuzzle
{
    private const string TaskName = "field script puzzle";
    private const int RecordBase = 0x220, RecordSize = 0x90, CountAt = 0x7C0, CursorAt = 0x7C4, MaxStrips = 12;
    // the I J K L rows (Haru, 2026-11-14: "IJKL cursor here will be very helpful"): what the strip shows, its edges, how it fits, the picture so far
    private readonly ShopPanel.Offer _panel = new();

    internal PicturePuzzle()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PicturePuzzle" }.Start();
    }

    private void Poll()
    {
        PicturePuzzleRules.Board? said = null, last = null;
        nint openWork = 0;
        int misses = 0;
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                if (!GameHasFocus()) { _panel.Withdraw(); continue; }
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                // one board that does not read whole (a swap's two slot writes caught between) is waited out; three in a row, or no task, end the
                // puzzle - a single torn read would otherwise speak the whole opening again mid-play (the review, 2026-11-14)
                var read = work == 0 ? null : ReadBoard(work);
                if (read == null && work != 0 && ++misses < 3) { last = null; continue; }
                if (read is not { } now) { (said, last, openWork, misses) = (null, null, 0, 0); _panel.Withdraw(); continue; }
                misses = 0;
                if (work != openWork) { (said, openWork) = (null, work); LogBoard(now, work, "opened"); }
                // two polls agree before a word: a swap writes two slots
                bool stable = last is { } l && l.State == now.State && l.Cursor == now.Cursor && l.Held == now.Held && l.PieceAt.SequenceEqual(now.PieceAt)
                              && l.Turn!.SequenceEqual(now.Turn!);
                last = now;
                bool solved = now.State is not (PicturePuzzleRules.Choosing or PicturePuzzleRules.Holding) && PicturePuzzleRules.IsWhole(now);
                if (!stable && !solved) continue;
                PicturePuzzleRules.Murals.TryGetValue(now.PuzzleId, out var mural);
                if (now.State is PicturePuzzleRules.Choosing or PicturePuzzleRules.Holding)
                    _panel.Show($"puzzle.{now.PuzzleId}.{now.Cursor}.{string.Join(",", now.PieceAt)}.{now.Held}.{string.Join(",", now.Turn!)}",
                        () => PicturePuzzleRules.PanelRows(now, mural).Select(r => new Battle.PanelCursor.Row(r.Text, r.Items)).ToList());
                else _panel.Withdraw();
                if (PicturePuzzleRules.Line(said, now, mural) is { } line)
                {
                    Speech.SayAsync(Input.KeyLayout.Say(line));
                    bool whole = now.State is not (PicturePuzzleRules.Choosing or PicturePuzzleRules.Holding);
                    if (whole || said == null) LogBoard(now, work, whole ? "solved" : "first words");
                    said = now;
                }
                // the states between (a pick-up's own) leave the last spoken board as it was
                else if (now.State is PicturePuzzleRules.Choosing or PicturePuzzleRules.Holding) said = now;
            }
            catch (Exception ex)
            {
                LogError($"[PicturePuzzle] poll failed: {ex.GetType().Name}: {ex.Message}");
                _panel.Withdraw();
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The board, or null when it does not read whole (the slots not one of each).</summary>
    private static PicturePuzzleRules.Board? ReadBoard(nint work)
    {
        int state = 0, id = 0, count = 0, cursor = 0;
        if (!TryReadRaw(work, &state, 4) || !TryReadRaw(work + 0x08, &id, 4) || !TryReadRaw(work + CountAt, &count, 4) || !TryReadRaw(work + CursorAt, &cursor, 4))
            return null;
        if (count is < 2 or > MaxStrips || cursor < 0 || cursor >= count) return null;
        var pieceAt = new int[count];
        var turn = new int[count];
        Array.Fill(pieceAt, -1);
        int held = -1;
        for (int r = 0; r < count; r++)
        {
            int flags = 0, slot = 0;
            float x = 0, y = 0, z = 0, w = 0;
            nint rec = work + RecordBase + r * RecordSize;
            if (!TryReadRaw(rec, &flags, 4) || !TryReadRaw(rec + 0x40, &slot, 4) || slot < 0 || slot >= count || pieceAt[slot] >= 0) return null;
            if (!TryReadRaw(rec + 0x50, &x, 4) || !TryReadRaw(rec + 0x54, &y, 4) || !TryReadRaw(rec + 0x58, &z, 4) || !TryReadRaw(rec + 0x5C, &w, 4)) return null;
            pieceAt[slot] = r;
            if ((flags & 2) != 0) held = r;
            double angle = Math.Atan2(2.0 * (z * w + y * x), 1.0 - 2.0 * (z * z + y * y));   // the game's own (its solve test), radians
            if (double.IsNaN(angle)) return null;
            turn[r] = (((int)Math.Round(angle / (Math.PI / 2)) % 4) + 4) % 4;                  // a turn mid-way counts as the nearest quarter
        }
        return new PicturePuzzleRules.Board(state, id, cursor, pieceAt, held, turn);
    }

    /// <summary>The board in the log (which mural, the order, each piece's turn in quarters: 1 left, 2 upside down, 3 right).</summary>
    private static void LogBoard(PicturePuzzleRules.Board b, nint work, string why)
        => Log($"[PicturePuzzle] {why}: puzzle {b.PuzzleId}, state {b.State}, {b.PieceAt.Length} pieces, piece in each slot {string.Join(" ", b.PieceAt)}, cursor {b.Cursor}, held {b.Held}; turn of each piece {string.Join(" ", b.Turn!)}"
            + (PicturePuzzleRules.Murals.ContainsKey(b.PuzzleId) ? "" : " - NOT DESCRIBED YET"));
}
