using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The COMMAND SCREEN (BATTLE_PLAN §7b, RE_FINDINGS §54): "Joker's turn. Mocking Snowman, 80 percent." when a member's
/// command screen comes up; "Mona, 1 More. …" when the same member comes back after its own action earned one (a
/// weakness or a knock-down); each change of the target — "Leafy Old Man, 75 percent, weak, down, 2 of 4." (enemies),
/// "Mona, HP 144 of 144, SP 84 of 84, 2 of 4." (allies), "All enemies."; the GUN's aim ("Gun, 8 ammo. Mad Marsh Horse, …");
/// and the "Guard?" box. "weak" / "technical" = the game's marks (BattleText.Mark) for what is aimed (the chosen skill in its
/// target step, Gun while aiming). It publishes the one chosen unit (BattleText.Aimed) for the IJKL target rows, and says the
/// turn again when a Hold Up's Break Formation brings the same screen back. Target lists are rebuilt every frame: a value is taken when
/// two polls agree. The turn line waits (≤ 4 s) while the feed is still wording the last action and queues behind a
/// result line in its grace time. Entering a skill's or item's TARGET step (BattleState.CommandPhase) says the target
/// again, cutting the skill's description — with one foe nothing else would.
/// </summary>
internal unsafe class BattleCommand
{
    private readonly Thread _thread;

