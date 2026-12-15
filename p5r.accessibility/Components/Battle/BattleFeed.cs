using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// WHAT HAPPENED (BATTLE_PLAN §7b, RE_FINDINGS §54), from the elements the battle adds to its Gui list (Gui + 0x28 → list →
/// + 0 first node; node + 0x30 next, + 0x10 element): SkillName (+ 0x28 kind, + 0x2C skill id) = an action starts — its
/// user is the unit whose datUnit + 0x28 acting flag is up; Damage (+ 0x20 display kind: 0 a damage number, 7 a heal
/// number, 2 / 5 the WEAK / resist popup that follows a number; + 0x24 amount; + 0x78 target Unit); MessageUI (+ 0x20 its
/// own copy of the text). As the game shows them: the BANNER the moment it appears ("Agi." · "Pixie attacks." · "Mocking
/// Snowman: Bufu." — a party member's plain Attack has none), then the RESULT when it lands, ~1–2 s later for a spell:
///   "Mocking Snowman took 70 damage. Weak. Knocked down." · several targets: "Mocking Snowman took 50 damage, weak,
///   knocked down. Leafy Old Man took 30 damage." · "Joker took 2 damage." · "Mona recovered 17 HP." (the HP change) ·
///   a support skill's state: "Joker: attack up." · a gun shot's bullets left: "Gallows-Flower took 55 damage. 7 ammo."
/// "Knocked down" / "defeated" = the down / dead bits (or leaving the list) against the state before the action. A party
/// member's action that scored a weakness or a knock-down marks its 1 More (BattleText.OneMoreUser). Unknown popup /
/// banner kinds are logged, not spoken; a hit on a unit the feed never saw is dropped (silence beats "Unknown took…").
/// </summary>
internal unsafe class BattleFeed
{
    private const long SkillNameVtable = 0x14198BD28, MessageUiVtable = 0x14198BD88, DamageVtable = 0x14198BB58;
    private const int NumberDamage = 0, NumberHeal = 7;
    private const int BannerItem = 2;   // a banner's kind: 1 a skill (0 = the plain Attack), 2 an item
    private const long ItemAfterCommandMs = 400;    // an item's banner this soon after a member's command screen is theirs (78 ms measured)
    // Popup kinds seen live: 1 a MISS (no number with it), 2 WEAK, 3 CRITICAL (Mona's Attack on a Corpse Bird), 5 resisted,
    // 6 TECHNICAL (Joker's Attack on a sleeping Night-Walking Warrior) — screenshots 2026-09-27; critical and technical knock
    // down and earn a 1 More like a weakness. 4 NULL (Yusuke's Bufu on a Mocking Snowman, which nulls Ice: 2026-10-24).
    private const int PopupMiss = 1, PopupNull = 4;
    /// <summary>+ 0x24 bits that UnitStates does not word: not a slot (0–18) nor a flag (21–24, 27).</summary>
    private const uint UnnamedStateBits = ~(0x7FFFFu | 1u << UnitStates.Tetrakarn | 1u << UnitStates.Makarakarn | 1u << UnitStates.Charge
        | 1u << UnitStates.Concentrate | 1u << UnitStates.Tetraja);
    /// <summary>The MISS popup's word in the game's language (BTL_MISS.GMD, RE §153).</summary>
    private static string Missed => ScreenWords.Get("battle.popup.missed", "Missed");   // lang: id

    private static readonly Dictionary<int, string> PopupWords = new()
        { [PopupMiss] = "missed", [2] = "weak", [3] = "critical", [5] = "resisted", [6] = "technical" };

    private sealed class Hit
    {
        public nint Unit;
        public readonly List<int> Amounts = new();   // each damage number drawn on it, in order (DamageWords)
        public bool Heal;
        public readonly List<string> Words = new();
    }

    private sealed class Pending
    {
        public bool Banner;                 // started by a SkillName element
        public int Kind, Skill;             // its + 0x28 / + 0x2C
        public BattleState.Unit? User;      // found while the action runs (the acting flag rises just before the banner)
        public readonly List<Hit> Hits = new();
        public readonly List<string> Messages = new();
        public int Misses;                 // MISS popups (no number before them: Agi missed, "Agi. Missed.")
        public readonly List<nint> Nulled = new();   // NULL popups on a known unit ("Mocking Snowman: null.")
        public int Nulls;                  // NULL popups with no unit
        public bool BannerSaid;             // the banner is spoken the moment it shows, the result when it lands
        public bool MultiHit;               // its skill can hit more than once (BattleState.MaxHits): wait for the last hit
        public bool SawActing;              // its user's acting flag was seen up
        public nint BannerElement;          // its SkillName element — the banner leaving the screen ends a flagless action
        public long BannerGoneAt;           // when it was last seen gone (0 while it shows)
        public long StartedAt, LastAt;
        public long ChangedAt;              // when a unit's ailments or states first moved (a support skill's only result)
        public readonly Dictionary<nint, int> HpDrops = new();   // each unit's HP falls during it, one a poll (DamageWords.Taken)
    }

