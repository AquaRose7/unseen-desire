using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The GENERIC SELECT — "…What should I do?" with a list and a description box: the library's
/// book list (and, through the same flowscript builtins SEL_GENERIC / SEL_GENERIC_EX, any other
/// list a script builds). Task <c>SEL_GENELIC_PROC</c> (the developers' spelling; update
/// FUN_1415F66F0), fields from its decompilation and the builtins, confirmed at Shujin's library
/// 2026-09-26 (RE_FINDINGS §47d):
///
///   work + 0x04 short state   4 = taking input (FUN_1415F6980)
///   work + 0x18 int   cursor  among the DRAWN rows (nine) · + 0x1C int the first row drawn: the option = their sum
///   work + 0x20 int   message-window slot · + 0x24 int the selection message in it
///   statics 0x14293D040 u64 HIDDEN options (SEL_GENERIC_MASK) · 0x14293D048 u64 DISABLED ones
///
/// The selection message's entries are control codes, not words: F2 44 prints a message
/// VARIABLE (the book titles, stored by SET_MSG_VAR — <see cref="DialogueReader.ReadText"/>),
/// F2 01 1F 01 turns the entry grey (the library lists each book twice, normal and greyed, and
/// hides one of each pair), and F3 9A a b names the entry's help message b ("HELP_BOOK_01"…).
/// The "…What should I do?" header is artwork.
/// </summary>
internal unsafe class GenericSelect
{
    private const string TaskName = "SEL_GENELIC_PROC";
    private const int SelectFunction = 0x15F66F0;
    private const int StateInput = 4;
    private static readonly nint HiddenMask = unchecked((nint)0x14293D040L);
    private static readonly nint DisabledMask = unchecked((nint)0x14293D048L);
    private const int ContextRegistryOffset = 0x2952E78;

    private readonly Thread _thread;

