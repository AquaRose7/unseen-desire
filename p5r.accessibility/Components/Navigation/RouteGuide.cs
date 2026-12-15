using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// GUIDED SELF-WALKING (CLAUDE.md rule 14): the player walks; this tells them where. A route
/// from <see cref="WalkMap"/> is a line of straight legs. While a route is active:
///   - a BEACON ticks a little way AHEAD of the player ALONG the route (a "carrot", not the
///     next corner), panned left / right against the CAMERA — the stick moves Joker relative to
///     the camera — bright ahead and muffled behind;
///   - the tick speeds up with the distance LEFT TO THE TARGET, and the pitch rises on the last
///     stretch;
///   - straying from the line re-plans from where the player actually is, SILENTLY (Haru,
///     2026-09-22: spoken turns and "New route" every few seconds were confusing — "let's use
///     the beacon to tell the way"; the turn list is read on demand with `\`).
/// Toggled by the player, silent otherwise: on demand, never ambient (project rule).
///
/// ⚠ The first version aimed the beacon at the next CORNER and took the tick rate from the
/// distance to it. Routes near walls are made of many 20 cm legs, so the corner was always
/// "close": the tick never changed (Haru), corners flashed past at running speed (6.4 m/s),
/// and the guide re-planned over and over. Aiming along the line needs no corner to be hit.
///
/// Position comes from memory (<see cref="Field"/>, free) on this component's own thread.
/// </summary>
internal sealed class RouteGuide
{
    private const float Arrived = 70f;
    private const float AtActionCm = 150f;          // standing this near a plan's first action: already at it (SetLine)
    private const float OffRoute = 300f;           // cm from the route line
    private const long ReplanFloorMs = 2500;
    private const float RealTurnDegrees = 35f, RealLeg = 120f;
    // The beacon keeps ONE pace and says the distance by LOUDNESS, as a real sound would (Haru, 2026-10-18: "we want the
    // beacon to not go faster and slower … to have different volume … to make it more real"; it ticked from every 1 s far
    // to every 0.08 s near, 1.25 x the pitch in the last 4 m): full at the target, half at 10 m, a fifth at 40 m and on.
    private const float BeaconGapSeconds = 0.45f, BeaconGain = 0.85f, HalfAtCm = 1000f, FarthestGain = 0.2f;

