using System.Runtime.InteropServices;
using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// TYCOON, the Thieves Den's card game (Play Area, "Play Tycoon"; plan database\plans\2026-10-22-tycoon.md, RE_FINDINGS §100) —
/// the table was silent. Haru's ruling for minigames holds: INFORM, never assist. Task <c>DAIFUGOU</c> (update FUN_1414578E0,
/// CALL_DAIFUGOU 0x141189820); one task holds every game played in a row. Its work, measured live over two logged games on
/// 2026-10-22:
///   + 0x0C int the STEP: 34 the card exchange (37 … 40 its swap), 41 / 43 a turn starts, 42 the table is cleared, 44 the
///   player's turn with nothing playable ("I don't have any cards I can play. Pass"), 45 a turn's choice, 46 the "I'll pass."
///   bubble, 52 … 56 / 60 a play's animation, 57 a player goes out, 61 … 64 the round's end, 65 the round's RESULT ("Continue"),
///   66 the game's final result ("End"), 70 the winner's line (read by the dialogue hook), 17 / 20 / 30 / 31 the next game's
///   difficulty and opening lines
///   + 0x2C int the ROUND (1–3) · + 0x48 + seat × 4 int the rank the seat FINISHED this round (5 = still playing; then the
///   title, below) · + 0x58 int the final place (1-based, on the final result) · + 0x60 int the position in the play ORDER, int[4]
///   at + 0x64 (the seats from the round's starter: [3, 0, 1, 2] when Ryuji the Beggar starts) — the seat whose turn it is =
///   order[position] · + 0x7C int why the table clears: 2 = an 8 Stop, 1 = everyone passed · + 0x88 int the TURNS taken this
///   round (one more as each turn ends, an 8 Stop's leader too; a seat that is out is skipped without one)
///   + 0x90 + seat × 0xB8 the SEAT (0 the player, 1 2 3 the others clockwise as drawn): + 0x00 int the TITLE from the last round
///   (0 Beggar, 1 Poor, 2 Commoner, 3 Rich, 4 Tycoon), + 0x04 int the party id (1 Joker, 4 Ann, 3 Morgana, 2 Ryuji), + 0x08 int
///   the cards left, + 0x10 the HAND: (int rank, int suit) pairs weakest first (<see cref="TycoonCards"/>), + 0x84 int the POINTS
///   (Tycoon 30, Rich 20, Poor 10, Beggar 0 a round)
///   + 0x55C int the cards on the TABLE · + 0x588 int the cards to give in the exchange · + 0x590 int the hand CURSOR (it skips
///   the cards that cannot be played) · + 0x5D4 + card byte SELECTED · + 0x5E2 + card byte PLAYABLE (not dimmed)
/// What is said: the others' moves as they happen, QUEUED so nothing is lost ("Ann plays a pair of 4s." / "Morgana passes." /
/// "8 Stop. Table cleared." / "Ryuji is out: Rich."), "Your turn." with the card under the cursor, the cursor and the selection
/// (interrupting), the exchange (the line the game draws as art: "The Beggar is Ryuji. I need to give up 2 cards."; then what
/// was given and taken), each round's result and the game's. I J K L: the hand grouped, the table, each seat, the round, the keys.
/// The opponents' remarks are voiced and drawn as bubbles the mod does not read (FGU_MAIN_SERIF*.BMD; not yet located live).
/// </summary>
internal sealed unsafe class Tycoon
{
    private const string TaskName = "DAIFUGOU";
    private const int Read = 0x5F0, Seats = 4, MaxCards = 14, Rounds = 3, Me = 0, StillPlaying = 5;
    private const int OffStep = 0x0C, OffRound = 0x2C, OffFinish = 0x48, OffFinalPlace = 0x58, OffPosition = 0x60, OffOrder = 0x64,
                      OffClearReason = 0x7C, OffTurns = 0x88, OffSeats = 0x90, SeatStride = 0xB8;
    private const int SeatTitle = 0x00, SeatParty = 0x04, SeatCount = 0x08, SeatHand = 0x10, SeatPoints = 0x84;
    private const int OffTableCount = 0x55C, OffToGive = 0x588, OffCursor = 0x590, OffSelected = 0x5D4, OffPlayable = 0x5E2;
    private const int StepExchange = 34, StepClear = 42, StepNothing = 44, StepChoose = 45, StepPassBubble = 46, StepResult = 65,
                      StepFinal = 66, ClearEightStop = 2, TitleTycoon = 4, TitleBeggar = 0, TitleRich = 3, TitlePoor = 1;
    private const int StepInfo = 17, StepMenu = 20, StepChallenges = 22, StepRecords = 23, FirstGameStep = 32, LastGameStep = 70;
    // + 0x30 the table's FLAGS: 1 = this turn LEADS a cleared table, 2 = the player's 8 Stop, 8 = a Revolution in effect,
    // 0x80 an opponent's turn, 0x400 a Revolution being played (measured 2026-10-22: Ann's four 4s, 1 -> 0x401 -> 8)
    private const int OffFlags = 0x30, FlagLead = 0x1, FlagRevolution = 0x8, FlagRevolutionPlayed = 0x400;
    // the RULES card (Ctrl): its own step; the step it returns to is kept at + 0x10. Its text is art, off the screen.
    private const int StepRules = 51;
    // the menus' left / right (A / D and the arrows by default; read live, 2026-10-22): the hand's cursor keys
    private const int CursorLeft = 13, CursorRight = 14;
    private static readonly (string Name, string Text)[] Rules =
    {
        ("Revolution", "When four of a kind is played, card strength is inverted until the end of round."),
        ("Counter Revolution", "Card strength can be reverted to normal by playing another four of a kind."),
        ("Joker", "This card can be played as any number card and also beats almost any number."),
        ("3-Spade Reversal", "The 3 of Spades is the only card that beats a Joker."),
        ("8 Stop", "When an 8 card is played, the current turn is ended."),
        ("Bankrupt", "If a player reaches Tycoon but loses it in a following round, they are demoted to the lowest rank and out of the round."),
    };
    // the PC-wide records (like the rest of the Den): the challenges' DONE bits (bit = challenge + 1), the finishes by
    // difficulty (int[3][4]: Tycoon, Rich, Poor, Beggar); the challenges' rewards are the exe's own table (index = challenge + 1)
    private const int ChallengeDone = 0x28DF228, RecordTable = 0x28DF128, ChallengeRewards = 0x199B0C0, ChallengeCount = 21;
    private const int MessageSlots = 0x2952E78, SlotCount = 0x40;
    // The menu's rows as the exe holds them (one block a language, RE §153); "Change Opponents" (row 1) is on the menu only once
    // unlocked (FGUREWARD.BMD MSG_MENBER "You may now Change Opponents."): five rows before, six after - live in a French test game,
    // 2026-12-12, where the mod had been silent on the six-row menu.
    private static readonly string[] MenuRows = { "Play Tycoon", "Change Opponents", "Challenges", "Records", "Tutorials", "Quit" };
    private static string MenuRow(int index) => ScreenWords.Get($"tycoon.menu.{index}", MenuRows[index]);
    private static readonly string[] Difficulties = { "Let's keep it casual.", "Let's play seriously.", "Let's play a cutthroat game." };
    /// <summary>A difficulty in the game's own words (TUTORIAL_MENU.BF SEL_001; RE §153).</summary>
    private static string Difficulty(int d) => ScreenWords.Get($"tycoon.difficulty.{d}", Difficulties[d]);
    private static readonly byte[] RewardFile = System.Text.Encoding.ASCII.GetBytes("reward_title\0");

