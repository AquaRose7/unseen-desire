using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// "JOB LISTINGS" — the part-time job magazine (Haru, 2026-10-19: "a menu I found and it's not accessible"; the rack at
/// Shibuya station). Task <c>CMP_ARBEIT_BOOK</c> (update FUN_140BD5020, input FUN_140BD5270, setup FUN_140BD55C0;
/// `C:\p5r_re\scripts\arbeit_book*.out`, RE_FINDINGS §76); the list itself is drawn by GENERIC_SELECT_DRAW with this task's
/// callbacks, so <see cref="GenericSelect"/> (SEL_GENELIC_PROC) never sees it.
///   work + 0x02 ushort state (4 = taking input) · + 0x04 short[] the jobs on offer (indexes into the job table, sorted by
///   the game) · + 0x18 int their count · + 0x1C + + 0x20 ints, their sum the highlighted row · + 0x30 int the message slot
///   of the descriptions' file.
///   Job table *(0x1428C4148), 0x30 a job: + 0x08 short its NAME's index in *(0x1428C41C8) (0x40 a name: "Triple Seven"),
///   + 0x0A short its DESCRIPTION message in that slot ("arbeit_under_help_combin": "Gain charm from customer service!" and
///   one line each for Time, Wage, Place, Requirements). "Job Listings" is the game's own string (FUN_140BD5860).
/// Read live on Haru's game: "Triple Seven", "Rafflesia", "Ore no Beko" (messages 5, 9, 13 in slot 53).
/// </summary>
internal sealed unsafe class JobListings
{
    private const string TaskName = "CMP_ARBEIT_BOOK";
    private const int StateInput = 4;
    private const int MaxJobs = 10;   // the job ids are shorts at + 0x04, the count at + 0x18: room for 10 (review)
    private static readonly nint JobTable = unchecked((nint)0x1428C4148L);
    private static readonly nint NameTable = unchecked((nint)0x1428C41C8L);
    private const int JobStride = 0x30, NameStride = 0x40;
    private const int ContextRegistryOffset = 0x2952E78;   // message context per slot (GenericSelect, RE_FINDINGS §47d)

    internal JobListings()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.JobListings" }.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x40];
        nint spokenWork = 0;
        int spokenRow = -1;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x40)) { spokenWork = 0; spokenRow = -1; continue; }
                // a break in the input state is a new opening: the row is said again when input comes back (review)
                if (*(ushort*)(w + 0x02) != StateInput) { spokenRow = -1; continue; }
                int count = *(int*)(w + 0x18), row = *(int*)(w + 0x1C) + *(int*)(w + 0x20), slot = *(int*)(w + 0x30);
                if (count is < 1 or > MaxJobs || (uint)row >= (uint)count) continue;
                if (work == spokenWork && row == spokenRow) continue;

                short job = *(short*)(w + 0x04 + row * 2);
                if (Describe(job, slot) is not { } line) continue;
                string spoken = $"{line.Name}, {ModWords.Of(row + 1, count)}." + (line.Help is { } help ? " " + help : "");
                Speech.SayAsync(work != spokenWork ? KeyHelp.WithKeys($"{ScreenWords.Get("jobs.title", "Job Listings")}. {ScreenWords.Get("select.do", "What should I do?")} {spoken}", "jobs") : spoken);
                spokenWork = work;
                spokenRow = row;
            }
            catch (Exception ex)
            {
                LogError($"[Jobs] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    internal static string? Name(short job) => Describe(job, -1)?.Name;

    /// <summary>The job's name and its description box, or null when the name cannot be read (silence beats a wrong one).</summary>
    internal static (string Name, string? Help)? Describe(short job, int slot)
    {
        if (job < 0) return null;
        nint entry = FtdTable.EntryAddress(JobTable, (uint)job, JobStride);
        short nameIndex = -1, message = -1;
        if (entry == 0 || !TryReadRaw(entry + 0x08, &nameIndex, 2) || !TryReadRaw(entry + 0x0A, &message, 2) || nameIndex < 0) return null;
        string? name = FtdTable.Text(NameTable, (uint)nameIndex, NameStride);
        return name is null ? null : (name, message >= 0 ? HelpText(slot, message) : null);
    }

    /// <summary>Message <paramref name="index"/> of the file loaded in message slot <paramref name="slot"/>, its lines as sentences.</summary>
    private static string? HelpText(int slot, int index)
    {
        if ((uint)slot >= 0x40) return null;
        nint ctx = 0, bmd = 0;
        uint count = 0, kind = 0, offset = 0;
        if (!TryReadRaw(BaseAddress + ContextRegistryOffset + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return null;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return null;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || (uint)index >= count) return null;
        nint record = bmd + (nint)(index + 4) * 8;
        if (!TryReadRaw(record, &kind, 4) || !TryReadRaw(record + 4, &offset, 4) || kind != 0 || offset is 0 or > 0x400000) return null;
        return MessagePanel.ReadRecord(record + (nint)offset + 4, ctx, lineBreaksEndSentences: true);
    }
}
