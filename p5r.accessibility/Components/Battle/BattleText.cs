using System.Text.RegularExpressions;
using p5r.accessibility.Native;

namespace p5r.accessibility.Components.Battle;

/// <summary>Shared wording of the battle readers, and the few facts they pass each other (they never call
/// each other — BATTLE_PLAN §7a).</summary>
internal static class BattleText
{
    /// <summary>Bumped by <see cref="BattleFeed"/> for every action it sees (a banner) — a member whose command
    /// screen comes back after its own action has a 1 More.</summary>
    internal static int Actions;

    /// <summary>True from an action's first element until its line was queued — a turn line waits for it.</summary>
    internal static volatile bool ActionInFlight;

    /// <summary>The party member whose last action earned a 1 More (a weakness or a knock-down — the game's rule),
    /// else 0. Set by <see cref="BattleFeed"/> when it words the action, cleared when the next action starts.</summary>
    internal static long OneMoreUser;

    /// <summary>The Participate of the member whose turn it is (the last command screen's owner — kept while the gun's aim
    /// stands alone after a 1 More), set by <see cref="BattleCommand"/>: a Hold Up's All-Out is THEIR finish.</summary>
    internal static long TurnMember;

    /// <summary>When <see cref="BattleCommand"/> last saw a member's command screen (or the gun's aim) up (TickCount64): an
    /// ITEM's banner raises no acting flag and pays no SP — it is the turn member's when it comes right after their screen.</summary>
    internal static long CommandSeenAt;

    /// <summary>When <see cref="BattleCommand"/> last SAID a member's turn line (TickCount64), 0 none yet: the first battle's
    /// keys follow it (<see cref="BattleKeys"/>).</summary>
    internal static long TurnSaidAt;

    /// <summary>Bumped by <see cref="BattleHoldUp"/> each time a Hold Up's buttons go away: a command screen that comes back after
    /// Break Formation (or a talk) is said again — it came back silent (2026-10-20).</summary>
    internal static int HoldUpsEnded;

    /// <summary>What the member is pointing at: one unit, and the skill (0 none), the gun or the plain Attack (the command
    /// screen) aimed at it; <paramref name="Baton"/> = the Baton Pass's choice of a member (its rows carry the game's WEAK!! mark).</summary>
    internal sealed record Aim(nint Participate, int Skill, bool Gun, bool Melee = false, bool Baton = false);

    /// <summary>Set by <see cref="BattleCommand"/> while one target is chosen (the command screen, a target step, the gun's aim),
    /// else null — the IJKL target rows (<see cref="BattlePanels"/>) follow it.</summary>
    internal static volatile Aim? Aimed;

    /// <summary>The last one-unit aim of a member's command (kept after the command closes) — whom a single-target skill went at: a
    /// NULL popup carries no unit (BattleFeed: "Mocking Snowman: null.").</summary>
    internal static volatile Aim? LastAimed;

    /// <summary>The item under the battle ITEM LIST's cursor (its id, how many, its place), set by <see cref="BattleItems"/> while
    /// the list or the item's target step is up, else null: the list's IJKL rows, and the target's mark for an attack item.</summary>
    internal sealed record ShownItem(int Item, int Owned, int Index, int Count);
    internal static volatile ShownItem? ListItem;

    /// <summary>The row under the battle SKILL LIST's cursor, as <see cref="BattleSkills"/> says it — its words one by one (name, cost, the
    /// game's marks, the place), its description, the Persona — while the list is up, else null: the list's IJKL rows (Haru, 2026-11-09).</summary>
    internal sealed record ShownSkill(string Key, IReadOnlyList<string> Parts, string? Help, string? Persona);
    internal static volatile ShownSkill? ListSkill;