    private readonly byte[] _buf = new byte[Read];
    private readonly List<(int Rank, int Suit)>[] _hands = { new(), new(), new(), new() };
    private readonly int[] _counts = new int[Seats], _finish = new int[Seats];
    private readonly bool[] _played = new bool[Seats];
    private readonly byte[] _selected = new byte[MaxCards];
    private nint _work;
    private int _step, _round, _turns, _current, _cursor, _lastPlayer = -1, _medalsAtStart = -1;
    private List<(int Rank, int Suit)> _lastPlay = new();
    private bool _turnSaid, _medalsPending, _infoPending;
    private string _panelKey = "";
    private int _menuRow = -1, _challengeRow = -1, _rewardSlot = -1;
    private uint _doneAtStart;
    private int _flags, _arrowCursor;
    private bool _eightStop, _rulesOpen, _arrowDown, _tableSeen;
    private int _clearReason;
    private long _arrowAt, _arrowKeysAt;
    private int[] _arrowKeys = Array.Empty<int>();
    private readonly byte[] _name = new byte[16];

    internal Tycoon()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Tycoon" }.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(30);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                bool ok;
                fixed (byte* p = _buf) ok = work != 0 && TryReadRaw(work, p, Read);
                if (!ok || !Valid())
                {
                    if (_work != 0 && work == 0) { MenuPanel.Clear(this); _panelKey = ""; _work = 0; }
                    continue;
                }
                if (work != _work) { _work = work; Baseline(); continue; }
                Step();
            }
            catch (Exception ex)
            {
                LogError($"[Tycoon] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    // ---- reading the work ----

    private int I(int o) => BitConverter.ToInt32(_buf, o);
    private int Count(int seat) => I(OffSeats + seat * SeatStride + SeatCount);
    private int Title(int seat) => I(OffSeats + seat * SeatStride + SeatTitle);
    private int Points(int seat) => I(OffSeats + seat * SeatStride + SeatPoints);
    private int Seat(int position) => I(OffOrder + (position & 3) * 4);
    private int CurrentSeat => Seat(I(OffPosition));

    private bool Valid()
    {
        if ((uint)I(OffStep) > 200 || (uint)I(OffPosition) >= Seats) return false;
        for (int s = 0; s < Seats; s++)
        {
            if ((uint)Count(s) > MaxCards || (uint)Seat(s) >= Seats) return false;
            int at = OffSeats + s * SeatStride + SeatHand;
            if (I(OffStep) is < FirstGameStep or > LastGameStep) continue;   // the menus' side keeps old hands: not read there
            for (int i = 0; i < Count(s); i++)
                if (!TycoonCards.Valid(I(at + i * 8), I(at + i * 8 + 4))) return false;   // mid-deal garbage (review 2026-10-22)
        }
        return true;
    }

    private List<(int Rank, int Suit)> Hand(int seat)
    {
        var hand = new List<(int, int)>(MaxCards);
        int n = Count(seat), at = OffSeats + seat * SeatStride + SeatHand;
        for (int i = 0; i < n; i++) hand.Add((I(at + i * 8), I(at + i * 8 + 4)));
        return hand;
    }

    private string Name(int seat)
    {
        if (seat == Me) return ModWords.Get("ty.you", "You");
        int party = I(OffSeats + seat * SeatStride + SeatParty);
        return Party.Name(party) ?? ModWords.Fill("ty.player", "Player {s1}", ("s1", seat + 1));
    }

    private static string Keys(int action, string fallback) => KeyBindings.Keys(action) ?? fallback;

    // ---- following the game ----

    /// <summary>A new task (or the first look at one): take everything as it is now, say nothing.</summary>
    private void Baseline()
    {
        for (int s = 0; s < Seats; s++)
        {
            _hands[s] = Hand(s);
            _counts[s] = Count(s);
            _finish[s] = I(OffFinish + s * 4);
            _played[s] = false;
        }
        _step = I(OffStep);
        _round = I(OffRound);
        _turns = I(OffTurns);
        _current = CurrentSeat;
        _cursor = I(OffCursor);
        for (int i = 0; i < MaxCards; i++) _selected[i] = _buf[OffSelected + i];
        _lastPlay = new();
        _lastPlayer = -1;
        _turnSaid = false;
        _medalsPending = false;
        _medalsAtStart = DenShared.Medals() ?? -1;
        _doneAtStart = DoneBits();
        _menuRow = _challengeRow = -1;
        _rulesOpen = _infoPending = _eightStop = _arrowDown = _tableSeen = false;
        _arrowAt = 0;
        _flags = I(OffFlags);
        _clearReason = I(OffClearReason);
        UpdatePanel();
    }

    private void Step()
    {
        int step = I(OffStep), round = I(OffRound), turns = I(OffTurns), current = CurrentSeat;
        // the RULES card (Ctrl) lies over whatever step was up and gives it back: read it, and leave the rest as it was (the
        // exchange line came again after the card closed)
        if (step == StepRules)
        {
            if (!_rulesOpen)
            {
                _rulesOpen = true;
                var rules = Rules.Select((r, i) => (Name: ScreenWords.Get($"tycoon.rule.{i}.name", r.Name), Text: ScreenWords.Get($"tycoon.rule.{i}.text", r.Text))).ToList();
                Speech.SayAsync(ModWords.Fill("ty.rules", "Rules. {s1} Close: {s2}.", ("s1", string.Join(" ", rules.Select(r => $"{r.Name}: {r.Text}"))), ("s2", Keys(1, "C"))));
                SetPanel(rules.Select(r => new Battle.PanelCursor.Row($"{r.Name}: {r.Text}", new[] { r.Name, r.Text })).ToList(), "tycoon rules");
            }
            return;
        }
        if (_rulesOpen) { _rulesOpen = false; _panelKey = ""; }
        // a GAME begins when the steps leave the menu's side; the round count is no guide (it runs 3, 4, then 1 again before
        // the INFO pop-up, whose challenges a baseline taken then would hide — heard silent, 2026-10-22)
        if (_step < FirstGameStep && step is >= FirstGameStep and <= LastGameStep)
        {
            _medalsAtStart = DenShared.Medals() ?? -1;
            _medalsPending = false;
            _doneAtStart = DoneBits();
        }
        var hands = new List<(int Rank, int Suit)>[Seats];
        bool newDeal = round != _round;
        for (int s = 0; s < Seats; s++)
        {
            hands[s] = Hand(s);
            if (hands[s].Count > _counts[s]) newDeal = true;
        }

        if (newDeal)
        {
            // a new round's deal: the hands start over; the exchange screen says itself
            for (int s = 0; s < Seats; s++) { _hands[s] = hands[s]; _counts[s] = hands[s].Count; _played[s] = false; _finish[s] = I(OffFinish + s * 4); }
            _lastPlay = new();
            _lastPlayer = -1;
            _turnSaid = false;
        }
        else
        {
            // PLAYS: a hand that shrank, starting with the seat whose turn it was
            int flags = I(OffFlags);
            bool anyPlay = false;
            for (int k = 0; k < Seats; k++)
            {
                int s = (_current + k) % Seats;
                // a seat that has finished plays nothing: a bankrupt Tycoon's hand may be emptied (not yet seen live)
                if (hands[s].Count >= _counts[s] || _finish[s] != StillPlaying || Bankrupt(s)) continue;
                var played = Minus(_hands[s], hands[s]);
                if (played.Count == 0) continue;
                // a play that LEADS while the last table was never said cleared: the clear came and went between two polls
                // (an opponent's 8 Stop goes 60 -> 43 with no clearing step, and leads 50 ms later: 2026-10-22)
                if ((flags & FlagLead) != 0) SayClear();
                Speech.SayEventAsync(s == Me ? ModWords.Fill("ty.you_play", "You play {s1}.", ("s1", TycoonCards.Play(played))) : ModWords.Fill("ty.plays", "{s1} plays {s2}.", ("s1", Name(s)), ("s2", TycoonCards.Play(played))));
                _played[s] = true;
                _lastPlay = played;
                _lastPlayer = s;
                _eightStop = false;
                _tableSeen = false;
                anyPlay = true;
            }
            // the REVOLUTION: its flag rises with the four cards; one played while another is in effect is the Counter
            if ((flags & FlagRevolutionPlayed) != 0 && (_flags & FlagRevolutionPlayed) == 0)
                Speech.SayEventAsync((_flags & FlagRevolution) != 0
                    ? ModWords.Fill("ty.counter_line", "{s1}! Card strength is back to normal.", ("s1", ScreenWords.Get("tycoon.counter", "Counter Revolution")))
                    : ModWords.Fill("ty.revolution_line", "{s1}! Card strength is inverted until the end of the round.", ("s1", ScreenWords.Get("tycoon.revolution", "Revolution"))));
            _flags = flags;
            // an 8 Stop is marked as the 8 lands (+ 0x7C = 2), before the table clears
            int reason = I(OffClearReason);
            if (reason == ClearEightStop && _clearReason != ClearEightStop) _eightStop = true;
            _clearReason = reason;
            if (I(OffTableCount) > 0) _tableSeen = true;
            // the EXCHANGE's swap: the player's hand changes with its count kept
            if (hands[Me].Count == _counts[Me] && !SameCards(hands[Me], _hands[Me]))
            {
                var gave = Minus(_hands[Me], hands[Me]);
                var got = Minus(hands[Me], _hands[Me]);
                if (gave.Count > 0 && got.Count > 0)
                    Speech.SayEventAsync(ModWords.Fill("ty.you_gave_and_got", "You gave {s1}, and got {s2}.", ("s1", TycoonCards.List(gave)), ("s2", TycoonCards.List(got))));
            }
            // a TURN ended: the seat whose turn it was passed unless it played
            if (turns == _turns + 1)
            {
                if (!_played[_current] && Count(_current) > 0)
                    Speech.SayEventAsync(_current == Me ? ModWords.Get("ty.you_pass", "You pass.") : ModWords.Fill("ty.passes", "{s1} passes.", ("s1", Name(_current))));
                _played[_current] = false;
            }
            else if (turns != _turns)
            {
                LogDebug($"[Tycoon] turns {_turns} -> {turns}: a turn not followed");
                Array.Clear(_played);
            }
            if (turns != _turns) _turnSaid = false;

            // the CLEAR: its own step, or the table emptied after a play (a lead in the same poll is said above)
            if ((step == StepClear && _step != StepClear) || (!anyPlay && _tableSeen && I(OffTableCount) == 0)) SayClear();

            // a seat FINISHED: out of cards, or the Tycoon's bankruptcy, or the last one left
            for (int s = 0; s < Seats; s++)
            {
                int finish = I(OffFinish + s * 4);
                if (_finish[s] == StillPlaying && TycoonCards.Title(finish) is { } title)
                {
                    if (Bankrupt(s))
                        Speech.SayEventAsync(s == Me ? ModWords.Get("ty.you_go_bankrupt_beggar", "You go bankrupt: Beggar.") : ModWords.Fill("ty.goes_bankrupt_beggar", "{s1} goes bankrupt: Beggar.", ("s1", Name(s))));
                    else if (hands[s].Count == 0)
                        Speech.SayEventAsync(s == Me ? ModWords.Fill("ty.you_re_out", "You're out: {s1}.", ("s1", title)) : ModWords.Fill("ty.is_out", "{s1} is out: {s2}.", ("s1", Name(s)), ("s2", title)));
                    else
                        Speech.SayEventAsync(s == Me ? ModWords.Fill("ty.you_end_as", "You end as {s1}.", ("s1", title)) : ModWords.Fill("ty.ends_as", "{s1} ends as {s2}.", ("s1", Name(s)), ("s2", title)));
                }
                _finish[s] = finish;
            }
        }

        bool handChanged = !SameCards(hands[Me], _hands[Me]);
        for (int s = 0; s < Seats; s++) { _hands[s] = hands[s]; _counts[s] = hands[s].Count; }
        _round = round;
        _turns = turns;
        _current = current;

        // the player's TURN, the cursor and the selection
        int cursor = I(OffCursor), n = hands[Me].Count;
        bool mine = current == Me && (step == StepChoose || step == StepNothing);
        if (mine && !_turnSaid)
        {
            _turnSaid = true;
            Speech.SayEventAsync(step == StepNothing
                ? ModWords.Fill("ty.turn_nothing", "Your turn. I don't have any cards I can play. {s1}: {s2}.", ("s1", ScreenWords.Get("tycoon.pass", "Pass")), ("s2", Keys(0, "Space")))
                : ModWords.Fill("ty.your_turn", "Your turn. {s1}", ("s1", CardLine(hands[Me], cursor))));
            _cursor = cursor;
        }
        if (step == StepExchange && _step != StepExchange)
        {
            Speech.SayEventAsync(string.Join(" ", new[] { "Exchanging cards.", ExchangeLine(), CardLine(hands[Me], cursor) }.Where(t => t.Length > 0)));
            _cursor = cursor;
        }
        bool choosing = (mine && step == StepChoose) || step == StepExchange;
        if (choosing && cursor != _cursor && (uint)cursor < (uint)n) Speech.SayAsync(CardLine(hands[Me], cursor));
        WatchArrows(hands[Me], cursor, _cursor, choosing);
        for (int i = 0; i < MaxCards; i++)
        {
            byte sel = _buf[OffSelected + i];
            if (choosing && sel != _selected[i] && i < n && step == _step && !handChanged)
                Speech.SayAsync($"{TycoonCards.Card(hands[Me][i].Rank, hands[Me][i].Suit)} {(sel != 0 ? "selected" : "unselected")}.");
            _selected[i] = sel;
        }
        _cursor = cursor;

        if (step == StepPassBubble && _step != StepPassBubble)
            Speech.SayAsync(ModWords.Fill("ty.pass_sure", "I'll pass. Confirm: {s1}. Back: {s2}.", ("s1", Keys(0, "Space")), ("s2", Keys(1, "C"))));
        if (step == StepResult && _step != StepResult)
            Speech.SayEventAsync(ModWords.Fill("ty.result", "Result, round {s1}. {s2} Continue: {s3}.", ("s1", ModWords.Of(round, Rounds)), ("s2", TycoonCards.Results(Standings())), ("s3", Keys(0, "Space"))));
        if (step == StepFinal && _step != StepFinal)
        {
            int place = I(OffFinalPlace);
            Speech.SayEventAsync(place is >= 1 and <= Seats ? ModWords.Fill("ty.final", "Final result: {s1}. End: {s2}.", ("s1", TycoonCards.Ordinal(place)), ("s2", Keys(0, "Space")))
                                                            : ModWords.Fill("ty.end", "End: {s1}.", ("s1", Keys(0, "Space"))));
            _medalsPending = _medalsAtStart >= 0;
        }
        if (step < FirstGameStep) _medalsPending = false;   // the final reward lands with its screen; INFO's medals are its own
        if (_medalsPending && DenShared.Medals() is int medals && medals > _medalsAtStart)
        {
            Speech.SayEventAsync(ModWords.Fill("ty.p_medals_obtained", "{s1} P Medals obtained.", ("s1", medals - _medalsAtStart)));
            _medalsPending = false;
            _medalsAtStart = medals;
        }
        Screens(step);
        _step = step;
        UpdatePanel();
    }

    // ---- Tycoon's own menu, its Challenges, its Records and the INFO pop-up: steps of the same task ----

    /// <summary>Called before <see cref="_step"/> moves on: an entry is <c>step != _step</c>.</summary>
    private void Screens(int step)
    {
        if (step == StepMenu) MenuCursor(); else _menuRow = -1;
        if (step == StepChallenges) ChallengeCursor(); else _challengeRow = -1;
        if (step == StepRecords && _step != StepRecords) Speech.SayAsync(RecordsLine());
        if (step != StepInfo) _infoPending = false;
        else if (_step != StepInfo) _infoPending = true;
        // the pop-up shows the challenges this game completed; its medals reach the total only once it is closed
        if (_infoPending && InfoLine() is { } info) { Speech.SayEventAsync(info); _infoPending = false; }
    }

    /// <summary>The menu (ITF_MPW_SELECT_SIMPLE, as the fast-travel map's list: + 0x02 u16 state, 5 = input, + 0x0C cursor,
    /// + 0x10 scroll, + 0x3550 count). Its five rows are art: the names off the screen.</summary>
    private void MenuCursor()
    {
        nint select = TaskRegistry.WorkOf(TaskRegistry.FindNode("ITF_MPW_SELECT_SIMPLE"));
        ushort state = 0;
        int cursor = 0, scroll = 0, count = 0;
        if (select == 0 || !TryReadRaw(select + 2, &state, 2) || state != 5 || !TryReadRaw(select + 0x0C, &cursor, 4)
            || !TryReadRaw(select + 0x10, &scroll, 4) || !TryReadRaw(select + 0x3550, &count, 4) || count is not (5 or 6)) return;
        int row = cursor + scroll;
        if ((uint)row >= (uint)count || row == _menuRow) return;
        int index = count == 6 || row == 0 ? row : row + 1;   // five rows: no Change Opponents
        string line = $"{MenuRow(index)}, {ModWords.Of(row + 1, count)}.";
        Speech.SayAsync(_menuRow < 0 ? ModWords.Fill("ty.tycoon", "Tycoon. {s1}{s2}", ("s1", line), ("s2", DenShared.YouHave())) : line);
        _menuRow = row;
    }

    /// <summary>The Challenge list (GENERIC_SELECT_DRAW, kind 0: + 0x02 short state, 4 = input, + 0x20 + + 0x24 shorts = the row,
    /// + 0x94C count). Its rows draw FGUREWARD.BMD (FUN_141443320 the name = the selection's option, FUN_1414432A0 the
    /// condition = message row + 3), "DONE" by bit row + 1, else the reward.</summary>
    private void ChallengeCursor()
    {
        nint select = TaskRegistry.WorkOf(TaskRegistry.FindNode("GENERIC_SELECT_DRAW"));
        short state = 0, first = 0, inView = 0;
        int count = 0;
        if (select == 0 || !TryReadRaw(select + 2, &state, 2) || state != 4 || !TryReadRaw(select + 0x20, &first, 2)
            || !TryReadRaw(select + 0x24, &inView, 2) || !TryReadRaw(select + 0x94C, &count, 4) || count != ChallengeCount) return;
        int row = first + inView;
        if ((uint)row >= ChallengeCount || row == _challengeRow || ChallengeLine(row) is not { } line) return;
        Speech.SayAsync(_challengeRow < 0 ? ModWords.Fill("ty.challenges_done", "Challenges, {s1} done.", ("s1", ModWords.Of(DoneCount(), ChallengeCount))) + " " + line : line);
        _challengeRow = row;
    }

    /// <summary>"Easy Master, 2 of 21. Become Tycoon five times across casual games. Reward 3 P Medals." / "…, done. …"</summary>
    private string? ChallengeLine(int id)
    {
        int slot = RewardSlot();
        if (slot < 0 || GenericSelect.EntryText(slot, 1, id) is not { } name) return null;
        bool done = Done(id);
        int reward = Reward(id);
        string condition = MessagePanel.ReadMessage(slot, id + 3) is { } c ? " " + c : "";
        return $"{name}, {ModWords.Of(id + 1, ChallengeCount)}{(done ? ModWords.Get("chal.done", ", done") : "")}.{condition}"
               + (done ? "" : " " + ModWords.Fill("ty.reward", "Reward {s1}.", ("s1", ModWords.Plural("ty.p_medals", reward, "{n} P Medal", "{n} P Medals").Replace("{n}", ModWords.Number(reward)))));   // lang: id (a slot)
    }

    /// <summary>INFO: the challenges finished since the game began, by name, and their medals — the game's pop-up shows the
    /// number alone ("INFO, 1 obtained").</summary>
    private string? InfoLine()
    {
        uint now = DoneBits(), fresh = now & ~_doneAtStart;
        if (fresh == 0) return null;
        int slot = RewardSlot(), total = 0;
        var names = new List<string>();
        for (int id = 0; id < ChallengeCount; id++)
        {
            if ((fresh >> (id + 1) & 1) == 0) continue;
            total += Reward(id);
            if (slot >= 0 && GenericSelect.EntryText(slot, 1, id) is { } name) names.Add(name);
        }
        _doneAtStart = now;
        string which = names.Count == 0 ? "" : names.Count == 1 ? ModWords.Fill("ty.challenge_complete", " Challenge complete: {s1}.", ("s1", names[0]))
                                                                : ModWords.Fill("ty.challenges_complete", " Challenges complete: {s1}.", ("s1", string.Join(", ", names)));
        return ModWords.Fill("ty.info", "Info.{s1} {s2} obtained. OK: {s3}.", ("s1", which), ("s2", ModWords.Plural("ty.p_medals", total, "{n} P Medal", "{n} P Medals").Replace("{n}", ModWords.Number(total))), ("s3", Keys(0, "Space")));   // lang: id (a slot)
    }

    private string RecordsLine()
    {
        var parts = new List<string>();
        int total = 0;
        for (int d = 0; d < Difficulties.Length; d++)
        {
            var c = Finishes(d);
            total += c.Sum();
            parts.Add(ModWords.Fill("ty.tycoon_rich_poor_beggar", "{s1} Tycoon {s2}, Rich {s3}, Poor {s4}, Beggar {s5}.", ("s1", Difficulty(d)), ("s2", c[0]), ("s3", c[1]), ("s4", c[2]), ("s5", c[3])));
        }
        return ModWords.Fill("ty.records", "Records. {s1} Played a total of {s2}. Back: {s3}.", ("s1", string.Join(" ", parts)), ("s2", total), ("s3", Keys(1, "C")));
    }

    /// <summary>The games finished as Tycoon, Rich, Poor and Beggar at difficulty <paramref name="d"/> (FUN_14142F170 adds them).</summary>
    private static int[] Finishes(int d)
    {
        var counts = new int[4];
        for (int r = 0; r < 4; r++)
        {
            int v = 0;
            counts[r] = TryReadRaw(BaseAddress + RecordTable + (d * 4 + r) * 4, &v, 4) && v > 0 ? v : 0;
        }
        return counts;
    }

    private static uint DoneBits()
    {
        uint bits = 0;
        return TryReadRaw(BaseAddress + ChallengeDone, &bits, 4) ? bits : 0;
    }

    private static bool Done(int id) => (DoneBits() >> (id + 1) & 1) != 0;

    private static int DoneCount()
    {
        uint bits = DoneBits();
        int n = 0;
        for (int id = 0; id < ChallengeCount; id++) n += (int)(bits >> (id + 1) & 1);
        return n;
    }

    /// <summary>The challenge's reward as the list draws it (0 … 99).</summary>
    private static int Reward(int id)
    {
        int v = 0;
        return TryReadRaw(BaseAddress + ChallengeRewards + (id + 1) * 4, &v, 4) ? Math.Clamp(v, 0, 99) : 0;
    }

    /// <summary>The message-window slot holding FGUREWARD.BMD (39 when measured; found by its first message's name, the game's own).</summary>
    private int RewardSlot()
    {
        if (_rewardSlot >= 0 && SlotHolds(_rewardSlot)) return _rewardSlot;
        _rewardSlot = -1;
        for (int s = 0; s < SlotCount; s++) if (SlotHolds(s)) return _rewardSlot = s;
        return -1;
    }

    private bool SlotHolds(int slot)
    {
        nint ctx = 0, bmd = 0;
        uint offset = 0;
        if (!TryReadRaw(BaseAddress + MessageSlots + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return false;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return false;
        if (!TryReadRaw(bmd + 0x24, &offset, 4) || offset == 0 || offset > 0x400000) return false;
        bool ok;
        fixed (byte* n = _name) ok = TryReadRaw(bmd + 0x20 + (nint)offset + 4, n, RewardFile.Length);
        return ok && _name.AsSpan(0, RewardFile.Length).SequenceEqual(RewardFile);
    }

    /// <summary>"Table cleared." once for the table last played on ("8 Stop. Table cleared." after an 8).</summary>
    private void SayClear()
    {
        if (_lastPlay.Count == 0) return;
        Speech.SayEventAsync(_eightStop ? ModWords.Get("ty.8_stop_table_cleared", "8 Stop. Table cleared.") : ModWords.Get("ty.table_cleared", "Table cleared."));
        _lastPlay = new();
        _lastPlayer = -1;
        _eightStop = false;
    }

    /// <summary>A left / right key that does not move the cursor (the game skips the cards that cannot be played: with one
    /// left, nothing moves) says the card again — heard silent by Haru, 2026-10-22.</summary>
    private void WatchArrows(List<(int Rank, int Suit)> hand, int cursor, int before, bool choosing)
    {
        if (ModMenu.IsOpen) { _arrowAt = 0; return; }
        long now = Environment.TickCount64;
        if (now >= _arrowKeysAt)
        {
            _arrowKeysAt = now + 2000;   // the player may change the bindings in the game's settings
            _arrowKeys = KeyBindings.Usages(CursorLeft).Concat(KeyBindings.Usages(CursorRight)).Select(Input.KeyLayout.VkOfHid)
                                    .Where(v => v != 0).Distinct().ToArray();
        }
        bool down = false;
        foreach (int vk in _arrowKeys) if ((GetAsyncKeyState(vk) & 0x8000) != 0) down = true;
        // the cursor BEFORE the press (the last poll's): the game can move it in the same frame the key goes down, and taking
        // the moved cursor as the start said every card twice (Haru, 2026-10-22)
        if (down && !_arrowDown && choosing) { _arrowAt = now + 150; _arrowCursor = before; }
        _arrowDown = down;
        if (!choosing) _arrowAt = 0;
        if (_arrowAt == 0) return;
        if (cursor != _arrowCursor) { _arrowAt = 0; return; }   // it moved: the move itself was said
        if (now < _arrowAt) return;
        _arrowAt = 0;
        Speech.SayAsync(CardLine(hand, cursor));
    }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    /// <summary>The last round's Tycoon made the Beggar: someone else finished first (the game's "Bankrupt!": "If tycoon doesn't
    /// finish 1st, they become a beggar", seen 2026-10-22). A Tycoon never finishes as Beggar otherwise.</summary>
    private bool Bankrupt(int seat) => _finish[seat] == StillPlaying && I(OffFinish + seat * 4) == TitleBeggar && Title(seat) == TitleTycoon;

    /// <summary>"Jack of Hearts, 5 of 13", with "selected" / "can't play" as the hand shows it.</summary>
    private string CardLine(List<(int Rank, int Suit)> hand, int cursor)
    {
        if ((uint)cursor >= (uint)hand.Count) return "";
        string line = $"{TycoonCards.Card(hand[cursor].Rank, hand[cursor].Suit)}, {ModWords.Of(cursor + 1, hand.Count)}";
        if (_buf[OffSelected + cursor] != 0) return line + ModWords.Get("ty.selected", ", selected.");
        if (_buf[OffPlayable + cursor] == 0) return line + ModWords.Get("ty.can_t_play", ", can't play.");
        // the game dims the rest: the cursor cannot move off this card
        int playable = 0, selected = 0;
        for (int i = 0; i < hand.Count; i++) { playable += _buf[OffPlayable + i] != 0 ? 1 : 0; selected += _buf[OffSelected + i] != 0 ? 1 : 0; }
        if (playable == 1 && selected == 0 && I(OffStep) == StepChoose) line += ModWords.Get("ty.the_only_card_you", ", the only card you can play");
        return line + ".";
    }

    /// <summary>The exchange as Joker's bubble says it (art): "The Beggar is Ryuji. I need to give up 2 cards."</summary>
    private string ExchangeLine()
    {
        int toGive = I(OffToGive), mine = Title(Me);
        int partnerTitle = mine switch { TitleTycoon => TitleBeggar, TitleRich => TitlePoor, TitlePoor => TitleRich, TitleBeggar => TitleTycoon, _ => -1 };
        int partner = -1;
        for (int s = 1; s < Seats; s++) if (Title(s) == partnerTitle) partner = s;
        if (partner < 0 || TycoonCards.Title(partnerTitle) is not { } who) return "";
        return toGive > 0 ? ModWords.Fill("ty.the_is", "The {s1} is {s2}.", ("s1", who), ("s2", Name(partner))) + " "
                                + ModWords.Plural("ty.give_up", toGive, "I need to give up {n} card.", "I need to give up {n} cards.").Replace("{n}", ModWords.Number(toGive))   // lang: id (a slot)
                          : ModWords.Fill("ty.the_is", "The {s1} is {s2}.", ("s1", who), ("s2", Name(partner)));
    }

    private List<(string Name, int Title, int Points)> Standings()
    {
        var list = new List<(string, int, int)>(Seats);
        for (int s = 0; s < Seats; s++) list.Add((Name(s), I(OffFinish + s * 4), Points(s)));
        return list;
    }

    // ---- the I J K L rows ----

    private void UpdatePanel()
    {
        int step = I(OffStep);
        if (step == StepRecords) { SetPanel(RecordRows()); return; }
        if (step is < FirstGameStep or > LastGameStep) { if (_panelKey.Length > 0) { MenuPanel.Clear(this); _panelKey = ""; } return; }
        var hand = _hands[Me];
        var rows = new List<Battle.PanelCursor.Row>
        {
            new(ModWords.Fill("ty.your_hand_cards", "Your hand, {s1} cards: {s2}.", ("s1", hand.Count), ("s2", TycoonCards.Hand(hand))), hand.Select(c => TycoonCards.Card(c.Rank, c.Suit)).ToList()),
            _lastPlay.Count == 0 || I(OffTableCount) == 0
                ? new(ModWords.Get("ty.table_empty", "Table: empty."), Array.Empty<string>())
                : new(ModWords.Fill("ty.table", "Table: {s1}, played by {s2}.", ("s1", TycoonCards.Play(_lastPlay)), ("s2", _lastPlayer == Me ? ModWords.Get("ty.you_lower", "you") : Name(_lastPlayer))),
                      _lastPlay.Select(c => TycoonCards.Card(c.Rank, c.Suit)).ToList()),
        };
        for (int s = 0; s < Seats; s++)
        {
            string title = TycoonCards.Title(Title(s)) ?? "";
            int finish = I(OffFinish + s * 4);
            string state = finish == StillPlaying || TycoonCards.Title(finish) is not { } done ? ModWords.Fill("ty.cards_left", "{s1} cards left", ("s1", Count(s)))
                         : finish == Title(s) ? ModWords.Get("ty.finished", "finished") : ModWords.Fill("ty.finished_as", "finished as {s1}", ("s1", done));
            string who = s == Me ? ModWords.Get("ty.you", "You") : Name(s);
            rows.Add(new(ModWords.Fill("ty.row_points", "{s1}, {s2}: {s3}. {s4} points.", ("s1", who), ("s2", title), ("s3", state), ("s4", Points(s))), new[] { who, title, state, ModWords.Fill("ty.points_2", "{s1} points", ("s1", Points(s))) }));
        }
        string revolution = (I(OffFlags) & FlagRevolution) != 0 ? ModWords.Get("ty.revolution_in_effect_card", " Revolution in effect: card strength is inverted.") : "";
        rows.Add(new(ModWords.Fill("ty.round_of", "Round {s1}.", ("s1", ModWords.Of(I(OffRound), Rounds))) + revolution, Array.Empty<string>()));
        var keys = new[]
        {
            ModWords.Fill("ty.key_select", "{s1}: select a card; again to play it", ("s1", Keys(0, "Space"))),
            ModWords.Fill("ty.key_pass", "{s1}: pass, or take a selection back", ("s1", Keys(1, "C"))),
            ModWords.Fill("ty.key_rules", "{s1}: rules", ("s1", Keys(49, "Ctrl"))), ModWords.Fill("ty.key_end", "{s1}: end the game", ("s1", Keys(52, "Alt"))),
            ModWords.Fill("ty.key_ff", "{s1}: fast-forward", ("s1", Keys(24, "F"))), ModWords.Fill("ty.key_subs", "{s1}: subtitles", ("s1", Keys(50, "Shift"))),
        };
        rows.Add(new("Keys: " + string.Join(". ", keys) + ".", keys));
        SetPanel(rows, "tycoon");
    }

    private List<Battle.PanelCursor.Row> RecordRows()
    {
        var rows = new List<Battle.PanelCursor.Row>();
        int total = 0;
        for (int d = 0; d < Difficulties.Length; d++)
        {
            var c = Finishes(d);
            total += c.Sum();
            var items = new[] { ModWords.Fill("ty.tycoon_2", "Tycoon {s1}", ("s1", c[0])), ModWords.Fill("ty.rich", "Rich {s1}", ("s1", c[1])), ModWords.Fill("ty.poor", "Poor {s1}", ("s1", c[2])), ModWords.Fill("ty.beggar", "Beggar {s1}", ("s1", c[3])) };
            rows.Add(new($"{Difficulty(d)} {string.Join(", ", items)}.", items));
        }
        rows.Add(new(ModWords.Fill("ty.played_a_total_of", "Played a total of {s1}.", ("s1", total)), Array.Empty<string>()));
        return rows;
    }

    private void SetPanel(List<Battle.PanelCursor.Row> rows, string screen = "tycoon records")
    {
        string key = screen + "|" + string.Join("|", rows.Select(r => r.Text));
        if (key == _panelKey) return;
        _panelKey = key;
        MenuPanel.Set(this, screen, rows);
    }

    // ---- card lists ----

    /// <summary>The cards of <paramref name="a"/> not in <paramref name="b"/>, as a multiset (two Jokers are the same card).</summary>
    private static List<(int Rank, int Suit)> Minus(List<(int Rank, int Suit)> a, List<(int Rank, int Suit)> b)
    {
        var rest = new List<(int, int)>(b);
        var result = new List<(int, int)>();
        foreach (var c in a)
            if (!rest.Remove(c)) result.Add(c);
        return result;
    }

    private static bool SameCards(List<(int Rank, int Suit)> a, List<(int Rank, int Suit)> b)
        => a.Count == b.Count && Minus(a, b).Count == 0;
}
