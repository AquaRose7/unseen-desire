using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The Velvet Room's MENUS — Igor's (Create New Personas / Register-Summon Personas …), Executions,
/// the Guillotine methods, the Compendium submenu — and the EXPLANATIONS topic lists
/// (RE_FINDINGS §51a). Checked in the Velvet Room on 2026-09-27 (Haru's slot 3, 4/18).
///
/// Task <c>fclCmbMenu</c> (update FUN_140EB2390, made by FUN_140EB3290(parent, TYPE) — one generic menu,
/// a new task per submenu):
///   work + 0x18 short state 3 = input · + 0x20 the row list {int count; node* first} (node + 0x10 next,
///   node + 0x18 item: + 4 int original row, + 8 the 0x8C table row: int show flag, int flag, char name[])
///   · + 0x28 short cursor · + 0x2A short scroll
/// The rows come from the loaded tables *(0x1428FFD30 + i*8), i = *(u32*)(0x141899998 + TYPE*4), rows
/// kept when their show flag is 0 or set (FUN_140EB3170): 0 Igor, 1 Executions, 2 Guillotine,
/// 5 Compendium, 7 Lockdown, 4 / 6 / 8 explanation topics. The drawn labels are ARTWORK; the ones seen
/// are authored below, others fall back to the table's own English name.
///
/// Task <c>fclCmbTalk</c> (the Explanations list; FUN_140ECEAF0 builds it): work + 0x18 short state
/// 3 = input · + 0x20 int TYPE · + 0x30 the list (same node layout, node + 0x18 = the 0x8C row copy,
/// name at + 8 — drawn as text) · + 0x68 → the selection object, + 0x20 int cursor. The explanation
/// itself is dialogue (DialogueReader).
/// </summary>
internal unsafe class VelvetMenus
{
    private const short StateInput = 3;

    private const string Look =
        "You stand at the bars of your cell in striped prison clothes, Igor at his desk far beyond them; the choices burst on " +
        "the left as big spiky stickers, the chosen one red, the others black.";
    // LOCKDOWN (the twins' Strength rank 3; its menu is TYPE 7, the same fclCmbMenu task — told apart by its first row's
    // table name "Detain"): its own screen, from a screenshot (2026-10-21).
    private const string LockdownLook = "A blue-lit incense burner hangs on chains inside a cell; the choices are stuck to the cracked wall beside it as big stickers, the chosen one red.";

    private readonly Thread _thread;