    /// <summary>
    /// The BATON each member holds (by Participate): 0 none, 1–3 the chain level. The game's panel shows the level the pass
    /// WOULD give — the passer's own + 1, at most 3: "Damage up", "Damage up ++", and at 3 "Skill Cost 0" + "Damage up ++++"
    /// (every skill free: the list draws 0 SP / 0 HP). No field holding it was found (participate, unit, datUnit and the
    /// Package compared at levels 0–3), so <see cref="BattleCommand"/> keeps the count from the game's own steps: a member's
    /// turn that begins right after a Baton Pass step, with no action between, received it; any other new turn holds none.
    /// A 1 More keeps it (Joker's skills were still free after his Agi). Trial battle, 2026-09-27.
    /// The level a pass LANDED at is the game's own word: the strip's "Attack and recovery up!" / "greatly up!" / "max up!"
    /// (datJyokyoHelp 313 / 314 / 315, ~2 s before the receiver's turn) — <see cref="BatonLanded"/>. A pass the mod never saw
    /// as a step (Morgana's own in the Baton Pass tutorial, BTL_0344) left every later level one short before (2026-10-21).
    /// </summary>
    internal static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, int> Baton = new();

    internal const int BatonMessage1 = 313;

    /// <summary>The level the last pass landed at (1–3), set by <see cref="BattleStrip"/>, taken by the receiver's turn; 0 = none.</summary>
    internal static int BatonLanded;

    internal static int BatonOf(nint participate) => Baton.TryGetValue(participate, out int level) ? level : 0;

    /// <summary>The Baton Pass panel's bonus lines for a chain level, as drawn.</summary>
    internal static string BatonBonus(int level) => level switch
    {
        1 => ModWords.Get("bat.baton1", "Damage up"),
        2 => ModWords.Get("bat.baton2", "Damage up ++"),
        _ => ModWords.Get("bat.baton3", "Skill Cost 0. Damage up ++++"),
    };

    /// <summary>"Leafy Old Man, 75 percent, weak, down, asleep, attack up" · "Mona, HP 144 of 144, SP 84 of 84, charged" — the
    /// whole unit, short (Haru, 2026-10-20: stopping on a target reads everything, as before). <paramref name="mark"/> = the
    /// game's mark for what is aimed at it ("weak", "technical"; <see cref="Mark"/>).</summary>
    internal static string Describe(BattleState.Unit u, string? mark = null)
    {
        var parts = Head(u, mark);
        parts.AddRange(Status(u));
        parts.AddRange(StateWords(u));                              // "guarding", "attack up", "accuracy and evasion down"
        return string.Join(", ", parts);
    }

    /// <summary>Who and how hurt: "Leafy Old Man", "75 percent", "weak" · "Mona", "HP 144 of 144", "SP 84 of 84" (and "5 ammo"
    /// when <paramref name="ammo"/>).</summary>
    /// <summary>A mark or popup the game DRAWS as a word, in the game's language (RE §153): "weak", "critical", "technical" (DAMAGE_DATA.SPD
    /// 95 96 126), "resisted", "missed" (the 3D BTL_RESIST.GMD / BTL_MISS.GMD). The English ids stay the code's: tests compare them.
    /// Another id (the mod's own "blocked", "unknown") is said as it is.</summary>
    internal static string Drawn(string id) => id switch
    {
        "blocked" => ModWords.Get("bat.blocked", "blocked"),   // lang: id (the mod's own marks)
        "unknown" => ModWords.Get("bat.unknown_mark", "unknown"),   // lang: id
        _ => ScreenWords.Get("battle.popup." + id, id),   // lang: id
    };

    internal static List<string> Head(BattleState.Unit u, string? mark = null, bool ammo = false)
    {
        var parts = new List<string> { BattleState.Name(u) ?? ModWords.Get("bat.unknown_name", "Unknown") };
        if (u.IsEnemy)
        {
            if (BattleState.HpPercent(u) is { } p) parts.Add(ModWords.Fill("bat.percent", "{s1} percent", ("s1", p)));
            if (mark != null) parts.Add(Drawn(mark));
            return parts;
        }
        if (BattleState.Gauge(u.Dat) is { } g)
        {
            parts.Add($"{ScreenWords.Hp} {ModWords.Of(g.Hp, g.MaxHp)}");
            parts.Add($"{ScreenWords.Sp} {ModWords.Of(g.Sp, g.MaxSp)}");
        }
        else
        {
            parts.Add($"{ScreenWords.Hp} {u.Hp}");
            parts.Add($"{ScreenWords.Sp} {u.Sp}");
        }
        if (ammo && u.Ammo >= 0) parts.Add(Ammo(u.Ammo));
        if (mark != null) parts.Add(Drawn(mark));   // a member: the Baton Pass's WEAK!! (BattlePanels)
        return parts;
    }

