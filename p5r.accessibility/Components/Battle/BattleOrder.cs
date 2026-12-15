using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The ORDER menu (T / LT) and its TACTICS (Palace battle, 2026-09-27; RE_FINDINGS §55i). Both are lists in the `battle` node's
/// MouseWork (rows / cursor); their labels are sprites, authored from screenshots:
///   · command step 5 (BattleState.CommandPhase), slot 0x40: Analysis (View Enemy Info), Party (Switch Members) when Hifumi's
///     ability allows a swap, Tactics (Give Instructions) on Joker's turn, Escape (Flee from Battle) — a Challenge Battle draws
///     no Tactics. "Order. Analysis, view enemy info, 1 of 3."
///   · step 18, slot 0x40: the member list — "All members" then each teammate with its tactic, in the battle's ally list
///     reversed without Joker (Ann, Ryuji, Morgana — one sample). "Tactics. All members, Direct Commands, 1 of 4."
///   · step 18, a member chosen: its five options in slot 0x40, the cursor opening on its current one — "Panther's tactics.
///     Direct Commands, 5 of 5." Each member's tactic = datUnit + 0x292, the option's own index (Ann: 4 → 1 with Full
///     Assault). "All members" chosen: the same options, said "All members' tactics." (Haru, 2026-10-27: "the menu to choose
///     the command for everyone … isn't reading").
///   Both sit in slot 0x40, each a list ELEMENT of its own, and they take turns: the first list of step 18 is the members',
///   confirming a row brings the options, choosing or backing out the members again — as a NEW element when a tactic changed
///   (it said nothing after Morgana's new tactic, Haru 2026-10-27). So a new element is told by its rows where they differ
///   (the options have five, the member list one more than the teammates), and by the turn where a full party's member list
///   has five too. Not by a second slot (one battle put the options in 0xB0 too, the next the members in 0x1B0), nor by
///   + 0x34 (100 on the options in one battle, 101 in the next): those guesses said "All members' tactics" on Morgana and
///   went silent after a choice. A new list is read once it has stood 80 ms: the options open on row 1 and the game moves
///   the cursor to the member's current tactic a frame later ("Act Freely, 1 of 5." then "Direct Commands, 5 of 5.").
/// Any other row count is logged once and left silent (a label list shorter than the screen is silent, not truncated).
/// </summary>
internal unsafe class BattleOrder
{
    private const int StepOrder = BattleState.PhaseOrder, StepTactics = BattleState.PhaseTactics;
    private static string Help(string command, string english) => ScreenWords.Get($"order.help.{command}", english);
    private static string Name(string command, string english) => ScreenWords.Get($"order.name.{command}", english);

    /// <summary>"All members", the first row of the tactics list, in the game's language (BATTLE\GUI\DAMAGE_DATA.SPD 166).</summary>
    private static string AllMembers => ScreenWords.Get("order.allmembers", "All members");

    private const int TacticCount = 5;   // a unit's tactic, 0 Act Freely ... 4 Direct Commands (the words: ScreenWords.Tactic)
    private readonly Thread _thread;

