using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// TOOL CRAFTING at the work desk in Leblanc's attic — the "TOOLS" window (Palace / Battle tabs,
/// "Left N", MATERIALS with Have / Need, then "Craft N"). Task <c>tool window(FLD)</c> (created by
/// FUN_1412EA230 for FLD_TOOL_CREATE; update FUN_1412D8510, draw FUN_1412DC970), confirmed at the
/// desk 2026-09-27 on slot 5 (RE_FINDINGS §50a). The fields, as FLD_TOOL_SET_ITEM_NAME /
/// FLD_TOOL_GET_CREATE_NUM (FUN_141165D90 / FUN_141165D20) read them:
///
///   work + 0x00  int    state   4 = open (the list, Info and the count all run in it)
///   work + 0x04  int    INPUT   1 = the window takes input · 9 = its script runs (Morgana's "So, you
///                       want to make…?" and the choice); back to 1 after "Cancel" → re-read the step
///   work + 0x50  ptr    the loaded field/panel/toolWin/toolWin.bin: RECIPES of 0x14 bytes —
///                       u16 tool, u16 tab, u32 unlock flag, 3 × (u16 material, u16 count)
///   work + 0xB0  byte   INFO open (X) · + 0xB1 byte COUNT step open (A)
///   work + 0xB4  int    the COUNT to craft · + 0xC0 int its maximum
///   work + 0xD0  short  the TAB (0 Palace, 1 Battle) · + 0xD4 short cursor · + 0xD8 short scroll
///   work + 0xE0 + tab*0xFC + row*8: u16 tool, u16 CRAFTABLE (0 = greyed), u32 recipe index
///   work + 0x1D0 + tab*0xFC  u16  rows on that tab
///
/// "Left N" is the flowscript COUNT[97] (toolWin.bf subtracts every craft from it). Names are
/// NAME.TBL (<see cref="ItemText"/>), Have = <see cref="ItemData.Owned"/>, the Info text is the
/// item's own description. Captions ("TOOLS", "MATERIALS", "Craftable") are artwork.
/// Morgana's lines and the "Make it / Cancel" choice are dialogue — DialogueReader / SelectionCursor.
/// </summary>
internal unsafe class CraftMenu
{
    private const string TaskName = "tool window(FLD)";
    private const int WindowFunction = 0x12D8510;
    private const int StateOpen = 4, InputReady = 1;
    private static readonly nint CraftsLeft = unchecked((nint)0x1428559C4L);   // COUNT[97]
    private static readonly string[] Tabs = { "Palace", "Battle" };

    private const string Look = "TOOLS in huge hand-cut letters at the top left with the Palace and Battle tabs beside it, "
                              + "the tools on a white card, a giant wrench showing how many you can still make, "
                              + "and the MATERIALS card below with Have and Need columns.";

    private readonly Thread _thread;
    // I J K L, as the shops' (Haru, 2026-10-28: "make also the IJKL/r3 cursor work here as well, in the crafting thingy"): the
    // tool, its materials, what is missing, its description, the crafts LEFT last — withdrawn while Morgana's question runs
    // (the dialogue's rows then) and on every way the window ends
    private readonly ShopPanel.Offer _panel = new();

