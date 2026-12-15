using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The "…What should I do?" list in its ITEM mode — the fishing pond's bait list ("Small Boilie ×7", Have: 7, the item's own
/// description box; 2026-10-21, RE_FINDINGS §89). Task <c>GENERIC_SELECT_DRAW</c> (update FUN_1415F77B0) built by
/// FUN_1415FFDB0 or inline from a 0x40-byte parameter block it keeps at work + 0x948; the fishing scene builds it in
/// FUN_14147E670 (`C:\p5r_re\scripts\fishing_bait.out`, `gsel_draw.out`). Its work:
///   + 0x00 ushort flags (bit 1 = the owner is closing it) · + 0x02 short state (4 = taking input) · + 0x04 short KIND (3 = item
///   rows; the job book and the script lists are kind 0 and have their own readers) · + 0x20 short the first row drawn ·
///   + 0x24 short the cursor among the rows drawn (their sum = the row, FUN_1415FFEF0) · + 0x94C int the row count ·
///   + 0x950 pointer to the rows: u16 item ids.
/// The name, the description and "have" are the item's own (<see cref="ItemText"/>, <see cref="ItemData"/>). The header is
/// artwork. Also built kind 3 by FUN_140CBF340 (owner FUN_140CBEC60, not seen live yet).
/// </summary>
internal sealed unsafe class ItemSelect
{
    private const string TaskName = "GENERIC_SELECT_DRAW";
    private const int StateInput = 4, KindItems = 3, KindDecorations = 1, MaxRows = 0x400;
    private const string DecorationsOwner = "SEL_GENELIC_ITEM";   // ⚠ the game's own spelling

    internal ItemSelect()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ItemSelect" }.Start();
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
                if (work == 0 || !TryReadRaw(work, w, 0x30)) { spokenWork = 0; spokenRow = -1; Withdraw(); continue; }
                // kind 3: the bait list (items with "have"); kind 1 under SEL_GENELIC_ITEM (FUN_1415F5D60, sel_generic_item*.out): the
                // room's DECORATIONS ("Let's decorate."; Haru, 2026-11-09: silent) — the same rows of item ids (Idol Poster 0x31C8, read
                // live), drawn with no count
                short kind = *(short*)(w + 0x04);
                bool decorations = kind == KindDecorations && TaskRegistry.FindNode(DecorationsOwner) != 0;
                if (kind != KindItems && !decorations) { Withdraw(); continue; }
                // a break in the input state is a new opening: the row is said again when input comes back
                if (*(short*)(w + 0x02) != StateInput || (*(ushort*)w & 2) != 0) { spokenRow = -1; Withdraw(); continue; }
                int count = 0, row = *(short*)(w + 0x20) + *(short*)(w + 0x24);
                nint rows = 0;
                ushort item = 0;
                if (!TryReadRaw(work + 0x94C, &count, 4) || !TryReadRaw(work + 0x950, &rows, 8) || rows < 0x10000) continue;
                if (count is < 1 or > MaxRows || (uint)row >= (uint)count) continue;
                if (work == spokenWork && row == spokenRow) continue;
                if (!TryReadRaw(rows + row * 2, &item, 2) || ItemText.ItemName(item) is not { } name) continue;

                int have = decorations ? -1 : ItemData.Owned(item);
                string? help = ItemText.ItemDescription(item);
                string spoken = $"{name}" + (have >= 0 ? ", " + ModWords.Fill("item.have", "have {s1}", ("s1", have)) : "") + $", {ModWords.Of(row + 1, count)}." + (help != null ? " " + help : "");
                Speech.SayAsync(work != spokenWork ? $"{ScreenWords.Get("select.do", "What should I do?")} {spoken}" : spoken);
                // I J K L (Haru, 2026-11-09: "make the IJKL work in the menu here and in the fishing"): the item, its description
                var panel = new List<Battle.PanelCursor.Row> { VelvetData.Row(name, have >= 0 ? ModWords.Fill("item.have", "have {s1}", ("s1", have)) : null, $"{ModWords.Of(row + 1, count)}") };
                if (help != null) panel.Add(VelvetData.Row(help));
                MenuPanel.Set(PanelOwner, $"itemselect{kind}|{row}", panel);   // another row starts at its first line
                _offered = true;
                spokenWork = work;
                spokenRow = row;
            }
            catch (Exception ex)
            {
                Withdraw();
                LogError($"[ItemSel] poll failed: {ex.GetType().Name}: {ex.Message}");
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
}