    /// <summary>Down and the ailments: "down", "asleep" — a fallen ally "incapacitated", one away on a boss's special order "sent"
    /// (the game's words).</summary>
    internal static List<string> Status(BattleState.Unit u)
    {
        var parts = new List<string>();
        if (!u.IsEnemy && u.IsDead) parts.Add(ModWords.Get("bat.incapacitated", "incapacitated"));
        if (u.IsSent) parts.Add(ModWords.Get("bat.sent", "sent"));
        if (u.IsDown) parts.Add(ModWords.Get("bat.down", "down"));
        parts.AddRange(AilmentWords(u.Ailments));
        return parts;
    }

    /// <summary>A member's bullets as the gun's aim draws them (AMMO 7): "7 ammo" (Haru, 2026-10-20).</summary>
    internal static string Ammo(int bullets) => $"{bullets} {ScreenWords.Get("battle.ammo", "ammo")}";   // the gun's AMMO (INIT_P5CAMP 733)

    /// <summary>The game's mark for an attack aimed at <paramref name="t"/> — the skill's, or the gun's: "weak" (a discovered
    /// weakness) before "technical" (the game's technical table, on a discovered affinity), else null (Haru, 2026-10-20: "say
    /// weak or technical like the game shows it").</summary>
    /// <param name="melee">The command screen's plain Attack (Physical) is what is aimed.</param>
    /// <param name="allTargets">An all-target cursor: the game draws no "?" there.</param>
    internal static string? Mark(BattleState.Unit t, int skill, bool gun, bool melee = false, bool allTargets = false)
    {
        if (!t.IsEnemy || (!gun && !melee && skill <= 0)) return null;
        int element = gun ? 1 : melee ? 0 : BattleState.Element(skill);
        // Makoto's SHADOW FACTORIZATION (rank 7): a DISCOVERED null / repel / drain draws the game's blocked mark (a red X over a
        // broken heart, the same for all three — screenshot 2026-10-24): "blocked", like the game (Haru, 2026-10-25: "when
        // targeting let's do lieke the game block, but when opening the shadow panel we read normally"). The game then draws no
        // WEAK / TECHNICAL (FUN_140AB6400).
        if (element is >= 0 and < 10 && BattleState.EnemyAffinity(t, element) is { } f && (f & 0x07) != 0
            && ConfidantAbility.Active(ConfidantAbility.ShadowFactorization) == true)
            return "blocked";
        if (BattleState.KnownWeak(t, element)) return "weak";
        if (BattleState.KnownTechnical(t, skill, gun, melee)) return "technical";
        // Makoto's SHADOW CALCULUS draws a "?" heart over an UNDISCOVERED affinity of the aimed element (sprite 0xBB, after the
        // weak / technical / blocked marks; one target only — FUN_140AB6400): "unknown" (Haru, 2026-10-25: "the mark only show
        // when the game do").
        if (!allTargets && element is >= 0 and < 10 && BattleState.EnemyAffinity(t, element) is null
            && ConfidantAbility.Active(ConfidantAbility.ShadowCalculus) == true)
            return "unknown";
        return null;
    }

    /// <summary>The IJKL rows of a unit (Haru, 2026-10-20: "first name, HP, and is the attack I'm pointing at them with weak or
    /// not; second status — down, dizzy; third buffs and debuffs"; J / L read a row's items one by one).</summary>
    internal static List<PanelCursor.Row> Rows(BattleState.Unit u, string? mark = null, bool ammo = false)
    {
        var head = Head(u, mark, ammo);
        var status = Status(u);
        var states = StateItems(u);
        var rows = new List<PanelCursor.Row>
        {
            new($"{string.Join(", ", head)}.", head),
            new(status.Count > 0 ? $"{Capital(string.Join(", ", status))}." : ModWords.Get("bat.no_ailments", "No ailments."), status),
            new(states.Count > 0 ? string.Join(" ", states.Select(s => $"{Capital(s)}.")) : ModWords.Get("bat.no_buffs", "No buffs or debuffs."), states),
        };
        // what an ENEMY looks like, a row only — not said on each target (2026-11-05); before the goals (Haru)
        if (u.IsEnemy && PersonaDescriptions.Row(PersonaDescriptions.Enemy(u.Id)) is { } look) rows.Add(look);
        if (ChallengeRow() is { } challenge) rows.Add(challenge);
        if (BattleGoals.Row() is { } goals) rows.Add(goals);        // the fight's goals and time left, always last
        return rows;
    }

