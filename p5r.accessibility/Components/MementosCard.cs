using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE FLOOR-CHANGE CARD in Mementos (Haru, 2026-10-23: "when you go down and up a panel apear if we can make that talks as
/// well"): taking an escalator shows "MEMENTOS — PATH OF AIYATSBUS — REST AREA 4" with the bus driving down to "AREA 5", for
/// about four seconds, before the next floor loads. It is the overview's own task, fld_panel_mementos_map (update
/// FUN_141267710), opened by FUN_141285110 with a 16-byte request copied to its work (RE_FINDINGS §101e,
/// `C:\p5r_re\scripts\mmt_map4.out`):
///   short + 0 / + 2  FROM: dungeon, level · short + 4 / + 6  TO: dungeon, level (2,4 → 2,5 measured, Rest Area 4 to Area 5)
///   int + 8          flags — bit 2 = the overview's list (FUN_141269B50 takes input only then), bit 8 another card mode;
///                    both clear on the floor change
/// The names: the dungeon table's place names (FLDPLACENAME, "Aiyatsbus: Area 5"). The card's REST / END tags are not said: the
/// level row's fixed-floor bit (+ 0x0E bit 4) covers both, and which is which is not pinned.
/// </summary>
internal sealed unsafe class MementosCard
{
    private const string Task = "fld_panel_mementos_map";
    private const int TaskFunction = 0x1267710;
    private const int OverviewList = 1 << 2, OtherCard = 1 << 8;
    private const string Look =
        "MEMENTOS in ransom-note letters tops a view of Mementos hanging on chains under a black-and-white city over a red " +
        "sea; a card names the path and the area you leave, and a little bus drives along a red line to the next area's card.";

    internal MementosCard()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.MementosCard" }.Start();
    }

    private void Poll()
    {
        string? spoken = null, seen = null;
        short* r = stackalloc short[6];   // once, outside the loop (a stackalloc per poll grows the stack until the game dies)
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task, TaskFunction));
                if (work == 0) { spoken = seen = null; continue; }
                if (!TryReadRaw(work, r, 12)) continue;
                int flags = *(int*)(r + 4);
                if ((flags & (OverviewList | OtherCard)) != 0) continue;
                string key = $"{work:X} {r[0]} {r[1]} {r[2]} {r[3]}";
                // the request lands in two steps (FROM read 0,0 then 1,0 in one second: the card was said twice, 2026-10-25):
                // speak once two polls agree, and a card's line once
                bool settled = key == seen;
                seen = key;
                if (!settled || Line(r[0], r[1], r[2], r[3]) is not { } line || $"{work:X} {line}" == spoken) continue;   // lang: mod text
                spoken = $"{work:X} {line}";
                Speech.SayAsync(Looks.After(line, "mementos.floor_card", Look));
                LogDebug($"[MementosCard] {r[0]},{r[1]} -> {r[2]},{r[3]} flags {flags:X}");
            }
            catch (Exception ex)
            {
                LogError($"[MementosCard] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"Path of Aiyatsbus: down from Area 4 to Area 5." — or the two whole names when the path changes.</summary>
    private static string? Line(int fromDng, int fromLevel, int toDng, int toLevel)
    {
        string? to = Name(toDng, toLevel);
        if (to is null) return null;
        string way = toDng > fromDng || (toDng == fromDng && toLevel > fromLevel) ? ModWords.Get("memcard.down", "down") : ModWords.Get("memcard.up", "up");
        string? from = Name(fromDng, fromLevel);
        if (from is null) return ModWords.Fill("memcard.to", "Mementos: {s1} to {s2}.", ("s1", way), ("s2", to));
        int a = from.IndexOf(": "), b = to.IndexOf(": ");
        if (a > 0 && b > 0 && from[..a] == to[..b]) return ModWords.Fill("memcard.path", "Path of {s1}: {s2} from {s3} to {s4}.", ("s1", from[..a]), ("s2", way), ("s3", from[(a + 2)..]), ("s4", to[(b + 2)..]));
        return ModWords.Fill("memcard.from_to", "Mementos: {s1} from {s2} to {s3}.", ("s1", way), ("s2", from), ("s3", to));
    }

    private static string? Name(int dng, int level) => DungeonTable.LevelName(dng, level);   // "Aiyatsbus: Rest Area 4", as the card
}
