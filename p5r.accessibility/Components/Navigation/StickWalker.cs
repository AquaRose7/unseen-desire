using System.Numerics;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE AUTO WALK, Backspace: THE STICK WALK (Haru, 2026-11-12: the rail "is buggy and may break saves"; design `2026-11-12-stick-walk-design.md`;
/// the only walk since 2026-11-15 - the rail, FLD_MODEL_RUN_TRANSLATE, is kept for reference in `Components\legacy\AutoWalker.cs`, not compiled).
/// The route the rail walked, but the GAME moves Joker: the mod holds the left stick toward the route's next corner against the camera (<see cref="StickFeed"/>, a
/// keyboard player's game answered a pad by <see cref="VirtualPad"/>) and the game walks him — its speed, its stairs, its collision. He can never
/// end up where a player could not walk. Each tick (33 ms) reads where he really is and steers again (<see cref="DriveSteer"/>,
/// <see cref="SteerProfile.Walk"/>: one push of 0.55, the game's dash on top while the player holds their run key, ended a coast before the end).
/// Ends (<see cref="StickWalkerRules"/>): the player's own move (silent, the input theirs at once), the target's own prompt (the arrival sound),
/// the route's end (turned the way the trigger asks — a rotation, never a move — then the arrival line), no progress twice (said, and the
/// spot logged with whether the walk map has a wall there), the game taking Joker, the field changing, focus lost (silent).
/// The start-time guards (first paid for by the rail, `legacy\AutoWalker.cs`): cover, an action playing, a laser's hit, the trigger zone, the 20 m limit.
/// </summary>
internal sealed class StickWalker
{
    /// <summary>What a start did: walking, no route, past the limit, already there, hidden in cover or busy, or no stop where his body fits.</summary>
    internal enum Started { Yes, NoRoute, TooFar, Here, Hidden, Tight }

    /// <summary>THE LIMIT (Haru, 2026-10-25: "limit auto walk to 20 meters so anything beyond it can't be auto walked to, default on"): with the mod
    /// menu's "Limit auto walk to 20 meters" on, a route longer than this is not walked (nor driven, in Mementos' car); P guides there instead.</summary>
    internal const float LimitCm = 2000f;
    internal const string LimitKey = "auto_walk_limit";
    internal static bool LimitOn => ModSettings.GetBool(LimitKey, Defaults.AutoWalkLimit);

    private const int TickMs = 33;
    private const float StuckCm = 30f;              // moved less than this in StickWalkerRules.StuckMs = no progress
    private const float OffRouteCm = 500f;          // this far off the leg: plan again from here
    private const long ReplanMs = 2000;
    private const long NoPositionMs = 1000;
    private const long LogEveryMs = 500;
    private const float ShortCm = 150f;             // a stop this far from its thing says where the thing is
    private const float WallReachCm = 70f;          // the stuck line's "a wall": the walk map has one this near the push's way (WallBump's)

    private readonly object _lock = new();
    private volatile bool _active;
    private bool _holding;
    private WalkMap? _map;
    private List<Vector2> _corners = new();
    private Vector2 _start;
    private Vector3 _goal, _stopAt;
    private int _aim, _pc;
    private string _name = "", _said = "";
    private Vector3? _shutDoor;          // the shut door this walk goes to (FieldNavigator.WalkToShutDoor), null for any other walk
    private const int CheckKind = 1;     // CheckPrompt's kind of a thing to examine ("Button": kind 1 id 155)
    private const float CheckNearShutCm = 500f;
    private (int, int, int) _field;
    private (float X, float Z)? _face;
    private PromptZone? _zone;
    private Func<float, float, bool>? _keepOff;   // this walk's no-stop test (a shut door's body), for the replan too
    private Func<float, float, bool>? _avoid;     // ground this walk never crosses (the bandit's other trigger line), for the replan too
    private bool _promptAtStart;
    private int _stuckReplans;                      // no-progress replans this walk (StickWalker's Stuck branch)
    private bool _lookedAtPerson;                   // the camera turned toward the walk's person this walk (LookAtPerson)
    private const int MaxStuckReplans = 3;
    private const float BlockedAheadCm = 60f;      // where the game stopped him: the ground this far ahead of his push
    private Vector2 _lastSeen, _loggedAtPos;
    private long _startedAt, _lastMovedAt, _lastReplan, _noPositionSince, _heldSince, _loggedAt;
    private int _rideOuts;                          // the game's short holds waited out in a row (StickWalkerRules.HoldEnds: the rain's umbrella)
    private Vector2 _rideOutAt;                     // where the last one was
    private long _intoSince;                        // carrying on into the trigger / onto the ledge since (StickWalkerRules), 0 = not
    private long _steppedAt;                        // the last tick he moved PressCm or more (pressed against a ledge: StickWalkerRules.OntoLedge)
    private Vector2 _prevHere;
    private Action? _then;                          // a step's walk: what to do once the game has moved him through it (a ticket gate: on to the target)
    private long _stepWaitSince;                    // a step's walk at its end, waiting for the game's push
    private bool _ledgeByBeam;                      // a laser on near the ledge stop: no carrying on past it (StickWalkerRules.NearBeam)
    private const float PressCm = 1.5f;
    private (float Right, float Ahead) _push;
    private Vector2 _aimWay;                        // the world way the last push aimed (the stuck line's wall check)

    internal StickWalker() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.StickWalker" }.Start();

    public bool Active => _active;

    /// <summary>"&lt;P&gt; guides you there" (on a pad its chord) in the game's language, the keys as the player's keyboard / pad names them.</summary>
    internal static string GuidesYouThere() => KeyBindings.PadInUse
        ? PadWords.Say(ModWords.Get("nav.walk.guides_pad", "LT and Y guide you there"))
        : Input.KeyLayout.Say(ModWords.Get("nav.walk.guides_keys", "<P> guides you there"));

    public Started Start(WalkMap map, string name, Vector3 from, Vector3 goal, int pc, (int, int, int) field, (float X, float Z)? face = null,
                                    string? label = null, PromptZone? zone = null, Func<float, float, bool>? keepOff = null, Func<float, float, bool>? avoid = null,
                                    Action? then = null, Vector3? shutDoor = null)
    {
        // A SHUT DOOR's walk, stuck at the door, ends at a check prompt up there (its Button: 156_6's way to Weapon Production, Haru 2026-12-06)
        _shutDoor = shutDoor;
        _keepOff = keepOff;
        _avoid = avoid;
        string said = label ?? name;
        // THE RAIL'S START-TIME GUARDS, as they are (the rail's, 2026-09 - 11): each was paid for
        if (Cover.TryGet(out var cover) && cover.Hidden)
        {
            Speech.SayAsync(CoverWords.LeaveFirst(KeyBindings.Keys(KeyBindings.Cancel)));
            return Started.Hidden;
        }
        if (Field.InAction())
        {
            Log("[StickWalk] an action plays: not started");
            Speech.SayAsync(ModWords.Get("nav.walk.still_moving", "A moment, Joker is still moving."));
            return Started.Hidden;
        }
        if (Beams.JokerHit())
        {
            Speech.SayAsync(ModWords.Get("nav.walk.laser_hit", "Hit by the laser, a moment."));
            return Started.Hidden;
        }
        // the route: into the target's trigger when it has one, else where his body fits, a ledge's stop exact — as the rail planned it
        // WIDE: a body's width off blocked ground where there is room — the game walks his body (WalkMap's AStar, wide)
        var inZone = face == null && zone is { HasArea: true } area ? map.FindStandingPathIn(from, area, goal.Y, wide: true, keepOff, avoid) : null;
        if (face == null && inZone == null && zone is { HasArea: true } outOfReach) zone = PromptZone.Toward(outOfReach.Centre.X, outOfReach.Centre.Y);
        var corners = face != null ? map.FindPath(from, goal, wide: true, avoid) : inZone ?? map.FindStandingPath(from, goal, wide: true, keepOff, avoid);
        if (corners == null)
        {
            if (face != null || map.FindPath(from, goal) == null) return Started.NoRoute;
            Speech.SayAsync(ModWords.Fill("nav.walk.too_tight", "{s1}: too tight a spot for auto walk; {s2}.", ("s1", said), ("s2", GuidesYouThere())));
            return Started.Tight;
        }
        if (corners.Count == 0)
        {
            Speech.SayAsync(ModWords.Fill("nav.fn.here", "{s1}, here.", ("s1", said)));
            if (zone is { } at0) TurnFor(at0, pc, from);
            else if (face is { } ledge0) TurnTo(pc, MathF.Atan2(ledge0.X, ledge0.Z) * 180f / MathF.PI);
            return Started.Here;
        }
        if (face != null && Vector2.Distance(new(corners[^1].X, corners[^1].Z), new(goal.X, goal.Z)) < 25f) corners[^1] = goal;
        float length = 0; Vector3 at = from;
        foreach (var c in corners) { length += Vector3.Distance(at, c); at = c; }
        if (LimitOn && length > LimitCm)
        {
            Speech.SayAsync(ModWords.Fill("nav.walk.too_far", "{s1}: {s2} to walk. Auto walk goes up to {s3}; {s4}.", ("s1", said),
                ("s2", ModWords.Meters(length / 100f, "F0")), ("s3", ModWords.Meters(LimitCm / 100f, "F0")), ("s4", GuidesYouThere())));
            return Started.TooFar;
        }
        // the hands: the game's own movement keys (the keys channel, when no pad is read) and every key of the four move actions (the player's move)
        StickFeed.SetKeys(Key(KeyBindings.MoveForward), Key(KeyBindings.MoveBack), Key(KeyBindings.MoveLeft), Key(KeyBindings.MoveRight));
        InputBlock.SetMoveKeys(KeyBindings.MoveDiks());
        long now = Environment.TickCount64;
        lock (_lock)
        {
            (_map, _goal, _name, _said, _field, _pc, _face, _zone) = (map, goal, name, said, field, pc, face, zone);
            _corners = corners.Select(p => new Vector2(p.X, p.Z)).ToList();
            _stopAt = corners[^1];
            _start = new Vector2(from.X, from.Z);
            _aim = 0;
            _promptAtStart = PromptMeans(CheckPrompt.CurrentName, name);
            _stuckReplans = 0;
            _lookedAtPerson = false;
            (_intoSince, _steppedAt, _prevHere) = (0, now, new Vector2(from.X, from.Z));
            _ledgeByBeam = face != null && StickWalkerRules.NearBeam(new Vector2(corners[^1].X, corners[^1].Z), Beams.Live(field.Item1, field.Item2).Select(l => l.Beam), StickWalkerRules.BeamClearCm);
            (_lastSeen, _lastMovedAt, _lastReplan, _noPositionSince, _heldSince, _startedAt, _rideOuts) = (_start, now, now, 0, 0, now, 0);
            (_loggedAt, _loggedAtPos, _push) = (now, _start, (0f, 0f));
            (_then, _stepWaitSince) = (then, 0);
            _active = true;
        }
        Log($"[StickWalk] to '{said}': {corners.Count} corners, {length / 100f:F1} m, stops at ({corners[^1].X:F0}, {corners[^1].Z:F0}), room {map.BodyRoom(corners[^1])}, "
            + $"{Vector2.Distance(new(corners[^1].X, corners[^1].Z), new(goal.X, goal.Z)) / 100f:F1} m from it; the stick by {(InputBlock.PadPolled ? "the pad" : "the keys")}");
        Speech.SayAsync(ModWords.Fill("nav.walk.walking_to", "Walking to {s1}, {s2}.", ("s1", said), ("s2", ModWords.Meters(length / 100f, length < 1000 ? "F1" : "F0"))));
        return Started.Yes;
    }

    private static int Key(int action) => KeyBindings.Usages(action) is { Length: > 0 } u ? StickFeed.DikOfHid(u[0]) : 0;

    /// <summary>Is the game's prompt now the target's own (StickWalkerRules.PromptMeans: by the prompt's ROW, every language)? (The auto drive's too.)</summary>
    internal static bool PromptMeans(string prompt, string name)
        => CheckPrompt.Current is var (kind, id) && StickWalkerRules.PromptMeans(prompt, kind, id, name);

    /// <summary>Standing in a trigger: turn him the way it asks, unless he faces a way it takes already (a rotation, never a move).</summary>
    internal static void TurnFor(PromptZone zone, int pc, Vector3 at)
    {
        if (Field.TryGetPlayerFacing(out float fx, out float fz) && zone.FacingOk(at.X, at.Z, fx, fz)) return;
        if (zone.FaceFrom(at.X, at.Z) is not { } way) return;
        float yaw = MathF.Atan2(way.X, way.Y) * 180f / MathF.PI;
        Flow.TryPostQuiet(f => { if (Field.InAction()) return; f.FLD_MODEL_SET_ROTATE(pc, 0f, yaw, 0f, 0); Flow.Settle(); });
    }

    /// <summary>Stop: the stick let go (the input comes back on the worker's next tick, after the keyboard's way back). Safe when idle.</summary>
    public void Stop(string? say, bool byMovement = false)
    {
        lock (_lock) { if (!_active) return; _active = false; _then = null; }
        StickFeed.Clear();
        if (say == null) return;
        if (byMovement) Speech.SayEventAsync(say); else Speech.SayAsync(say);
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(TickMs);
            try { lock (_lock) Tick(); }
            catch (Exception ex)
            {
                lock (_lock) _active = false;
                StickFeed.Clear();
                LogError($"[StickWalk] {ex.GetType().Name}: {ex.Message}");
                Keep();   // the input back first: the player's keys were dead through the second's pause (review, 2026-11-14)
                Thread.Sleep(1000);
            }
            finally { Keep(); }
        }
    }

    /// <summary>The game sees none of the player's input while the walk holds the stick. At the end: the stick let go FIRST, a keyboard player's
    /// screen given its keys back (one read of Scroll Lock: the fed stick turned the game's device flag to the pad — the gate, 2026-11-12), then
    /// the input back.</summary>
    private void Keep()
    {
        bool want = _active;
        if (want == _holding) return;
        if (want) InputBlock.Block(InputBlock.AutoWalk);
        else
        {
            StickFeed.Clear();
            if (StickFeed.UsePad && !KeyBindings.PadInUse)
            {
                StickFeed.Kick();
                for (int i = 0; i < 10 && !StickFeed.Kicked; i++) Thread.Sleep(10);
            }
            InputBlock.Release(InputBlock.AutoWalk);
        }
        _holding = want;
    }

    private void End(string why, string? say = null, bool byMovement = false)
    {
        Log($"[StickWalk] to '{_said}' ended: {why}");
        Stop(say, byMovement: byMovement);
    }

    private void Tick()
    {
        if (!_active) return;
        if (!GameHasFocus()) { End("the game lost focus"); return; }
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _field) { End("the field changed"); return; }
        // the mod menu or the map cursor opened over the walk: the stick would walk on under it (the drive's review, 2026-11-10)
        if (InputBlock.HeldByOthers(InputBlock.AutoWalk)) { End("a screen of the mod took the input"); return; }
        long now = Environment.TickCount64;
        // a laser's hit plays out by itself: the stick let go, nothing else (the game moves him; no halt exists to freeze him)
        if (Beams.JokerHit()) { End("into a laser"); return; }
        if (!Field.JokerCanMove())
        {
            StickFeed.Clear();
            if (_heldSince == 0) _heldSince = now;
            // in the real world the rain's umbrella under a roof is waited out (StickWalkerRules.HoldEnds); a battle or a talk ends the walk at once
            if (StickWalkerRules.HoldEnds(now - _heldSince, !Field.IsMetaverse(major), BattleState.InBattle, _rideOuts, DialogueReader.TalkOnScreen))
                End("the game took Joker (scene / talk / battle / menu)");
            return;
        }
        if (_heldSince != 0 && now - _heldSince >= StickWalkerRules.HeldGraceMs)
        {
            // waited out: on from where he stands, the stand not counted as no progress
            _rideOuts++;
            bool placed = Field.TryGetDungeonPosition(out float hx, out _, out float hz);   // no handle: the hold may have swapped his model
            if (placed) _rideOutAt = new Vector2(hx, hz);
            // SET DOWN ELSEWHERE (StickWalkerRules.MovedByGame): the game moved him - a ticket gate - and the leg he walked is over; on to the
            // walk's own target when this was a step to it (FieldNavigator's continuation), else the walk ends where he is
            if (placed && StickWalkerRules.MovedByGame(Vector2.Distance(_prevHere, _rideOutAt)))
            {
                // ... unless the player moved during the push: their own move takes over, as anywhere in a walk (the review, 2026-11-15)
                var then = InputBlock.PlayerMovedAt > _startedAt ? null : _then;
                float moved = Vector2.Distance(_prevHere, _rideOutAt);
                _heldSince = 0;
                End($"the game moved Joker {moved / 100f:F1} m (a gate?)" + (then != null ? ": on to the walk's target" : _then != null ? ": the player moved, no walk on" : ""));
                then?.Invoke();
                return;
            }
            _lastMovedAt = now;
            _lastReplan = 0;   // a hold that set him down elsewhere: the off-route test may plan again on the next tick (the second review)
            Log($"[StickWalk] the game held Joker {now - _heldSince} ms (the umbrella under a roof?): on, {_rideOuts} in a row of {StickWalkerRules.MaxRideOuts}");
        }
        _heldSince = 0;
        // a climb, a jump or the hook's swing: the game's own motion, never pushed through
        if (Field.InAction()) { End("an action plays"); return; }
        if (!Field.TryGetPlayerPosition(_pc, out float x, out float y, out float z))
        {
            // the rain's umbrella swaps Joker's model and its handle (Field.TryGetPlayerHandle): the walk goes on with the model now there
            if (FieldNavigator.PlayerHandle is var swapped && swapped != _pc && Field.TryGetPlayerPosition(swapped, out x, out y, out z))
            {
                Log($"[StickWalk] Joker's model was swapped (handle {_pc} -> {swapped}: the umbrella?): on with it");
                _pc = swapped;
            }
            else
            {
                StickFeed.Clear();
                if (_noPositionSince == 0) _noPositionSince = now;
                else if (now - _noPositionSince > NoPositionMs) End("no position");
                return;
            }
        }
        _noPositionSince = 0;
        var here = new Vector2(x, z);
        _rideOuts = StickWalkerRules.RideOutsInARow(_rideOuts, Vector2.Distance(here, _rideOutAt));   // walked on from the last hold: a new roof

        if (Vector2.Distance(here, _lastSeen) > StuckCm) { _lastSeen = here; _lastMovedAt = now; }
        if (Vector2.Distance(here, _prevHere) >= PressCm) _steppedAt = now;
        _prevHere = here;
        bool promptUp = PromptMeans(CheckPrompt.CurrentName, _name);
        // a PERSON's prompt needs them on screen (StickWalkerRules.LookAtPerson): near them with no prompt, the camera turns toward them, once
        if (!promptUp && !_lookedAtPerson && TargetPerson() is { } person
            && StickWalkerRules.LookAtPerson(here, person, Field.TryGetCameraView(out _, out float viewYaw, out _, out _) ? viewYaw : Camera.Yaw))
        {
            // a camera the map fixes takes no turn (FLD_ROT_WORLD_CAMERA acts in modes 0 and 6 - 10): Hawaii's beach said "Camera north east." each
            // walk with the camera unmoved (2026-12-15) - not tried there; otherwise marked once the job is queued (a full queue tries again)
            if (Field.TryGetCamera(out int mode, out _) && !Field.CameraIsFree(mode)) _lookedAtPerson = true;
            else if (LookAt(here, person)) _lookedAtPerson = true;
        }
        bool inTrigger = _zone is { HasArea: true } zone && zone.Contains(x, z);
        bool inItsTrigger = promptUp && inTrigger;
        // the route's end short of the trigger its stop is in: on into it (StickWalkerRules.IntoTrigger)
        bool arrived = _intoSince != 0 || DriveSteer.Arrived(here, _corners, _start, SteerProfile.Walk);
        bool stopInTrigger = _zone is { HasArea: true } sz && sz.Contains(_corners[^1].X, _corners[^1].Y);
        long carried = _intoSince == 0 ? 0 : now - _intoSince;
        bool into = StickWalkerRules.IntoTrigger(arrived, stopInTrigger, inTrigger, carried);
        // ... and short of a ledge: on along its way until pressed against it (StickWalkerRules.OntoLedge)
        var ledgeWay = _face is { } lf && lf.X * lf.X + lf.Z * lf.Z > 1e-6f ? Vector2.Normalize(new Vector2(lf.X, lf.Z)) : Vector2.Zero;
        float pastStop = Vector2.Dot(here - _corners[^1], ledgeWay);
        bool onto = !into && !_ledgeByBeam && StickWalkerRules.OntoLedge(arrived, ledgeWay != Vector2.Zero, pastStop, _intoSince == 0 ? 0 : now - Math.Max(_steppedAt, _intoSince), carried);
        var (end, promptAtStart) = StickWalkerRules.Decide(promptUp, _promptAtStart, inItsTrigger,
            arrived && !into && !onto, now - _lastMovedAt, InputBlock.PlayerMovedAt > _startedAt);
        _promptAtStart = promptAtStart;
        switch (end)
        {
            case StickWalkerRules.End.PlayerMoved: End("the player moved"); return;
            case StickWalkerRules.End.Prompt:
                End($"its prompt is up, corner {ModWords.Of(_aim + 1, _corners.Count)}, at ({x:F0}, {z:F0})");
                Audio.UiSounds.Arrival?.Play();
                return;
            case StickWalkerRules.End.RouteEnd:
                // a step's walk (a ticket gate, _then): its end is where the game takes him through - the stick let go, a moment's wait for the
                // push (the hold above, then MovedByGame), and only then the end as it is
                if (_then != null)
                {
                    if (_stepWaitSince == 0) { _stepWaitSince = now; StickFeed.Clear(); Log("[StickWalk] at the step's end: waiting for the game to move him"); }
                    if (now - _stepWaitSince < StickWalkerRules.StepWaitMs) return;
                }
                if (_intoSince != 0)
                    Log(ledgeWay != Vector2.Zero ? $"[StickWalk] carried on {now - _intoSince} ms to the ledge, {pastStop:F0} cm past the stop"
                                                 : $"[StickWalk] carried on {now - _intoSince} ms, {(inTrigger ? "in" : "still OUTSIDE")} its trigger");
                Arrive(new Vector3(x, y, z));
                return;
            case StickWalkerRules.End.Stuck:
            {
                // STUCK AT A SHUT DOOR with a check prompt up where he stands (156_6's Weapon Production: its Button, Haru 2026-12-06): the walk ends there and
                // says so - no replan pushes into the closed door again. Only when stuck: most shut doors with a prompt near are locked ones opened
                // from the other side later (Haru), and a walk that reaches its door is left as it was
                if (_shutDoor is { } shut && CheckPrompt.Current.Kind == CheckKind && CheckPrompt.CurrentName is { Length: > 0 } check
                    && !PromptMeans(check, _name) && Vector2.Distance(here, new Vector2(shut.X, shut.Z)) < CheckNearShutCm && PeopleNear(here).Count == 0)
                {
                    End($"stuck at the shut door, {Vector2.Distance(here, new Vector2(shut.X, shut.Z)) / 100f:F1} m from it, with '{check}' up at ({x:F0}, {z:F0})");
                    Audio.UiSounds.Arrival?.Play();
                    Speech.SayEventAsync(ModWords.Fill("nav.walk.door_shut", "{s1}. The door ahead is shut.", ("s1", check)));
                    return;
                }
                // a person standing on the route (the walk map knows no people; the game's collision does): planned again round them. And where the
                // map has NO wall the game's stop is the answer: the ground just ahead of his push is blocked (Akihabara's crowd, a prop no file holds) -
                // kept clear of too, up to MaxStuckReplans times a walk; a wall the map has gets its one replan as before
                var people = PeopleNear(here);
                var keep = people.Select(p => p.At).ToList();
                bool unmapped = WallWords(new Vector3(x, y, z)) == "no wall on the map" && _aimWay.LengthSquared() > 0.0001f;   // lang: mod text
                if (unmapped) keep.Add(here + Vector2.Normalize(_aimWay) * BlockedAheadCm);
                if (_stuckReplans < (unmapped ? MaxStuckReplans : 1)
                    && Replan(new Vector3(x, y, z), $"no progress{(people.Count > 0 ? $", {people.Count} people near" : "")}{(unmapped ? ", blocked ahead where the map has no wall" : "")}", keep))
                { _stuckReplans++; _lastMovedAt = now; return; }
                // the NEAREST one with a name of his own - never a pair's "Listen" (the review, 2026-11-15: "Listen is in the way")
                string? who = people.Where(p => p.Name.Length > 0 && p.Name != FieldNavigator.ListenName).OrderBy(p => Vector2.Distance(p.At, here))
                                    .Select(p => p.Name).FirstOrDefault() ?? (people.Count > 0 ? ModWords.Get("nav.walk.someone", "someone") : null);
                End($"stuck at ({x:F0}, {y:F0}, {z:F0}), corner {ModWords.Of(_aim + 1, _corners.Count)}, {WallWords(new Vector3(x, y, z))}"
                    + (people.Count > 0 ? $", {people.Count} people within {PeopleNearCm / 100f:F1} m ({string.Join(", ", people.Select(p => p.Name.Length > 0 ? p.Name : "unnamed"))})" : ""),
                    who != null ? ModWords.Fill("nav.walk.in_the_way", "Auto walk stopped, {s1} is in the way.", ("s1", who))
                               : ModWords.Get("nav.walk.something_in_the_way", "Auto walk stopped, something is in the way."), byMovement: true);
            }
                return;
        }

        if (into || onto)
        {
            if (_intoSince == 0)
            {
                _intoSince = now;
                Log(onto ? $"[StickWalk] at the route's end ({x:F0}, {z:F0}), {-pastStop:F0} cm short of the ledge's stop: on along its way"
                         : $"[StickWalk] at the route's end ({x:F0}, {z:F0}) outside its trigger: on into it");
            }
            // at a walk toward the trigger's middle, or along the ledge's way, no lean off the walls: the stop is a step away
            Camera.Request();
            float intoYaw = Field.TryGetCameraView(out _, out float memYaw0, out _, out _) ? memYaw0 : Camera.Yaw;
            // toward a POINT, re-aimed every tick (the route's own way): a fixed way walked 40 degrees off it on a camera yaw just after a teleport
            // (155_5's Jump Down 12 and Climb 7 in the actions sweep, 2026-11-14: 60 - 76 cm off the ledge, no prompt)
            if (onto && _corners[^1] + ledgeWay * StickWalkerRules.LedgePastCm - here is var ahead && ahead.LengthSquared() > 1f) _aimWay = Vector2.Normalize(ahead);
            else if (_zone is { } tz && tz.AimFrom(x, z) - here is var mid && mid.LengthSquared() > 1f) _aimWay = Vector2.Normalize(mid);
            _push = DriveSteer.Push(_aimWay.X * 100f, _aimWay.Y * 100f, intoYaw, SteerProfile.Walk.MinTilt);
            StickFeed.UsePad = InputBlock.PadPolled;
            StickFeed.Set(_push.Right, _push.Ahead);
            StickFeed.Dash = false;
            return;
        }

        _aim = DriveSteer.Aim(here, _corners, _start, _aim, SteerProfile.Walk);
        var corner = _corners[_aim];
        var legFrom = _aim == 0 ? _start : _corners[_aim - 1];
        if (DistanceToSegment(here, legFrom, corner) > OffRouteCm && now - _lastReplan > ReplanMs && Replan(new Vector3(x, y, z), "off the route")) return;

        // THE CAMERA AS IT IS NOW: its work's yaw (camWork + 0x304, a free read, every tick) — Camera.Yaw comes from a builtin posted only while
        // the Flow worker is idle and sat at 170 for four seconds while the game's free camera swung behind the walking Joker; every push then
        // pointed 30 - 40 degrees off and he walked into walls (the night sweep's pilot, 151_2, 2026-11-13). The builtin's value only when no read.
        Camera.Request();
        float flowYaw = Camera.Yaw;
        float yaw = Field.TryGetCameraView(out _, out float memYaw, out _, out _) ? memYaw : flowYaw;
        bool last = _aim == _corners.Count - 1;
        float turn = last ? 0f : DriveSteer.TurnDeg(legFrom, corner, _corners[_aim + 1]);
        float toCorner = Vector2.Distance(here, corner);
        bool run = Hotkeys.ShiftHeld || PadKeys.RightTriggerHeld;
        // aimed along the leg, not at the far corner (DriveSteer.Carrot): the clear line the route found is where he walks
        var carrot = DriveSteer.Carrot(here, _corners, _start, _aim, SteerProfile.Walk);
        if ((carrot - here).LengthSquared() > 1f) _aimWay = Vector2.Normalize(carrot - here);
        // a body's width off the walls the map knows (DriveSteer.Repel), faded over the last metre so a stop against a wall is still reached
        var lean = _map is { } m ? DriveSteer.Repel(d => m.ClearDistance(new Vector3(x, y, z), d.X, d.Y, SteerProfile.Walk.RepelCm + 10f), SteerProfile.Walk.RepelCm) : Vector2.Zero;
        if (last) lean *= Math.Clamp(toCorner / 100f, 0f, 1f);
        var way = _aimWay + lean;
        // in cm, as Push reads it: a unit direction is under its 1 cm "no push" (the first build of the lean stood every walk still)
        _push = DriveSteer.Push(way.X * 100f, way.Y * 100f, yaw, DriveSteer.Tilt(toCorner, last, turn, SteerProfile.Walk));
        StickFeed.UsePad = InputBlock.PadPolled;
        StickFeed.Set(_push.Right, _push.Ahead);
        StickFeed.Dash = DriveSteer.Dash(toCorner, last, turn, SteerProfile.Walk, run);

        if (now - _loggedAt >= LogEveryMs)
        {
            var moved = here - _loggedAtPos;
            float secs = (now - _loggedAt) / 1000f;
            LogDebug($"[StickWalk] at ({x:F0}, {z:F0}), corner {_aim + 1}/{_corners.Count} {toCorner / 100f:F1} m, camera {yaw:F0} (builtin {flowYaw:F0}), push ({_push.Right:F2}, {_push.Ahead:F2})"
                     + $"{(StickFeed.Dash ? " dash" : "")} by {(StickFeed.UsePad ? "pad" : "keys")}; moving {moved.Length() / secs / 100f:F1} m/s");
            (_loggedAt, _loggedAtPos) = (now, here);
        }
    }

    private const float PeopleNearCm = 150f;   // a person this near a stuck walk may be what stops him
    private const float PersonClearCm = 60f;   // the ground a route keeps off round such a person (his body and Joker's)
    private const float OwnGroundCm = 35f;     // ... but never the ground Joker stands on: the route must be able to leave it
    private const float TargetPersonCm = 150f; // a person of the walk's own name this near its goal is its target (a talk, a Listen pair), never avoided

    /// <summary>The people standing within <see cref="PeopleNearCm"/> of him, the walk's own target excepted: the list's (FieldNavigator.People: the live
    /// read, else the placement on file - Sojiro has no live position; its names, its spoiler rules), and the nameless passers-by the list leaves out,
    /// where the game has them now (their live position; "" for their name: Akihabara's crowd).</summary>
    private List<(Vector2 At, string Name)> PeopleNear(Vector2 here)
    {
        var goal = new Vector2(_goal.X, _goal.Z);
        bool Near(Vector2 at) => Vector2.Distance(at, here) <= PeopleNearCm;
        // the walk's own target: the person of its name at its goal (Sojiro on the bean shelf is no target of a walk to the bean shelf)
        bool Target((Vector2 At, string Name) p) => p.Name.Length > 0 && p.Name == _name && Vector2.Distance(p.At, goal) < TargetPersonCm;
        var near = FieldNavigator.People.Where(p => Near(p.At) && !Target(p)).ToList();
        var targets = FieldNavigator.People.Where(Target).ToList();
        bool assembled = Field.TryGetCurrent(out int major, out _, out _) && WalkMap.IsAssembled(major);
        if (Field.TryGetLiveNpcs(_live))
            foreach (var p in _live.Values)
            {
                // the list's own rule (AddLiveNpcs): on an assembled floor (Mementos) one not shown is the party out of sight, nobody in the way
                if (!p.HasPosition || p.Hidden || assembled && !p.Shown) continue;
                var at = new Vector2(p.X, p.Z);
                if (Near(at) && !near.Any(n => Vector2.Distance(n.At, at) < SamePersonCm) && !targets.Any(n => Vector2.Distance(n.At, at) < SamePersonCm))
                    near.Add((at, ""));
            }
        // the city's random crowd (Native.Crowd, the task "field crowd CTRL(NEW)"): nameless, standing where its spots put them this visit
        _crowd.Clear();
        if (Native.Crowd.TryGet(_crowd))
            foreach (var c in _crowd)
            {
                var at = new Vector2(c.X, c.Z);
                if (Near(at) && !near.Any(n => Vector2.Distance(n.At, at) < SamePersonCm)) near.Add((at, ""));
            }
        return near;
    }
    private readonly Dictionary<int, Field.LiveNpc> _live = new();

    /// <summary>The walk's own person: the one of its name at its goal (a talk, a Listen pair), where the list has them now; null for a thing.</summary>
    private Vector2? TargetPerson()
    {
        var goal = new Vector2(_goal.X, _goal.Z);
        foreach (var p in FieldNavigator.People)
            if (p.Name.Length > 0 && p.Name == _name && Vector2.Distance(p.At, goal) < TargetPersonCm) return p.At;
        // a friend walking with him (Hawaii's Ryuji) by name alone: one of each, and they follow him away from the walk's goal (the review, 2026-12-15)
        foreach (var p in FieldNavigator.Walkers)
            if (p.Name.Length > 0 && p.Name == _name) return p.At;
        return null;
    }

    /// <summary>Turns the camera toward the walk's person (the camera keys' builtin, at once) so the game offers their prompt: a camera the
    /// player holds is held at the new point, as Shift + J / L leave it; the new direction is said, queued (the walk caused it).</summary>
    /// <returns>False when the Flow queue refused the job (tried again on the next tick).</returns>
    private static bool LookAt(Vector2 here, Vector2 person)
    {
        float target = StickWalkerRules.YawToward(here, person);
        return Flow.TryPost(f =>
        {
            if (!Field.JokerCanMove() || Field.InAction()) return;   // a scene or an action took him meanwhile: the camera is not ours
            if (Cover.TryGet(out var cover) && cover.Hidden) return;  // in cover the camera is the cover's
            float was = f.FLD_CAMERA_GET_YAW(); Flow.Settle();
            f.FLD_ROT_WORLD_CAMERA((int)MathF.Round(target), 0); Flow.Settle();
            float after = f.FLD_CAMERA_GET_YAW(); Flow.Settle();
            bool held = !float.IsNaN(Camera.OwnerHeldYaw);
            if (held) Camera.HoldYaw(target); else Camera.Said(after);
            Log($"[StickWalk] the walk's person is off screen: camera yaw {was:F0} -> asked {target:F0} -> now {after:F0}{(held ? ", held there" : "")}");
            // said only when it turned: a camera that refused the turn is where the player last heard it
            if (MathF.Abs(StickWalkerRules.YawDelta(was, after)) > 2f)
                Speech.SayEventAsync(ModWords.Fill("nav.fn.camera", "Camera {s1}.", ("s1", CompassWords.Name16(CompassWords.Wind16(after)))));
        });
    }
    private readonly List<Vector3> _crowd = new();
    private const float SamePersonCm = 40f;    // a live person this near a listed one is that one

    /// <summary>The route again from where he stands, to the same stop (into the trigger when it has one). False: none (the walk goes on as it was).
    /// <paramref name="keepClear"/>: people the route goes round (<see cref="PersonClearCm"/>), for the rest of this walk.</summary>
    private bool Replan(Vector3 here, string why, IReadOnlyList<Vector2>? keepClear = null)
    {
        if (_map is not { } map) return false;
        _lastReplan = Environment.TickCount64;
        if (keepClear is { Count: > 0 })
        {
            var people = keepClear.ToArray();
            var own = new Vector2(here.X, here.Z);
            var before = _avoid;
            _avoid = (ax, az) => before != null && before(ax, az)
                || Vector2.Distance(new Vector2(ax, az), own) > OwnGroundCm && people.Any(p => Vector2.Distance(new Vector2(ax, az), p) < PersonClearCm);
        }
        var again = _face == null && _zone is { HasArea: true } area ? map.FindStandingPathIn(here, area, _goal.Y, wide: true, _keepOff, _avoid) : null;
        again ??= _face != null ? map.FindPath(here, _stopAt, wide: true, _avoid) : map.FindStandingPath(here, _stopAt, wide: true, _keepOff, _avoid);
        if (again is not { Count: > 0 }) return false;
        Log($"[StickWalk] {why} at ({here.X:F0}, {here.Z:F0}): planned again, {again.Count} corners");
        _corners = again.Select(p => new Vector2(p.X, p.Z)).ToList();
        _start = new Vector2(here.X, here.Z);
        _aim = 0;
        _intoSince = 0;
        return true;
    }

    /// <summary>"a wall" / "no wall on the map" the way he was pushed (WallBump's words): the second is a place the walk map must learn.</summary>
    private string WallWords(Vector3 here)
    {
        if (_map is not { } map) return "no map";
        // the world way the walk aimed (toward its carrot), not the push turned back through a camera yaw that can be stale
        if (_aimWay.LengthSquared() < 0.0001f) return "no push";
        return map.ClearDistance(here, _aimWay.X, _aimWay.Y, WallReachCm + 10f) < WallReachCm ? "a wall" : "no wall on the map";
    }

    /// <summary>The route's end with no prompt: turned the way the trigger asks (a ledge across it, a trigger's own way, on the spot the way he walked
    /// in; the rule the rail's FaceGoal had, `legacy\AutoWalker.cs`), a rotation only; then the arrival line when he stopped short of the thing.</summary>
    private void Arrive(Vector3 here)
    {
        var (goal, stopAt, said, name, face, zone, pc) = (_goal, _stopAt, _said, _name, _face, _zone, _pc);
        Vector2 legFrom = _corners.Count > 1 ? _corners[^2] : _start;
        End($"arrived at the route's end ({here.X:F0}, {here.Z:F0}), {Vector2.Distance(new(here.X, here.Z), new(goal.X, goal.Z)) / 100f:F1} m from it");
        float dx = goal.X - here.X, dz = goal.Z - here.Z;
        if (face is { } f) (dx, dz) = (f.X * 100f, f.Z * 100f);
        else if (zone is { } z) { var way = z.FaceFrom(stopAt.X, stopAt.Z); (dx, dz) = way is { } w ? (w.X * 100f, w.Y * 100f) : (0f, 0f); }
        else if (dx * dx + dz * dz <= 20f * 20f) (dx, dz) = (goal.X - legFrom.X, goal.Z - legFrom.Y);
        bool turn = dx * dx + dz * dz > 20f * 20f;
        float yaw = MathF.Atan2(dx, dz) * 180f / MathF.PI;
        Audio.UiSounds.Arrival?.Play();
        new Thread(() =>
        {
            // guarded: an exception escaping a thread ends the game (the review, 2026-11-15)
            try
            {
                // THE COAST FIRST: he runs on ~0.2 s after the stick is let go, and while he moves the game turns him toward his motion — a turn given
                // then was lost (a hiding spot ended 20 cm from it with no cover prompt: the smoke test, 2026-11-12). Turned once he stands still, and
                // not if he moved on since (the player walked away, or took the prompt: the job's own InAction check)
                var still = WaitStill(pc, 700);
                bool turned = false;
                if (turn && still is { } s && Field.JokerCanMove() && Field.TryGetPlayerPosition(pc, out float sx, out _, out float sz)
                    && Vector2.Distance(new(sx, sz), s) < 10f)
                {
                    TurnTo(pc, yaw);
                    turned = true;
                }
                Thread.Sleep(400);
                Log($"[StickWalk] arrived at '{name}', {(turned ? $"turned to yaw {yaw:F0}" : turn ? "NOT turned (still moving)" : "no turn")}; prompt now: '{CheckPrompt.CurrentName}'"
                    + (zone is { } wz ? $"; trigger shape {wz.Shape} mode {wz.Mode}, the stop {(wz.Contains(here.X, here.Z) ? "in" : "OUTSIDE")} it" : ""));
                float offX = goal.X - stopAt.X, offZ = goal.Z - stopAt.Z, off = MathF.Sqrt(offX * offX + offZ * offZ);
                if (face == null && off >= ShortCm && !PromptMeans(CheckPrompt.CurrentName, name) && zone?.HasArea != true)
                    Speech.SayEventAsync(ModWords.Fill("nav.walk.off_by", "{s1}, {s2}, {s3}.", ("s1", said), ("s2", Compass.Toward(offX, offZ)),
                        ("s3", ModWords.Meters(off / 100f, off < 1000f ? "F1" : "F0"))));
            }
            catch (Exception ex) { LogError($"[StickWalk] arrival: {ex.GetType().Name}: {ex.Message}"); }
        }) { IsBackground = true }.Start();
    }

    /// <summary>Where he stands once two reads 50 ms apart agree within 1.5 cm (his coast over), waiting up to <paramref name="maxMs"/>; null: no
    /// position, or still moving at the end.</summary>
    private static Vector2? WaitStill(int pc, int maxMs)
    {
        Vector2? last = null;
        for (int waited = 0; waited <= maxMs; waited += 50)
        {
            if (!Field.TryGetPlayerPosition(pc, out float x, out _, out float z)) return null;
            var p = new Vector2(x, z);
            if (last is { } l && Vector2.Distance(l, p) < 1.5f) return p;
            last = p;
            Thread.Sleep(50);
        }
        return null;
    }

    /// <summary>A turn of the model on the spot (FLD_MODEL_SET_ROTATE, 0 frames), never over an action begun since (checked as the job runs).</summary>
    private static void TurnTo(int pc, float yaw)
        => Flow.TryPostQuiet(f => { if (Field.InAction() || Beams.JokerHit()) return; f.FLD_MODEL_SET_ROTATE(pc, 0f, yaw, 0f, 0); Flow.Settle(); });

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float len2 = ab.LengthSquared();
        float k = len2 < 1f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f);
        return Vector2.Distance(p, a + ab * k);
    }
}
