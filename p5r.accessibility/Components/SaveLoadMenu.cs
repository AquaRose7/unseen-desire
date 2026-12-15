using System.Text;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The save/load slot list — the title screen's LOAD and the in-game save menu, which are the
/// same screen and the same task. Speaks the slot number AND the slot's contents.
///
///   gate     the task <c>load</c> exists ONLY while this screen is open
///   details  <c>load work + 0x30 + slot * 0xE0</c> — 16 parsed save headers, inside the task
///   slot     <c>*(work + 0xE30)  +  *(work + 0xE34)</c> — window position + scroll offset
///   header   <c>*(work + 0xFC8) -> layout root; *(root + 0x2C8) -> text node; node + 0x9C</c>
///            the line drawn beside "LOAD" ("Reread your entries up to this point?")
///   ready    <c>*(int*)(work + 0x14) == 8</c>  AND  <c>*(byte*)(work + 0x18) &amp; 1</c>
///
/// ⚠ THE SCREEN IS NOT READABLE THE MOMENT ITS TASK EXISTS. The second build spoke as soon as
/// `load` appeared and Haru heard "slot 1, empty", "slot 2", "slot 2" and only then the slot
/// the screen really opened on — and no header. Measured with `open_watch.py load`: the save
/// headers arrive ~690 ms after the task appears (every slot reads "empty" until then), the
/// remembered cursor is restored after that, and the header node is still blank at first.
/// The handler (`FUN_140D91BD0`) is a state machine on work+0x14 running 1,5,6,3,4,7,8; case
/// 8 is the input state, and it begins with `if ((work[0x18] &amp; 1) == 0)` — wait for the
/// header job, then set the bit and restore the cursor. State 8 with that bit set is therefore
/// the game's OWN "now taking input" condition, not a stopwatch. Other states (9.. = the
/// confirm prompt, 0xE = the wrap animation) are silent and return to 8.
///
/// Everything below was checked against the drawn screen at slots 1, 8, 9 and 16
/// (RE_FINDINGS §12, 2026-09-17).
///
/// ⚠ <c>work+0xE30</c> ALONE IS NOT THE SLOT. The list holds 16 slots and draws about six, so
/// +0xE30 is the cursor's position inside the visible window (0..5) and +0xE34 is how far the
/// list has scrolled (0..10). The first build spoke +0xE30 only and Haru heard "1, 2, 3",
/// silence through the middle of the list, then "4, 5, 6" on the LAST slots. It had been
/// "verified" by stepping 0→1→2→3 — exactly the range in which a window index and a real
/// index are identical. When verifying a list cursor, step it past the first screenful.
///
/// ⚠ WHERE THE DETAILS COME FROM. The game parses every save file's header into a 0xE0-byte
/// record (<c>FUN_14033AD80</c>; job named <c>dataHeaderReadThread</c> by the developers). The
/// field offsets below are the argument list of the game's own summary builder
/// <c>FUN_1403465B0</c> — its layout, not an inference. Haru's suggestion to look at how P4G
/// Access read save slots is what reframed the hunt from "find a pointer to the summary
/// string" (five failures) to "find who BUILDS it".
///
/// ⚠ Dead ends recorded so they are not retried: the static <c>0x14254D430</c> (the header
/// job pointer) and the global <c>0x14286AAC8</c> both read 0 on this screen; the summary
/// STRINGS found earlier live in buffers that move between redraws; and the five-panel array
/// at <c>TITLE_DRAW work+0x180 + n*0x30</c> does not move with the cursor.
/// </summary>
internal unsafe class SaveLoadMenu
{
    /// <summary>Present only while the screen is up — verified by comparing the live task list
    /// with the menu open and then closed. ⚠ LOAD and SAVE are two tasks with ONE work layout:
    /// `load` (title Load, camp System → Load Data) and `save` (Start / ≡ in the field, FUN_140D93870,
    /// measured 2026-09-26: state 8 + flag bit 0, cursor +0xE30 / +0xE34, slot records at +0x30 all
    /// identical). Only the header node differs: root + 0x2C8 on `load`, root + 0xAD8 on `save`
    /// ("Record your actions up to this point?", found by scan_text → node = root + 0x408 → the
    /// pointer that holds it). The first build watched `load` only, so Save was silent.</summary>
    private static readonly (string Task, int HeaderNode)[] Screens = { ("load", 0x2C8), ("save", 0xAD8) };

    /// <summary>How many times the LOAD list has opened: a save loaded since may be another play (PalaceMap forgets the areas
    /// Joker walked in).</summary>
    internal static volatile int LoadOpenings;