    /// <summary>A Challenge Battle's high score and won rewards as its fight began (<see cref="ChallengeResult"/> notes them): the
    /// result page tells a new high score and a reward won NOW from them. Null outside one.</summary>
    internal static volatile ChallengeStart? ChallengeBegan;
    internal sealed record ChallengeStart(int Id, uint High, IReadOnlySet<int> Won);

    /// <summary>
    /// The Challenge RESULT page as rows (the page draws the mode and level, the high score, the score, and the three rewards with
    /// DONE stamps): 1 "Trial level 10 result. Score 3,515. High score 15,667." · 2 "Rewards. Ember Ring, required score 25,000.
    /// Duke's Coat, required score 15,000, done. …" — a reward won by this run says "won", a beaten high score "New high score".
    /// </summary>
    internal static List<PanelCursor.Row>? ChallengeResultRows()
    {
        if (ChallengeData.Current is not (> 0 and var id) || ChallengeData.Score is not { } score) return null;
        var began = ChallengeBegan is { } b && b.Id == id ? b : null;
        var head = new List<string> { ModWords.Fill("bat.ch.result", "{s1} result", ("s1", ChallengeData.Title(id))), ModWords.Fill("bat.ch.score", "Score {s1}", ("s1", score)) };
        if (began != null && score > began.High) head.Add(ModWords.Fill("bat.ch.new_high", "New high score, was {s1}", ("s1", began.High)));
        else if (ChallengeData.HighScore(id) is { } high) head.Add(ModWords.Fill("bat.ch.high", "High score {s1}", ("s1", high)));
        var rewards = ChallengeData.Rewards(id).Select(r =>
            r.Won && began != null && !began.Won.Contains(r.Index)
                ? ModWords.Fill("bat.ch.reward_won", "{s1}, required score {s2}, won", ("s1", r.Item), ("s2", r.Score)) : ChallengeData.Words(r)).ToList();
        var rows = new List<PanelCursor.Row> { new($"{string.Join(". ", head)}.", head) };
        if (rewards.Count > 0) rows.Add(new(ModWords.Fill("bat.ch.rewards", "Rewards. {s1}.", ("s1", string.Join(". ", rewards))), rewards));
        return rows;
    }

    /// <summary>
    /// A CHALLENGE BATTLE's row (Haru, 2026-10-20: "the points, the number that appears in the battle, as a new row"), what its HUD
    /// draws: the score, the next reward ("REWARD 25,000"), "Win in N action(s) +10,000", the score bonuses, and the round —
    /// "Challenge. Score 808. Next reward at 25,000, Ember Ring. Win in 14 actions for plus 10,000. Wind Attack Score, times 3.
    /// Round 1 of 2." Null outside a Challenge Battle.
    /// </summary>
    internal static PanelCursor.Row? ChallengeRow()
    {
        if (!BattleState.IsChallenge || ChallengeData.Current is not (> 0 and var id)) return null;
        var items = new List<string>();
        if (ChallengeData.Score is { } score)
        {
            items.Add(ModWords.Fill("bat.ch.score", "Score {s1}", ("s1", score)));
            if (ChallengeData.NextReward(id, score) is { } next) items.Add(ModWords.Fill("bat.ch.next", "Next reward at {s1}, {s2}", ("s1", next.Score), ("s2", next.Item)));
        }
        if (ChallengeData.ActionGoal(id) is { } goal && ChallengeData.ActionsUsed(BattleState.Package) is { } used)
            items.Add(used < goal.Actions ? ModWords.Fill("bat.ch.win_in", "Win in {s1} actions for plus {s2}", ("s1", goal.Actions - used), ("s2", goal.Bonus))
                                          : ModWords.Fill("bat.ch.no_actions", "No actions left for the plus {s1}", ("s1", goal.Bonus)));
        items.AddRange(ChallengeData.Bonuses(id));
        int rounds = ChallengeData.Rounds(id).Count;
        if (ChallengeData.Round is { } round && rounds > 0) items.Add(ModWords.Fill("bat.ch.round", "Round {s1}", ("s1", ModWords.Of(round, rounds))));
        return items.Count > 0 ? new(ModWords.Fill("bat.ch.challenge", "Challenge. {s1}.", ("s1", string.Join(". ", items))), items) : null;
    }

