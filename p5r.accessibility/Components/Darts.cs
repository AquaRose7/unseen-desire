using p5r.accessibility.Audio;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// DARTS (Kichijoji's darts bar; event 767 1) — the board was silent (2026-10-21, RE_FINDINGS §90). Haru: "speak what to do with
/// few sound cues", P4G's rule: inform, the game plays as for a sighted player. Task <c>DARTS_MAIN_TASK</c> (update
/// FUN_1413F0310), one per round (CALL_DARTS_PLAY_ROUND). Its work:
///   + 0x00 int state (8 = a round) · + 0x04 int step (3 = aiming, 13 = the round's results, "Next") · + 0x288 int the round
///   (0–4) · + 0x2AC int the score left · + 0x2B8 / + 0x10E0 + dart × 4 the dart's POINTS / REGION (−1 = the bull)
///   + 0x3D0 float the oval's turn (≈ 3.95° a unit from upright, measured) · + 0x3D4 / + 0x3D8 the oval's centre — where the
///   player aims; it sways a little until the aim is held · + 0x3EC + dart × 8 the DOT: while Shift is held (+ 0x1CD4 = 1) the
///   oval stops and the dot sweeps along its long axis (~260 px/s, ± 140 px, twice past the centre every ~2.4 s); the dart
///   lands where the dot is · + 0x404 the 80 regions (<see cref="DartsBoard"/>) · + 0xEAC / + 0xEB0 the board's centre,
///   + 0xEB4 the bull's radius, + 0xEBC the inner bull's · + 0xEE6 byte a BUST · + 0xEE8 int 1 = the PARTNER throws this round
///   (the game then skips the player's input, FUN_1413F96B0) · + 0xEEC int darts thrown this round.
/// Speech: "Round 2 of 5. 243 left. 3 darts."; the spot under the oval as it moves ("Triple 20", "Bull", "Off the board"); the
/// oval's turn against the ring ("Oval along the ring"); each dart ("Single 13. 288 left."), a bust, the round's total.
/// Sound: while the aim is held, the <see cref="AimTone"/> — from the dot ahead by the output's delay to the oval's centre; on
/// the spot aimed at, steady.
/// THE TARGET (Haru, 2026-11-11: "we want to choose our target so we can know what point we are to hit … the game will be still on the
/// player to play and target"): minus / equals the ring (inner bull, bull, inner single, triple, outer single, double), [ / ] the
/// number round the board (the game's own order, <see cref="DartsBoard.BoardOrder"/>); the pad's LT + d-pad. Said with its points and
/// which way it lies from the oval; the oval's spot then says "on target" or the way; comma says both again. The tone is steady on the
/// target chosen (a single of its number either ring, both bulls as one), else on the spot under the oval when the aim was taken.
/// The CHALLENGE GUIDE (LB, step 4): its cursor = + 0x1DD4 (the row on screen) + + 0x1DD8 (the first row drawn), ten challenges that
/// wrap (their text is artwork: written from the screen). The SCORE GUIDE (X held): byte + 0xF53 = 1 while it shows — the game's own
/// flag, set each frame the button is held (FUN_1413F1BA0) and the draw's test for its picture (sprite 0x71); a fixed example of 20 (its
/// picture does not follow the oval). RE_FINDINGS §90.
/// The INFO ROWS (Haru, 2026-11-11: "we want to know how many points left while in the medal of playing … IJKL / right steck to read
/// the info taht apear on screen"): the shared panel's I / K (the pad's right stick up / down) through the points left with the game's
/// CHECKOUT, the round and the darts left, this round's darts, the target. Rows only: J / L and the stick's left / right turn the oval.
/// Offered through the whole round (the aim, the partner's, the results); a round starts at the top.
/// </summary>
internal sealed unsafe class Darts
{
    private const string TaskName = "DARTS_MAIN_TASK";
    // Read covers the Challenge Guide's cursor (+ 0x1DD4 / + 0x1DD8): 0x1D00 stopped short of it and every LB poll threw (Haru, 2026-11-11)
    private const int StateRound = 8, StepAim = 3, StepResults = 13, Read = 0x1E00, Rounds = 5, DartsPerRound = 3;
    private static readonly nint PointsTable = unchecked((nint)0x141907530L);
    // the CHECKOUT panel's table: score × 0x18 → { int number, int ring (0 single, 1 double, 2 triple) }, zero = no one-dart finish
    private static readonly nint CheckoutTable = unchecked((nint)0x14246F410L);
    private const int CheckoutStride = 0x18, CheckoutMax = 60;
    private const float UnitDegrees = 3.95f, Sweep = 140f, AheadSeconds = 0.14f;