    internal CraftMenu()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CraftMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x100];
        nint spokenWork = 0;
        int spokenTab = -1, spokenRow = -1, spokenCount = -1;
        bool spokenInfo = false, spokenStep = false, hadInput = false;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) { _panel.Withdraw(); continue; }

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, WindowFunction));
                if (work == 0 || !TryReadRaw(work, w, 0x100)) { _panel.Withdraw(); spokenWork = 0; hadInput = false; continue; }
                // the window not open (closing, opening): the next input is a new opening, even on this work — a task may land on
                // a freed address (full review, 2026-10-26); its script running (+ 0x04 = 9, Morgana's question) is a resume
                if (*(int*)w != StateOpen) { _panel.Withdraw(); spokenWork = 0; hadInput = false; continue; }
                if (*(int*)(w + 0x04) != InputReady) { _panel.Withdraw(); hadInput = false; continue; }

                int tab = *(short*)(w + 0xD0);
                int row = *(short*)(w + 0xD8) + *(short*)(w + 0xD4);
                bool info = w[0xB0] != 0, step = w[0xB1] != 0;
                int count = *(int*)(w + 0xB4), max = *(int*)(w + 0xC0);
                ushort rows = 0;
                if ((uint)tab >= (uint)Tabs.Length || !TryReadRaw(work + 0x1D0 + (nint)tab * 0xFC, &rows, 2)) continue;
                if (rows is 0 or > 30 || (uint)row >= rows) continue;

                bool opening = work != spokenWork, resumed = !hadInput;
                bool tabMoved = tab != spokenTab, rowMoved = row != spokenRow;
                if (!opening && !resumed && !tabMoved && !rowMoved && info == spokenInfo && step == spokenStep
                    && (!step || count == spokenCount)) continue;

                uint entry0 = 0, entry1 = 0;
                nint entry = work + 0xE0 + (nint)tab * 0xFC + (nint)row * 8;
                if (!TryReadRaw(entry, &entry0, 4) || !TryReadRaw(entry + 4, &entry1, 4)) continue;
                int tool = (int)(entry0 & 0xFFFF);
                bool craftable = (entry0 >> 16) != 0;
                var recipe = Recipe(*(nint*)(w + 0x50), (int)entry1, tool);
                int crafts = Left(), owned = ItemData.Owned(tool), at = row, count0 = rows;   // copies for the rows' builder
                _panel.Show($"{tab}|{row}|{tool}|{owned}|{crafts}", () => PanelRows(tool, craftable, recipe, at, count0, crafts));

                string line;
                if (step)
                {
                    // The count step: "Craft 2 of 2. Left 0. Uses Silk Yarn 2, Plant Balm 2."
                    int left = Left();
                    line = ModWords.Fill("craft.count", "Craft {s1}.", ("s1", ModWords.Of(count, max)));
                    if (left >= 0) line += ModWords.Fill("craft.left_after", " Left {s1}.", ("s1", Math.Max(0, left - count)));
                    if (recipe.Count > 0)
                        line += ModWords.Fill("craft.uses", " Uses {s1}.", ("s1", string.Join(", ", recipe.Select(m => $"{Name(m.Item)} {m.Need * count}"))));
                }
                else if (info && !(opening || resumed || tabMoved || rowMoved))
                {
                    line = ItemText.ItemDescription(tool) ?? Name(tool);   // X pressed on the same row
                }
                else
                {
                    line = RowLine(tool, craftable, recipe, row, rows, info);
                    if (opening || tabMoved) line = ModWords.Fill("craft.tab_tools", "{s1}, {s2} tools.", ("s1", ScreenWords.Get($"craft.tab.{tab}", Tabs[tab])), ("s2", rows)) + " " + line;   // the tab off its art (§153)
                    if (opening)
                    {
                        string intro = ModWords.Get("craft.tools", "Tools.");
                                            if (Left() is var left and >= 0) intro += ModWords.Fill("craft.left_after", " Left {s1}.", ("s1", left));
                        line = KeyHelp.WithKeys(Looks.After(intro + " " + line, "craft", Look), "craft", rows: true);
                    }
                }

                spokenWork = work; spokenTab = tab; spokenRow = row; hadInput = true;
                spokenInfo = info; spokenStep = step; spokenCount = count;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Craft] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"Goho-M, have 0. Needs Silk Yarn 1, have 7; Plant Balm 1, have 7. 1 of 4."</summary>
    private static string RowLine(int tool, bool craftable, List<(int Item, int Need)> recipe, int row, int rows, bool info)
    {
        string line = Name(tool);
        int have = ItemData.Owned(tool);
        if (have >= 0) line += ", " + ModWords.Fill("shop.have_lower", "have {s1}", ("s1", have));
        if (!craftable)
        {
            var lacking = recipe.Where(m => ItemData.Owned(m.Item) is var h && h >= 0 && h < m.Need).Select(m => Name(m.Item)).ToList();
            line += lacking.Count > 0 ? ModWords.Fill("craft.cant_lacking", ", can't craft, not enough {s1}", ("s1", string.Join(ModWords.Get("craft.or", " or "), lacking))) : ModWords.Get("craft.cant", ", can't craft");
        }
        line += ".";
        if (recipe.Count > 0)
            line += ModWords.Fill("craft.needs_line", " Needs {s1}.", ("s1", string.Join("; ", recipe.Select(m => ItemData.Owned(m.Item) is var h && h >= 0
                        ? ModWords.Fill("craft.need_have", "{s1} {s2}, have {s3}", ("s1", Name(m.Item)), ("s2", m.Need), ("s3", h)) : $"{Name(m.Item)} {m.Need}"))));
        line += $" {ModWords.Of(row + 1, rows)}.";
        if (info && ItemText.ItemDescription(tool) is { } about) line += " " + about;
        return line;
    }

    /// <summary>The tool's I J K L rows: its name, how many you have, can't craft, its place · the materials, each "needs N, have
    /// M" (J / L one by one) · what is missing · its description · the crafts left.</summary>
    private static List<Battle.PanelCursor.Row> PanelRows(int tool, bool craftable, List<(int Item, int Need)> recipe, int row, int rows, int left)
    {
        int have = ItemData.Owned(tool);
        var head = ShopPanel.Items(Name(tool), have >= 0 ? ModWords.Fill("item.have", "have {s1}", ("s1", have)) : null, craftable ? null : ModWords.Get("craft.cant_row", "can't craft"), $"{ModWords.Of(row + 1, rows)}");
        Battle.PanelCursor.Row? needs = null;
        if (recipe.Count > 0)
        {
            var each = recipe.Select(m => ItemData.Owned(m.Item) is var h && h >= 0
                                          ? ModWords.Fill("craft.needs_have", "{s1}, needs {s2}, have {s3}", ("s1", Name(m.Item)), ("s2", m.Need), ("s3", h)) : ModWords.Fill("craft.needs", "{s1}, needs {s2}", ("s1", Name(m.Item)), ("s2", m.Need))).ToList();
            needs = new(ModWords.Fill("craft.needs_row", "Needs: {s1}.", ("s1", string.Join("; ", each))), each);
        }
        var lacking = recipe.Where(m => ItemData.Owned(m.Item) is var h && h >= 0 && h < m.Need).Select(m => Name(m.Item)).ToList();
        return ShopPanel.Rows(head, needs, !craftable && lacking.Count > 0 ? ShopPanel.Text(ModWords.Fill("craft.not_enough", "Not enough {s1}", ("s1", string.Join(ModWords.Get("craft.or", " or "), lacking)))) : null,
            ShopPanel.Text(ItemText.ItemDescription(tool)), left >= 0 ? ShopPanel.Items(ModWords.Fill("craft.left", "Left {s1}", ("s1", left))) : null);
    }

    /// <summary>The recipe's materials from the game's loaded toolWin.bin — only when its tool matches the row.</summary>
    private static List<(int Item, int Need)> Recipe(nint table, int index, int tool)
    {
        var list = new List<(int, int)>();
        if (table < 0x10000 || (uint)index >= 64) return list;
        ushort* r = stackalloc ushort[10];
        if (!TryReadRaw(table + (nint)index * 0x14, r, 0x14) || r[0] != tool) return list;
        for (int k = 0; k < 3; k++)
            if (r[4 + k * 2] != 0 && r[5 + k * 2] != 0) list.Add((r[4 + k * 2], r[5 + k * 2]));
        return list;
    }

    private static int Left()
    {
        int left = -1;
        return TryReadRaw(CraftsLeft, &left, 4) && left is >= 0 and < 100 ? left : -1;
    }

    private static string Name(int item) => ItemText.ItemName(item) ?? ModWords.Fill("jose.item_n", "Item {s1}", ("s1", item.ToString("X4")));
}