    private const int InfoArrayOffset = 0x30;
    private const int InfoStride = 0xE0;
    private const int SlotCount = 16;
    private const int WindowCursorOffset = 0xE30;   // followed directly by the scroll at +0xE34

    private const int StateOffset = 0x14;           // int; 8 = the input state
    private const int InputState = 8;
    private const int ReadyFlagsOffset = 0x18;      // bit 0 = headers loaded, cursor restored

    // The header line. It is real text (message SAVELOAD_TXT_TITLE_LOAD / _SAVE in the game's
    // saveload message file) but it does NOT pass through SetText, unlike the "Loading this
    // file. Is this okay?" prompt, which the dialogue reader already speaks. The game copies
    // it into a text node of the screen's layout object: node+0x00 = 0x10, +0x0C/+0x10 = x/y
    // (475, 83), string at +0x9C. Found 2026-09-17 by scan_text + find_ptrs_to; checked with
    // `database\frida\ui_text.py load 0xFC8 0x2C8`.
    private const int LayoutRootOffset = 0xFC8;
    private const int NodeTextOffset = 0x9C;
    private const int NodeType = 0x10;

    // Slot-info record fields (NUL-terminated strings unless noted).
    private const int OffState = 0x00;      // int: 1 = has data, 0 = empty, -1 = unreadable
    private const int OffLevel = 0x10;      // byte
    private const int OffHours = 0x12, OffMinutes = 0x16;
    private const int OffMonth = 0x1A, OffDay = 0x1E, OffWeekday = 0x22;
    private const int OffTimeOfDay = 0x2A;  // 0x18 long
    private const int OffDifficulty = 0x42; // 0x14 long
    private const int OffLocation = 0x56;   // 0x30 long
    private const int OffGivenName = 0xA6;  // 0x20 long, fullwidth UTF-8

    private static readonly string[] Months =
    {
        "January", "February", "March", "April", "May", "June", "July",
        "August", "September", "October", "November", "December"
    };