    private readonly object _lock = new();
    // Haru's beacon samples (2026-09-22): beacon2 for the real world, beacon3 for the Metaverse —
    // a different sound in the two halves of the game. Either may be missing; the sine ping is
    // the fallback. Left / right = pan, behind = the low-pass "muffle" (Openness), as before.
    private readonly BeaconVoice _beacon = new(NavAudio.Format, BeaconVoice.TryLoadMono("beacon2.wav", out var b2) ? b2 : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
    private readonly BeaconVoice _beaconMetaverse = new(NavAudio.Format, BeaconVoice.TryLoadMono("beacon3.wav", out var b3) ? b3 : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
    private BeaconVoice Voice => Field.IsMetaverse(_field.major) ? _beaconMetaverse : _beacon;
    private ModSound VoiceSound => Field.IsMetaverse(_field.major) ? ModSound.BeaconMetaverse : ModSound.BeaconRealWorld;
    private void Quiet() => _beacon.Playing = _beaconMetaverse.Playing = _eye.Playing = false;
    // A SHADOW as the target walks: the goal FOLLOWS it (FollowShadow). Its sound stays the normal beacon — Haru tried the
    // Shadow sound as the beacon (2026-09-28) and asked for the beacon back.
    private const float ShadowMoved = 300f;          // cm a guided Shadow walks before the route is re-planned to it
    private const long ShadowReplanMs = 1500;
    private int _shadowSlot = -1;                    // the Shadow guided to (its slot in the symbol table), -1 = a place
    // THE HUNT (ShadowHunt, Haru's lock-on, 2026-11-25): where on the Shadow the route goes (its back, by the game's ambush rule), and while it
    // runs the route never "arrives" (the Shadow walks on: the hunt ends at the battle) and follows it closely.
    private volatile Func<Shadows.Symbol, Vector3>? _shadowGoal;
    private const float HuntMoved = 100f;
    private const long HuntReplanMs = 500;
    private sealed record AimPoint(Vector3 At, float RemainingCm, long Tick);
    private AimPoint? _aim;                          // where the beacon sounds from (the next real turn), for the hunt's camera
    // NO WALKING ROUTE (Haru, 2026-10-17: "what do you think if it says target is below then point at it"): the beacon
    // points STRAIGHT at the target (above / below with 3D sound) and the route is looked for again every second — once
    // Joker can walk there (climbed down, say), it becomes a normal route and says so.
    private bool _direct;
    private long _retryAt;
    private const long RetryMs = 1000;
    // AN ACTION LANDS FIRST. The guide took "another island" as done while Joker was still in the air, re-planned from there, and said "Lost the route." (16 of 21 in a tester's
    // log, 2026-11-01; offline every plan can be followed from each landing: walktest --plan-chain). It waits for the ground, up to this long.
    private long _landingUntil, _landingFrom;
    private bool _inAction;   // a climb, a jump or the hook's swing plays (Field.InAction): quiet until it ends
    private const long LandingMs = 3000, LandingFirstMs = 400;
    private readonly List<Shadows.Symbol> _symbols = new();
    /// <summary>
    /// THIRD EYE GUIDANCE (Haru's design, 2026-09-23): while the game's Third Eye is held, the
    /// beacon falls silent and a CONTINUOUS sound sits in the direction of the NEXT TURN — "if it
    /// is 5 metres to the right you hear it from the right". Reaching that turn plays a short cue
    /// and the sound jumps to the new direction; arriving plays the normal reach sound. With no
    /// route running, holding Third Eye starts one to the selected entry.
    /// The continuous tone = Haru's own thirdEyeBeacon (2026-09-28, "not the normal beacon faster" — it was beacon2
    /// looping with no gap); the first one an 8 s low pulse, replaced the same night by Haru's second (see <see cref="EyeGain"/>).
    /// TURN BY TURN (Haru, 2026-09-28 — "the navigation in the third eye will be what I thought when I proposed this first"):
    /// the tone sits on the next REAL turn (<see cref="_turns"/>: the legs `\` reads, jogs under 35° or 1.2 m merged — a
    /// route along a wall is a chain of 20 cm corners), NVDA says the leg as the Third Eye opens ("5 meters right", in the
    /// camera's frame, the one the tone is placed in), and at each turn Haru's thirdEyeSwitch plays, the tone jumps on and
    /// the next leg is said ("4 meters ahead", queued: movement never interrupts).
    /// </summary>
    internal const string EyeFile = "thirdEyeBeacon.wav";
    // Haru's SECOND Third Eye sound (2026-09-28, NewThirdEyeBeacon): a 2 s rhythmic figure, ~2.9 kHz, RMS 0.054, peak 0.65 —
    // louder than the first (RMS 0.035): 3.5 would clip, 2.0 keeps it near where beacon2 stood.
    internal const float EyeGain = 2.0f;
    private readonly BeaconVoice _eye = new(NavAudio.Format, BeaconVoice.TryLoadMono(EyeFile, out var e2) ? e2 : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
    private Vector3? _cursorLeg;                 // the map cursor's route: the turn its leg was last said for (null = none said yet)
    private Vector3? _eyeTurn;                   // the turn the eye tone was last put on (and its leg spoken); null = the eye just opened
    private int[] _turns = Array.Empty<int>();   // indices into _line of the REAL turns (the last = the end of the line)
    private bool _eyeWasHeld;

    private volatile WalkMap? _map;   // written under _lock; read alone by Active
    // ROUTES THROUGH ACTIONS (Haru, 2026-09-28): the Palace's climb / jump pairs; the current leg ends at an action spot
    // when _legAction is set — the guide names it there, waits for it to be done, and re-plans from where it landed.
    private IReadOnlyList<RoutePlanner.Edge> _edges = Array.Empty<RoutePlanner.Edge>();
    private string? _legAction;
    private Vector3? _legAnchor;
    private int _legHit = -1;                      // the leg ends in a warp's trigger (RoutePlanner.Step.Hit): turned the way it asks, as a target's
    private List<string> _planActions = new();
    private bool _actionSaid;
    private int _legIsland = -1;   // the island the action leg starts on: leaving it = the action is done
    private Vector3[] _line = Array.Empty<Vector3>();   // the start point, then every corner
    private float[] _along = Array.Empty<float>();      // distance along the line at each point
    private float _progress;
    private Vector3 _goal;
    private PromptZone? _zone;                     // the game's trigger at the end of the route: arrived = standing in it
    private Func<bool>? _done;                     // the target's own end, when it has one: a Mementos unexplored area once its piece is explored
    private Func<float, float, bool>? _avoid;      // ground the route never crosses (the bandit's other trigger line)
    private string _name = "";
    private int _pc;
    private (int major, int minor, int div) _field;
    private long _lastReplan;

    internal RouteGuide()
    {
        NavAudio.AddInput(_beacon);
        NavAudio.AddInput(_beaconMetaverse);
        NavAudio.AddInput(_eye);
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.RouteGuide" }.Start();
    }

    // without the lock: the guide thread holds it through a whole tick, a re-plan included (full review, 2026-10-26)
    internal bool Active => _map != null;
    /// <summary>The route guides the MAP CURSOR (FieldNavigator.CursorGuide), not Joker.</summary>
    internal bool ForCursor => _map != null && _forCursor;
    private volatile bool _forCursor;
    /// <summary>The frame the beacon is placed in: the camera, or north for the map cursor's route.</summary>
    private float FrameYaw => _forCursor ? Bearing.NorthYaw : Camera.Yaw;

    /// <summary>The current line's whole length (to its end or to the plan's first action), as "Route to X, N meters" said it; null without a route.</summary>
    internal float? LineCm { get { var along = _along; return _map != null && along.Length > 0 ? along[^1] : null; } }   // no lock: a key reads it

    /// <summary>The route's current leg ends at an action (a climb, a jump, the hook): the camera is the action's, not the hunt's.</summary>
    internal bool OnActionLeg => _map != null && _legAction != null;

    // hunting: no arrival anywhere - the direct mode and the landing too (review, 2026-11-25); the Shadow walks on
    private bool Hunting => _shadowGoal != null && _shadowSlot >= 0;

    /// <summary>The Shadow this route follows (its slot), -1 for a place or none.</summary>
    internal int ShadowSlot => _map != null ? _shadowSlot : -1;

    /// <summary>THE HUNT: the route's goal on a followed Shadow (null = the Shadow itself, the usual). Set while ShadowHunt runs.</summary>
    internal Func<Shadows.Symbol, Vector3>? ShadowGoal { get => _shadowGoal; set { _shadowGoal = value; _lastReplan = 0; } }

    /// <summary>Where the beacon sounds from now (the route's next real turn, or the target itself with no walking route) and the length left;
    /// null when no route runs or the guide has not placed it within the last second (the Third Eye's own tone, an action under way).</summary>
    internal (Vector3 At, float RemainingCm)? Aim
        => _map != null && Volatile.Read(ref _aim) is { } a && Environment.TickCount64 - a.Tick < 1000 ? (a.At, a.RemainingCm) : null;

    /// <summary>Begin guiding. Speaks the summary and the first leg; false when no route exists.</summary>
    private bool _eyeOnly;   // started by Third Eye: lives only while it is held, never a beacon

    /// <param name="shadowSlot">A Shadow's slot in the symbol table when the target is a Shadow (-1 = a place).</param>
    /// <param name="zone">The game's trigger at <paramref name="goal"/>, when known: the route ends in it, and Joker is turned the way it asks once he stops.</param>
    /// <param name="avoid">Ground the route never crosses, its re-plans too (<see cref="WalkMap.FindPath"/>): the bandit's other trigger line.</param>
    /// <param name="blocked">What keeps it out of reach, said with "No walking route" (a switch puzzle's dimmed airlock: "Airlock 12 is dimmed").</param>
    internal bool Start(WalkMap map, string name, Vector3 from, Vector3 goal, int pc, (int, int, int) field, bool eyeOnly = false,
                       IReadOnlyList<RoutePlanner.Edge>? edges = null, int shadowSlot = -1, bool quiet = false, PromptZone? zone = null, Func<bool>? done = null,
                       Func<float, float, bool>? avoid = null, bool forCursor = false, string? blocked = null)
    {
        lock (_lock)   // the guide thread reads the line under the same lock
        {
            _forCursor = forCursor;
            _cursorLeg = null;
            if (forCursor) _shadowGoal = null;   // the cursor's route is never a hunt's (it would never arrive: Hunting)
            _edges = edges ?? Array.Empty<RoutePlanner.Edge>();
            _avoid = avoid;
            _direct = !SetLine(map, from, goal);
            if (_direct && eyeOnly) return false;
            Quiet();
            (_map, _name, _goal, _pc, _field, _eyeOnly, _zone, _done) = (map, name, goal, pc, field, eyeOnly, zone, done);
            _landingUntil = 0;
            _inAction = false;
            _turning = null;
            _shadowSlot = shadowSlot;
            if (_direct)
            {
                Straight(from);
                _retryAt = Environment.TickCount64 + RetryMs;
                Speech.SayAsync(blocked != null
                    ? ModWords.Fill("nav.route.no_route_blocked", "No walking route to {s1}: {s2}. {s3}.", ("s1", name), ("s2", blocked), ("s3", Where(from, goal)))
                    : ModWords.Fill("nav.route.no_route", "No walking route to {s1}. {s2}.", ("s1", name), ("s2", Where(from, goal))));
                Log($"[Route] no walking route to {name}: pointing straight at it ({goal.X:F0}, {goal.Y:F0}, {goal.Z:F0})");
            }
            else if (!eyeOnly && !quiet) Speech.SayAsync(_legAction == null ? ModWords.Fill("nav.route.route_to", "Route to {s1}, {s2}.", ("s1", name), ("s2", Metres(_along[^1])))
                : ModWords.Fill("nav.route.route_through", "Route to {s1}: {s2}. {s3} to the {s4}.", ("s1", name),
                    ("s2", string.Join(ModWords.Get("nav.route.then_join", ", then "), _planActions)), ("s3", Metres(_along[^1])), ("s4", _legAction)));
        }
        NavAudio.SetWant(this, true);
        return true;
    }

    /// <param name="byMovement">Ended by where Joker went, not a key: the line queues instead of cutting speech (full review,
    /// 2026-10-26).</param>
    internal void Stop(string? say = null, bool byMovement = false)
    {
        lock (_lock) { if (_map == null) return; _map = null; }
        Quiet();
        NavAudio.SetWant(this, false);
        if (say == null) return;
        if (byMovement) Speech.SayEventAsync(say); else Speech.SayAsync(say);
    }

    /// <summary>The direct mode's line: Joker to the target, one leg (its end is the "next turn").</summary>
    private void Straight(Vector3 from)
    {
        _line = new[] { from, _goal };
        _along = new[] { 0f, Flat(from, _goal) };
        _progress = 0f;
        _turns = new[] { 1 };
        (_legAction, _actionSaid, _legIsland, _planActions) = (null, false, -1, new());
    }

    /// <summary>"It is below, 3 meters down, south west, 11 meters" — where a target is, from here.</summary>
    internal static string Where(Vector3 from, Vector3 to)
    {
        float dy = to.Y - from.Y;
        string rise = ModWords.Meters(MathF.Round(MathF.Abs(dy) / 100f), "F0");
        string height = MathF.Abs(dy) < 150f ? "" : dy < 0 ? ModWords.Fill("nav.route.below", "below, {s1} down, ", ("s1", rise))
                                                            : ModWords.Fill("nav.route.above", "above, {s1} up, ", ("s1", rise));
        return ModWords.Fill("nav.itis", "It is {where}, {distance}", ("where", height + Compass.Toward(to.X - from.X, to.Z - from.Z)),
            ("distance", ModWords.Meters(MathF.Round(Flat(from, to) / 100f), "F0")));
    }

    /// <summary>A route with a trigger at its end has arrived in the trigger: 70 cm from its stop can still be outside it. Near the stop counts too: a stop by a wall may
    /// be nearer the wall than a body gets (his centre keeps 40 - 45 cm off).</summary>
    private bool InZone(PromptZone zone, Vector3 here)
        => MathF.Abs(here.Y - _goal.Y) < 200f && (zone.Reaches(here.X, here.Z) || Flat(here, _line[^1]) < NearStop);
    private const float NearStop = 45f;

    private void EndAt(int pc)
    {
        var zone = _zone;
        bool cursor = _forCursor;
        Stop(null);
        UiSounds.Arrival?.Play();
        if (zone is { } z && !cursor) TurnWhenStopped(z, pc);   // the cursor arrived: Joker is not turned
    }

    private bool AtGoal(Vector3 here)
        => MathF.Abs(here.Y - _goal.Y) < 200f && (Flat(here, _goal) < Arrived || _zone is { HasArea: true } z && z.Reaches(here.X, here.Z));

    /// <summary>No walking route from where he stands now. The guide does not let go of the target: the beacon points straight at it and the route is looked for again every
    /// second, as for a route that starts with none. A Third Eye's route ends with the eye, and has no such mode.</summary>
    private void NoLine(Vector3 here)
    {
        if (_eyeOnly) { Stop(ModWords.Get("nav.route.lost_the_route", "Lost the route."), byMovement: true); return; }
        _direct = true;
        Straight(here);
        _retryAt = Environment.TickCount64 + RetryMs;
        Speech.SayEventAsync(ModWords.Fill("nav.route.no_walking_route_to", "No walking route to {s1} from here. {s2}.", ("s1", _name), ("s2", Where(here, _goal))));
        Log($"[Route] no line from ({here.X:F0}, {here.Y:F0}, {here.Z:F0}) to {_name}: pointing straight at it");
    }

    private bool SetLine(WalkMap map, Vector3 from, Vector3 goal)
    {
        // Not on Joker's island? Then the first leg ends at the first action of the plan (RoutePlanner).
        var plan = _edges.Count > 0 ? RoutePlanner.Plan(map, from, goal, _edges) : null;
        string? action = null;
        Vector3? anchor = null;
        int hit = -1;
        if (plan is { Count: > 1 }) { goal = plan[0].Goal; action = plan[0].Action; anchor = plan[0].Anchor; hit = plan[0].Hit; }
        var corners = map.FindPath(from, goal, avoid: _avoid);
        // already standing at the first action (the walk there just ended): the leg is where he stands — U and P said "No walking route" there, at a Slide (153_12)
        // and at a Climb (153_1, Haru's log 02:16:27), while the list said "via Slide"
        if ((corners == null || corners.Count == 0) && action != null && Flat(from, goal) <= AtActionCm) corners = new() { goal };
        if (corners == null || corners.Count == 0) return false;
        var line = new Vector3[corners.Count + 1];
        var along = new float[corners.Count + 1];
        line[0] = from;
        for (int i = 0; i < corners.Count; i++)
        {
            line[i + 1] = corners[i];
            along[i + 1] = along[i] + Flat(line[i], line[i + 1]);
        }
        lock (_lock)
        {
            (_line, _along, _progress) = (line, along, 0f);
            _turns = RealTurns(line);
            (_legAction, _actionSaid, _legAnchor, _legHit) = (action, false, anchor, hit);
            _legIsland = action != null ? map.IslandOf(from, 200f) : -1;   // the same rule as RoutePlanner's start
            _planActions = plan is { Count: > 1 } ? plan.Where(st => st.Action != null).Select(st => st.Action!).ToList() : new();
        }
        Log($"[Route] {line.Length - 1} legs, {along[^1] / 100f:F1} m: " + string.Join(" -> ", line.Select(c => $"({c.X:F0}, {c.Z:F0})")));
        return true;
    }

    // ── describing the line ──────────────────────────────────────────────────────────────

    private static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    private static string Metres(float cm) => ModWords.Meters(cm / 100f, cm < 1000 ? "F1" : "F0");

    /// <summary>
    /// The way from HERE as turn-by-turn legs — "5 meters east, 4 meters north, then 2 meters" —
    /// for the `\` key: a fresh route from the player's position to <paramref name="goal"/>, only
    /// real turns kept (>= 35 degrees and >= 1.2 m), null when there is no route.
    /// </summary>
    internal static string? Directions(WalkMap map, Vector3 from, Vector3 goal, IReadOnlyList<RoutePlanner.Edge>? edges = null,
                                       Func<float, float, bool>? avoid = null)
    {
        // Through actions: every leg's turns, each ending "then Climb" — the next leg starts where the action lands.
        if (edges is { Count: > 0 } && RoutePlanner.Plan(map, from, goal, edges) is { Count: > 1 } plan)
        {
            var parts = new List<string>();
            float walked = 0;
            var at = from;
            foreach (var step in plan)
            {
                // standing at an action's spot already: no walk before it (SetLine's rule), not "no route"
                var leg = Legs(map, at, step.Goal, avoid) ?? (step.Action != null && Flat(at, step.Goal) <= AtActionCm ? ("", 0f) : null);
                if (leg is not { } l) return null;
                if (l.total < 100f) { if (step.Action != null) parts.Add(ModWords.Fill("nav.route.then", "then {s1}", ("s1", step.Action))); }   // no "0 meters north east"
                else parts.Add(step.Action == null ? l.words : ModWords.Fill("nav.route.leg_then", "{s1}, then {s2}", ("s1", l.words), ("s2", step.Action)));
                walked += l.total; at = step.Land;
            }
            return ModWords.Fill("nav.route.of_walking", "{s1}. {s2} of walking.", ("s1", string.Join(ModWords.Get("nav.route.join", ". "), parts)), ("s2", Metres(walked)));
        }
        return Legs(map, from, goal, avoid) is not { } only ? null
             : only.total < 100f ? ModWords.Get("nav.route.right_here", "Right here.")   // not "0 meters north east. 0.2 meters away."
             : ModWords.Fill("nav.route.away", "{s1}. {s2} away.", ("s1", only.words), ("s2", Metres(only.total)));
    }

    private static (string words, float total)? Legs(WalkMap map, Vector3 from, Vector3 goal, Func<float, float, bool>? avoid = null)
    {
        var corners = map.FindPath(from, goal, avoid: avoid);
        if (corners == null || corners.Count == 0) return null;
        var pts = new List<Vector3> { from };
        pts.AddRange(corners);

        // merge legs whose heading barely changes, and short jogs, into their neighbour
        var legs = new List<(Vector3 from, Vector3 to)>();
        for (int i = 1; i < pts.Count; i++)
        {
            if (legs.Count > 0)
            {
                var (a0, a1) = legs[^1];
                Vector3 a = a1 - a0, b = pts[i] - a1;
                float angle = MathF.Abs(MathF.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z)) * 180f / MathF.PI;
                if (angle < RealTurnDegrees || Flat(a1, pts[i]) < RealLeg) { legs[^1] = (a0, pts[i]); continue; }
            }
            legs.Add((pts[i - 1], pts[i]));
        }
        var words = legs.Select(l => ModWords.Fill("nav.route.leg", "{s1} {s2}", ("s1", ModWords.Meters(MathF.Round(Flat(l.from, l.to) / 100f), "F0")),
            ("s2", Compass.Toward(l.to.X - l.from.X, l.to.Z - l.from.Z))));
        float total = 0; Vector3 p = from;
        foreach (var c in corners) { total += Flat(p, c); p = c; }
        return (string.Join(", ", words), total);
    }

    // ── following ────────────────────────────────────────────────────────────────────────

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(50);
            try { lock (_lock) Tick(); }
            catch (Exception ex) { LogError($"[Route] tick failed: {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    /// <summary>THE ROUTE'S END, WHEN HE HAS STOPPED: a player's own walk leaves him facing the way he came, and a trigger may want another
    /// (Haru, 2026-11-01: "navagation that doesn't end with the check"). Standing still in the zone with no prompt he is told which way to turn, once; the mod does not turn him
    /// (Haru, 2026-11-02: "no promt other than moveing the player let it say turn x"). Never while he moves, hidden, or held. The auto walk does turn him: it has him.</summary>
    internal void TurnWhenStopped(PromptZone zone, int pc)
    {
        if (Field.TryGetPlayerPosition(pc, out float x, out float y, out float z))
            lock (_lock) _turning = (zone, pc, new Vector3(x, y, z), new Vector3(x, y, z), Environment.TickCount64, Environment.TickCount64 + TurnWithinMs);
    }

    private (PromptZone Zone, int Pc, Vector3 Ended, Vector3 At, long StillSince, long Until)? _turning;
    private const long TurnWithinMs = 8000, StillMs = 250;
    private const float TurnNearCm = 100f;

    private void TickTurn()
    {
        if (_turning is not { } t) return;
        long now = Environment.TickCount64;
        if (now > t.Until || !Field.TryGetPlayerPosition(t.Pc, out float x, out float y, out float z)) { _turning = null; return; }
        var here = new Vector3(x, y, z);
        if (Vector3.Distance(here, t.At) > 5f) { _turning = t with { At = here, StillSince = now }; return; }
        if (now - t.StillSince < StillMs || !Field.JokerCanMove()) return;
        if (Cover.TryGet(out var cover) && cover.Hidden) return;
        // Just short of a thin zone he is turned all the same: the way it asks is the way that takes him in
        if (CheckPrompt.CurrentName != "" || Flat(here, t.Ended) > TurnNearCm) { _turning = null; return; }
        // (at a hook GrappleGuide says the way: the camera is what it wants, not his facing)
        if (!t.Zone.IsHook && (!Field.TryGetPlayerFacing(out float fx, out float fz) || !t.Zone.FacingOk(x, z, fx, fz)) && t.Zone.FaceFrom(x, z) is { } way)
            Speech.SayEventAsync(ModWords.Fill("nav.route.turn", "Turn {s1}.", ("s1", Compass.Toward(way.X, way.Y))));
        _turning = null;
    }

    private void Tick()
    {
        TickTurn();
        WalkMap? map; int pc; (int, int, int) field;
        lock (_lock)
        {
            if (_map == null)
            {
                // No route: holding Third Eye asks for one to the selected entry (once per hold).
                bool held = Field.JokerCanMove() && Field.ThirdEyeHeld();
                if (held && !_eyeWasHeld) FieldNavigator.RequestGuideToSelection();
                _eyeWasHeld = held;
                return;
            }
            (map, pc, field) = (_map, _pc, _field);
        }

        // In a battle, a menu, a conversation or a scene the beacon stops but the route is kept: it guides on once Joker
        // can move again.
        // The top-down map cursor is the ear (Ear): a beacon from Joker would be heard at the cursor, so it waits there too. THE CURSOR'S OWN ROUTE
        // (FieldNavigator.CursorGuide; Haru, 2026-11-25: P on a row of the scanner inside the cursor) follows the cursor instead, and ends with it.
        bool forCursor = _forCursor;
        var cursorAt = Ear.Cursor;
        if (forCursor && cursorAt == null) { Stop(null); return; }
        if (!Field.JokerCanMove() || !forCursor && cursorAt != null) { Quiet(); return; }
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != field) { Stop(ModWords.Get("nav.route.route_ended", "Route ended."), byMovement: true); return; }
        float x = 0, y = 0, z = 0;
        if (forCursor && cursorAt is { } ca) (x, y, z) = (ca.X, ca.Y, ca.Z);
        else if (!Field.TryGetPlayerPosition(pc, out x, out y, out z)) { Stop(ModWords.Get("nav.route.route_ended", "Route ended."), byMovement: true); return; }
        var here = new Vector3(x, y, z);
        // AN ACTION PLAYS (Haru, 2026-11-06: "for the grappling hook make it when the animation is going route and beacon stop for a
        // moment so no route is not appearing"): a climb, a jump or the hook's swing — the player's state machine, Field.InAction.
        // Joker "can move" all the while and his position runs through the air (the swing parks it at (-6400, 0, -6400) for 6 s):
        // the beacon and the eye's tone go quiet and nothing is planned; once he stands free the route is planned from where he
        // landed (the landing wait below, as after an action of the route).
        if (!forCursor && Field.InAction())
        {
            Quiet();
            if (!_inAction) { _inAction = true; LogDebug("[Route] an action plays: quiet until it ends"); }
            return;
        }
        if (_inAction)
        {
            _inAction = false;
            LogDebug("[Route] the action ended: the route from where he landed");
            if (!_direct)
            {
                _landingFrom = Environment.TickCount64;
                _landingUntil = _landingFrom + LandingMs;
                return;
            }
        }
        // ARRIVED BY ITS OWN RULE: the car drove onto the unexplored piece 3 m from the route's point and on past it, the route led him back, and no arrival sound came
        // (Haru, 2026-11-03: "I explored this area but the mod says still unexplored ... the arivel sound didn't played")
        if (_done?.Invoke() == true) { EndAt(pc); return; }
        if (_shadowSlot >= 0 && !FollowShadow(map, here)) return;
        if (_direct)
        {
            if (Flat(here, _goal) < Arrived && MathF.Abs(here.Y - _goal.Y) < 200f) { if (Hunting) { Quiet(); return; } EndAt(pc); return; }
            if (Environment.TickCount64 >= _retryAt)
            {
                _retryAt = Environment.TickCount64 + RetryMs;
                if (SetLine(map, here, _goal))
                {
                    _direct = false;
                    Speech.SayEventAsync(ModWords.Fill("nav.route.walking_route_to", "Walking route to {s1}, {s2}.", ("s1", _name), ("s2", Metres(_along[^1]))));
                    return;
                }
            }
            Straight(here);
            Camera.Request();
            bool eyeHeld = Field.ThirdEyeHeld();
            if (eyeHeld != _eyeWasHeld) { _eyeWasHeld = eyeHeld; _eyeTurn = null; }
            if (eyeHeld) { _beacon.Playing = _beaconMetaverse.Playing = false; EyeSound(here); }
            else { _eye.Playing = false; Sound(here, _goal, Flat(here, _goal)); }
            return;
        }

        if (_landingUntil != 0)
        {
            Quiet();
            long now = Environment.TickCount64;
            if (AtGoal(here)) { _landingUntil = 0; if (!Hunting) EndAt(pc); return; }
            if (now - _landingFrom < LandingFirstMs) return;
            if (SetLine(map, here, _goal)) { _landingUntil = 0; return; }
            // (153_9's hook swing — 7 s, Joker parked at (-6400, 0, -6400) — once said "No walking route" mid-swing: the game's action
            // state holds the guide through it now, above. A 15 s wait on no open ground was taken out: OpenAt is exact, and a landing
            // on ground the map lacks kept the guide silent 15 s — review, 2026-11-06.)
            if (now >= _landingUntil) { _landingUntil = 0; NoLine(here); }
            return;
        }

        // The action is done when Joker stands on another island (islands only join through actions): the next leg
        // starts where it landed. Re-planned silently, like any other re-plan; the beacon carries on.
        if (_legAction != null && _legIsland >= 0 && map.IslandOf(here, 200f) is int island && island >= 0 && island != _legIsland)
        {
            LogDebug($"[Route] {_legAction} done, island {_legIsland} -> {island}");
            _landingFrom = Environment.TickCount64;
            _landingUntil = _landingFrom + LandingMs;
            return;
        }

        if (_legAction == null && _zone is { HasArea: true } zone ? InZone(zone, here) : Flat(here, _line[^1]) < Arrived)
        {
            // hunting: at the Shadow's back there is nothing to arrive at - it walks on and the line follows it (the battle ends the hunt)
            if (_legAction == null && Hunting) { Quiet(); return; }
            if (_legAction == null) { EndAt(pc); return; }
            // At an action of the plan: say it once, go quiet, and wait for it to be done — landing on its other end puts
            // Joker off this line, and the re-plan below takes the next leg from there.
            if (!_actionSaid)
            {
                _actionSaid = true;
                UiSounds.Arrival?.Play();
                Speech.SayEventAsync($"{_legAction}.");
                if (forCursor) { }   // the cursor at an action: said, nothing turned (the cursor crosses it with a push)
                else if (_legAnchor is { } hook) TurnWhenStopped(PromptZone.Anchor(hook.X, hook.Y, hook.Z), pc);   // the game offers a hook only with the camera on its anchor
                // a picture jump's prompt wants a facing as any trigger's (a nameless warp has moved him before this)
                else if (_legHit >= 0 && Native.HitRecords.TryLive(_legHit, out var trigger, out _) && trigger.HasArea) TurnWhenStopped(trigger, pc);
            }
            Quiet();
            return;
        }
        if (_actionSaid && Flat(here, _line[^1]) > 300f) _actionSaid = false;   // walked away: coming back names it again

        // Where on the line is the player? Only look a little behind and some way ahead of the
        // last known progress, so a route that doubles back cannot jump to its far side.
        float best = float.MaxValue, at = _progress;
        for (int i = 0; i < _line.Length - 1; i++)
        {
            if (_along[i + 1] < _progress - 150f || _along[i] > _progress + 600f) continue;
            float k = Project(here, _line[i], _line[i + 1]);
            float d = Flat(here, Vector3.Lerp(_line[i], _line[i + 1], k));
            if (d < best) { best = d; at = _along[i] + k * (_along[i + 1] - _along[i]); }
        }

        if (best > OffRoute && Environment.TickCount64 - _lastReplan > ReplanFloorMs)
        {
            _lastReplan = Environment.TickCount64;
            if (SetLine(map, here, _goal)) return;
            // IN THE AIR: a climb, a jump or a drop under way, no ground under him yet. Each climb said "No walking route to Button 4 from here" and a second
            // later "Walking route to Button 4" (153_3, Haru's play of 2026-11-04: "isn't the place a little weird with navigation"). Planned from where he
            // lands, as after an action of the route; still none when the wait is over, it is said then.
            if (map.OpenAt(here.X, here.Y, here.Z) == 0)
            {
                _landingFrom = Environment.TickCount64;
                _landingUntil = _landingFrom + LandingMs;
                return;
            }
            NoLine(here);
            return;
        }
        _progress = MathF.Max(_progress, at);

        Camera.Request();
        bool eye = Field.ThirdEyeHeld();
        if (eye != _eyeWasHeld) { LogDebug($"[Route] third eye {(eye ? "held" : "released")}"); _eyeWasHeld = eye; _eyeTurn = null; }
        if (eye) { _beacon.Playing = _beaconMetaverse.Playing = false; EyeSound(here); }
        else if (_eyeOnly) { Stop(null); return; }          // the eye is closed: an eye-started route ends with it
        // P: the beacon sounds from the next REAL turn, like the Third Eye without its switch sound and spoken legs (Haru,
        // 2026-10-17: "follow the route … not straight point at it, same like the third eye but without the more sounds");
        // it was a point 2.5 m along the line, which swung round every corner early.
        else { _eye.Playing = false; Sound(here, _line[NextTurn()], _along[^1] - _progress); if (forCursor) CursorLeg(here); }
    }

    /// <summary>A Shadow target walks: its live position is the goal. Gone (beaten, vanished — state 8 — or out of the
    /// table) = the route ends with "Shadow gone."; walked more than <see cref="ShadowMoved"/> = re-planned silently, at most
    /// every <see cref="ShadowReplanMs"/>. False when the route ended.</summary>
    private bool FollowShadow(WalkMap map, Vector3 here)
    {
        if (!Shadows.TryGet(_symbols)) return true;   // not readable this tick: keep the line
        int i = _symbols.FindIndex(s => s.Slot == _shadowSlot);
        if (i < 0) { Stop(ModWords.Get("nav.route.shadow_gone", "Shadow gone."), byMovement: true); return false; }
        var hunt = _shadowGoal;
        var at = hunt?.Invoke(_symbols[i]) ?? new Vector3(_symbols[i].X, _symbols[i].Y, _symbols[i].Z);
        if (Flat(at, _goal) > (hunt != null ? HuntMoved : ShadowMoved) && Environment.TickCount64 - _lastReplan > (hunt != null ? HuntReplanMs : ShadowReplanMs))
        {
            _lastReplan = Environment.TickCount64;
            var old = _goal;
            _goal = at;
            if (SetLine(map, here, _goal))
            {
                if (_direct) { _direct = false; Speech.SayEventAsync(ModWords.Fill("nav.route.walking_route_to", "Walking route to {s1}, {s2}.", ("s1", _name), ("s2", Metres(_along[^1])))); }
            }
            else if (!_direct) { _goal = old; LogDebug($"[Route] no route to the Shadow's new spot ({at.X:F0}, {at.Z:F0}): keeping the old line"); }
        }
        return true;
    }

    private static float Project(Vector3 p, Vector3 a, Vector3 b)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z, l = dx * dx + dz * dz;
        return l == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / l, 0, 1);
    }

    /// <summary>The next REAL turn still ahead of the player's progress (the last one = the end of the line).</summary>
    private int NextTurn()
    {
        int next = _turns.Length > 0 ? _turns[^1] : _line.Length - 1;
        foreach (int t in _turns) if (_along[t] > _progress + 30f) { next = t; break; }
        return next;
    }

    /// <summary>The ends of the legs `\` reads (<see cref="Legs"/>'s rule): a jog under <see cref="RealTurnDegrees"/> or
    /// shorter than <see cref="RealLeg"/> is merged into the leg before it.</summary>
    private static int[] RealTurns(Vector3[] line)
    {
        var ends = new List<int>();
        for (int i = 1; i < line.Length; i++)
        {
            if (ends.Count > 0)
            {
                Vector3 a0 = line[ends.Count > 1 ? ends[^2] : 0], a1 = line[ends[^1]];
                Vector3 a = a1 - a0, b = line[i] - a1;
                float angle = MathF.Abs(MathF.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z)) * 180f / MathF.PI;
                if (angle < RealTurnDegrees || Flat(a1, line[i]) < RealLeg) { ends[^1] = i; continue; }
            }
            ends.Add(i);
        }
        return ends.ToArray();
    }