    private readonly Thread _thread;
    // An element is known by its address, class AND content: a new banner or number can land on a freed one's address.
    private readonly HashSet<(nint, long, long)> _elements = new();
    private readonly Dictionary<nint, (int Hp, int Sp, uint Ail, UnitStates States, string Name, int Id, bool IsEnemy)> _before = new();   // by Unit
    private readonly Dictionary<nint, nint> _targets = new();      // by Participate: its action's first target at the baseline
    private readonly Dictionary<nint, int> _ammoSaid = new();                           // by Unit: the bullets last told
    private uint? _scoreTold;                       // a Challenge Battle's score as last told (null: not one, or not read yet)
    private long _scoreMovedAt;                     // when it was seen ahead of the told score with no action pending
    private readonly HashSet<nint> _unknownLogged = new();
    private long _idleMovedAt;                      // when a state was first seen put on with no action pending (Idle)
    private readonly Dictionary<nint, int> _lastSp = new();                             // by Unit pointer, the poll before
    private readonly Dictionary<nint, int> _lastHp = new();                             // by Unit pointer, the poll before
    private readonly Dictionary<nint, long> _actingSince = new();                       // by Unit pointer: when its flag rose
    private Pending? _action;

    internal BattleFeed()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleFeed" };
        _thread.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package == 0)
                {
                    // The battle object is gone: an action still pending cannot be worded right (every unit would
                    // read as "defeated") — drop it; silence beats a wrong line.
                    _action = null;
                    BattleText.ActionInFlight = false;
                    _elements.Clear(); _before.Clear(); _targets.Clear(); _names.Clear(); _unknownLogged.Clear(); _lastSp.Clear(); _lastHp.Clear(); _actingSince.Clear(); _ammoSaid.Clear();
                    _scoreTold = null;
                    _idleMovedAt = 0;
                    continue;
                }
                var roster = new Dictionary<nint, BattleState.Unit>();
                foreach (var u in BattleState.Units(package, enemies: false).Concat(BattleState.Units(package, enemies: true)))
                    roster.TryAdd(u.UnitPtr, u);
                long tick = Environment.TickCount64;
                foreach (var u in roster.Values)
                    if (!u.IsActing) _actingSince.Remove(u.UnitPtr);
                    else _actingSince.TryAdd(u.UnitPtr, tick);
                Scan(BattleState.Gui(package), roster);

                long now = Environment.TickCount64;
                if (_action != null)
                {
                    // HP still MOVING = the action still landing: a multi-hit skill's repeats on one unit can draw the same number, which
                    // the scan takes for the hit before — each fall is counted, and the quiet waits for the last (Make it Rain, 2026-11-11)
                    foreach (var moved in roster.Values)
                        if (_lastHp.TryGetValue(moved.UnitPtr, out int hpWas) && moved.Hp != hpWas)
                        {
                            _action.LastAt = now;
                            if (moved.Hp < hpWas) _action.HpDrops[moved.UnitPtr] = _action.HpDrops.GetValueOrDefault(moved.UnitPtr) + 1;
                        }
                    if (_action.User is null && ActingUser(roster) is { } user) _action.User = user;
                    // The banner as soon as its user is known (the acting flag rises just before it) — 300 ms at most.
                    if (_action.Banner && !_action.BannerSaid && (_action.User != null || now - _action.StartedAt > 300))
                    {
                        SayBanner(_action);
                        // TEMPORARY until the userless "Agi." in a Rush is explained (RE_FINDINGS §56 Open; twice, the last
                        // Jack-o'-Lantern after two fell, no result line after it): what every unit showed at that moment
                        if (_action.User is null)
                            Log($"[BattleFeed] no user for banner kind {_action.Kind} id {_action.Skill} after {now - _action.StartedAt} ms, rush {BattleState.RushOn(BattleState.Gui(package))}: "
                                + string.Join("; ", roster.Values.Select(u => $"{BattleState.Name(u) ?? u.Id.ToString()} {(u.IsEnemy ? "E" : "P")} hp {u.Hp} sp {u.Sp}"
                                    + $"{(_lastSp.TryGetValue(u.UnitPtr, out int was) ? $" (was {was})" : "")}{(u.IsActing ? " ACTING" : "")} acting 0x{u.Acting:X}{(u.IsDead ? " dead" : "")}")));
                    }
                    // The result when the game is done with it: the number, its popup, the HP and the down bit all land in
                    // one poll (Garu on a Succubus, recorder 2026-09-27), so 300 ms of quiet; with no hit yet (the banner comes
                    // ~1–2 s before a spell lands), only once the user's acting flag drops — the game's own end of the action
                    // (CLAUDE.md 13d); 3 s when no flag was seen; 8 s at most.
                    bool said = _action.Hits.Count > 0 || _action.Messages.Count > 0 || _action.Misses > 0
                        || _action.Nulled.Count > 0 || _action.Nulls > 0;
                    bool acting = _action.User is { } u && roster.TryGetValue(u.UnitPtr, out var cur) && cur.IsActing;
                    if (acting) _action.SawActing = true;
                    // Some enemy actions raise no acting flag (a 1 More; the Dog Ghost's Tarukaja): their user is known by the
                    // SP paid, and their effect lands 0.3–0.7 s after the BANNER leaves the screen (Tarukaja: 5 s after it
                    // showed) — so without a flag, the banner gone for 1 s ends it.
                    // A SUPPORT skill has no number: its result is the state it leaves, which can land AFTER its user's flag
                    // drops (Skull's Tarukaja on Joker behind another game, 2026-10-20: "Skull used Tarukaja." and no "Joker:
                    // attack up.") — so with nothing said yet, the action ends 300 ms after a unit's state moved, or once the
                    // banner has been gone 1 s.
                    bool userDone = _action.SawActing && !acting;
                    bool bannerDone = _action.BannerGoneAt > 0 && now - _action.BannerGoneAt > 1000;
                    long quiet = now - _action.LastAt, age = now - _action.StartedAt;
                    if (!said && _action.ChangedAt == 0 && StatusMoved(roster)) _action.ChangedAt = now;
                    bool changeLanded = _action.ChangedAt > 0 && now - _action.ChangedAt > 300;
                    // How long after its last number an action is done. A multi-hit skill's hits come 0.5–0.85 s apart (battle
                    // recordings; Kamoshida's Volleyball Assault, 1–3 hits, was "Panther took 9 damage." then "Panther took 16
                    // damage."): it waits 1 s (an enemy's acting flag cannot end it sooner: not every enemy raises one). A gun's
                    // bullets come 0.1–0.3 s apart.
                    // 8 s with nothing said ends it; once a number came, only the quiet does (a new banner ends it too): Myriad
                    // Truths on a Queen's Necklace landed 7, 8 and 9 s after its banner and the 8 s cap split it into three lines
                    // (test of 2026-10-20). 20 s is the net.
                    long doneAfter = _action.MultiHit ? 1000 : _action.Banner ? 300 : 400;
                    if ((said && quiet > doneAfter) || (!said && changeLanded)
                        || (!said && userDone && quiet > 300 && (bannerDone || _action.BannerElement == 0))
                        || (!said && !_action.SawActing && (bannerDone || (_action.BannerElement == 0 && age > 3000)))
                        || (!said && age > 8000) || age > 20000)
                        Flush(roster);
                }
                if (_action == null) Idle(roster);                      // the state an action starts from
                foreach (var u in roster.Values) { _lastSp[u.UnitPtr] = u.Sp; _lastHp[u.UnitPtr] = u.Hp; }
                PointsLate();
            }
            catch (Exception ex)
            {
                LogError($"[BattleFeed] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>
    /// With no action pending: a state PUT ON a unit since the baseline — an ailment, a buff or debuff, a wall, a flag — is a line
    /// of its own once it has held 300 ms ("Suguru Asmodeus Kamoshida: attack up."). Kamoshida's Libido Boost came with no user
    /// and its attack up landed after the action had ended: never said, while every turn line after it read "attack up"
    /// (2026-10-20). A state running OUT is no line (the turn and target lines drop it). Else the baseline follows the game.
    /// </summary>
    private void Idle(Dictionary<nint, BattleState.Unit> roster)
    {
        var gained = new List<string>();
        bool downedEnemy = false;
        foreach (var u in roster.Values)
        {
            if (!_before.TryGetValue(u.UnitPtr, out var b) || u.IsDead) continue;
            var w = BattleText.AilmentWords(u.Ailments & ~b.Ail & BattleText.AilmentMask).ToList();
            // KNOCKED DOWN after its action was already worded: Shinya's Down Shot (no number, no acting flag) closes 1 s after its
            // banner leaves and the Shadow falls later (2026-10-24: "Down Shot." and no more).
            if (u.IsDown && (b.Ail & BattleState.DownBit) == 0) { w.Insert(0, ModWords.Get("bat.knocked_down", "knocked down")); if (u.IsEnemy) downedEnemy = true; }
            w.AddRange(UnitStates.Changes(b.States, u.States, gainsOnly: true));
            if (w.Count > 0 && BattleState.Name(u) is { } who) gained.Add(ModWords.Fill("bat.who_words", "{s1}: {s2}", ("s1", who), ("s2", string.Join(", ", w))));
        }
        if (gained.Count == 0) { _idleMovedAt = 0; Snapshot(roster); return; }
        long now = Environment.TickCount64;
        if (_idleMovedAt == 0) { _idleMovedAt = now; return; }
        if (now - _idleMovedAt < 300) return;                       // the baseline holds until it is said
        _idleMovedAt = 0;
        // an enemy knocked down by the turn member's action earns its 1 More (BattleCommand: "Joker, 1 More.")
        if (downedEnemy && BattleState.UnitOf((nint)Volatile.Read(ref BattleText.TurnMember)) is { IsEnemy: false } member)
            Volatile.Write(ref BattleText.OneMoreUser, (long)member.Participate);
        Speech.SayFeedAsync(string.Join(". ", gained) + ".");
        Snapshot(roster);
    }

    // A unit's name, decoded once per unit and id (the snapshot ran BattleState.Name for every unit on every 40 ms poll — full
    // review, 2026-10-26); only a name that read is kept, so an unreadable one is asked again.
    private readonly Dictionary<nint, (int Id, bool Disaster, string Name)> _names = new();

    private string NameOf(BattleState.Unit u)
    {
        if (_names.TryGetValue(u.UnitPtr, out var n) && n.Id == u.Id && n.Disaster == u.IsDisaster) return n.Name;
        if (BattleState.Name(u) is not { } name) return ModWords.Get("bat.unknown_name", "Unknown");
        _names[u.UnitPtr] = (u.Id, u.IsDisaster, name);
        return name;
    }

    private void Snapshot(Dictionary<nint, BattleState.Unit> roster)
    {
        foreach (var u in roster.Values)
        {
            _before[u.UnitPtr] = (u.Hp, u.Sp, u.Ailments, u.States, NameOf(u), u.Id, u.IsEnemy);
            _targets[u.Participate] = BattleState.FirstTarget(u.Participate);
            if (u.Ammo >= 0) _ammoSaid.TryAdd(u.UnitPtr, u.Ammo);
        }
    }

    /// <summary>"Plus 156 points" when a Challenge Battle's score rose since it was last told (and remember it), else null.</summary>
    private string? Points()
    {
        if (!BattleState.IsChallenge || ChallengeData.Score is not { } score) { _scoreTold = null; return null; }
        if (_scoreTold is not { } told) { _scoreTold = score; return null; }
        _scoreTold = score;
        return score > told ? ModWords.Fill("bat.plus_points", "Plus {s1} points", ("s1", score - told)) : null;
    }

    /// <summary>A score that rose with no action to word it (it landed after the action's line, or came without one): its own line
    /// once it has held 0.6 s. The first reading in a battle only sets the baseline.</summary>
    private void PointsLate()
    {
        if (_action != null || !BattleState.IsChallenge || ChallengeData.Score is not { } score) return;
        // the result page states the final score itself (a "win within N actions" bonus lands there): no line of its own
        if (BattleState.ChallengeEnded(BattleState.Package)) { _scoreTold = score; _scoreMovedAt = 0; return; }
        if (_scoreTold is not { } told) { _scoreTold = score; return; }
        // A score that FELL is the new fight's reset: the challenge block keeps the last run's score (3,192) for the first
        // seconds of the next battle, then 0 (watched 2026-10-20) — follow it, or the first gain is swallowed (session review).
        if (score <= told) { _scoreTold = score; _scoreMovedAt = 0; return; }
        long now = Environment.TickCount64;
        if (_scoreMovedAt == 0) { _scoreMovedAt = now; return; }
        if (now - _scoreMovedAt < 600) return;
        _scoreMovedAt = 0;
        if (Points() is { } points) Speech.SayFeedAsync(points + ".");
    }

    /// <summary>A unit gained something Flush would WORD since the action's start: an ailment, a slot's value (not its turns), a
    /// flag. A flag LOST does not count (session review, 2026-10-20): a Charge spent as its attack runs would have ended the
    /// action before its hits landed.</summary>
    private bool StatusMoved(Dictionary<nint, BattleState.Unit> roster) =>
        roster.Values.Any(u => _before.TryGetValue(u.UnitPtr, out var b) && !u.IsDead
            && ((u.Ailments & ~b.Ail & (BattleText.AilmentMask | BattleState.DownBit)) != 0       // (down: a Down Shot's only result)
                || u.States.Values != b.States.Values || u.States.ValuesHigh != b.States.ValuesHigh
                || (u.States.Flags & ~b.States.Flags & ~0x7FFFFu) != 0));

    private void Scan(nint gui, Dictionary<nint, BattleState.Unit> roster)
    {
        nint list = 0, node = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x28, &list, 8) || list < 0x10000 || !TryReadRaw(list, &node, 8)) return;
        var now = new HashSet<(nint, long, long)>();
        for (int n = 0; node >= 0x10000 && n < 64; n++)
        {
            nint el = 0, next = 0;
            long vtable = 0;
            if (!TryReadRaw(node + 0x10, &el, 8) || !TryReadRaw(node + 0x30, &next, 8)) break;
            node = next;
            if (el < 0x10000 || !TryReadRaw(el, &vtable, 8)) continue;
            if (vtable != SkillNameVtable && vtable != MessageUiVtable && vtable != DamageVtable) continue;
            long sig = 0;                                           // banner: kind / id · number: kind / amount / target · text: pointer
            if (vtable == MessageUiVtable) TryReadRaw(el + 0x20, &sig, 8);
            else
            {
                long a = 0, b = 0;
                TryReadRaw(el + (vtable == SkillNameVtable ? 0x28 : 0x20), &a, 8);
                if (vtable == DamageVtable) TryReadRaw(el + 0x78, &b, 8);
                sig = a ^ (b << 1);
            }
            var key = (el, vtable, sig);
            now.Add(key);
            if (_elements.Contains(key)) continue;
            OnNew(el, vtable, roster);
        }
        _elements.Clear();
        _elements.UnionWith(now);
        if (_action is { BannerElement: not 0 } pending)
        {
            bool shown = now.Any(k => k.Item1 == pending.BannerElement && k.Item2 == SkillNameVtable);
            if (shown) pending.BannerGoneAt = 0;
            else if (pending.BannerGoneAt == 0) pending.BannerGoneAt = Environment.TickCount64;
        }
    }

    private void OnNew(nint el, long vtable, Dictionary<nint, BattleState.Unit> roster)
    {
        long now = Environment.TickCount64;
        if (vtable == SkillNameVtable)
        {
            int kind = 0, id = 0;
            if (!TryReadRaw(el + 0x28, &kind, 4) || !TryReadRaw(el + 0x2C, &id, 4)) return;
            if (_action != null) { Flush(roster); Snapshot(roster); }   // this action starts from the state NOW
            _action = new Pending { Banner = true, Kind = kind, Skill = id, StartedAt = now, LastAt = now, BannerElement = el,
                                    MultiHit = kind == 1 && BattleState.MaxHits(id) > 1 };
            _action.User = UserOf(roster);
            // An ITEM raises no acting flag and pays no SP (Freeze Spray, Palace 2026-10-19: every unit's flags 0): it is the turn
            // member's when their command screen was up a moment ago — an enemy's item comes after its own long turn.
            long sinceCommand = now - Volatile.Read(ref BattleText.CommandSeenAt);
            if (_action.User is null && kind == BannerItem && sinceCommand < ItemAfterCommandMs)
                _action.User = BattleState.UnitOf((nint)Volatile.Read(ref BattleText.TurnMember));
            BattleText.ActionInFlight = true;
            Volatile.Write(ref BattleText.OneMoreUser, 0);
            Interlocked.Increment(ref BattleText.Actions);
            if (_action.User != null) SayBanner(_action);
            // speak FIRST, log after (the logger can block ~190 ms; the session review, 2026-10-19)
            if (kind is not (1 or BannerItem)) Log($"[BattleFeed] banner kind {kind} id {id} — not worded yet");
            else if (kind == BannerItem)
                Log($"[BattleFeed] item banner 0x{id:X}: {ItemText.ItemName(id) ?? "no name"}, {sinceCommand} ms after a command screen, user {(_action.User is { } iu ? BattleState.Name(iu) : "none")}");
            return;
        }

        if (_action == null)
        {
            // A hit with no banner (a gun shot, a counter, the All-Out) is an action of its own: its 1 More starts unearned, and
            // the command screen (or the gun's aim) that comes back after it is a new step for BattleCommand.
            _action = new Pending { StartedAt = now };
            Volatile.Write(ref BattleText.OneMoreUser, 0);
            Interlocked.Increment(ref BattleText.Actions);
        }
        _action.LastAt = now;
        BattleText.ActionInFlight = true;
        if (vtable == MessageUiVtable)
        {
            nint text = 0;
            if (TryReadRaw(el + 0x20, &text, 8) && text >= 0x10000 && ItemText.Decode(text, 0x100) is { Length: > 0 } s)
                _action.Messages.Add(s);
            return;
        }

        int display = 0, amount = 0;
        nint target = 0;
        if (!TryReadRaw(el + 0x20, &display, 4) || !TryReadRaw(el + 0x24, &amount, 4) || !TryReadRaw(el + 0x78, &target, 8)) return;
        nint victim = target;                                       // (a lambda cannot capture a local whose address was taken)
        if (display is NumberDamage or NumberHeal && victim >= 0x10000)
        {
            var hit = _action.Hits.FirstOrDefault(h => h.Unit == victim);
            if (hit == null) { hit = new Hit { Unit = victim }; _action.Hits.Add(hit); }
            if (display == NumberHeal) hit.Heal = true; else hit.Amounts.Add(amount);
        }
        else if (display == PopupNull)
        {
            // NULL draws no number: its unit is its own + 0x78 when the game gives one, else it is only counted.
            if (victim >= 0x10000) { if (!_action.Nulled.Contains(victim)) _action.Nulled.Add(victim); }
            else _action.Nulls++;
        }
        else if (PopupWords.TryGetValue(display, out var word))
        {
            // A popup carries no target (+ 0x78 is null): it belongs to the number drawn just before it — a MISS has none.
            var last = _action.Hits.LastOrDefault();
            if (last != null && display != PopupMiss) { if (!last.Words.Contains(word)) last.Words.Add(word); }
            else if (display == PopupMiss) _action.Misses++;
        }
        else Log($"[BattleFeed] display kind {display} amount {amount} — not worded yet");
    }

    /// <summary>Who uses the skill whose banner just showed: the unit with its acting flag up — or, when none is (an enemy's
    /// 1 More: the Leafy Old Man's Sukunda came 330 ms after its flag dropped from the Bufu before it, and no flag rose), the
    /// one unit whose SP dropped in this very poll: the cost is paid as the banner shows (SP 89 → 81 with Sukunda, 93 → 89
    /// with Bufu — recorder, 2026-09-27).</summary>
    private BattleState.Unit? UserOf(Dictionary<nint, BattleState.Unit> roster)
    {
        if (ActingUser(roster) is { } acting) return acting;
        var paid = roster.Values.Where(u => _lastSp.TryGetValue(u.UnitPtr, out int sp) && u.Sp < sp).ToList();
        return paid.Count == 1 ? paid[0] : null;
    }

    /// <summary>The unit whose acting flag rose LAST: a frightened Skull kept his up for 20 s, and the Dog Ghost's Giant Slice
    /// was named his.</summary>
    private BattleState.Unit? ActingUser(Dictionary<nint, BattleState.Unit> roster)
    {
        var acting = roster.Values.Where(u => u.IsActing).OrderByDescending(u => _actingSince.GetValueOrDefault(u.UnitPtr)).ToList();
        return acting.Count > 0 ? acting[0] : null;
    }

    private void Flush(Dictionary<nint, BattleState.Unit> roster)
    {
        var action = _action!;
        _action = null;
        _idleMovedAt = 0;                                           // the action words what moved during it
        var sentences = new List<string>();
        var defeats = new List<string>();                           // the looks of the bosses this action killed
        bool scored = false, downWithoutHit = false;
        // What the action did besides its numbers — ailments gained, states raised, lowered or put up: a buff, a debuff, a wall,
        // Charge or an ailment has no number of its own ("Dormina." … "Night-Walking Warrior: asleep."; "Tarukaja." … "Panther:
        // attack up."; "Charge." … "Skull: charged.").
        var status = new Dictionary<nint, List<string>>();
        // SP restored draws no number of its own (Soma: "Mona recovered 32 HP." and not a word of SP — Haru, 2026-10-20): the SP
        // each unit gained during the action joins its heal ("recovered 32 HP and 20 SP"), or is its own ("recovered 50 SP").
        var spGained = new Dictionary<nint, int>();
        string? unnamed = null;                                     // logged after the line is spoken
        foreach (var u in roster.Values)
        {
            if (!_before.TryGetValue(u.UnitPtr, out var b) || u.IsDead) continue;
            if (u.Sp > b.Sp) spGained[u.UnitPtr] = u.Sp - b.Sp;
            var w = BattleText.AilmentWords(u.Ailments & ~b.Ail & BattleText.AilmentMask).ToList();
            // KNOCKED DOWN with no number drawn on it (Shinya's Down Shot: "Down Shot. Mocking Snowman: knocked down." — a hit's own
            // line says it otherwise); an enemy knocked down by a party member's action earns its 1 More like a weakness.
            if (u.IsDown && (b.Ail & BattleState.DownBit) == 0 && action.Hits.All(h => h.Unit != u.UnitPtr))
            {
                w.Insert(0, ModWords.Get("bat.knocked_down", "knocked down"));
                if (u.IsEnemy) scored = downWithoutHit = true;
            }
            w.AddRange(UnitStates.Changes(b.States, u.States));
            // A state bit no slot or flag names (+ 0x24 bits 19, 20, 25, 26, 28–31): named by the skill that set it.
            if ((u.States.Flags & ~b.States.Flags & UnnamedStateBits) != 0 && action.Skill > 0
                && ItemText.Name(ItemText.SectionSkill, action.Skill) is { } effect)
            {
                w.Add(effect);
                unnamed = $"[BattleFeed] state bits 0x{u.States.Flags & ~b.States.Flags & UnnamedStateBits:X} from skill {action.Skill} ({effect}) — named by the skill";   // lang: id (logged)
            }
            if (w.Count > 0) status[u.UnitPtr] = w;
        }
        foreach (var hit in action.Hits)
        {
            bool known = _before.TryGetValue(hit.Unit, out var was);
            bool present = roster.TryGetValue(hit.Unit, out var now);
            if (!known && !present)
            {
                if (_unknownLogged.Add(hit.Unit)) Log($"[BattleFeed] a hit on an unknown unit {hit.Unit:X} — not spoken");
                continue;
            }
            string name = (present ? BattleState.Name(now) : null) ?? was.Name ?? ModWords.Get("bat.unknown_name", "Unknown");
            var words = new List<string>();
            if (hit.Heal)
            {
                int gained = present && known ? now.Hp - was.Hp : 0;
                spGained.Remove(hit.Unit, out int sp);
                if (gained <= 0 && sp <= 0) continue;
                words.Add(ModWords.Fill("bat.recovered", "{s1} recovered {s2}", ("s1", name), ("s2", Recovered(gained, sp))));
                if (status.Remove(hit.Unit, out var healed)) words.AddRange(healed);
            }
            else
            {
                // a skill's hits each their number ("441 and 869"); a bannerless hit (the gun's bullets) draws a running total; HP lost
                // beyond the numbers = repeats drawn with the same number ("126 damage in 7 hits")
                bool died = !present || now.IsDead;
                // not for the action's own USER: its HP cost (a physical skill, paid at the banner) is no hit — a counter on it would
                // read cost + damage (review, 2026-11-11); its numbers stand
                bool user = action.User is { } by && by.UnitPtr == hit.Unit;
                int hpLost = present && known && !user ? was.Hp - now.Hp : 0;
                words.Add(ModWords.Fill("bat.took", "{s1} took {s2}", ("s1", name), ("s2", DamageWords.Taken(hit.Amounts, !action.Banner, hpLost, action.HpDrops.GetValueOrDefault(hit.Unit), died))));
                words.AddRange(hit.Words.Select(BattleText.Drawn));   // the ids stay English for the test below
                bool down = present && known && now.IsDown && (was.Ail & BattleState.DownBit) == 0;
                if (down) words.Add(ModWords.Get("bat.knocked_down", "knocked down"));
                if (!present || now.IsDead)
                {
                    words.Add(ModWords.Get("bat.defeated", "defeated"));
                    // a boss's DEATH plays a short animation of its own: its look after the line (skill_looks.txt "defeat:<unit>")
                    int id = present ? now.Id : known ? was.Id : 0;
                    if ((present ? now.IsEnemy : known && was.IsEnemy) && Describe.SkillLooks.Defeat(id) is { } death) defeats.Add(death);
                }
                if (status.Remove(hit.Unit, out var more)) words.AddRange(more);
                if (down || hit.Words.Contains("weak") || hit.Words.Contains("critical") || hit.Words.Contains("technical")) scored = true;   // lang: mod text
            }
            sentences.Add(action.Hits.Count == 1
                ? string.Join(". ", words.Select(Capital))
                : string.Join(", ", words));
        }
        // A gun shot has no banner and often no acting flag: one that hit only enemies is the turn member's (BattleText.TurnMember).
        // So is a Down Shot's: its banner raises no acting flag, and its only result is the enemy knocked down (2026-10-24).
        var scorer = action.User ?? ((!action.Banner && action.Hits.Count > 0
            && action.Hits.All(h => roster.TryGetValue(h.Unit, out var u) && u.IsEnemy)) || downWithoutHit && action.Hits.Count == 0
            ? BattleState.UnitOf((nint)Volatile.Read(ref BattleText.TurnMember)) : null);
        if (scored && scorer is { IsEnemy: false } member) Volatile.Write(ref BattleText.OneMoreUser, (long)member.Participate);
        foreach (var (unit, sp) in spGained)                      // SP with no HP number (Snuff Soul, a Soma on a full-HP member)
            if (roster.TryGetValue(unit, out var u) && BattleState.Name(u) is { } who)
            {
                string restored = ModWords.Fill("bat.recovered", "{s1} recovered {s2}", ("s1", who), ("s2", $"{sp} {ScreenWords.Sp}"));
                if (status.Remove(unit, out var more)) restored += ", " + string.Join(", ", more);
                sentences.Add(restored);
            }
        foreach (var (unit, words) in status)
            if (roster.TryGetValue(unit, out var u) && BattleState.Name(u) is { } who) sentences.Add(ModWords.Fill("bat.who_words", "{s1}: {s2}", ("s1", who), ("s2", string.Join(", ", words))));
        bool nullSaid = false;
        foreach (var unit in action.Nulled)                       // (a unit the feed never saw: the bare "Null", never "Unknown")
            if ((roster.TryGetValue(unit, out var n) ? BattleState.Name(n) : _before.TryGetValue(unit, out var b) ? b.Name : null) is { } nulledBy)
            { sentences.Add(ModWords.Fill("bat.nulled", "{s1}: null", ("s1", nulledBy))); nullSaid = true; }
        // One NULL and no number from a member's action: the one unit it aimed at (BattleText.LastAimed) — its target.
        if (!nullSaid && action.Nulls == 1 && action.Nulled.Count == 0 && action.Hits.Count == 0 && action.User is { IsEnemy: false }
            && BattleText.LastAimed is { } aimed
            && roster.Values.FirstOrDefault(r => r.Participate == aimed.Participate) is { IsEnemy: true } target
            && BattleState.Name(target) is { } targetName)
        { sentences.Add(ModWords.Fill("bat.nulled", "{s1}: null", ("s1", targetName))); nullSaid = true; }
        if (!nullSaid && (action.Nulls > 0 || action.Nulled.Count > 0)) sentences.Add(ModWords.Get("bat.null", "Null"));
        if (action.Misses > 0) sentences.Add(MissedLine(action, roster));
        // A gun shot: the bullets left, after every shot (Haru, 2026-10-20: "you can shoot more than once — whenever you shoot
        // you hear 3 ammo"). The aim stays open between shots; the count is the member's own (datUnit + 0x294).
        foreach (var u in roster.Values)
            if (u.Ammo >= 0 && _ammoSaid.TryGetValue(u.UnitPtr, out int told) && u.Ammo != told)
            {
                _ammoSaid[u.UnitPtr] = u.Ammo;
                if (u.Ammo < told) sentences.Add(BattleText.Ammo(u.Ammo));
            }
        // A Challenge Battle: the points the action scored (Haru, 2026-10-20: "when it increases say the increase amount — Joker
        // used Agi, hits for x damage + y"). The gains already carry the score bonuses (Mona's Garu: 52 damage, + 156 for Wind × 3).
        if (Points() is { } points) sentences.Add(points);
        bool look = false;
        string line = string.Join(" ", new[] { action.BannerSaid ? "" : Prefix(action, out look), sentences.Count > 0 ? string.Join(". ", sentences) + "." : "" }
            .Where(s => s.Length > 0));
        if (line.Length > 0) Speech.SayFeedAsync(line, look ? LookGraceMs : 3500L);
        foreach (string death in defeats) Speech.SayFeedAsync(death);
        foreach (var m in action.Messages) Speech.SayFeedAsync(m);
        if (unnamed != null) Log(unnamed);
        BattleText.ActionInFlight = false;
        Snapshot(roster);                                           // the worded state is the next action's baseline
    }

    /// <summary>The banner the moment the game shows it (Haru, 2026-09-27: "read the skill the first time it is used, then
    /// the damage when it appears") — the result follows as its own line when it lands, ~1–2 s later for a spell.</summary>
    private static void SayBanner(Pending action)
    {
        action.BannerSaid = true;
        if (Prefix(action, out bool look) is { Length: > 0 } banner) Speech.SayFeedAsync(banner, look ? LookGraceMs : 3500L);
    }

    /// <summary>How long a skill line WITH its description holds the next battle line (the damage, the turn): its own length's
    /// grace, up to 12 s, as the All-Out's description - else the damage of a fast skill cut the description (Cross Slash's landed
    /// 3.6 s after its line; Haru, 2026-12-01: "if something cut they won't read?"). The player's own keys still cut it.</summary>
    private const long LookGraceMs = 12000L;

    /// <summary>"Missed Pixie" — a MISS popup carries no target (+ 0x78 null), so in a line that HIT others the missed ones are
    /// the units of the hit side that stood before it and took no number: named only when there are exactly as many of them as
    /// MISS popups (a Null or a Repel also draws no number); otherwise the bare "Missed". With no hit at all the misses were on
    /// the user's foes: named when only one of them stands (Joker's Myriad Truths on the lone Vulture, test of 2026-10-20).</summary>
    private string MissedLine(Pending action, Dictionary<nint, BattleState.Unit> roster)
    {
        if (action.Hits.Count == 0)
        {
            var user = action.User ?? (!action.Banner ? BattleState.UnitOf((nint)Volatile.Read(ref BattleText.TurnMember)) : null);
            if (user is not { } by)
                return action.Misses == 1 && action.Nulls == 0 && action.Nulled.Count == 0
                    && action.Banner && action.Kind == 1 && BattleState.SingleTarget(action.Skill)
                    && MovedTarget(roster) is { } lone && BattleState.Name(lone) is { } loneName ? Missed + " " + loneName : Missed;
            var foes = roster.Values.Where(u => u.IsEnemy != by.IsEnemy && !u.IsDead && (!u.IsEnemy || u.IsCombatant)).ToList();
            if (foes.Count == 1 && BattleState.Name(foes[0]) is { } name) return Missed + " " + name;
            // ONE miss among several foes: the user's own first target (Haru, 2026-10-25: "the battle miss text" — an enemy's
            // single attack on one of four was a bare "Missed"). Only when that MISS is the action's ONLY result: a Mabufu that
            // missed one and was nulled by the rest drew no number either, and its first target need not be the one missed.
            if (action.Misses == 1 && action.Nulls == 0 && action.Nulled.Count == 0
                && BattleState.FirstTarget(by.Participate) is var dat and not 0
                && foes.FirstOrDefault(f => f.Dat == dat) is { Dat: not 0 } aimed && BattleState.Name(aimed) is { } aimedName)
                return Missed + " " + aimedName;
            return Missed;
        }
        var sides = action.Hits.Select(h => roster.TryGetValue(h.Unit, out var u) ? (bool?)u.IsEnemy : null).Distinct().ToList();
        if (sides.Count != 1 || sides[0] is not bool enemies) return Missed;
        var missed = roster.Values.Where(u => u.IsEnemy == enemies && !u.IsDead && _before.ContainsKey(u.UnitPtr)
            && action.Hits.All(h => h.Unit != u.UnitPtr)).ToList();
        if (missed.Count != action.Misses) return Missed;
        return Missed + " " + string.Join(ModWords.Get("nav.fn.and", " and "), missed.Select(u => BattleState.Name(u) ?? ModWords.Get("bat.unknown_name", "Unknown")));
    }

    /// <summary>The unit an action's lone MISS was on when its user is unknown — a flagless enemy action that paid no SP (the
    /// Bringer of Misfortune's Taunt on the party said a bare "Missed.", Haru 2026-11-04): a unit's first target is written as its
    /// action starts (<see cref="BattleState.FirstTarget"/>), so the ONE unit whose target moved since the baseline acted, and its
    /// new target is the unit missed. Only for a skill that aims at ONE unit (<see cref="BattleState.SingleTarget"/>: a skill on
    /// several has its own first target, not the one missed — review, 2026-11-05) and when nothing else moved anywhere (an ailment
    /// or a state put on); else null — the bare "Missed".</summary>
    private BattleState.Unit? MovedTarget(Dictionary<nint, BattleState.Unit> roster)
    {
        nint moved = 0;
        int count = 0;
        foreach (var u in roster.Values)
        {
            if (_before.TryGetValue(u.UnitPtr, out var b)
                && (u.Ailments != b.Ail || u.States.Flags != b.States.Flags || u.States.Values != b.States.Values)) return null;
            nint now = BattleState.FirstTarget(u.Participate);
            if (now != 0 && _targets.TryGetValue(u.Participate, out nint was) && was != now) { moved = now; count++; }
        }
        if (count != 1) return null;
        foreach (var u in roster.Values)
            if (u.Dat == moved && !u.IsDead) return u;
        return null;
    }

    /// <summary>Who did what, for party and enemies alike (Haru, 2026-09-27: "Joker used Agi, Skull used Zio"): "Joker used Agi."
    /// · "Leafy Old Man used Bufu." · "Joker attacks." (the measured plain Attack: kind 1, skill 0) · "Joker used Air Cannon."
    /// (kind 2 = an ITEM, its id the item's own: 0x302A Air Cannon, 0x302C Stun Gun — Haru's log, 2026-10-18) · with no user
    /// found, the skill or item alone ("Agi.") — an unmeasured banner kind says just who acted.</summary>
    /// <param name="look">True when the skill's description was added (its line then holds the next one longer).</param>
    private static string Prefix(Pending a, out bool look)
    {
        look = false;
        if (!a.Banner) return "";
        string? skill = a.Kind == 1 && a.Skill > 0 ? ItemText.Name(ItemText.SectionSkill, a.Skill)
                      : a.Kind == BannerItem && a.Skill > 0 ? ItemText.ItemName(a.Skill) : null;
        bool plainAttack = a.Kind == 1 && a.Skill == 0;
        string? who = a.User is { } user ? BattleState.Name(user) : null;
        string banner = who is null ? skill is null ? "" : Sentence(skill)
                      : skill != null ? Sentence(ModWords.Fill("bat.used", "{s1} used {s2}", ("s1", who), ("s2", skill)))
                      : plainAttack ? ModWords.Fill("bat.attacks", "{s1} attacks.", ("s1", who)) : $"{who}.";
        // a skill's look after its banner, whoever uses it - a boss's own, a Persona's signature, a Severe / Colossal one
        // (skill_looks.txt; Haru, 2026-11-29 / 30)
        if (!(a.Kind == 1 && a.Skill > 0 && skill != null)) return banner;
        string said = Describe.SkillLooks.After(banner, a.Skill);
        look = said.Length > banner.Length;
        return said;
    }

    /// <summary>A skill named with its own mark keeps it: "Explosion!" (a Disaster Shadow's, id 653), not "Explosion!.".</summary>
    private static string Sentence(string s) => s.EndsWith('!') || s.EndsWith('?') || s.EndsWith('.') ? s : s + ".";

    private static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    /// <summary>"32 HP and 20 SP" · "32 HP" · "20 SP".</summary>
    private static string Recovered(int hp, int sp) => hp > 0 && sp > 0 ? $"{hp} {ScreenWords.Hp}{ModWords.Get("nav.fn.and", " and ")}{sp} {ScreenWords.Sp}" : hp > 0 ? $"{hp} {ScreenWords.Hp}" : $"{sp} {ScreenWords.Sp}";
}
