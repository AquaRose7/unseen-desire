using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The MONEY PANEL — the yen the scripts show beside a question that costs money (CALL_GLOBAL_MONEY_PANEL, 33 scripts: the jazz
/// club's 3,000 yen, Leblanc's bathhouse, the clinic's and the shops' questions). 2026-10-22, RE_FINDINGS §95;
/// `C:\p5r_re\scripts\time_money.out`. Task <c>CMP_DRAW_MONEY_PANEL</c> (update FUN_140C4C500, created by FUN_140C4C330):
///   work + 0x02 short state  (0 / 1 load, 2 sliding in, 3 / 4 shown; the builtin waits for it, the question's choice after)
///   work + 0x18 int the money · + 0x1C int a change shown with it · + 0x20 int the total drawn (clamped to 9,999,999)
///   work + 0x170 int KIND   0 yen (the scripts' panel); 1 / 2 other counts (count 90 / item 0x153, never seen) — left silent
/// Said once per opening, QUEUED: the question's first option is queued too, so neither cuts the other.
/// </summary>
internal sealed unsafe class MoneyPanel
{
    private const string TaskName = "CMP_DRAW_MONEY_PANEL";
    private const int Function = 0xC4C500, StateShown = 3, KindYen = 0;

    internal MoneyPanel()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.MoneyPanel" }.Start();
    }

    private void Poll()
    {
        nint spokenWork = 0;
        short state = 0;
        int total = 0, kind = 0;
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, Function));
                if (work == 0) { spokenWork = 0; continue; }
                if (!TryReadRaw(work + 0x02, &state, 2)) continue;
                if (state < StateShown) { spokenWork = 0; continue; }   // a panel reopened at the same address
                if (work == spokenWork) continue;
                if (!TryReadRaw(work + 0x170, &kind, 4) || !TryReadRaw(work + 0x20, &total, 4)) continue;
                spokenWork = work;
                if (kind != KindYen || total < 0) continue;
                Speech.SayEventAsync(ModWords.Fill("money.you_have", "You have {s1} {s2}.", ("s1", total), ("s2", ScreenWords.Yen)));
            }
            catch (Exception ex)
            {
                LogError($"[Money] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