    /// <summary>O and ; ' — a party member whole: "Joker, HP 161 of 171, SP 6 of 82, 6 ammo, asleep. Attack up, 3 turns. Charged."</summary>
    internal static string Full(BattleState.Unit u)
    {
        var parts = Head(u, ammo: !u.IsEnemy);
        parts.AddRange(Status(u));
        return $"{string.Join(", ", parts)}." + string.Concat(StateItems(u).Select(s => $" {Capital(s)}."));
    }

    /// <summary>The states as items, with their turns — GUARDING first (Haru, 2026-10-20: "guard doesn't show in the O or ; ' or
    /// the buffs"), then the buffs, debuffs, walls, Charge … (UnitStates).</summary>
    internal static List<string> StateItems(BattleState.Unit u)
    {
        var items = u.States.Items();
        if (u.IsGuarding) items.Insert(0, ModWords.Get("bat.guarding", "guarding"));
        return items;
    }

    /// <summary>The same, short, for a whole line ("guarding, attack up").</summary>
    internal static List<string> StateWords(BattleState.Unit u)
    {
        var words = u.States.Words();
        if (u.IsGuarding) words.Insert(0, ModWords.Get("bat.guarding", "guarding"));
        return words;
    }

    internal static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    /// <summary>
    /// The AILMENTS in datUnit + 0x14, bit by bit as the game's own skill table inflicts them (SKILL.TBL + 0x1C of Agi, Bufu,
    /// Zio, Dazzler, Pulinpa, Evil Touch, Makajama, Famine's Breath, Dormina, Taunt, Ominous Words, Marin Karin — read live
    /// 2026-09-27; Dormina's sleep 0x100 and Evil Touch's fear 0x20 seen landing): burn 0x1 … brainwash 0x800. (0x80000 is
    /// death, 0x100000 down — said on their own.)
    /// </summary>
    private static string[] Ailments => ModWords.List("bat.ailment",
        "burning", "frozen", "shocked", "dizzy", "confused", "afraid", "forgetful", "hungry", "asleep", "enraged", "in despair", "brainwashed");

    /// <summary>PAINTED: bit 0x40000, what The Artist's Grace inflicts (SKILL.TBL + 0x20 of skill 473; also Fake Artist's Grace 369,
    /// Distorted Vanity 629, Removal Potion 553). Live 2026-11-06, Madarame's fight (F9 battle 840): Mona's datUnit + 0x14 went 0 →
    /// 0x40000, the only change, as the picture showed her painted black; the strip's "Now weak to all affinities!" (message 341)
    /// carries her id 3. The game names no such state (its skill help is BLANK): Haru's word, "colored or painted", and the strip's.</summary>
    internal const uint PaintedBit = 0x40000;
    internal const uint AilmentMask = 0xFFF | PaintedBit;

    internal static IEnumerable<string> AilmentWords(uint ailments)
    {
        var words = Ailments;
        for (int b = 0; b < words.Length; b++)
            if ((ailments & (1u << b)) != 0) yield return words[b];
        if ((ailments & PaintedBit) != 0) yield return ModWords.Get("bat.painted", "painted, weak to all affinities");
    }

    /// <summary>The game's abbreviations, spoken ("Light Phys dmg" → "Light Phys damage").</summary>
    internal static string Spoken(string text) => Regex.Replace(text, @"\bdmg\b", "damage");   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
}