    internal VelvetMenus()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.VelvetMenus" };
        _thread.Start();
    }

    private void Poll()
    {
        nint menuWork = 0, talkWork = 0;
        int menuRow = -1, talkRow = -1;
        bool menuInput = false, talkInput = false;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint root = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbRoot"));
                if (root == 0) { menuWork = talkWork = 0; menuInput = false; _tableList = 0; continue; }

                // Igor's menus. Each is a new task; one can land on the address the last one freed (going
                // back to Igor's first menu was silent once), so a break in the input state opens it anew.
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbMenu"));
                short state = 0;
                if (work != 0 && TryReadRaw(work + 0x18, &state, 2) && state == StateInput
                    && MenuRow(work, out int row, out int count, out string label, out string? table))
                {
                    bool opening = work != menuWork || !menuInput;
                    if (opening || row != menuRow)
                    {
                        string line = $"{label}, {ModWords.Of(row + 1, count)}.";
                        if (opening)
                        {
                            string intro = VelvetData.Bubble(root) is { } bubble ? bubble + " " : "";
                            bool lockdown = table == "CELL";   // lang: id - the Lockdown menu, told by its rows in every language
                            line = KeyHelp.WithKeys(Looks.After(intro + line, lockdown ? "velvet_lockdown" : "velvet", lockdown ? LockdownLook : Look), lockdown ? "velvet.lockdown" : "velvet.menu");
                        }
                        menuWork = work;
                        menuRow = row;
                        Speech.SayAsync(line);
                    }
                    menuInput = true;
                }
                else { menuInput = false; _tableList = 0; }   // a menu that stops taking input is told anew (review, 2026-12-11)

                // The Explanations topics.
                nint talk = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbTalk"));
                if (talk == 0) { talkWork = 0; talkInput = false; continue; }
                if (!TryReadRaw(talk + 0x18, &state, 2) || state != StateInput) { talkInput = false; continue; }
                if (!TalkRow(talk, out int trow, out int tcount, out string topic)) continue;
                bool topened = talk != talkWork;
                if (!topened && talkInput && trow == talkRow) continue;
                string tline = $"{topic}, {ModWords.Of(trow + 1, tcount)}.";
                if (topened && VelvetData.Bubble(root) is { } tb) tline = ModWords.Fill("velvet.explanations", "Explanations. {s1} {s2}", ("s1", tb), ("s2", tline));
                talkWork = talk;
                talkRow = trow;
                talkInput = true;
                Speech.SayAsync(tline);
            }
            catch (Exception ex)
            {
                LogError($"[Velvet] menu poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static bool MenuRow(nint work, out int row, out int count, out string label, out string? table)
    {
        row = count = 0;
        label = "";
        table = null;
        nint list = 0;
        int n = 0;
        short cursor = 0, scroll = 0;
        if (!TryReadRaw(work + 0x20, &list, 8) || list < 0x10000 || !TryReadRaw(list, &n, 4) || n is <= 0 or > 32) return false;
        count = n;
        if (!TryReadRaw(work + 0x28, &cursor, 2) || !TryReadRaw(work + 0x2A, &scroll, 2)) return false;
        row = cursor + scroll;
        if ((uint)row >= (uint)count) return false;
        nint item = Node(list, row);
        int original = 0;
        if (item == 0 || !TryReadRaw(item + 4, &original, 4)) return false;
        string? name = ItemText.Decode(item + 0x10, 0x80);
        if (name is null) return false;
        table = MenuTable(list, n, original, name);
        // another language: the row's two-part label off its own picture, the menu told by its rows (ScreenWords "velvet.*", RE §153)
        label = GameLanguage.IsEnglish || table == null ? Label(name, original) : ScreenWords.Get($"velvet.{table}.{original}", name);
        return true;
    }

    // The five menu tables of INIT\FCLTABLE.BIN (fclHelpTable_COMBINE_ROOT / _SUB / _G, _COMPEND, _CELL; rows of 0x8C, the name at + 8):
    // a list is the table whose name at each row's ORIGINAL index is that row's name (the Asian games give two tables' first rows one
    // name, ギロチン合体: a name alone cannot tell the menu). The game keeps no number for the menu (FUN_140EB3170 copies only the rows),
    // but every menu always shows two rows or more (show flag 0: ROOT 0 2, SUB 0 3, G 0 2, COMPEND and CELL all) and every list the
    // game can build matches exactly its own table in all nine languages (checked offline, RE §153). Worked out once per list.
    private static readonly string[] MenuTables = { "ROOT", "SUB", "G", "COMPEND", "CELL" };
    private static readonly string[] EnglishRows =
    {
        "Execute Persona|Lockdown|View Compendium", "Guillotine|Gallows|Electric Chair|Explanations",
        "Guillotine Fusion|Group Guillotine|Fusion Search|Public Execution", "View Compendium|Register Personas|Explanations",
        "Detain|Use Item|Discharge|Explanations",
    };
    private static nint _tableList;
    private static int _tableCount;
    private static string? _table;
    private static List<(int Original, string Name)> _tableRows = new();

    /// <summary>The menu table of a list. The answer is kept per list, but a new menu can be built at the freed address with the same
    /// count (review, 2026-12-11: Igor's 3 rows then the Compendium's 3): it stands only while the row under the cursor is one of the
    /// rows it was worked out from - a string compare a poll, no reads.</summary>
    private static string? MenuTable(nint list, int count, int atOriginal, string atName)
    {
        if (list == _tableList && count == _tableCount && _tableRows.Contains((atOriginal, atName))) return _table;
        var rows = new List<(int Original, string Name)>(count);
        for (int i = 0; i < count; i++)
        {
            nint item = Node(list, i);
            int original = 0;
            if (item == 0 || !TryReadRaw(item + 4, &original, 4) || ItemText.Decode(item + 0x10, 0x80) is not { } name) return null;
            rows.Add((original, name));
        }
        string? found = null;
        for (int t = 0; t < MenuTables.Length && found == null; t++)
        {
            string[] names = ScreenWords.Get($"velvet.rows.{MenuTables[t]}", EnglishRows[t]).Split('|');
            if (rows.All(r => (uint)r.Original < (uint)names.Length && names[r.Original] == r.Name)) found = MenuTables[t];
        }
        (_tableList, _tableCount, _table, _tableRows) = (list, count, found, rows);
        return found;
    }

    private static bool TalkRow(nint talk, out int row, out int count, out string topic)
    {
        row = count = 0;
        topic = "";
        nint list = 0, selection = 0;
        int n = 0, r = 0;
        if (!TryReadRaw(talk + 0x30, &list, 8) || list < 0x10000 || !TryReadRaw(list, &n, 4) || n is <= 0 or > 32) return false;
        if (!TryReadRaw(talk + 0x68, &selection, 8) || selection < 0x10000 || !TryReadRaw(selection + 0x20, &r, 4)) return false;
        count = n;
        row = r;
        if ((uint)row >= (uint)count) return false;
        nint data = Node(list, row);
        if (data == 0 || ItemText.Decode(data + 8, 0x80) is not { } name) return false;
        topic = name;
        return true;
    }

    /// <summary>The data of node <paramref name="index"/> of a {count, first} list (node + 0x10 next, + 0x18 data).</summary>
    private static nint Node(nint list, int index)
    {
        nint node = 0, data = 0;
        if (!TryReadRaw(list + 8, &node, 8)) return 0;
        for (int i = 0; i < index && node >= 0x10000; i++)
            if (!TryReadRaw(node + 0x10, &node, 8)) return 0;
        return node >= 0x10000 && TryReadRaw(node + 0x18, &data, 8) && data >= 0x10000 ? data : 0;
    }

    /// <summary>The drawn label (artwork, read off the screen) for a table row; its own name otherwise.</summary>
    private static string Label(string name, int original) => name switch
    {
        "Execute Persona" => "Create New Personas, Executions",
        "View Compendium" when original == 2 => "Register or Summon Personas, Inmate Registry",
        "View Compendium" => "View or Summon Personas, Check Registry",
        "Register Personas" => "Register Personas, New Entry",
        "Guillotine" => "Persona Fusion, Guillotine",
        "Guillotine Fusion" => "Normal Fusion, Dyad Guillotine",
        "Fusion Search" => "Fuse by Result, Guillotine Search",
        "Group Guillotine" => "Advanced Fusion, Group Guillotine",            // screenshot 2026-10-21
        "Public Execution" => "Network Fusion, Public Execution",
        "Gallows" => "Strengthen Persona, Gallows",                          // Executions (screenshot 2026-10-21)
        "Electric Chair" => "Itemize Persona, Electric Chair",
        "Detain" => "Train Persona, Detain",                                 // Lockdown (screenshot 2026-10-21)
        "Use Item" => "Use Item, Present",
        "Discharge" => "Reclaim Persona, Discharge",
        _ => name,
    };
}