    internal BattleCommand()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleCommand" };
        _thread.Start();
    }

    private void Poll()
    {
        nint actor = 0;              // the member whose turn was last announced
        int actionsAtTurn = -1;      // BattleText.Actions when it was announced
        int holdUpsAtTurn = -1;      // BattleText.HoldUpsEnded then: Break Formation brings the same screen back
        string? turnPrefix = null;   // a turn line waiting for its target
        long pendingSince = 0;
        string? candidate = null, spokenTarget = null;
        bool aiming = false, guardSaid = false;
        bool downShotSaid = false;   // this aim's "Down Shot: Tab." is out
        int lastPhase = -1;
        bool targetStep = false;     // a target step just opened: say the target even though it did not change
        string stepPrefix = "";      // "Baton Pass: Damage up. " before the first target of that step
        int batonOffered = 0;        // the level the open Baton Pass gives (BattleText.Baton)
        int batonActions = -1;       // BattleText.Actions while it was open
        var phasesLogged = new HashSet<int>();
        nint intelSpoken = 0;        // the unit Battle Intel last read (0 = not open)
        nint intelNext = 0;          // the unit it opened on: the one marked NEXT
        bool rushOn = false, rushStopped = false;
        int showtimeBy = 0;          // the party id offered a Showtime this turn (step 28)
        string? swapCandidate = null, swapSpoken = null;   // the party swap's last read / spoken stop (SwapLine)
        int swapPhaseSpoken = -1;    // its step when last spoken: entering a step says "Switch out." / "Switch in." first
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package == 0)
                {
                    actor = 0; actionsAtTurn = holdUpsAtTurn = -1; turnPrefix = null; candidate = spokenTarget = null; aiming = guardSaid = false;
                    Volatile.Write(ref BattleText.TurnMember, 0);
                    BattleText.Aimed = null;
                    batonOffered = 0; BattleText.Baton.Clear(); Volatile.Write(ref BattleText.BatonLanded, 0);
                    rushOn = rushStopped = false;
                    continue;
                }
                nint gui = BattleState.Gui(package);
                // RUSH (Tab): the party fights by itself — the feed words every attack; "Rush." when it starts, and the next
                // command screen (C stops it) says "Rush stopped." before its turn line (not at the victory: no command screen).
                bool rush = BattleState.RushOn(gui);
                if (rush && !rushOn) { Speech.SayAsync($"{ConfigText.Name(93) ?? "Rush"}."); rushStopped = false; }   // the game's own name (RE §153)
                else if (!rush && rushOn) rushStopped = true;
                rushOn = rush;
                // The gun's aim can be up WITHOUT a command panel: after a gun shot's 1 More it stays up with guiGunSelect's aim
                // byte 0 (RE_FINDINGS §73b, Palace 2026-10-18) — the shooter's 1 More once the feed has worded the shot as scoring.
                BattleState.Unit? who = BattleState.Actor(gui);
                long turnMember = Volatile.Read(ref BattleText.TurnMember);
                bool afterShot = who is null && turnMember != 0 && Volatile.Read(ref BattleText.OneMoreUser) == turnMember;
                var gun = BattleState.GunTargets(gui, afterShot);
                // THE CLIP: fire held down empties it, and A / D move the aim while it fires: aim byte 0, no command, no 1 More yet, and the mod said nothing (a player, 2026-11-02: "swap
                // targets to shoot at another foe, the mod goes silent"). The new target alone, on the two-poll rule; the aim's element is gone when the clip ends (RE_FINDINGS §73b).
                if (who is null && gun is null && turnMember != 0 && spokenTarget != null && BattleState.GunTargets(gui, afterShot: true) is { Count: 1 } clip
                    && BattleState.UnitOf((nint)turnMember) is { IsEnemy: false } firing)
                {
                    string clipKey = clip[0].Participate.ToString();
                    if (clipKey == candidate && clipKey != spokenTarget)
                    {
                        spokenTarget = clipKey;
                        BattleText.LastAimed = BattleText.Aimed = new(clip[0].Participate, 0, true, false);
                        Speech.SayAsync(TargetLine(package, firing, clip, gun: true, 0, withPosition: true, melee: false));
                    }
                    candidate = clipKey;
                    continue;
                }
                if (who is null && gun is null)
                {
                    // The Showtime's target step ended in the attack (no command any more): which pair, and what it shows.
                    if (lastPhase == BattleState.PhaseShowtimeTarget && showtimeBy != 0)
                    {
                        var lineUp = Party.LineUp();
                        if (Showtimes.Identify(showtimeBy, lineUp, s => GameFlags.IsSet(Showtimes.UnlockBit(s)) == true) is { } pair)
                            Speech.SayAsync(Showtimes.Line(pair, Showtimes.Said(pair), Looks.Take($"battle.showtime.{pair.Skill}")));
                        else Speech.SayAsync($"{Showtime}.");
                        showtimeBy = 0;
                        lastPhase = -1;
                    }
                    candidate = null; aiming = guardSaid = false; BattleText.Aimed = null; continue;
                }
                var shooter = who is null && afterShot ? BattleState.UnitOf((nint)turnMember) : null;
                var member = who ?? shooter ?? default;
                bool hasMember = who != null || shooter != null;
                if (hasMember) Volatile.Write(ref BattleText.CommandSeenAt, Environment.TickCount64);

                int actions = Volatile.Read(ref BattleText.Actions);
                int holdUps = Volatile.Read(ref BattleText.HoldUpsEnded);
                if (hasMember && (member.Participate != actor || actions != actionsAtTurn || holdUps != holdUpsAtTurn && holdUpsAtTurn >= 0))
                {
                    string name = BattleState.Name(member) ?? ModWords.Get("bat.unknown_name", "Unknown");
                    bool oneMore = member.Participate == actor && Volatile.Read(ref BattleText.OneMoreUser) == (long)member.Participate;
                    turnPrefix = oneMore ? ModWords.Fill("bat.one_more", "{s1}, 1 More.", ("s1", name)) : ModWords.Fill("bat.turn", "{s1}'s turn.", ("s1", name));
                    if (member.Participate != actor)
                    {
                        // A new member: holding the baton at the level the game's strip said it landed at; else (no strip line
                        // read) only when a Baton Pass was open and nobody acted since.
                        int landed = Interlocked.Exchange(ref BattleText.BatonLanded, 0);
                        bool received = batonOffered > 0 && actions == batonActions;
                        BattleText.Baton[member.Participate] = landed > 0 ? landed : received ? batonOffered : 0;
                        batonOffered = 0;
                    }
                    if (BattleText.BatonOf(member.Participate) == 3) turnPrefix += ModWords.Get("bat.skill_cost0", " Skill Cost 0.");
                    if (rushStopped) { turnPrefix = ScreenWords.Get("battle.rushstop", "Rush stopped") + ". " + turnPrefix; rushStopped = false; }   // STOP RUSH (BTL_BTN.SPD 85)
                    pendingSince = Environment.TickCount64;
                    actor = member.Participate;
                    Volatile.Write(ref BattleText.TurnMember, (long)actor);
                    actionsAtTurn = actions;
                    spokenTarget = null;
                }
                if (hasMember) holdUpsAtTurn = holdUps;

                // Which step of the command (BattleState.CommandPhase): 10 command screen, 11 the "Guard?" box, 3 / 6 the skill /
                // item list, 4 a target step, 5 the Order menu, 18 Tactics, 17 the Persona status page, 7 the enemy panel, 24 Battle Intel, 22 → 8 the Baton Pass ("Baton Pass.
                // Mona, HP …, 1 of 3."). A skill's or item's TARGET step keeps the target the command screen had, so no change
                // announces it — and with one foe nothing can be moved to hear it (Haru, 2026-09-27: "auto read the target in
                // skills"): entering it says the target, cutting the description. An unknown step is logged once and treated as
                // a target step.
                var (phase, from) = BattleState.CommandPhase(gui);
                if (phase != lastPhase)
                {
                    bool known = phase is -1 or BattleState.PhaseCommand or BattleState.PhaseCommandAgain or BattleState.PhaseGuard or BattleState.PhaseSkillList
                        or BattleState.PhaseItemList or BattleState.PhaseTarget or BattleState.PhaseStatusPage
                        or BattleState.PhaseBatonOpening or BattleState.PhaseBaton
                        or BattleState.PhaseListToTarget or BattleState.PhaseBatonReceived or BattleState.PhaseOrder
                        or BattleState.PhaseTactics or BattleState.PhaseAnalyze or BattleState.PhaseIntel
                        or BattleState.PhaseShowtimeOffer or BattleState.PhaseShowtimeTarget or BattleState.PhaseSwapOpening
                    or BattleState.PhaseSwapOut or BattleState.PhaseSwapIn or BattleState.PhaseSwapConfirm or BattleState.PhaseSwapDone
                    or BattleState.PhaseGunAim;
                    targetStep = phase is BattleState.PhaseTarget or BattleState.PhaseBaton or BattleState.PhaseShowtimeTarget || !known;
                    stepPrefix = "";
                    // SHOWTIME offered as the turn opens (its banner, then "SHOWTIME! Z" over the command screen): with the turn
                    // line, or after it when that was already said.
                    if (phase == BattleState.PhaseShowtimeOffer && who != null)
                    {
                        showtimeBy = member.Id;
                        string offer = KeyBindings.Keys(BattleState.ActionShowtime) is { } k ? $"{Showtime}: {k}." : $"{Showtime}.";
                        if (turnPrefix != null) turnPrefix += " " + offer;
                        else Speech.SayAsync(offer);
                    }
                    if (phase == BattleState.PhaseShowtimeTarget && who != null) stepPrefix = $"{Showtime}. ";
                    if (phase == BattleState.PhaseBaton && who != null)
                    {
                        batonOffered = Math.Min(3, BattleText.BatonOf(member.Participate) + 1);
                        batonActions = actions;
                        stepPrefix = $"{ScreenWords.Get("battle.cmd.baton", "Baton Pass")}: {BattleText.BatonBonus(batonOffered)}. ";
                    }
                    if (!known && phasesLogged.Add(phase))
                        Log($"[BattleCommand] command step {phase} (from {from}) — first seen, its target is read");
                    lastPhase = phase;
                }

                // "Guard?" — A / B box with no cursor. (Menu mode 0 was used first: it is also 0 while a battle starts, and
                // "Guard?" was said before the first turn line.)
                if (who != null && phase == BattleState.PhaseGuard)
                {
                    BattleText.Aimed = null;
                    if (!guardSaid)
                    {
                        guardSaid = true;
                        Speech.SayAsync(ModWords.Get("bat.guard_q", "Guard?"));                             // no keys (Haru: shortcuts later)
                    }
                    continue;
                }
                guardSaid = false;

                // BATTLE INTEL (S): its own cursor over every unit, allies then enemies — "Battle Intel. Mona, next, HP 133 of 164,
                // SP 99 of 99, 4 of 6." then each unit it moves to. The screen marks ONE unit "NEXT", the one that acts next, and
                // opens on it (its setup, FUN_140A9F7F0, asks the turn queue FUN_140903F30(…, 1) and puts the cursor there): the
                // unit it opens on is said "next" wherever the cursor meets it (Haru, 2026-10-25: "I don't know if the game shows
                // more like how turn in next and after" — only NEXT, no later turns). An enemy's banner shows its level ("Lv 11").
                if (who != null && phase == BattleState.PhaseIntel)
                {
                    if (BattleState.IntelSelection(gui) is { } intel)
                    {
                        BattleText.Aimed = new(intel.Unit.Participate, 0, false);   // the IJKL rows follow the Intel's unit
                        if (intel.Unit.Participate != intelSpoken)
                        {
                            if (intelSpoken == 0) intelNext = intel.Unit.Participate;
                            var parts = BattleText.Describe(intel.Unit).Split(", ").ToList();
                            if (intel.Unit.IsEnemy && !BattleState.StatsHidden(intel.Unit) && BattleState.EnemyRecord(intel.Unit.Id) is { Level: > 0 } rec)
                                parts.Insert(1, $"{ScreenWords.Level} {rec.Level}");
                            if (intel.Unit.Participate == intelNext) parts.Insert(1, ModWords.Get("bat.next", "next"));
                            Speech.SayAsync($"{(intelSpoken == 0 ? ScreenWords.Get("battle.intel", "Battle Intel") + ". " : "")}{string.Join(", ", parts)}, {ModWords.Of(intel.Index + 1, intel.Count)}.");
                            intelSpoken = intel.Unit.Participate;
                        }
                    }
                    else BattleText.Aimed = null;
                    continue;
                }
                intelSpoken = 0;

                // The PARTY SWAP (Order → Party): who goes out — "Switch out. Mona, HP 133 of 164, SP 99 of 99, 1 of 3." and each
                // member the cursor moves to; who comes in — "Switch in. Yusuke, level 15, HP 192, SP 86, 1 of 1."; the box —
                // "Switch out? Mona for Yusuke." Silent while the camera moves (21) and after Yes (23). A value is taken when two
                // polls agree (the target list is rebuilt every frame).
                if (who != null && phase is BattleState.PhaseSwapOpening or BattleState.PhaseSwapOut or BattleState.PhaseSwapIn
                    or BattleState.PhaseSwapConfirm or BattleState.PhaseSwapDone)
                {
                    BattleText.Aimed = null;
                    var (swapKey, swapLine) = SwapLine(phase, gui);
                    if (swapKey != null && swapKey == swapCandidate && swapKey != swapSpoken)
                    {
                        string prefix = phase == swapPhaseSpoken ? ""
                            : phase == BattleState.PhaseSwapOut ? ModWords.Get("bat.switch_out", "Switch out. ") : phase == BattleState.PhaseSwapIn ? ModWords.Get("bat.switch_in", "Switch in. ") : "";
                        Speech.SayAsync(prefix + swapLine);
                        swapSpoken = swapKey;
                        swapPhaseSpoken = phase;
                    }
                    swapCandidate = swapKey;
                    continue;
                }
                swapSpoken = swapCandidate = null;
                swapPhaseSpoken = -1;

                var targets = gun ?? BattleState.Targets(gui);
                // The same unit is the same target whether the gun or the command screen aims at it (leaving the aim
                // repeated it); "Gun." is said when the aim opens (see `aiming`).
                string? key = targets is null ? null : string.Join("|", targets.Select(t => t.Participate));
                bool stable = key != null && key == candidate;
                candidate = key;
                // A target is only news where it can be chosen: the command screen, a target step, the Baton Pass, the gun's aim
                // (and an unknown step). In a list the target list follows the last target step (Dia's ally stayed there and
                // was read over the next skill's row); the switch to a skill's side happens in step 20, before step 4.
                bool choosing = gun != null || BattleState.IsCommandScreen(phase) || phase is BattleState.PhaseTarget or BattleState.PhaseBaton
                    or BattleState.PhaseShowtimeTarget || targetStep;
                // The IJKL target rows (BattlePanels) follow ONE chosen unit and what is aimed at it.
                // On the command screen what is aimed is the plain Attack (Space attacks at once): its WEAK / TECHNICAL mark.
                bool melee = gun == null && BattleState.IsCommandScreen(phase);
                // what is aimed: the skill whose target step this is, or an ITEM's skill (Air Cannon casts a Wind skill — Haru,
                // 2026-10-20: "when you use a skill item attack it doesn't show the weak")
                int aimedSkill = !stable || gun != null || melee ? 0                       // (only a settled target is worded)
                    : from == BattleState.PhaseItemList && BattleText.ListItem is { } shown ? ItemData.Skill(shown.Item)
                    : BattleState.ListSkill(member);
                BattleText.Aimed = stable && choosing && targets!.Count == 1
                    ? new(targets[0].Participate, aimedSkill, gun != null, melee, phase == BattleState.PhaseBaton) : null;
                if (stable && choosing && targets!.Count > 1) BattleText.LastAimed = null;     // an all-target skill: no one unit
                else if (BattleText.Aimed is { } aimedNow) BattleText.LastAimed = aimedNow;

                if (turnPrefix != null && hasMember)
                {
                    long waited = Environment.TickCount64 - pendingSince;
                    if (BattleText.ActionInFlight && waited < 4000) continue;      // the feed speaks first
                    // (No "drop it when a menu is open" rule: the menu mode still reads the LAST member's skill list for a
                    // moment when a new turn begins, and that rule threw Mona's turn line away.)
                    if (!stable && waited < 400) continue;                         // wait for the target
                    string line = stable ? $"{turnPrefix} {TargetLine(package, member, targets!, gun != null, aimedSkill, withPosition: false, melee: melee)}" : turnPrefix;
                    Speech.SayAsync(line, interrupt: !Speech.FeedProtected);      // never cuts a result line
                    Volatile.Write(ref BattleText.TurnSaidAt, Environment.TickCount64);
                    turnPrefix = null;
                    spokenTarget = stable ? key : null;
                    targetStep = false;                                            // the turn line said it
                    if (gun != null) aiming = true;                                // (the shot's 1 More: no "Gun." after it)
                    continue;
                }
                if (gun == null) aiming = downShotSaid = false;
                bool opening = gun != null && !aiming;
                // The Baton Pass step still shows the enemy for a few frames before its ally: wait for the ally.
                bool batonEnemy = phase == BattleState.PhaseBaton && targets != null && targets.Any(t => t.IsEnemy);
                if (stable && choosing && !batonEnemy && (key != spokenTarget || opening || targetStep))
                {
                    spokenTarget = key;
                    targetStep = false;
                    string line = stepPrefix + TargetLine(package, member, targets!, gun != null, aimedSkill, withPosition: true,
                        excludeActor: phase == BattleState.PhaseBaton, melee: melee);
                    stepPrefix = "";
                    // The bullets left as the aim opens: "Gun, 8 ammo." (Haru, 2026-10-20; each shot says what is left: BattleFeed)
                    // Shinya's DOWN SHOT, when the aim draws its Special row: "Gun, 8 ammo. Down Shot: Tab. …"
                    string special = opening && BattleState.GunSpecial(gui) ? DownShotLine + " " : "";
                    if (special.Length > 0) downShotSaid = true;
                    string gunWord = ScreenWords.Get("battle.cmd.gun", "Gun");   // the command's 3D word (BTL_MENU_CMND_FRONT.GMD)
                    Speech.SayAsync(opening ? (member.Ammo >= 0 ? $"{gunWord}, {BattleText.Ammo(member.Ammo)}. {special}{line}" : $"{gunWord}. {special}{line}") : line);
                    if (gun != null) aiming = true;                            // only once the opening line is out
                }
                // The Special row can come a frame after the aim opens (its flag, guiGunSelect + 0x8B1, was still clear as the
                // opening line was said, 2026-10-24): then it follows, queued.
                else if (aiming && gun != null && !downShotSaid && BattleState.GunSpecial(gui))
                {
                    downShotSaid = true;
                    Speech.SayEventAsync(DownShotLine);
                }
            }
            catch (Exception ex)
            {
                LogError($"[BattleCommand] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The key the gun aim's Special row draws is Rush's, action 74 (Tab fired the Down Shot, 2026-10-24).</summary>
    private static string DownShotLine => $"{ConfigText.Name(94) ?? "Down Shot"}: {KeyBindings.Keys(74) ?? "Tab"}.";   // lang: id (the game's config name; the English only if its table is missing)
    /// <summary>Showtime by the game's own name in its language (the config name table, 92: SPÉCIAL in French; RE §153).</summary>
    private static string Showtime => ConfigText.Name(92) ?? "Showtime";

    /// <summary>The party swap's stop (key, line) for <paramref name="phase"/>, or (null, null): step 14 the member under the cursor
    /// with "N of M" down the line-up without Joker (Morgana, Ryuji, Ann as drawn, 2026-10-24); step 12 the backup
    /// (BattleState.SwapIn) as the CHANGE screen draws it — level, HP, SP; step 13 the box with both names.</summary>
    private static (string? Key, string? Line) SwapLine(int phase, nint gui)
    {
        var targets = BattleState.Targets(gui);
        var outgoing = targets is { Count: 1 } && !targets[0].IsEnemy ? targets[0] : (BattleState.Unit?)null;
        switch (phase)
        {
            case BattleState.PhaseSwapOut when outgoing is { } t:
                var rows = Party.LineUp().Where(id => id != 1).ToList();
                int i = rows.IndexOf(t.Id);
                return ($"out|{t.Participate}", BattleText.Describe(t) + (i >= 0 ? $", {ModWords.Of(i + 1, rows.Count)}." : "."));
            case BattleState.PhaseSwapIn when BattleState.SwapIn(gui) is { } inc && Party.BattleName(inc.Id) is { } name:
                string stats = Party.Stats(inc.Id) is { } s ? $", {ScreenWords.Level} {s.Level}, {ScreenWords.Hp} {s.Hp}, {ScreenWords.Sp} {s.Sp}" : "";
                return ($"in|{inc.Id}", $"{name}{stats}, {ModWords.Of(inc.Index + 1, inc.Count)}.");
            case BattleState.PhaseSwapConfirm when outgoing is { } t && BattleState.SwapIn(gui) is { } inc
                && BattleState.Name(t) is { } outName && Party.BattleName(inc.Id) is { } inName:
                return ($"confirm|{t.Participate}|{inc.Id}", ModWords.Fill("bat.switch_confirm", "Switch out? {s1} for {s2}.", ("s1", outName), ("s2", inName)));
        }
        return (null, null);
    }

    /// <summary>An all-target cursor with the marks the game draws over each enemy — WEAK and TECHNICAL, and with Makoto's Shadow
    /// Factorization a discovered null / repel / drain ("blocked") — as the one-target line says them (<see cref="BattleText.Mark"/>): "All
    /// enemies. Weak: Incubus, Succubus. Technical: Pixie." (Haru, 2026-10-24: "it doesn't say weak when targeting … we show
    /// taktical weak and we'll be like the real game"). Left to right on screen.</summary>
    private static string AllEnemiesLine(List<BattleState.Unit> targets, bool gun, int skill, bool melee)
    {
        // each mark the game draws, in this order: "weak", "technical", and with Shadow Factorization "blocked"
        var marked = new Dictionary<string, List<string>>();
        foreach (var t in BattleState.InScreenOrder(targets))
            if (BattleText.Mark(t, skill, gun, melee, allTargets: true) is { } mark)
                (marked.TryGetValue(mark, out var names) ? names : marked[mark] = new()).Add(BattleState.Name(t) ?? ModWords.Get("bat.unknown_name", "Unknown"));
        string line = ModWords.Get("bat.all_enemies", "All enemies.");
        foreach (var mark in new[] { "weak", "technical", "blocked" })
            if (marked.TryGetValue(mark, out var names))
            {
                string word = BattleText.Drawn(mark);
                line += $" {char.ToUpperInvariant(word[0])}{word[1..]}: {string.Join(", ", names)}.";
            }
        return line;
    }

    private static string TargetLine(nint package, BattleState.Unit member, List<BattleState.Unit> targets, bool gun, int skill, bool withPosition,
        bool excludeActor = false, bool melee = false)
    {
        if (targets.Count > 1) return targets.All(t => t.IsEnemy) ? AllEnemiesLine(targets, gun, skill, melee) : ModWords.Get("bat.all_allies", "All allies.");
        var t = targets[0];
        // What is aimed at it — the gun, the plain Attack, the skill or the item's skill whose target step this is — its WEAK or
        // TECHNICAL mark.
        string line = BattleText.Describe(t, BattleText.Mark(t, skill, gun, melee));
        // The Baton Pass crosses out a member who has already acted this round (it refuses them), and marks WEAK!! on one who
        // has a skill for a known weakness (Mona lost it once the Pyromaniac and the Horse were down).
        if (excludeActor && !t.IsEnemy)
            line += !t.StillToAct ? ModWords.Get("bat.already_acted", ", already acted") : BattleState.CanHitWeakness(package, t) ? ", " + BattleText.Drawn("weak") : "";
        if (withPosition)
        {
            // "N of M" in the order A / D steps through — left to right on screen (BattleState.InScreenOrder).
            // A Baton Pass goes to the OTHER members only: the passer is not one of the stops.
            // A boss fight's props are not stops until the game makes them targets (BattleState.Unit.IsCombatant).
            var side = BattleState.InScreenOrder(BattleState.Units(package, t.IsEnemy)
                .Where(u => !u.IsDead && (!u.IsEnemy || u.IsCombatant) && !(excludeActor && u.Participate == member.Participate)));
            int i = side.FindIndex(u => u.Participate == t.Participate);
            if (i >= 0) line += $", {ModWords.Of(i + 1, side.Count)}";
        }
        return line + ".";
    }
}