    /// <summary>The player's aim or its Challenge Guide is up: the pad's RT belongs to the game (its aim) — PadKeys' RT layer stands aside.</summary>
    internal static volatile bool Active;

    private const int StepGuide = 4, GuideCount = 10, ScoreGuideUp = 0xF53;
    private const float HereCm = 6f, LittleCm = 30f;   // screen units of the board (its triple ring 26 wide)

    // the challenges as the guide draws them (artwork, read off the screen 2026-11-11): name, points, what it asks
    private static readonly (string Name, int Points, string Asks)[] Challenges =
    {
        ("Nice One", 1, "When one dart goes into the bull and your score is less than 100."),
        ("Finish", 1, "Bring your points to 0."),
        ("Master Out", 1, "Finish the game with a double, triple or bullseye."),
        ("High Out", 1, "Finish the game when your score is over 100."),
        ("Low Ton", 1, "Obtain a score between 100 and 150."),
        ("Hat-Trick", 2, "All three darts hit the bullseye."),
        ("High Ton", 2, "Obtain a score over 151."),
        ("Ton 80", 3, "All three darts hit the triple 20."),
        ("Three in a Bed", 2, "All three darts hit the same double or triple."),
        ("Three in the Black", 3, "All three darts hit the inner bullseye."),
    };
    private const string ScoreGuide = "Score guide: Single 20, 20 points. Double, the score is doubled: 40 points. Triple, the score is tripled: "
                                    + "60 points. Bull or inner bull: 50 points.";

    // the target: a target ring (DartsBoard.TargetRings, −1 none) and a number; the keys only ask, the poll thread does the rest
    private int _ring = -1, _number = 20, _ringAsk, _numberAsk, _whereAsk;
    private static volatile bool _aiming;
    private int[] _order = Array.Empty<int>();

    // the info rows last offered: what they were built from (offered again only when it changes, or when the panel came back free)
    private (nint, int, int, int, int, int, int, int, int, int, bool, bool) _rowsKey;
    private bool _rowsUp;

    private readonly AimTone _tone = new();
    private readonly byte[] _buf = new byte[Read];
    private readonly byte[] _points = new byte[DartsBoard.Regions];
    private readonly float[] _regions = new float[DartsBoard.Regions * 8];

