using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle ITEM LIST (R / pad X), worded as the camp's item list: opening "Items. Soul Drop ×2, 1 of 19. Restores 10 SP to
/// one ally."; moving "Snuff Soul ×1, 2 of 19. …". Open in command step 6 (BattleState.CommandPhase) — the gun's aim has the
/// item list's menu mode (2) too, so the step decides. Rows = MouseWork slot 0x40 (rows / cursor); their items =
/// BattleState.ItemListIds (u16 ids in list order at *(CommandPanel + 0x20) + 0x4D0 — Trial battle 2026-09-27). When the ids
/// and the rows disagree the list stays silent and one log line says so. The item's target step is BattleCommand's; coming
/// back from it reads the row again.
/// </summary>
internal unsafe class BattleItems
{
    private readonly Thread _thread;

    internal BattleItems()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleItems" };
        _thread.Start();
    }

    private void Poll()
    {
        string spoken = "";
        string mismatchLogged = "";
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                nint gui = BattleState.Gui(package);
                var (phase, from) = BattleState.CommandPhase(gui);
                // An item's target step (or its way there) keeps the list: coming back reads the row again, without "Items.".
                if (package != 0 && from == BattleState.PhaseItemList
                    && phase is BattleState.PhaseTarget or BattleState.PhaseListToTarget) { if (spoken != "") spoken = "back"; continue; }
                if (package == 0 || phase != BattleState.PhaseItemList) { spoken = ""; BattleText.ListItem = null; continue; }
                nint node = TaskRegistry.FindNode("battle");
                if (VelvetData.MouseList(node, 0x40) is not { } list || BattleState.Actor(gui) is not { } member) continue;
                var ids = BattleState.ItemListIds(gui, list.Count);
                if (ids is null || list.Cursor >= ids.Count)
                {
                    string m = $"{list.Count}|{ids?.Count}";
                    if (m != mismatchLogged)
                    {
                        mismatchLogged = m;
                        Log($"[BattleItems] rows do not match: the list has {list.Count} rows, the item array {ids?.Count.ToString() ?? "none"} — silent");
                    }
                    continue;
                }
                int item = ids[list.Cursor];
                int owned = Math.Max(0, ItemData.Owned(item));
                // what the list's I J K L rows read, and what an attack item's target step is marked by (BattleText.ListItem)
                BattleText.ListItem = new(item, owned, list.Cursor, list.Count);
                string key = $"{member.Participate}|{list.Cursor}|{item}";
                if (key == spoken) continue;
                string line = $"{ItemText.ItemName(item) ?? $"Item {item:X4}"} ×{owned}, {ModWords.Of(list.Cursor + 1, list.Count)}.";   // lang: id (an unknown id's fallback)
                if (ItemText.ItemDescription(item) is { Length: > 0 } help) line += " " + BattleText.Spoken(help);
                if (spoken == "") line = $"{ScreenWords.Get("battle.cmd.item", "Items")}. " + line;   // the command's 3D word
                spoken = key;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[BattleItems] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
