using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The HOLD UP (RE_FINDINGS §55): every enemy is down and the party surrounds them — task <c>enemytalk</c> (update
/// FUN_140B40170; work + 0x00 its state, 6 while it runs), work + 0x20 → the talk context: + 0x88 its state FUNCTION
/// (FUN_140B50E40 = the three buttons, waiting while + 0xA0 — the choice — is 0), + 0x20 the negotiator's Participate.
/// The buttons have no cursor, each is a key: Menu (Tab / pad Y) All-Out Attack, Confirm (Space / A) Talk, Cancel
/// (C / B) Break Formation. Talk's answer list and the whole negotiation are read by
/// SelectionCursor / DialogueReader (the Shadow's name comes from the script's name override, DialogueReader).
///   "Hold Up! Berith, Irritable." — no keys yet (Haru, 2026-09-27: the shortcuts come later).
/// </summary>
internal unsafe class BattleHoldUp
{
    private const long ButtonsState = 0x140B50E40;
    private readonly Thread _thread;

    internal BattleHoldUp()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleHoldUp" };
        _thread.Start();
    }

    private void Poll()
    {
        bool open = false, intro = false;
        nint lastHeld = 0, lastCtx = 0;
        while (true)
        {
            // Fast while a Hold Up is up: the task can be gone a frame after the choice (the Succubus All-Out was missed at 60 ms).
            Thread.Sleep(open ? 15 : _allOutAt != 0 ? 30 : 60);
            try
            {
                if (!BattleState.InBattle)
                {
                    open = false; _allOutAt = 0; _talkState = -1; _rewardCtx = 0; _allOutCtx = 0;
                    Volatile.Write(ref AllOutChosenAt, 0);
                    continue;
                }
                WatchFinish();
                var (fn, choice, ctx) = State();
                // A TALK that ends in the All-Out: the prologue's (Haru, 2026-11-27: the Mysterious Girl's All-Out was silent). Its choice
                // reads 5 (Talk), a scripted talk (task BTL_0337_TALK) runs, and the context goes to the talk's END state FUN_140B50060
                // with its OUTCOME + 0x90 = 5 - the byte choice 1 writes (enemytalk3.out); the end state copies it into the result
                // + 0x94 (talk_end_140b50060.out), and the talk's own outcomes reach it too (talk_states.out: case 5, unless flag
                // 0x3000000a makes it 9). allout_watch of the prologue: fn 0x140B4BD40 -> 0x140B50060 -> 0x140B50050, choice 5, then the
                // brawl and her finish. Once per context (the choice path may have said it already).
                if (ctx != 0 && ctx != _allOutCtx && choice is AllOutChoice or TalkChoice && fn is AllOutState or AllOutNextState)
                {
                    byte outcome = 0;
                    if (TryReadRaw(ctx + 0x90, &outcome, 1) && outcome == AllOutOutcome)
                    {
                        Log($"[BattleHoldUp] the talk ended in the All-Out (choice {choice}, outcome {outcome})");
                        AllOut(ctx);
                    }
                }
                WatchReward(ctx);
                if (open && fn == 0)
                {
                    // The task can end in the very frame of the choice (Haru's two All-Outs, 2026-09-27: never seen at 15 ms).
                    // The freed talk context still holds it: + 0x88 = FUN_140B50060 (then FUN_140B50050, one frame later —
                    // allout_watch.py, 2026-10-18) and + 0xA0 = 1 are what the All-Out writes.
                    long lateFn = 0;
                    int late = 0;
                    bool read = TryReadRaw(lastCtx + 0x88, &lateFn, 8) && TryReadRaw(lastCtx + 0xA0, &late, 4);
                    if (read && lateFn is AllOutState or AllOutNextState && late == AllOutChoice)
                        AllOut(lastCtx);
                    // The buttons ended with NO choice in the context (+ 0xA0 = 0, still FUN_140B50E40): the ALL-OUT, chosen
                    // where the buttons' function never records it — with RUSH on (Tab is both keys: Haru pressed it over and
                    // over, 2026-10-18: "I didn't hear anything in the all-out-attack"), and pressed the INSTANT the buttons come
                    // up (Haru's pad, 2026-10-27, Skull's Bicorns: the Hold Up and its end in one second, no Rush; reproduced
                    // with pad Y every 80 ms from the last hit). Talk and Break Formation are always seen; every unseen end in the
                    // logs since 10-17 (26 in 16 logs) was followed by an All-Out. Said at once (the brawl starts then). ONLY that
                    // signature: a Break Formation or Talk recorded in the frame the task ended (+ 0xA0 = 3 / 5), or a context
                    // that no longer reads, is not an All-Out — nothing is said (review, 2026-10-28).
                    else if (read && late == 0 && lateFn == ButtonsState)
                    {
                        Log($"[BattleHoldUp] ended from the buttons, choice not seen (context says {late}, state 0x{lateFn:X}): the All-Out");
                        AllOut(lastCtx);
                    }
                    else Log($"[BattleHoldUp] ended from the buttons (read {read}, context says {late}, state 0x{lateFn:X}) — not an All-Out: nothing said");
                }
                bool buttons = fn == ButtonsState && choice == 0;
                if (buttons && !open) { intro = true; lastHeld = 0; _allOutCtx = 0; }
                if (buttons)
                {
                    lastCtx = ctx;
                    // Whom the Hold Up talks to: the held Shadow's pointer comes ~1 s after the buttons (Haru chose the All-Out
                    // before it twice, and heard no Hold Up line at all) — the only Shadow standing is known at once; with
                    // several, "Hold Up!" goes out AT ONCE and the name follows as its own line (Haru, 2026-10-18: "yes so
                    // fast battle won't bug" — the ≤ 1 s wait for the name is gone).
                    var standing = BattleState.Foes(BattleState.Package);
                    nint held = HeldShadow();
                    if (held == 0 && standing.Count == 1) held = standing[0].Participate;
                    if (intro)
                    {
                        intro = false;
                        lastHeld = held;
                        // Queued behind a result line in its grace time (the knock-down that caused it), like the turn line. No
                        // keys (Haru: the shortcuts come later).
                        // the banner's word (the 3D letters inside BES_UI_HOLDUP.EPL: BRAQUAGE ! in French; RE §153)
                        Speech.SayAsync($"{ScreenWords.Get("battle.holdup", "Hold Up!")} {Describe(held, withPosition: false)}".TrimEnd(), interrupt: !Speech.FeedProtected);
                    }
                    else if (!intro && held != 0 && held != lastHeld)
                    {
                        bool first = lastHeld == 0;                         // the late name after a bare "Hold Up!"
                        lastHeld = held;                                    // the Target keys choose whom to talk to
                        Speech.SayAsync(Describe(held, withPosition: true).TrimEnd(), interrupt: !first);
                    }
                }
                else if (open && choice > 0)
                {
                    // The choice (FUN_140B50E40 → + 0xA0): 5 = Talk (measured), 1 = All-Out Attack (confirmed live).
                    Log($"[BattleHoldUp] choice {choice}");
                    // The All-Out's own damage is not worded: a fatal one draws no numbers (its finish card only), a
                    // surviving enemy's are drawn and read by the feed (Haru: "match the real game").
                    if (choice == AllOutChoice) AllOut(ctx);
                }
                // The buttons went away (any choice): the member's command screen that comes back after Break Formation is said
                // again (BattleCommand) — it came back silent (2026-10-20, Mona's 1 More).
                if (open && !buttons) Interlocked.Increment(ref BattleText.HoldUpsEnded);
                open = buttons;
            }
            catch (Exception ex)
            {
                LogError($"[BattleHoldUp] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private const int AllOutChoice = 1;                         // confirmed live: "[BattleHoldUp] choice 1" with the All-Out
    private const int FinisherSlot = 0x8E0, SpecialEncounter = 0x340, SpecialFinisher = 10;
    private const int TalkChoice = 5;                           // measured: Talk (the prologue's scripted talk too)
    private const byte AllOutOutcome = 5;                       // the talk context's outcome + 0x90 for the All-Out, however it was reached
    private nint _allOutCtx;                                    // the talk context whose All-Out was said (0 none): said once
    private const long AllOutState = 0x140B50060;               // FUN_140B50E40 sets it with choice 1 (+ 0x90 = 5)
    private const long AllOutNextState = 0x140B50050;           // … and it moves on to this one a frame later

    // The All-Out's FINISH (RE_FINDINGS §73, allout_watch.py + burst frames, 2026-10-18): when the All-Out ENDS the battle, every
    // enemy's btl::Unit + 0xA0 turns 1 at the white flash that opens the leader's pose (2 while cowering in the Hold Up, 0 in
    // the brawl, back to 0 as the card shows); an All-Out that leaves a battle going (a reinforcement wave) never sets it.
    // ⚠ It is not the finish alone: Panther's All-Out left the Guard Captain standing at 10 percent and its + 0xA0 turned 1 all the
    // same — "Panther's finish." was said and the fight went on (Haru, 2026-10-28: "it didn't kill so the fight continues but the
    // description for the ending described"). Its damage had been drawn and its HP lowered; a fatal All-Out lowers no HP at all
    // (waiting for every enemy dead silenced every finish, Haru's Palace run the same afternoon): AllOutFinish decides.
    private const int UnitScene = 0xA0, SceneFinish = 1;
    private long _allOutAt;                                     // when the All-Out was chosen; 0 = no finish watched for
    private List<(nint Unit, nint Participate, int Hp)> _foes = new();  // the enemies standing then: btl::Unit, Participate, HP
    private const long FinishWindowMs = 12000;                  // from the choice
    private int _leaderId;
    private string? _leaderName;

    /// <summary>When the last All-Out was chosen (TickCount64), 0 none in this battle.</summary>
    internal static long AllOutChosenAt;

    /// <summary>The All-Out plays — its brawl, its finish, until the results or the next turn line: the pad's RT is free there and
    /// its speech chords work (Haru, 2026-11-04: "in the all-out-attack and its finishing animation … to be able to use the rt").</summary>
    internal static bool AllOutPlaying => Volatile.Read(ref AllOutChosenAt) is > 0 and var t && Volatile.Read(ref BattleText.TurnSaidAt) < t;

    /// <summary>The All-Out was chosen: say it (with the brawl's look) and watch for its finish — the pose is the leader's, the
    /// member whose turn made the Hold Up.</summary>
    private void AllOut(nint ctx)
    {
        if (ctx != 0 && ctx == _allOutCtx) return;
        _allOutCtx = ctx;
        // It is an action: a command screen that comes back after it (a reinforcement wave) is a new turn, not a 1 More.
        Interlocked.Increment(ref BattleText.Actions);
        Volatile.Write(ref BattleText.OneMoreUser, 0);
        string allOut = ScreenWords.Get("battle.allout", "All-Out Attack");   // the Hold Up menu's own picture (DAMAGE_DATA.SPD 172)
        Speech.SayFeedAsync(Looks.Take("battle.allout") ? $"{allOut}. {AllOutLooks.Brawl}" : $"{allOut}.", maxGraceMs: 9000);
        _foes = BattleState.Foes(BattleState.Package).Select(u => (u.UnitPtr, u.Participate, u.Hp)).ToList();
        // THE FINISHER, as the game picks it (FUN_1406E3CE0, the finish's loader: allout_finish_1406e3ce0.out). It copies the unit handle at
        // Package + 0x8C8 (its object, the Participate, at + 0x18 = Package + 0x8E0, as the party list's node + 0x10 / + 0x28) and plays that
        // member's finish, bksk_<name>, while it is alive; in encounter 0x340 (Package + 0x278, RE §55) it walks the party (+ 0x110) for member 10
        // instead. The prologue's casino (encounter 0x337): her Vorpal Blade runs inside Joker's turn, the game played HER finish, and "Joker's
        // finish" was said over it by the turn member (Haru, 2026-11-27). The turn member stays the fallback (it matched every finish before).
        var turn = BattleState.UnitOf((nint)Volatile.Read(ref BattleText.TurnMember));
        var leader = turn;
        nint package = BattleState.Package, finisher = 0;
        int encounter = 0;
        if (package != 0 && TryReadRaw(package + FinisherSlot, &finisher, 8) && finisher >= 0x10000
            && BattleState.UnitOf(finisher) is { IsEnemy: false, Hp: > 0 } picked)
            leader = picked;
        if (package != 0 && TryReadRaw(package + 0x278, &encounter, 4) && encounter == SpecialEncounter
            && BattleState.Units(package, enemies: false).FirstOrDefault(u => u.Id == SpecialFinisher) is { Participate: not 0 } member)
            leader = member;
        _leaderId = leader is { IsEnemy: false } l ? l.Id : 0;
        _leaderName = leader is { IsEnemy: false } m ? BattleState.Name(m) : null;
        _allOutAt = Environment.TickCount64;
        Volatile.Write(ref AllOutChosenAt, _allOutAt);
        Log($"[BattleHoldUp] All-Out led by {_leaderName ?? "nobody known"} ({_leaderId}; the turn's {(turn is { } tu ? tu.Id : 0)}, encounter 0x{encounter:X}), {_foes.Count} enemies standing");
    }

    // The NEGOTIATION's reward (RE_FINDINGS §73c, talk_reward.py + the talk state FUN_140B4BD40, 2026-10-18): asked for money or
    // an item, the Shadow hands it over with an "Obtained 227 yen!" / "Obtained Revival Bead!" banner (FUN_140AD8160, 0x13C /
    // 0x13D) that is in no Gui list and no message the hooks see. The context's + 0x1DC says WHAT is given — 1 the yen (+ 0x27C,
    // twice that when + 0x298 is set; 202 → the results' 634 = 432 for the Jacks + 202), 2 an item (+ 0x280 the id, 0x300F =
    // Revival Bead as drawn) — and is set only WITH the banner: the talk's MESSAGE (+ 0x1C8, set by FUN_140B41210) turns to the
    // reward's own in the same poll (0xE with 1; 0x33 with 2 — Haru's Revival Bead, 2026-10-18), and + 0x1DC is 0 again at the
    // next message. ⚠ + 0x2C4 (which reply the item gets, 1 / 2 / 3) is set at the CHOICE, two seconds before the banner: keyed on
    // it, "Obtained Revival Bead." came before the Shadow handed it over (Haru: "read before the banner shows, not with it").
    private const int TalkMessage = 0x1C8, RewardKind = 0x1DC, RewardYen = 0x27C, RewardDouble = 0x298, RewardItem = 0x280;
    private const int KindYen = 1, KindItem = 2;
    private int _talkState = -1;
    private nint _rewardCtx;
    private bool _rewardSaid;           // once per Hold Up

    private void WatchReward(nint ctx)
    {
        if (ctx == 0) { _talkState = -1; return; }
        if (ctx != _rewardCtx) { _rewardCtx = ctx; _talkState = -1; _rewardSaid = false; }
        int message = -1, kind = 0;
        if (!TryReadRaw(ctx + TalkMessage, &message, 4) || !TryReadRaw(ctx + RewardKind, &kind, 4)) return;
        if (message == _talkState) return;
        _talkState = message;
        if (_rewardSaid || kind is not (KindYen or KindItem)) return;
        string? line = null;
        if (kind == KindYen)
        {
            int yen = 0;
            byte twice = 0;
            if (!TryReadRaw(ctx + RewardYen, &yen, 4) || !TryReadRaw(ctx + RewardDouble, &twice, 1)) return;
            if (twice != 0) yen *= 2;
            if (yen > 0) line = ModWords.Fill("bat.hold.yen", "Obtained {s1} {s2}.", ("s1", yen), ("s2", ScreenWords.Yen));
        }
        else
        {
            ushort item = 0;
            if (!TryReadRaw(ctx + RewardItem, &item, 2)) return;
            if (ItemText.ItemName(item) is { } name) line = ModWords.Fill("bat.hold.item", "Obtained {s1}.", ("s1", name));
            else Log($"[BattleHoldUp] reward item 0x{item:X} has no name — not worded");
        }
        _rewardSaid = true;
        if (line != null) Speech.SayAsync(line, interrupt: false);
    }

    private void WatchFinish()
    {
        if (_allOutAt == 0) return;
        if (Environment.TickCount64 - _allOutAt > FinishWindowMs || _foes.Count == 0)
        {
            Log("[BattleHoldUp] All-Out: no finish (the battle goes on)");
            _allOutAt = 0;
            return;
        }
        foreach (var (unit, _, _) in _foes)
        {
            int scene = 0;
            if (!TryReadRaw(unit + UnitScene, &scene, 4) || scene != SceneFinish) return;
        }
        // The flag is up on every one: the finish unless a foe stands with the All-Out's damage taken. A foe whose unit no
        // longer reads (-1) is gone, not standing (review, 2026-10-28). Decided once; the HP is logged either way.
        _allOutAt = 0;
        var hp = _foes.Select(f => BattleState.UnitOf(f.Participate) is { } u ? (u.IsDead ? 0 : Math.Max(u.Hp, 1)) : -1).ToList();
        string hpChange = $"HP {string.Join(", ", _foes.Select(f => f.Hp))} at the choice, {string.Join(", ", hp)} now";   // lang: id (logged)
        if (!AllOutFinish.IsFinish(_foes.Select(f => f.Hp).ToList(), hp))
        {
            Log($"[BattleHoldUp] All-Out: the pose flag is up on a foe it hurt and left standing ({hpChange}) — no finish");
            return;
        }
        // Its own long grace: the results line queues behind it instead of cutting it.
        Speech.SayFeedAsync(_leaderName is { } name ? AllOutLooks.FinishLine(_leaderId, name) : ModWords.Get("bat.hold.finish", "All-Out finish."), maxGraceMs: 12000);
        Log($"[BattleHoldUp] All-Out: the pose flag is up, no foe hurt and standing ({hpChange}): the finish");
    }

    private static readonly nint TalkInfo = unchecked((nint)0x142345B00L);           // + enemy id × 0x18: byte 1 = the type

    /// <summary>The Shadow the Hold Up talks to: the talk context + 0x10 → + 0x60, its Participate — it follows the Target keys
    /// (two Gallows-Flowers: index 1 → 0 → 1 with right, right). 0 until set.</summary>
    private static nint HeldShadow()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("enemytalk")), ctx = 0, holder = 0, part = 0;
        // For its first moment it holds a unit that is not an enemy (the Hold Up line went out without the name, Berith's name
        // came a second later): only an enemy counts.
        return work != 0 && TryReadRaw(work + 0x20, &ctx, 8) && ctx >= 0x10000 && TryReadRaw(ctx + 0x10, &holder, 8)
            && holder >= 0x10000 && TryReadRaw(holder + 0x60, &part, 8) && BattleState.UnitOf(part) is { IsEnemy: true } ? part : 0;
    }

    /// <summary>"Gallows-Flower, Upbeat. " (+ ", 1 of 2" when switching) — its personality as the banner draws it ("Type
    /// Upbeat"): TALKINFO byte 1 — 1 Irritable (Berith), 2 Upbeat (Gallows-Flower, Angel), 3 Gloomy (Succubus) seen on screen;
    /// 0 Timid, the one left of the four (BTL_BTN.SPD draws Irritable, Timid, Upbeat, Gloomy).</summary>
    private static string Describe(nint part, bool withPosition)
    {
        if (BattleState.UnitOf(part) is not { IsEnemy: true } enemy) return "";
        byte type = 0xFF;
        TryReadRaw(TalkInfo + (nint)enemy.Id * 0x18 + 1, &type, 1);
        string? word = type switch { 0 => "Timid", 1 => "Irritable", 2 => "Upbeat", 3 => "Gloomy", _ => null };
        if (word != null) word = ScreenWords.Get($"battle.mood.{type}", word);   // the banner's picture (BTL_BTN.SPD 48 - 51; RE §153)
        if (word is null) Log($"[BattleHoldUp] personality type {type} for enemy {enemy.Id} — not worded yet");
        // its LEVEL too (Haru: "Hold Up! Berith, level N, Irritable." — the enemy panel's own source, EnemyRecord)
        string level = !BattleState.StatsHidden(enemy) && BattleState.EnemyRecord(enemy.Id) is { Level: > 0 } rec ? $", {ScreenWords.Level} {rec.Level}" : "";
        string line = $"{BattleState.Name(enemy)}{level}{(word != null ? ", " + word : "")}";
        if (withPosition)
        {
            var side = BattleState.InScreenOrder(BattleState.Foes(BattleState.Package));
            int i = side.FindIndex(u => u.Participate == part);
            if (i >= 0) line += $", {ModWords.Of(i + 1, side.Count)}";
        }
        return line + ". ";
    }

    /// <summary>The Hold Up's three buttons are up, waiting for a choice (F2 says them: BattleKeys).</summary>
    internal static bool ButtonsUp => State() is { Fn: ButtonsState, Choice: 0 };

    /// <summary>The talk context's state function, choice and address ((0, -1, 0) when there is no Hold Up).</summary>
    private static (long Fn, int Choice, nint Ctx) State()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("enemytalk")), ctx = 0;
        long fn = 0;
        int choice = -1;
        if (work == 0 || !TryReadRaw(work + 0x20, &ctx, 8) || ctx < 0x10000
            || !TryReadRaw(ctx + 0x88, &fn, 8) || !TryReadRaw(ctx + 0xA0, &choice, 4)) return (0, -1, 0);
        return (fn, choice, ctx);
    }
}