    internal Darts()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Darts" }.Start();
        // the scanner's own keys: they answer only while Joker can walk, so in darts they are the target's
        Hotkeys.Register("darts target in", Hotkeys.VkMinus, () => { if (_aiming) Interlocked.Decrement(ref _ringAsk); });
        Hotkeys.Register("darts target out", Hotkeys.VkEquals, () => { if (_aiming) Interlocked.Increment(ref _ringAsk); });
        Hotkeys.Register("darts target back", Hotkeys.VkLeftBracket, () => { if (_aiming) Interlocked.Decrement(ref _numberAsk); }, shift: false, ctrl: false);
        Hotkeys.Register("darts target on", Hotkeys.VkRightBracket, () => { if (_aiming) Interlocked.Increment(ref _numberAsk); }, shift: false, ctrl: false);
        Hotkeys.Register("darts where", Hotkeys.VkComma, () => { if (_aiming) Interlocked.Exchange(ref _whereAsk, 1); }, shift: false);
    }

    private void Poll()
    {
        nint lastWork = 0, announcedWork = 0, lastOrderWork = 0, targetGame = 0;
        int lastRound = -1, announcedRound = -1, lastThrown = 0, aimSpot = int.MinValue, heldTarget = int.MinValue;
        string spokenSpot = "", candidate = "";
        long candidateAt = 0, rotAt = 0, prevAt = 0;
        float lastRot = float.NaN, spokenRot = float.NaN, prevX = 0, prevY = 0;
        bool held = false, resultsSaid = false, scoreGuideSaid = false;
        int guideRow = -1;
        while (true)
        {
            Thread.Sleep(held ? 15 : 40);
            bool aimingNow = false;   // published once the poll is done: a key between its start and the aim's check is not lost
            try
            {
                nint work = GameHasFocus() ? TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName)) : 0;
                bool ok;
                fixed (byte* p = _buf) ok = work != 0 && TryReadRaw(work, p, Read);
                if (!ok) { StopTone(ref held); WithdrawRows(); lastWork = 0; Active = false; guideRow = -1; continue; }

                int state = I(0), step = I(4), round = I(0x288), score = I(0x2AC), thrown = I(0xEEC);
                Active = state == StateRound && (step == StepAim || step == StepGuide) && I(0xEE8) != 1;
                if (state != StateRound || (uint)round >= Rounds || (uint)thrown > DartsPerRound) { StopTone(ref held); WithdrawRows(); continue; }
                if (_points[0] == 0) fixed (byte* p = _points) TryReadRaw(PointsTable, p, DartsBoard.Regions);
                for (int i = 0; i < _regions.Length; i++) _regions[i] = F(0x404 + i * 4);
                bool partner = I(0xEE8) == 1;
                float cx = F(0x3D4), cy = F(0x3D8);
                string spot = SpotName(cx, cy, out int spotId);
                OfferRows(work, step, round, score, Landed(step, thrown, score), partner, _buf[0xEE6] != 0, cx, cy, spotId);

                // the CHALLENGE GUIDE (LB): its highlighted challenge as the cursor moves
                if (step == StepGuide)
                {
                    StopTone(ref held);
                    int row = I(0x1DD4) + I(0x1DD8);
                    if ((uint)row < GuideCount && row != guideRow)
                    {
                        // in the game's language: the names and POINT off the guide's picture, the descriptions the exe's own table (RE §153)
                        var c = Challenges[row];
                        string name = ScreenWords.Get($"darts.challenge.name.{row}", c.Name), asks = ScreenWords.Get($"darts.challenge.asks.{row}", c.Asks);
                        string point = c.Points == 1 ? ScreenWords.Get("darts.point.one", "point") : ScreenWords.Get("darts.point.many", "points");
                        Speech.SayAsync((guideRow < 0 ? ScreenWords.Get("darts.guide.title", "Challenge guide") + ". " : "") + $"{name}, {c.Points} {point}. {asks} {ModWords.Of(row + 1, GuideCount)}.");
                        guideRow = row;
                    }
                    continue;
                }
                guideRow = -1;
                bool newRound = work != lastWork || round != lastRound;
                if (newRound) { lastThrown = thrown; resultsSaid = false; }
                // a NEW game (its first round's task) starts with no target; within one game the target carries on (review, 2026-11-11:
                // the last game's target was said and toned in the next with no key pressed)
                if (round == 0 && work != targetGame) { _ring = -1; targetGame = work; }
                lastWork = work;
                lastRound = round;

                // the darts thrown since the last poll, then what is left
                if (thrown > lastThrown)
                {
                    StopTone(ref held);
                    var line = new System.Text.StringBuilder();
                    for (int d = lastThrown; d < thrown; d++) line.Append(DartLine(I(0x10E0 + d * 4), I(0x2B8 + d * 4))).Append(' ');
                    line.Append(_buf[0xEE6] != 0 ? ModWords.Get("darts.bust", "Bust. ") + ModWords.Fill("darts.left", "{s1} left.", ("s1", score)) : ModWords.Fill("darts.left", "{s1} left.", ("s1", score)));
                    Speech.SayAsync(line.ToString());
                }
                lastThrown = thrown;

                if (step == StepResults)
                {
                    StopTone(ref held);
                    if (!resultsSaid)
                    {
                        int done = Landed(step, thrown, score), total = 0;
                        var line = new System.Text.StringBuilder();
                        for (int d = lastThrown; d < done; d++) line.Append(DartLine(I(0x10E0 + d * 4), I(0x2B8 + d * 4))).Append(' ');
                        for (int d = 0; d < done; d++) total += I(0x2B8 + d * 4);
                        line.Append(_buf[0xEE6] != 0 ? ModWords.Fill("darts.bust_round", "Bust. Round {s1} counts nothing. {s2} left. Next.", ("s1", round + 1), ("s2", score))
                                                     : ModWords.Fill("darts.round_total", "Round {s1}: {s2} points. {s3} left. Next.", ("s1", round + 1), ("s2", total), ("s3", score)));
                        Speech.SayAsync(line.ToString());
                        lastThrown = done;
                        resultsSaid = true;
                    }
                    continue;
                }
                if (step != StepAim || TutorialText.Showing()) { StopTone(ref held); continue; }

                float rot = F(0x3D0);
                long now = Environment.TickCount64;
                // the board's order once it is whole (an empty one left [ / ] dead for the round — review)
                if (work != lastOrderWork)
                {
                    _order = DartsBoard.BoardOrder(_regions, _points, F(0xEAC), F(0xEB0));
                    if (_order.Length == DartsBoard.PerRing) lastOrderWork = work;
                }

                // the SCORE GUIDE (X held): said once each time it shows. Its flag is the game's own (+ 0x2D8 and the HUD's fade, read
                // first, were not: + 0x2D8 was 1 through Haru's game and the guide never spoke, 2026-11-11)
                bool scoreGuide = _buf[ScoreGuideUp] != 0;
                if (scoreGuide && !scoreGuideSaid) Speech.SayAsync(ScreenWords.Get("darts.scoreguide", ScoreGuide));   // its picture, dart_02 (RE §153)
                scoreGuideSaid = scoreGuide;
                if (work != announcedWork || round != announcedRound)
                {
                    // the round's opening says where the oval is; the spot is not said again on top of it. A partner's
                    // round (heard 2026-10-21: Ryuji's rounds opened "3 darts. Aiming at Inner bull.") says only that
                    string opening = partner ? ModWords.Fill("darts.partner_round", "Round {s1}, your partner throws. {s2} left.", ("s1", ModWords.Of(round + 1, Rounds)), ("s2", score))
                                             : ModWords.Fill("darts.round_open", "Round {s1}. {s2} left. {s3} darts.", ("s1", ModWords.Of(round + 1, Rounds)), ("s2", score), ("s3", DartsPerRound - thrown))
                                               + (spot.Length > 0 ? ModWords.Fill("darts.aiming", " Aiming at {s1}.", ("s1", spot)) : "");
                    // the game's keys and the mod's, the first round of a game (KeyHelp), not every round
                    Speech.SayAsync(work != announcedWork && !partner ? KeyHelp.WithKeys(opening, "darts") : opening);
                    announcedWork = work; announcedRound = round;
                    spokenSpot = candidate = spot; aimSpot = spotId;
                    lastRot = spokenRot = rot;
                }
                // the partner aims by itself: its darts are said as they land, its aim is not followed
                if (partner) { StopTone(ref held); continue; }

                if (_buf[0x1CD4] == 0)
                {
                    StopTone(ref held);
                    aimingNow = true;
                    // the TARGET's keys: the ring, the number, where (the keys only asked)
                    int ringAsk = Interlocked.Exchange(ref _ringAsk, 0), numberAsk = Interlocked.Exchange(ref _numberAsk, 0);
                    if (ringAsk != 0 || numberAsk != 0)
                    {
                        MoveTarget(ringAsk, numberAsk, spotId);
                        Speech.SayAsync(ModWords.Fill("darts.target_way", "Target: {s1}. {s2}", ("s1", DartsBoard.TargetName(_ring, _number)), ("s2", Way(cx, cy, spotId))));
                    }
                    if (Interlocked.Exchange(ref _whereAsk, 0) != 0)
                        Speech.SayAsync((spot.Length > 0 ? $"{spot}. " : "") + (_ring < 0 ? ModWords.Get("darts.no_target", "No target.") : ModWords.Fill("darts.target_way", "Target: {s1}. {s2}", ("s1", DartsBoard.TargetName(_ring, _number)), ("s2", Way(cx, cy, spotId)))));
                    // the spot under the oval, once it has settled (it sways a little) — and the target's way from it
                    if (spot != candidate) { candidate = spot; candidateAt = now; }
                    else if (spot.Length > 0 && spot != spokenSpot && now - candidateAt >= 120)
                    {
                        Speech.SayAsync(_ring < 0 ? spot : OnTarget(spotId) ? ModWords.Fill("darts.on_target", "{s1}, on target.", ("s1", spot)) : ModWords.Fill("darts.spot_target", "{s1}. Target {s2}", ("s1", spot), ("s2", Way(cx, cy, spotId))));
                        spokenSpot = spot;
                    }
                    if (spot.Length > 0) aimSpot = spotId;
                    // the oval's turn against the ring, once J / L have stopped
                    if (rot != lastRot) { lastRot = rot; rotAt = now; }
                    else if (MathF.Abs(rot - spokenRot) > 0.5f && now - rotAt >= 250)
                    {
                        Speech.SayAsync(ModWords.Fill("darts.oval", "Oval {s1}.", ("s1", DartsBoard.Orientation(Axis(rot), Radial(cx, cy)))));
                        spokenRot = rot;
                    }
                    continue;
                }

                // the aim is held: the oval stands still and the dot sweeps along it (three darts thrown: + 0x404 is the
                // region table, not a dot — review)
                if (thrown >= DartsPerRound) { StopTone(ref held); continue; }
                float dx = F(0x3EC + thrown * 8), dy = F(0x3F0 + thrown * 8);
                if (!held) { held = true; heldTarget = _ring >= 0 ? int.MaxValue : aimSpot; prevAt = 0; }   // MaxValue: the target chosen
                float ax = dx, ay = dy;   // ahead by the output's delay: the tone is heard where the dot is when it is heard
                if (prevAt != 0 && now > prevAt)
                {
                    float dt = (now - prevAt) / 1000f;
                    ax += (dx - prevX) / dt * AheadSeconds;
                    ay += (dy - prevY) / dt * AheadSeconds;
                }
                prevX = dx; prevY = dy; prevAt = now;
                float axis = Axis(rot) * MathF.PI / 180f;
                float along = (ax - cx) * MathF.Cos(axis) + (ay - cy) * MathF.Sin(axis);
                float dist = MathF.Sqrt((ax - cx) * (ax - cx) + (ay - cy) * (ay - cy));
                SpotName(ax, ay, out int under);
                // both bulls are 50: one target; the target chosen: OnTarget (a single either ring)
                bool onTarget = heldTarget == int.MaxValue ? OnTarget(under)
                    : heldTarget != int.MinValue && (under == heldTarget || (heldTarget is -1 or -2 && under is -1 or -2));
                _tone.Set(dist / Sweep, along / Sweep, onTarget);
            }
            catch (Exception ex)
            {
                _tone.Off();
                WithdrawRows();   // the rows not left up over a failed poll (the darts review's minor 3, 2026-11-11)
                LogError($"[Darts] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
            finally { _aiming = aimingNow; }
        }
    }

    /// <summary>The darts landed this round: + 0xEEC — but at the RESULTS the round's last dart has not moved it on.</summary>
    private int Landed(int step, int thrown, int score)
    {
        if (step != StepResults) return thrown;
        // the round's LAST dart (the third, or the one that busts) does not move the count on: it is the one at the count itself
        // (heard 2026-10-21: "Round 1: 17 points" after 4, 13 and a missed third dart)
        int done = Math.Min(thrown + 1, DartsPerRound);
        // a checkout before the third dart DOES move the count on: the slot after it was never thrown (heard 2026-10-21, a phantom
        // "Single 10" after "Double 12, 0 left": region 0 with 0 points — Single 10 scores 10)
        if (score == 0 && done > thrown && I(0x10E0 + thrown * 4) == 0 && I(0x2B8 + thrown * 4) == 0) done = thrown;
        return done;
    }

    /// <summary>The INFO ROWS, offered again when what they say changes (a dart, the round, the target, the oval's spot and way).</summary>
    private void OfferRows(nint work, int step, int round, int score, int landed, bool partner, bool bust, float cx, float cy, int spotId)
    {
        bool aim = step == StepAim && !partner;   // the way to the target only while the player aims
        var key = (work, round, score, landed, step, _ring, _number, aim ? spotId : 0, aim ? (int)cx >> 3 : 0, aim ? (int)cy >> 3 : 0, bust, partner);
        if (MenuPanel.HeldByAnother(this) || key == _rowsKey && MenuPanel.Owns(this)) return;

        var none = Array.Empty<string>();
        var rows = new List<Battle.PanelCursor.Row>(4);
        // the points left, and the game's CHECKOUT when it shows one
        rows.Add(new((bust ? ModWords.Get("darts.bust", "Bust. ") : "") + ModWords.Fill("darts.left", "{s1} left.", ("s1", score)) + (Checkout(score) is { } c ? ModWords.Fill("darts.checkout", " Checkout: {s1}.", ("s1", c)) : ""), none));
        // the round, and the darts left in it
        int left = Math.Max(0, DartsPerRound - landed);
        rows.Add(new(ModWords.Fill("darts.round", "Round {s1}", ("s1", ModWords.Of(round + 1, Rounds))) + (partner ? ModWords.Get("darts.partner_throws", ", your partner throws. ") : ". ")
                     + (left == 0 ? ModWords.Get("darts.no_darts_left", "No darts left.") : ModWords.Plural("darts.darts_left", left, "{n} dart left.", "{n} darts left.").Replace("{n}", ModWords.Number(left))), none));   // lang: id (a slot)
        // this round's darts, as the RESULT column shows them
        var darts = new System.Text.StringBuilder(landed == 0 ? ModWords.Get("darts.none_yet", "No darts yet this round.") : ModWords.Get("darts.this_round", "This round:"));
        int total = 0;
        for (int d = 0; d < landed && d < DartsPerRound; d++)
        {
            darts.Append(' ').Append(DartLine(I(0x10E0 + d * 4), I(0x2B8 + d * 4)));
            total += I(0x2B8 + d * 4);
        }
        if (landed > 0) darts.Append(bust ? ModWords.Get("darts.bust_end", " Bust.") : " " + ModWords.Plural("darts.points", total, "{n} point.", "{n} points.").Replace("{n}", ModWords.Number(total)));   // lang: id (a slot)
        rows.Add(new(darts.ToString(), none));
        // the target chosen, and its way from the oval while the player aims
        rows.Add(new(_ring < 0 ? ModWords.Get("darts.no_target", "No target.") : ModWords.Fill("darts.target", "Target: {s1}.", ("s1", DartsBoard.TargetName(_ring, _number))) + (aim ? " " + Way(cx, cy, spotId) : ""), none));

        MenuPanel.Set(this, $"darts {work:X} {round}", rows, rowsOnly: true);
        _rowsKey = key;
        _rowsUp = true;
    }

    private void WithdrawRows()
    {
        if (!_rowsUp) return;
        MenuPanel.Clear(this);
        _rowsUp = false;
        _rowsKey = default;
    }

    /// <summary>The game's CHECKOUT hint: the one dart that finishes <paramref name="score"/> ("Double 16", "Bull"), or null (none
    /// for that score, or over 60).</summary>
    private static string? Checkout(int score)
    {
        if (score is < 1 or > CheckoutMax) return null;
        int number = 0, ring = 0;
        nint at = CheckoutTable + score * CheckoutStride;
        if (!TryReadRaw(at, &number, 4) || !TryReadRaw(at + 4, &ring, 4) || number is < 1 or > 50) return null;
        return ring switch
        {
            0 => number == 50 ? DartsBoard.Bull : number <= 20 ? DartsBoard.Single(number) : null,
            1 when number <= 20 => DartsBoard.Double(number),
            2 when number <= 20 => DartsBoard.Triple(number),
            _ => null,
        };
    }

    /// <summary>Step the target: <paramref name="rings"/> inward (−) / outward (+), clamped; <paramref name="numbers"/> round the board,
    /// wrapping (from a bull it goes to the triple). The first press starts at the spot under the oval, else Triple 20.</summary>
    private void MoveTarget(int rings, int numbers, int spotId)
    {
        if (_ring < 0)
        {
            (_ring, _number) = spotId == -2 ? (DartsBoard.InnerBullRing, 20) : spotId == -1 ? (DartsBoard.BullRing, 20) : (3, 20);
            if (spotId >= 0 && spotId < DartsBoard.Regions && _points[spotId % DartsBoard.PerRing] is >= 1 and <= 20 and var n)
                (_ring, _number) = ((spotId / DartsBoard.PerRing) switch { 0 => 2, 1 => 3, 2 => 4, _ => 5 }, n);
            rings = numbers = 0;   // the first press names where it starts
        }
        _ring = Math.Clamp(_ring + rings, 0, DartsBoard.TargetRings - 1);
        if (numbers != 0 && _order.Length == DartsBoard.PerRing)
        {
            if (_ring <= DartsBoard.BullRing) _ring = 3;
            int at = Array.IndexOf(_order, _number);
            _number = _order[(((at < 0 ? 0 : at) + numbers) % DartsBoard.PerRing + DartsBoard.PerRing) % DartsBoard.PerRing];
        }
    }

    /// <summary>The spot <paramref name="under"/> (a SpotName id) is the target chosen: its region, a single of its number in either ring,
    /// either bull for a bull.</summary>
    private bool OnTarget(int under)
    {
        if (_ring < 0) return false;
        if (_ring <= DartsBoard.BullRing) return under is -1 or -2;
        int game = DartsBoard.GameRing(_ring);
        if (under == DartsBoard.RegionOf(game, _number, _points)) return true;
        return game is 0 or 2 && (under == DartsBoard.RegionOf(0, _number, _points) || under == DartsBoard.RegionOf(2, _number, _points));
    }

    /// <summary>"on it" or which way the target lies from the oval's centre: "up and a little left".</summary>
    private string Way(float cx, float cy, int spotId)
    {
        if (OnTarget(spotId)) return ModWords.Get("darts.on_it", "On it.");
        float tx = F(0xEAC), ty = F(0xEB0);
        if (_ring > DartsBoard.BullRing && DartsBoard.RegionOf(DartsBoard.GameRing(_ring), _number, _points) is var r and >= 0)
            (tx, ty) = DartsBoard.Centre(_regions.AsSpan(r * 8, 8));
        string way = DartsBoard.Direction(tx - cx, ty - cy, HereCm, LittleCm);
        return char.ToUpperInvariant(way[0]) + way[1..] + ".";
    }

    private void StopTone(ref bool held)
    {
        _tone.Off();
        held = false;
    }

    /// <summary>"Triple 13, 39." / "Single 4." / "Bull, 50." / "Off the board." — a thrown dart from the game's own record.</summary>
    private string DartLine(int region, int points)
    {
        if (points == 50) return ModWords.Fill("darts.with_points", "{s1}, {s2}", ("s1", DartsBoard.Bull), ("s2", 50)) + ".";   // no region scores 50; FUN_14140B000 gives a bull as region −1
        if (DartsBoard.Name(region, _points) is not { } name) return points == 0 ? DartsBoard.OffBoard + "." : $"{points}.";
        return DartsBoard.IsSingle(region) ? $"{name}." : $"{name}, {points}.";   // "Single 4, 4" said the number twice   // lang: mod text
    }

    /// <summary>The spot at (x, y): "Inner bull", "Bull", a region, "Off the board". <paramref name="id"/> tells two spots apart
    /// (−2 inner bull, −1 bull, a region's index, −3 off the board, int.MinValue unknown).</summary>
    private string SpotName(float x, float y, out int id)
    {
        float bx = F(0xEAC), by = F(0xEB0), dist = MathF.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by));
        if (dist <= F(0xEBC)) { id = -2; return DartsBoard.InnerBull; }
        if (dist <= F(0xEB4)) { id = -1; return DartsBoard.Bull; }
        int region = DartsBoard.Find(_regions, x, y);
        if (region >= 0 && DartsBoard.Name(region, _points) is { } name) { id = region; return name; }
        if (dist > F(0xEC4) * 0.75f - 30f) { id = -3; return DartsBoard.OffBoard; }
        id = int.MinValue;
        return "";
    }

    private static float Axis(float rot) => 90f + rot * UnitDegrees;
    private float Radial(float x, float y) => MathF.Atan2(y - F(0xEB0), x - F(0xEAC)) * 180f / MathF.PI;

    private int I(int o) => BitConverter.ToInt32(_buf, o);
    private float F(int o) => BitConverter.ToSingle(_buf, o);
}
