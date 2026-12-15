using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE TEXT LOG — B in a talk (the keyboard's "Log", action 18): "TEXT LOG" with the date, then the talk's lines under their
/// speakers, the newest at the bottom; up / down move a red marker over them, Space plays a line's voice, C goes back
/// (2026-10-26, slot 10: Morgana's Consult in Mementos). Haru, 2026-10-26: "text log accessibility we didn't touched this yet".
/// Tasks <c>itfBacklogDraw</c> (FUN_1416436F0) and <c>itfBacklogDraw_KF</c> (FUN_14164BF20), one layout (RE_FINDINGS §104,
/// <c>backlog_1026.out</c>): work + 0x0C flags — bit 3 while the log is up, bit 1 while it closes; + 0x1C the CURSOR, set to
/// the newest line when it opens. work + 0 → the log; + 8 → {int COUNT; + 8 the first node}; node + 0x10 the next, node + 0x18
/// → its ENTRY: + 0x04 the message's index, + 0x08 its message-context SLOT (registry 0x142952E78 + slot × 0x40, ctx + 8 the
/// message file — the log keeps it loaded), + 0x0C the PAGE (one entry a page) — or, on a choice (a selection record), a MASK
/// of the options not shown — + 0x10 the option chosen among those shown, + 0x14 1 on Joker's choice; + 0x18 a copy of the line's
/// 32 message variables (its context's + 0x1D8 block: item names and numbers as they were when said). Live: 18 entries, Ryuji's
/// two-page line as two, "Talk to the team" under mask 9 (options 0 and 3 hidden: the screen draws the other three), "How is
/// everyone?" chosen = 1.
/// Said: "Text log." with the newest line on opening, then each line the marker reaches — "Morgana: What are you gonna do,
/// Joker? 1 of 18." — and a choice as "Chose Talk to the team. Also offered: Use items to heal, Continue exploring.". A screen
/// the player opens to read, so it is read in voice mode too (the game voices a line only on Space).
/// </summary>
internal unsafe class TextLog
{
    private static readonly string[] Tasks = { "itfBacklogDraw", "itfBacklogDraw_KF" };
    private const uint UpBit = 0x8, ClosingBit = 0x2;
    private const int MaxEntries = 2000;
    private const long Registry = 0x142952E78L;

    private readonly Thread _thread;

    internal TextLog()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.TextLog" };
        _thread.Start();
    }

    private void Poll()
    {
        nint shown = 0;          // the log's work while it is up
        bool fresh = false;      // "Text log." not said yet for this opening
        int spoken = -1;
        int failedAt = -1, failures = 0;   // the entry that did not read, and for how many polls
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = OpenLog();
                if (work == 0) { shown = 0; spoken = -1; continue; }
                if (work != shown) { shown = work; fresh = true; spoken = -1; }
                int cursor = 0;
                nint list = List(work, out int count);
                if (list == 0 || !TryReadRaw(work + 0x1C, &cursor, 4) || (uint)cursor >= (uint)count || cursor == spoken) continue;
                string? line = Line(list, cursor);
                // an entry that does not read for a few polls is said by its place, never left silent (review, 2026-10-26)
                if (line == null && (cursor != failedAt || ++failures < 5)) { if (cursor != failedAt) (failedAt, failures) = (cursor, 1); continue; }
                (failedAt, failures) = (-1, 0);
                spoken = cursor;
                Speech.SayAsync($"{(fresh ? ModWords.Get("textlog.title", "Text log.") + " " : "")}{(line != null ? Sentence(line) + " " : "")}{ModWords.Of(cursor + 1, count)}.");
                fresh = false;
            }
            catch (Exception ex)
            {
                LogError($"[TextLog] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The work of the log that is up (not closing), or 0.</summary>
    private static nint OpenLog()
    {
        foreach (string task in Tasks)
        {
            nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(task));
            uint flags = 0;
            if (work != 0 && TryReadRaw(work + 0x0C, &flags, 4) && (flags & UpBit) != 0 && (flags & ClosingBit) == 0) return work;
        }
        return 0;
    }

    private static nint List(nint work, out int count)
    {
        count = 0;
        nint log = 0, list = 0;
        int n = 0;
        if (!TryReadRaw(work, &log, 8) || log < 0x10000 || !TryReadRaw(log + 8, &list, 8) || list < 0x10000
            || !TryReadRaw(list, &n, 4) || n is <= 0 or > MaxEntries) return 0;
        count = n;
        return list;
    }

    /// <summary>Entry <paramref name="index"/> as said: "Speaker: text" for a line's page, "Chose …" for a choice; null when it
    /// does not read.</summary>
    private static string? Line(nint list, int index)
    {
        nint node = 0, entry = 0;
        if (!TryReadRaw(list + 8, &node, 8)) return null;
        for (int i = 0; i < index; i++)
            if (node < 0x10000 || !TryReadRaw(node + 0x10, &node, 8)) return null;
        if (node < 0x10000 || !TryReadRaw(node + 0x18, &entry, 8) || entry < 0x10000) return null;
        int* f = stackalloc int[4];                 // + 0x04 message, + 0x08 slot, + 0x0C page / hidden options, + 0x10 chosen
        if (!TryReadRaw(entry + 4, f, 16)) return null;
        int message = f[0], slot = f[1], page = f[2], chosen = f[3];
        nint ctx = 0, bmd = 0;
        if (slot is < 0 or >= 64 || !TryReadRaw(unchecked((nint)Registry) + slot * 0x40, &ctx, 8) || ctx < 0x10000
            || !TryReadRaw(ctx + 8, &bmd, 8) || bmd < 0x10000) return null;
        uint messages = 0, kind = 0, offset = 0;
        if (!TryReadRaw(bmd + 0x18, &messages, 4) || (uint)message >= messages) return null;
        nint at = bmd + 0x20 + (nint)message * 8;
        if (!TryReadRaw(at, &kind, 4) || !TryReadRaw(at + 4, &offset, 4) || offset == 0 || offset > 0x400000) return null;
        nint record = at + 4 + (nint)offset;
        // the line's VARIABLES as they were when it was said: the entry keeps a copy of its context's block (+ 0x18: 32 pointers, as
        // context + 0x1D8; their kinds follow at + 0x118). The context itself holds whatever the talk set since: the TV shopping's
        // "1 Blaring Alarm Clock and 1 Face Beautifier!" read "1  and 1 !" in the log (Haru, 2026-11-10; slots 0 and 1 held the items
        // 0x3283 and 0x3146, 8 and 9 the counts)
        nint vars = entry + 0x18 - DialogueReader.MessageVarOffset;
        if (kind == 1) return Choice(record, vars, page, chosen);
        ushort pages = 0;
        if (!TryReadRaw(record + 0x18, &pages, 2) || page < 0 || page >= pages) return null;
        if (PageText(record + 0x1C + (nint)page * 4, vars) is not { } text) return null;
        return DialogueReader.SpeakerOf(bmd, record) is { } who ? $"{who}: {text}" : text;
    }

    /// <summary>A choice as the log draws it: the options shown (not in <paramref name="hidden"/>), the chosen one bright.</summary>
    private static string? Choice(nint record, nint ctx, int hidden, int chosen)
    {
        ushort options = 0;
        if (!TryReadRaw(record + 0x1A, &options, 2) || options is 0 or > 32) return null;
        var shown = new List<string?>();                      // null = an option that did not read: the others still say
        for (int i = 0; i < options; i++)
            if ((hidden & (1 << i)) == 0) shown.Add(PageText(record + 0x20 + (nint)i * 4, ctx));
        if ((uint)chosen >= (uint)shown.Count) return null;
        var others = shown.Where((o, i) => i != chosen && o != null).Select(o => o!).ToList();
        string line = shown[chosen] is { } pick ? Sentence(ModWords.Fill("textlog.chose", "Chose {s1}", ("s1", pick))) : ModWords.Fill("textlog.chose_option", "Chose option {s1}.", ("s1", chosen + 1));
        return others.Count > 0 ? $"{line} {ModWords.Fill("textlog.also_offered", "Also offered: {s1}", ("s1", Sentence(string.Join(", ", others))))}" : line;
    }

    private static string? PageText(nint slotAt, nint ctx)
    {
        uint rel = 0;
        if (!TryReadRaw(slotAt, &rel, 4) || rel == 0 || rel > 0x400000) return null;
        string text = DialogueReader.ReadText(slotAt + (nint)rel, ctx).Trim();
        return text.Length > 0 ? text : null;
    }

    private static string Sentence(string s) => s.Length > 0 && ".?!…".Contains(s[^1]) ? s : s + ".";
}