    internal BattleOrder()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleOrder" };
        _thread.Start();
    }

    private void Poll()
    {
        string spoken = "", logged = "", screen = "";
        int lastStep = -1;
        long stepSince = 0;
        int memberRow = 0;
        nint element = 0;             // the list element in slot 0x40 now, while Tactics is up (0 = none yet)
        bool options = false;         // ... and whether it is the options (else the member list)
        long elementSince = 0;        // when it appeared
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                int step = BattleState.CommandPhase(BattleState.Gui(package)).Phase;
                if (step != lastStep) { lastStep = step; stepSince = Environment.TickCount64; element = 0; }
                // The rows are rebuilt just after the Order step begins: the first poll can still see the LAST Order menu's list
                // (Yusuke's three rows read on Joker's four, 2026-10-24) — wait a few frames.
                if (step == StepOrder && Environment.TickCount64 - stepSince < 150) continue;
                nint node = TaskRegistry.FindNode("battle");
                if (package == 0 || step is not (StepOrder or StepTactics) || VelvetData.MouseList(node, 0x40) is not { } list)
                { spoken = screen = ""; continue; }

                string now, line, header = "";
                if (step == StepOrder)
                {
                    // The game's own rule (the step's setup FUN_140A7D760, RE_FINDINGS §102): Analysis; PARTY when Hifumi's
                    // ability allows a swap (Koma Sabaki on Joker's turn, Togo System on anyone's); TACTICS only when the one
                    // choosing is Joker (his datUnit: type 1, id 1); Escape. Two rows = neither, four = both; with three, Joker's
                    // extra row is Tactics and a teammate's is Party (Haru: Tactics "works in Joker, not the other members").
                    int extra = list.Count - 2;
                    if (extra is < 0 or > 2) { LogOnce(ref logged, $"order {list.Count}"); continue; }
                    bool joker = BattleState.Actor(BattleState.Gui(package)) is { IsEnemy: false, Id: 1 };
                    // the commands and the help under each in the game's language, off its own art (the names: the 3D words of
                    // BATTLE\GUI\BTL_COMMAND.GMD; the helps: BTL_BTN.SPD 75 78 77 76; RE §153)
                    var rows = new List<string> { $"{Name("analysis", "Analysis")}, {Help("analysis", "view enemy info")}" };
                    if (extra == 2 || extra == 1 && !joker) rows.Add($"{Name("party", "Party")}, {Help("party", "switch members")}");
                    if (extra == 2 || extra == 1 && joker) rows.Add($"{Name("tactics", "Tactics")}, {Help("tactics", "give instructions")}");
                    rows.Add($"{Name("escape", "Escape")}, {Help("escape", "flee from battle")}");
                    if (list.Cursor < 0 || list.Cursor >= rows.Count) { LogOnce(ref logged, $"order cursor {list.Cursor}"); continue; }
                    now = "order";
                    line = $"{rows[list.Cursor]}, {ModWords.Of(list.Cursor + 1, list.Count)}.";
                    if (screen != now) header = $"{ScreenWords.Get("battle.cmd.order", "Order")}. ";
                }
                else if (VelvetData.MouseListElement(node, 0x40) is not { } current) continue;
                else if (!TacticsLists.Follow(current, list.Count, Members(package).Count, Environment.TickCount64, stepSince,
                                              ref element, ref options, ref elementSince, out string? problem))
                {
                    if (problem != null) LogOnce(ref logged, problem);
                    continue;
                }
                else if (options)
                {
                    // a member's options, or the whole party's: whose by the member row that was confirmed
                    now = $"options{memberRow}";
                    line = $"{(list.Cursor < TacticCount ? ScreenWords.Tactic(list.Cursor) : "")}, {ModWords.Of(list.Cursor + 1, list.Count)}.";
                    if (screen != now)
                    {
                        var members = Members(package);
                        // the mod's words (authored, RE §153)
                        header = (memberRow == 0 ? ScreenWords.Get("mod.tactics.all", "All members' tactics")
                            : memberRow <= members.Count ? ScreenWords.Get("mod.tactics.of", "{0}'s tactics").Replace("{0}", BattleState.Name(members[memberRow - 1]))
                            : ScreenWords.Get("mod.tactics.their", "Their tactics")) + ". ";
                    }
                }
                else
                {
                    var members = Members(package);
                    now = "members";
                    memberRow = list.Cursor;
                    if (list.Cursor == 0)
                    {
                        var all = members.Select(TacticOf).Distinct().ToList();
                        line = all.Count == 1 && all[0] is { } common ? $"{AllMembers}, {common}" : AllMembers;
                    }
                    else
                    {
                        var m = members[list.Cursor - 1];
                        line = $"{BattleState.Name(m)}{(TacticOf(m) is { } t ? ", " + t : "")}";
                    }
                    line += $", {ModWords.Of(list.Cursor + 1, list.Count)}.";
                    if (screen is "" or "order") header = $"{Name("tactics", "Tactics")}. ";   // not again when an option list closes
                }
                // the key leaves the header out: "Morgana's tactics. Act Freely, 1 of 5." came again as "Act Freely, 1 of 5." on
                // the next poll, once the header was no longer due (live, 2026-10-27)
                string key = $"{now}|{list.Cursor}|{line}";
                if (key == spoken) continue;
                spoken = key;
                screen = now;
                Speech.SayAsync(header + line);
            }
            catch (Exception ex)
            {
                LogError($"[BattleOrder] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static void LogOnce(ref string logged, string what)
    {
        if (what == logged) return;
        logged = what;
        Log($"[BattleOrder] rows not as measured ({what}) — silent");
    }

    /// <summary>The teammates as Tactics lists them: the battle's ally list reversed, without Joker.</summary>
    private static List<BattleState.Unit> Members(nint package) =>
        BattleState.Units(package, enemies: false).Where(u => u.Id != 1).Reverse().ToList();

    private static string? TacticOf(BattleState.Unit member)
    {
        byte tactic = 0;
        return TryReadRaw(member.Dat + 0x292, &tactic, 1) && tactic < TacticCount ? ScreenWords.Tactic(tactic) : null;
    }
}