    private static string[] Around => ModWords.List("nav.route.around", "ahead", "ahead right", "right", "behind right", "behind", "behind left", "left", "ahead left");

    /// <summary>"ahead", "right", "behind left" … — where a point lies against the CAMERA (the stick's frame, and the one every
    /// sound is placed in), from <see cref="Camera.Relative"/>'s components.</summary>
    private static string Relative(float ahead, float right)
        => Around[(int)MathF.Round((((MathF.Atan2(right, ahead) * 180f / MathF.PI) % 360f + 360f) % 360f) / 45f) % 8];

    private static string MetresWord(float cm) => ModWords.Meters(Math.Max(1, (int)MathF.Round(cm / 100f)), "0");

    /// <summary>The continuous sound from the next real turn; the switch sound, a jump and the next leg when it is reached.</summary>
    private void EyeSound(Vector3 here)
    {
        int next = NextTurn();

        Vector3 target = _line[next];
        var (ahead, right) = Bearing.Relative(FrameYaw, target.X - here.X, target.Z - here.Z);
        float distance = Flat(here, target);
        // A NEW turn — the eye just opened, a turn was passed, a re-plan moved it: the leg is said, and past a turn the switch
        // sound plays first. Opening the eye is a key press (it may cut speech); a turn is movement (it queues).
        if (_eyeTurn is not { } last || Flat(last, target) > 100f)
        {
            bool opening = _eyeTurn == null;
            _eyeTurn = target;
            string leg = ModWords.Fill("nav.route.leg", "{s1} {s2}", ("s1", MetresWord(distance)), ("s2", Relative(ahead, right)));
            if (opening) Speech.SayAsync(leg);
            else { UiSounds.TurnCue?.Play(); Speech.SayEventAsync(leg); }
            LogDebug($"[Route] third eye leg: {leg}");
        }
        _eye.GapFrames = 0;
        float front = BeaconVoice.Front(ahead);
        var (az, el) = Bearing.Source(FrameYaw, target.X - here.X, target.Y - here.Y, target.Z - here.Z);   // a turn up the stairs sounds above
        _eye.Place(gain: (0.35f + 0.25f * (1f - Math.Clamp(distance / 1500f, 0f, 1f))) * (0.6f + 0.4f * front) * EyeGain * SoundSettings.Gain(ModSound.ThirdEye), az, el, rate: next == _line.Length - 1 ? 1.15f : 1f);
        _eye.Playing = true;
    }