    internal GenericSelect()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.GenericSelect" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x40];
        int spokenCursor = -1;
        nint spokenWork = 0;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, SelectFunction));
                if (work == 0 || !TryReadRaw(work, w, 0x40)) { spokenCursor = -1; spokenWork = 0; Withdraw(); continue; }
                // 4 → 5 / 6 → 7 → gone (generic_select.out): input never comes back to the same task, so out of it = the next
                // input is a NEW opening, even on a freed address reused (full review, 2026-10-26)
                if (*(short*)(w + 0x04) != StateInput) { spokenCursor = -1; spokenWork = 0; Withdraw(); continue; }

                // the row = the cursor among the DRAWN rows (+ 0x18) + the first row drawn (+ 0x1C): nine are drawn, and a longer list slides under a cursor
                // that stays on the bottom row - read alone, the row never changed and a long list fell silent past its ninth (ShrineFox's mod menu, Haru
                // 2026-11-26); the game's own confirm takes their sum (FUN_1415F66F0: + 0x1C + + 0x18, generic_select2.out)
                int cursor = *(int*)(w + 0x18) + *(int*)(w + 0x1C), slot = *(int*)(w + 0x20), message = *(int*)(w + 0x24);
                bool opening = work != spokenWork;
                if (!opening && cursor == spokenCursor) continue;

                var options = Options(slot, message);
                if (options is null || (uint)cursor >= (uint)options.Count) continue;
                spokenWork = work;
                spokenCursor = cursor;

                var (text, help, grey) = options[cursor];
                string line = $"{text}{(grey ? ", " + ModWords.Get("sel.unavailable", "unavailable") : "")}, {ModWords.Of(cursor + 1, options.Count)}.";
                if (help is not null) line += " " + help;
                if (opening) line = ScreenWords.Get("select.do", "What should I do?") + " " + line;   // its art (SHAREDUI 97, §153)
                Speech.SayAsync(line);
                // I J K L (Haru, 2026-11-09, the library's books: "put the IJKL cursor here as well"): the option, its description
                var rows = new List<Battle.PanelCursor.Row> { VelvetData.Row(text, grey ? ModWords.Get("sel.unavailable", "unavailable") : null, $"{ModWords.Of(cursor + 1, options.Count)}") };
                if (help is not null) rows.Add(VelvetData.Row(help));
                MenuPanel.Set(PanelOwner, $"genericselect|{cursor}", rows);
                _offered = true;
            }
            catch (Exception ex)
            {
                Withdraw();
                LogError($"[GenSel] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static readonly object PanelOwner = new();
    private static bool _offered;

    private static void Withdraw()
    {
        if (!_offered) return;
        MenuPanel.Clear(PanelOwner);
        _offered = false;
    }

    /// <summary>The visible options in order: text, help, greyed. Null on any doubt.</summary>
    private static List<(string Text, string? Help, bool Grey)>? Options(int slot, int message)
    {
        if ((uint)slot >= 0x40 || message < 0) return null;
        nint ctx = 0, bmd = 0;
        ulong hidden = 0, disabled = 0;
        uint count = 0;
        if (!TryReadRaw(BaseAddress + ContextRegistryOffset + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return null;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return null;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || (uint)message >= count) return null;
        if (!TryReadRaw(HiddenMask, &hidden, 8) || !TryReadRaw(DisabledMask, &disabled, 8)) return null;

        nint record = Record(bmd, message, out uint kind);
        ushort entries = 0;
        if (record == 0 || kind != 1 || !TryReadRaw(record + 0x1A, &entries, 2) || entries == 0 || entries > 64) return null;

        var list = new List<(string, string?, bool)>();
        for (int e = 0; e < entries; e++)
        {
            if ((hidden >> e & 1) != 0) continue;
            nint slotPtr = record + 0x20 + (nint)e * 4;               // offsets are self-relative once loaded
            uint rel = 0;
            if (!TryReadRaw(slotPtr, &rel, 4) || rel == 0 || rel > 0x100000) return null;
            nint page = slotPtr + (nint)rel;

            string text = DialogueReader.ReadText(page, ctx);
            Scan(page, out int help, out bool grey);
            string? helpText = help >= 0 && help < count && Record(bmd, help, out uint hk) is var hr and not 0 && hk == 0
                ? MessagePanel.ReadRecord(hr) : null;
            list.Add((text, helpText, grey || (disabled >> e & 1) != 0));
        }
        return list;
    }

    /// <summary>One entry of a selection message, by its index and ignoring the hide / disable masks — the jazz club's friend list
    /// draws entry [member id] of its script's SEL_SELECT_FRIEND (<see cref="FriendSelect"/>). Null on any doubt.</summary>
    internal static string? EntryText(int slot, int message, int entry)
    {
        if ((uint)slot >= 0x40 || message < 0 || entry < 0) return null;
        nint ctx = 0, bmd = 0;
        uint count = 0;
        ushort entries = 0;
        if (!TryReadRaw(BaseAddress + ContextRegistryOffset + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return null;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return null;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || (uint)message >= count) return null;
        nint record = Record(bmd, message, out uint kind);
        if (record == 0 || kind != 1 || !TryReadRaw(record + 0x1A, &entries, 2) || entry >= entries || entries > 64) return null;
        nint slotPtr = record + 0x20 + (nint)entry * 4;               // offsets are self-relative once loaded
        uint offset = 0;
        if (!TryReadRaw(slotPtr, &offset, 4) || offset == 0 || offset > 0x100000) return null;
        string text = DialogueReader.ReadText(slotPtr + (nint)offset, ctx).Trim();
        return text.Length > 0 ? text : null;
    }

    private static nint Record(nint bmd, int index, out uint kind)
    {
        nint entry = bmd + (nint)(index + 4) * 8;
        uint k = 0, offset = 0;
        kind = 0;
        if (!TryReadRaw(entry, &k, 4) || !TryReadRaw(entry + 4, &offset, 4) || offset == 0 || offset > 0x400000) return 0;
        kind = k;
        return entry + (nint)offset + 4;
    }

    /// <summary>The entry's help message (F3 9A a b → b) and grey colour (F2 01 1F 01), from its codes.</summary>
    private static void Scan(nint page, out int help, out bool grey)
    {
        help = -1; grey = false;
        byte* b = stackalloc byte[0x80];
        if (!TryReadRaw(page, b, 0x80)) return;
        for (int i = 0; i < 0x80 && b[i] != 0;)
        {
            if (b[i] >= 0xF0 && i + 1 < 0x80)
            {
                int len = Math.Max(2, 2 * (b[i] & 0x0F));
                if (b[i + 1] == 0x9A && len >= 6 && i + 5 < 0x80) help = (b[i + 4] - 1) | ((b[i + 5] - 1) << 8);
                if (b[i + 1] == 0x01 && len >= 4 && i + 2 < 0x80 && b[i + 2] == 0x1F) grey = true;
                i += len;
            }
            else i += b[i] >= 0x80 ? 2 : 1;
        }
    }
}