    /// <summary>The record's weekday abbreviation by its place, Sunday first (ScreenWords.Date's order).</summary>
    private static readonly string[] WeekdayOrder = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };   // lang: id (the record's own)

    private static readonly Dictionary<string, string> Weekdays = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mon"] = "Monday", ["Tue"] = "Tuesday", ["Wed"] = "Wednesday", ["Thu"] = "Thursday",
        ["Fri"] = "Friday", ["Sat"] = "Saturday", ["Sun"] = "Sunday",
    };

    // ⚠ No backdrop: the `load` task is ALSO the camp's System → Load Data, where the place Joker stands shows behind, not
    // the title's crossing (the session review, 2026-10-19).
    private static string LoadLook()
        => Describe.DescWords.Fill("Big ransom-note letters spell LOAD at the top left; the save slots fan out across the screen as tilted cards, the " +
           "chosen one red with its date in huge numbers, the empty ones grey and marked NONE. " +
           "Bottom left: Back, {back}; Confirm, {confirm}.",
           ("back", KeyBindings.Keys(KeyBindings.Cancel) ?? ModWords.Get("kh.back", "Back")), ("confirm", KeyBindings.Keys(KeyBindings.Confirm) ?? ModWords.Get("kh.confirm", "Confirm")));

    private readonly Thread _thread;
    // I J K L (Haru, 2026-11-05: "the save/load menus we want to make IJKL work in them"): the slot under the cursor in rows —
    // when, where, who, how long; offered while the list takes input, withdrawn when the screen closes
    private readonly ShopPanel.Offer _rows = new();
    private nint _node;
    private int _candidate = -1;    // slot seen on the previous poll, not yet spoken
    private int _spokenSlot = -1;
    private int _spokenState = int.MinValue;

    internal SaveLoadMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.SaveLoadMenu" };
        _thread.Start();
    }

    private void Reset()
    {
        _candidate = -1;
        _spokenSlot = -1;
        _spokenState = int.MinValue;
    }

    private void Poll()
    {
        // Allocated ONCE, outside the loop: stackalloc inside a loop never frees until the
        // method returns, and this method never returns.
        byte* info = stackalloc byte[InfoStride];
        int* pair = stackalloc int[2];

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                // Fresh every poll — a cached node stays "valid" because freed memory keeps
                // its name string, which has silently stranded a reader here before.
                nint node = 0;
                int headerNode = 0;
                foreach (var (task, headerOffset) in Screens)
                    if ((node = TaskRegistry.FindNode(task)) != 0) { headerNode = headerOffset; break; }
                if (node == 0) { _node = 0; Reset(); _rows.Withdraw(); continue; }

                if (node != _node)
                {
                    _node = node;
                    Reset();            // a reopened screen should announce where it starts
                    if (headerNode == Screens[0].HeaderNode) LoadOpenings++;
                }

                nint work = TaskRegistry.WorkOf(node);
                if (work == 0) continue;

                // The game's own "taking input" condition — see the header comment. Until
                // then the slots read empty and the cursor is not where it will open.
                if (!TryReadRaw(work + StateOffset, pair, 8)) continue;   // state, then flags
                if (pair[0] != InputState || (pair[1] & 1) == 0) { _candidate = -1; continue; }

                // Window position and scroll offset are adjacent ints: one read for both.
                if (!TryReadRaw(work + WindowCursorOffset, pair, 8)) continue;
                int slot = pair[0] + pair[1];
                if (pair[0] < 0 || pair[1] < 0 || slot >= SlotCount) continue;

                // The game writes the two fields separately (wrapping 16→1 changes both), so a
                // poll can land between the writes. Only accept a slot seen on two consecutive
                // polls — a consistency check on the read, not a delay on the speech.
                if (slot != _candidate) { _candidate = slot; continue; }

                if (!TryReadRaw(work + InfoArrayOffset + slot * InfoStride, info, InfoStride)) continue;
                int state = *(int*)(info + OffState);
                var groups = Groups(info, state);
                int shown = slot;
                _rows.Show($"saveload|{slot}|{state}", () => Rows(shown, groups));

                // Re-announce when the slot's STATE changes under a parked cursor: headers load
                // on a background job, so a slot can read "empty" for a moment after opening.
                if (slot == _spokenSlot && state == _spokenState) continue;

                // First announcement after the screen opens: lead with the header line, in
                // the same utterance so the slot does not interrupt it.
                string? header = _spokenSlot < 0 ? ReadHeader(work, headerNode) : null;

                _spokenSlot = slot;
                _spokenState = state;
                string line = $"{ScreenWords.Get("mod.slot", "Slot")} {slot + 1}, {string.Join(", ", groups.SelectMany(g => g))}";
                if (header != null) line = $"{header} {line}";
                // and the LOAD screen's look, once it opens, after the slot (Haru, 2026-10-19: "the load menu doesn't have
                // description"; authored from a screenshot of the title's Load). The save screen has none until it is seen.
                if (header != null && headerNode == Screens[0].HeaderNode) line = Looks.After(line, "load.screen", LoadLook());
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[SaveLoad] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The header line through the game's own pointers; null (and one debug line
    /// naming the failed hop) when anything does not look right — silence beats garbage.</summary>
    private static string? ReadHeader(nint work, int headerNodeOffset)
    {
        nint root = 0, node = 0;
        if (!TryReadRaw(work + LayoutRootOffset, &root, 8) || root < 0x10000)
        { LogDebug($"[SaveLoad] header: no layout root at work+0x{LayoutRootOffset:X} ({root:X})"); return null; }
        if (!TryReadRaw(root + headerNodeOffset, &node, 8) || node < 0x10000)
        { LogDebug($"[SaveLoad] header: no text node at root+0x{headerNodeOffset:X} ({node:X})"); return null; }

        // ⚠ The game REBUILDS this node every frame: for a fraction of a millisecond the text
        // is empty and bit 0 of the flags is set (measured: flags flip 0x11/0x10 and the text
        // blanks once per frame; 0x20 is also set during the opening fade). So one empty read
        // means "caught mid-rebuild", not "no header" — re-read immediately, a few times.
        const int Max = 0x80;
        byte* buf = stackalloc byte[Max];
        int flags = 0, len = 0;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            if (!TryReadRaw(node, &flags, 4) || (flags & NodeType) == 0) continue;
            if (!TryReadRaw(node + NodeTextOffset, buf, Max)) continue;

            len = 0;
            while (len < Max && buf[len] >= 0x20) len++;
            if (len > 0 && len < Max && buf[len] == 0)
                // the game's own text code (ASCII + 2-byte glyphs): a Japanese header read as UTF-8 was garbage (review, 2026-12-11)
                return GameText.Decode(new ReadOnlySpan<byte>(buf, len)).Trim();
        }
        LogDebug($"[SaveLoad] header: unreadable after retries (flags 0x{flags:X}, length {len})");
        return null;
    }

    /// <summary>The slot's details as its card draws them, in four groups — when (date, time of day), where, who (level, name), how
    /// long (play time, difficulty) — the empty ones left out; one group "empty" or "unreadable data". The spoken line is them all.</summary>
    private static List<List<string>> Groups(byte* info, int state)
    {
        // the mod's words in the game's language (authored, ScreenWords "mod.*"; the date as GameCalendar's - review's live check,
        // 2026-12-11); the record's own text (time of day, place, difficulty) is the save's, as its card draws it
        if (state == 0) return new() { new() { ScreenWords.Get("mod.empty", "empty") } };
        if (state != 1) return new() { new() { ScreenWords.Get("mod.unreadable", "unreadable data") } };

        var when = new List<string>(2);
        string month = Str(info, OffMonth, 4), day = Str(info, OffDay, 4), weekday = Str(info, OffWeekday, 8);
        int w = Array.IndexOf(WeekdayOrder, weekday.Length >= 3 ? weekday[..3] : weekday);
        if (int.TryParse(month, out int m) && m is >= 1 and <= 12 && int.TryParse(day, out int d) && w >= 0)
            when.Add(ScreenWords.Date(w, d, m, Weekdays[WeekdayOrder[w]], Months[m - 1]));
        else
        {
            string date = FormatDate(month, day);
            if (Weekdays.TryGetValue(weekday, out var full)) weekday = full;
            if (date.Length > 0 && weekday.Length > 0) when.Add($"{weekday}, {date}");
            else if (date.Length > 0) when.Add(date);
        }
        Add(when, Str(info, OffTimeOfDay, 0x18));

        var where = new List<string>(1);
        Add(where, Str(info, OffLocation, 0x30));

        var who = new List<string>(2) { $"{ScreenWords.Get("mod.level", "level")} {info[OffLevel]}" };
        Add(who, FullwidthToAscii(Str(info, OffGivenName, 0x20)));

        var play = new List<string>(2);
        string hours = Str(info, OffHours, 4), minutes = Str(info, OffMinutes, 4);
        if (hours.Length > 0 || minutes.Length > 0)
        {
            int h = int.TryParse(hours, out int hh) ? hh : 0, mins = int.TryParse(minutes, out int mm) ? mm : 0;
            play.Add(ModWords.Fill("save.playtime", "play time {s1} {s2}",
                ("s1", ModWords.Plural("time.hour", h, "{n} hour", "{n} hours").Replace("{n}", ModWords.Number(h))),   // lang: id (a slot)
                ("s2", ModWords.Plural("time.minute", mins, "{n} minute", "{n} minutes").Replace("{n}", ModWords.Number(mins)))));   // lang: id (a slot)
        }
        Add(play, Str(info, OffDifficulty, 0x14));

        return new List<List<string>> { when, where, who, play }.Where(g => g.Count > 0).ToList();
    }

    /// <summary>The I J K L rows: "Slot 5 of 16" with when, then where, who and how long, a row each.</summary>
    private static List<Battle.PanelCursor.Row> Rows(int slot, List<List<string>> groups)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        for (int i = 0; i < groups.Count; i++)
        {
            var items = i == 0 ? new[] { $"{ScreenWords.Get("mod.slot", "Slot")} {ModWords.Of(slot + 1, SlotCount)}" }.Concat(groups[0]).ToList() : groups[i];
            rows.Add(new(string.Join(", ", items) + ".", items));
        }
        return rows;
    }

    private static void Add(List<string> parts, string s)
    {
        if (s.Length > 0) parts.Add(s);
    }

    /// <summary>Bounded NUL-terminated UTF-8 read out of the already-copied record.</summary>
    private static string Str(byte* info, int offset, int max)
    {
        int len = 0;
        while (len < max && offset + len < InfoStride && info[offset + len] != 0) len++;
        return len == 0 ? "" : Encoding.UTF8.GetString(info + offset, len).Trim();
    }

    private static string FormatDate(string month, string day)
    {
        if (month.Length == 0 || day.Length == 0) return "";
        return int.TryParse(month, out int m) && m is >= 1 and <= 12
            ? $"{Months[m - 1]} {day}"
            : $"{month}/{day}";
    }

    /// <summary>The protagonist's name is stored as fullwidth letters (Ｈａｒｕ), which a
    /// screen reader spells out or skips.</summary>
    private static string FullwidthToAscii(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
            sb.Append(c is >= '！' and <= '～' ? (char)(c - 0xFEE0) : c);
        return sb.ToString();
    }
}