    /// <summary>THE MAP CURSOR'S ROUTE TURN BY TURN (Haru, 2026-11-25: "the route beacon turn by turn so we get the route while we are in it"): each new leg -
    /// the first, past a turn, after a re-plan - said in compass words, north up as the cursor is ("4 meters north west"), queued after the route's own
    /// line; past a turn the turn cue first, as the Third Eye's legs.</summary>
    private void CursorLeg(Vector3 here)
    {
        var target = _line[NextTurn()];
        if (_cursorLeg is { } last && Flat(last, target) <= 100f) return;
        bool first = _cursorLeg == null;
        _cursorLeg = target;
        float distance = Flat(here, target);
        if (distance < 50f) return;
        if (!first) UiSounds.TurnCue?.Play();
        string leg = ModWords.Fill("nav.route.leg_end", "{s1} {s2}.", ("s1", MetresWord(distance)), ("s2", Compass.Toward(target.X - here.X, target.Z - here.Z)));
        Speech.SayEventAsync(leg);
        LogDebug($"[Route] the cursor's leg: {leg}");
    }

    private void Sound(Vector3 here, Vector3 carrot, float remaining)
    {
        Volatile.Write(ref _aim, new AimPoint(carrot, remaining, Environment.TickCount64));
        var (ahead, right) = Bearing.Relative(FrameYaw, carrot.X - here.X, carrot.Z - here.Z);
        float loud = MathF.Max(FarthestGain, 1f / (1f + remaining / HalfAtCm));
        var voice = Voice;
        voice.GapFrames = (int)(NavAudio.Format.SampleRate * BeaconGapSeconds);
        // Behind = clearly muffled AND quieter (Haru: "south is not that clear"): the old floor of
        // 0.25 openness left the sample too bright behind the head.
        float front = BeaconVoice.Front(ahead);
        var (az, el) = Bearing.Source(FrameYaw, carrot.X - here.X, carrot.Y - here.Y, carrot.Z - here.Z);   // the route climbing = above
        voice.Place(gain: BeaconGain * loud * (0.6f + 0.4f * front) * SoundSettings.Gain(VoiceSound), az, el);
        voice.Playing = true;
    }
}
