// ⚠ LEGACY, NOT COMPILED (Components\legacy is excluded in the csproj). THE RAIL WALK, removed 2026-11-15 (Haru: "remove the old auto walk
// system but keep it in a place to check it when we need to check something"): the auto walk is StickWalker now, the game moving Joker. What
// StickWalker kept from here lives there (Started, the limit, PromptMeans, TurnFor); WalkMap's RailLegs, the rail's alone, is at the end of this
// file. Kept as it was on its last day (main 6afac9a7).
using System.Numerics;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using p5rpc.lib.interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// AUTO-WALK: the game's own "run this model to a point" (FLD_MODEL_RUN_TRANSLATE) chained along
/// OUR route. The builtin is a straight rail with no pathfinding and no collision (RE_FINDINGS
/// §19–§20: it arrived to the decimal at ~640 cm/s), so it is only ever given a leg that
/// <see cref="WalkMap"/> has already found clear — corner to corner. A convenience layer: Haru's
/// rule is that guided SELF-walking stays the main way (CLAUDE.md rule 14).
///
/// One leg at a time: issue it, watch the position (a free memory read) until the corner is
/// reached, then the next. No movement for a while = something the collision map does not know
/// about (a shut door, an NPC, an event) -> stop and say so. Stopping early = a run to where
/// Joker already stands, which the game treats as "place now" and ends the rail.
///
/// THE PROMPT ENDS THE WALK (Haru, 2026-09-19): arriving on the rail DOES raise the game's check
/// prompt — what stops it is FACING. So the walk stops the moment <see cref="CheckPrompt"/> shows
/// the target's own name, wherever on the route that happens; and if it reaches the end without
/// it, Joker is turned to face the target (FLD_MODEL_SET_ROTATE: Euler degrees, 0 frames = at
/// once — decompiled, nav_prompt.out) and the result is logged.
///
/// ⚠ Known limit: a leg that starts on flat ground and ends up a staircase interpolates height
/// in a straight line, so Joker can float or sink a little mid-leg.
///
/// HOW IT LOOKS (Haru, 2026-10-25: "it's powerful, but it's ugly... like Joker's model is flying to the object"): the rail
/// moves the model only — he kept facing where he stood and kept his standing pose. Each leg now turns him toward its corner
/// first (FLD_MODEL_SET_ROTATE over a few frames), the walk plays his RUN motion (MDL_ANIM, as the Palace scripts do around a
/// WALK_TRANSLATE: `MDL_ANIM(pc, 1, 1, 3, 1.0)` … `MDL_ANIM(pc, 0, 1, 3, 1.0)`) and the end puts him back to standing. Both
/// builtins return 1 on every path (MDL_ANIM's obfuscated constants decode to 1; SET_ROTATE returns 1); FLD_UNIT_SET_RUN /
/// _WAIT return 0 — a waiting builtin to p5rpc.lib — and are NOT used (`C:\p5r_re\scripts\unit_set_run_1025.out`).
///
/// THE LIMIT (Haru, same day: "limit auto walk to 20 meters so anything beyond it can't be auto walked to, default on"): with
/// the mod menu's "Limit auto walk to 20 meters" on, a route longer than that is not walked; P guides there instead.
/// </summary>
internal sealed class AutoWalker : IWalker
{
    private const float Reached = 30f;            // cm from a corner = arrived there
    private const long StuckMs = 1800;
    private const float ShortCm = 150f;          // a stop this far from its thing says where the thing is
    internal const float LimitCm = 2000f;
    internal const string LimitKey = "auto_walk_limit";
    internal static bool LimitOn => ModSettings.GetBool(LimitKey, Defaults.AutoWalkLimit);
    private const int RunMotion = 2, StandMotion = 0, MotionBlend = 3, TurnFrames = 4;

    internal enum Started { Yes, NoRoute, TooFar, Here, Hidden, Tight }

    private readonly object _lock = new();
    private List<Vector3> _corners = new();
    private int _leg;
    private bool _issued;
    private string _name = "", _said = "";
    private Vector3 _goal, _start;
    private (float X, float Z)? _face;          // a traversal's direction: face it on arrival (the ledge), not the spot
    private PromptZone? _zone;                  // the game's trigger for the target: the stop is in it, the turn is the one it asks
    private int _pc;
    private (int, int, int) _field;
    private Vector3 _stopAt;                    // where the rail ends: how far the game then moves him is logged (FaceGoal)
    private Vector3 _lastSeen;
    private long _lastMovedAt;
    private long _startedAt, _askedHandleAt;
    private const long HandleWaitMs = 4000, HandleAskMs = 500;   // the car's model comes up a second or two after the prompt
    private volatile bool _active;
    private bool _holding;                      // the game's input taken for the rail (Keep; this worker only)
    private bool _promptAtStart;                // the target's name was on the prompt as he set off: not this walk's end until it has gone
    private long _heldSince;                    // the game took him: when (the halt waits HeldGraceMs for a laser's hit, which takes no halt)
    private const long HeldGraceMs = 200;

    internal AutoWalker() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.AutoWalker" }.Start();

    public bool Active => _active;

    /// <param name="name">The target's name as the game's prompt says it (the walk stops on that prompt).</param>
    /// <param name="label">What is said for it, when that differs: the scanner's numbered name ("Door 2").</param>
    /// <param name="zone">The game's trigger for it (<see cref="PromptZone"/>), when known.</param>
    public Started Start(WalkMap map, string name, Vector3 from, Vector3 goal, int pc, (int, int, int) field, (float X, float Z)? face = null,
                           string? label = null, PromptZone? zone = null, Func<float, float, bool>? keepOff = null, Func<float, float, bool>? avoid = null)
    {
        string said = label ?? name;
        // HIDDEN: the game still holds him in cover, and the rail dragged him with it — 14 m and a Shelf stolen, "hidden" all the
        // way, the stick dead and the ambush never offered; he came free only in the next battle (a tester's log, 2026-11-01).
        if (Cover.TryGet(out var cover) && cover.Hidden)
        {
            Speech.SayAsync(CoverWords.LeaveFirst(KeyBindings.Keys(KeyBindings.Cancel)));
            return Started.Hidden;
        }
        // a climb, a jump or the hook's swing plays (Field.InAction): never a rail over the game's own motion — the press waits for
        // it in FieldNavigator.WhenFree; this is the last guard (an action begun between the press and here)
        if (Field.InAction())
        {
            Log("[AutoWalk] an action plays: no rail over it");
            Speech.SayAsync("A moment, Joker is still moving.");
            return Started.Hidden;
        }
        // a beam's hit plays out by itself: a run motion started over it never lets it end (Tick)
        if (Beams.JokerHit())
        {
            Speech.SayAsync("Hit by the laser, a moment.");
            return Started.Hidden;
        }
        // A climb / jump keeps its end at the ledge: its prompt comes only against it (the stop is turned across it). Anything else
        // stops where his body fits (FindStandingPath): the rail ends exactly where it is sent, and a body inside a wall is pushed through it.
        // A target with a known trigger: into the trigger, which is often not where the thing stands; no way into it, to the thing as before.
        var inZone = face == null && zone is { HasArea: true } area ? map.FindStandingPathIn(from, area, goal.Y, keepOff: keepOff, avoid: avoid) : null;
        // No stop fits in the trigger (a thing across a gap or behind bars): the walk ends short of it, so he is told where it is and turned toward it, as the route does.
        if (face == null && inZone == null && zone is { HasArea: true } outOfReach) zone = PromptZone.Toward(outOfReach.Centre.X, outOfReach.Centre.Y);
        var corners = face != null ? map.FindPath(from, goal, avoid: avoid) : inZone ?? map.FindStandingPath(from, goal, keepOff: keepOff, avoid: avoid);
        if (corners == null)
        {
            if (face != null || map.FindPath(from, goal) == null) return Started.NoRoute;
            string guideKey = KeyBindings.PadInUse ? Input.PadWords.Say("LT and Y guide") : "P guides";
            Speech.SayAsync($"{said}: too tight a spot for auto walk; {guideKey} you there.");
            return Started.Tight;
        }
        // a route with no corner: Joker stands at it already (the escape: "No route to Dirty Bed." 0.1 m from it, 2026-10-27)
        if (corners.Count == 0)
        {
            Speech.SayAsync($"{said}, here.");
            if (zone is { } at0) TurnFor(at0, pc, from);
            else if (face is { } ledge0) { float yaw0 = MathF.Atan2(ledge0.X, ledge0.Z) * 180f / MathF.PI; Flow.TryPost(f => { if (Field.InAction()) return; f.FLD_MODEL_SET_ROTATE(pc, 0f, yaw0, 0f, 0); Flow.Settle(); }); }
            return Started.Here;
        }
        // a ledge's stop is exact: the strip is narrower than a cell (ToLedge)
        if (face != null && Vector2.Distance(new(corners[^1].X, corners[^1].Z), new(goal.X, goal.Z)) < 25f) corners[^1] = goal;
        float length = 0; Vector3 at = from;
        foreach (var c in corners) { length += Vector3.Distance(at, c); at = c; }
        if (LimitOn && length > LimitCm)
        {
            // the WALK, not the scanner's straight line: "Sojiro Sakura's House, 40 meters" was 70 meters of street (2026-10-25)
            string guide = KeyBindings.PadInUse ? Input.PadWords.Say("LT and Y guide") : "P guides";   // the guide key of the device in use
            Speech.SayAsync($"{said}: {length / 100f:F0} meters to walk. Auto walk goes up to {LimitCm / 100f:F0} meters; {guide} you there.");
            return Started.TooFar;
        }
        lock (_lock)
        {
            (_corners, _leg, _issued, _name, _pc, _field, _goal, _start, _face) = (map.RailLegs(from, corners), 0, false, name, pc, field, goal, from, face);
            _zone = zone;
            _stopAt = corners[^1];
            _said = said;
            (_lastSeen, _lastMovedAt) = (from, Environment.TickCount64);
            (_startedAt, _askedHandleAt) = (Environment.TickCount64, 0);
            _promptAtStart = PromptMeans(CheckPrompt.CurrentName, name);
            _heldSince = 0;
            _active = true;
        }
        Log($"[AutoWalk] to '{said}': {corners.Count} legs, {length / 100f:F1} m, stops at ({corners[^1].X:F0}, {corners[^1].Z:F0}), room {map.BodyRoom(corners[^1])}, {Vector2.Distance(new(corners[^1].X, corners[^1].Z), new(goal.X, goal.Z)) / 100f:F1} m from it");
        Speech.SayAsync($"Walking to {said}, {(length < 1000 ? $"{length / 100f:F1}" : $"{length / 100f:F0}")} meters.");
        return Started.Yes;
    }

    /// <summary>Stop where Joker stands, standing again. Safe to call when idle. <paramref name="stand"/> false: the game has
    /// taken him (a scene, a talk) — end the rail but leave his pose to the game.</summary>
    /// <param name="byMovement">Ended by the walk itself (stuck), not a key: the line queues instead of cutting speech (full
    /// review, 2026-10-26).</param>
    public void Stop(string? say, bool stand = true, bool byMovement = false)
    {
        int pc;
        lock (_lock) { if (!_active) return; _active = false; pc = _pc; }
        // never over a laser's hit, read as the job runs: a rail to where he stands, or a stand, replaces the hit's motion, whose end the game waits for — he froze for
        // good (RE_FINDINGS §115). A hold that outlasts Tick's grace before the hit comes, or a stop key pressed as it lands, reached here (review, 2026-11-03).
        // Nor over an ACTION the player began: the walk ends on its prompt and a fast press starts the climb or jump before this job runs (Haru's log, 2026-11-06).
        Flow.TryPost(f => { if (Beams.JokerHit() || Field.InAction()) return; Halt(f, pc); if (stand) Stand(f, pc); });
        if (say == null) return;
        if (byMovement) Speech.SayEventAsync(say); else Speech.SayAsync(say);
    }

    private static void Stand(IFlowCaller f, int pc) { f.MDL_ANIM(pc, StandMotion, 1, MotionBlend, 1.0f); Flow.Settle(); }

    /// <summary>Standing in a trigger: turn him the way it asks, unless he faces a way it takes already. Also for a guided route's end.</summary>
    internal static void TurnFor(PromptZone zone, int pc, Vector3 at)
    {
        if (Field.TryGetPlayerFacing(out float fx, out float fz) && zone.FacingOk(at.X, at.Z, fx, fz)) return;
        if (zone.FaceFrom(at.X, at.Z) is not { } way) return;
        float yaw = MathF.Atan2(way.X, way.Y) * 180f / MathF.PI;
        Flow.TryPostQuiet(f => { if (Field.InAction()) return; f.FLD_MODEL_SET_ROTATE(pc, 0f, yaw, 0f, 0); Flow.Settle(); });
    }

    /// <summary>At the end without the prompt: turn Joker toward the target and see if it comes.</summary>
    private void FaceGoal(int pc, Vector3 here, string name)
    {
        float dx = _goal.X - here.X, dz = _goal.Z - here.Z;
        if (_face is { } f) (dx, dz) = (f.X * 100f, f.Z * 100f);   // a climb / drop: face across the ledge
        // The game's trigger says which way. Toward the thing was wrong for three in ten of the field's triggers: they want an edge's way
        // (a Velvet Room's Igor: north; the walk turned him east, and no prompt came).
        else if (_zone is { } zone)
        {
            var way = zone.FaceFrom(_stopAt.X, _stopAt.Z);
            (dx, dz) = way is { } w ? (w.X * 100f, w.Y * 100f) : (0f, 0f);
        }
        // Standing ON the spot: face the way he walked in — the last leg's direction. ⚠ "No turn" there left a Palace
        // safe room's door without its prompt (Joker 16 cm from the trigger, facing away; 2026-09-28).
        else if (dx * dx + dz * dz <= 20f * 20f)
        {
            Vector3 from = _corners.Count > 1 ? _corners[^2] : _start;
            (dx, dz) = (_goal.X - from.X, _goal.Z - from.Z);
        }
        bool turn = dx * dx + dz * dz > 20f * 20f;       // no leg to take a direction from either: leave him as he is
        float yaw = MathF.Atan2(dx, dz) * 180f / MathF.PI;   // game yaw: 0 = +Z, 90 = +X
        // (the prompt is often up as the rail ends, and a fast player has begun the action before this job runs: then neither the turn nor the
        // stand — a stand replaces the game's motion, the laser's freeze of RE §115; Haru's jumps measured 1.4 – 3.1 m "PUSHED", 2026-11-06)
        Flow.TryPost(f => { if (Field.InAction()) return; if (turn) { f.FLD_MODEL_SET_ROTATE(pc, 0f, yaw, 0f, 0); Flow.Settle(); } Stand(f, pc); });
        Audio.UiSounds.Arrival?.Play();

        // this walk's own: a new walk inside the 600 ms must not lend its values to this line (the review, 2026-11-01)
        var (goal, stopAt, said, ledge, walkZone) = (_goal, _stopAt, _said, _face != null, _zone);
        new Thread(() =>
        {
            Thread.Sleep(600);
            // the game moving him off the rail's end means his body did not fit there: the one line a player's log needs to show it
            string pushed = Field.TryGetPlayerPosition(pc, out float px, out _, out float pz) && Vector2.Distance(new(px, pz), new(stopAt.X, stopAt.Z)) is > 60f and var moved
                ? $"; PUSHED {moved:F0} cm off the stop to ({px:F0}, {pz:F0})" : "";
            string zoneWords = walkZone is { } wz ? $"; trigger shape {wz.Shape} mode {wz.Mode}, the stop {(wz.Contains(stopAt.X, stopAt.Z) ? "in" : "OUTSIDE")} it" : "";
            Log($"[AutoWalk] arrived at '{name}', {(turn ? $"turned to yaw {yaw:F0}" : "on the spot, no turn")}; prompt now: '{CheckPrompt.CurrentName}'{pushed}{zoneWords}");
            // Stopped short of it (a walk stops where his body fits, up to 3 m off) and the game offers nothing yet: say where it is,
            // or the arrival sound promises a thing that is not there
            float offX = goal.X - stopAt.X, offZ = goal.Z - stopAt.Z, off = MathF.Sqrt(offX * offX + offZ * offZ);
            if (!ledge && off >= ShortCm && !PromptMeans(CheckPrompt.CurrentName, name) && walkZone?.HasArea != true)
                Speech.SayEventAsync($"{said}, {Compass.Toward(offX, offZ)}, {(off < 1000f ? $"{off / 100f:F1}" : $"{off / 100f:F0}")} meters.");
        }) { IsBackground = true }.Start();
    }

    /// <summary>Is the game's prompt the target's own? A listed "Door" is raised as "Open Door" while it is shut. (The auto drive's too.)</summary>
    internal static bool PromptMeans(string prompt, string name)
        => prompt == name || (name == FieldTargets.DoorName && prompt == "Open Door")
           || (name.EndsWith("Chest") && prompt == "Open Chest")                                     // ChestSpots: "Chest", "Locked Chest"
           || (name.StartsWith(FieldTargets.DoorTo) && prompt == name[FieldTargets.DoorTo.Length..]);   // "Go to, West Building 1F"

    private static void Halt(IFlowCaller f, int pc)
    {
        if (!Field.TryGetPlayerPosition(pc, out float x, out float y, out float z)) return;
        f.FLD_MODEL_RUN_TRANSLATE(pc, x, y, z); Flow.Settle();   // zero distance = placed at once, rail ended
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(50);
            try { Keep(); Tick(); Keep(); }
            catch (Exception ex)
            {
                // end the rail AND the run motion (a bare _active = false left him running on the spot: review, 2026-10-26)
                try { Stop(null); } catch { _active = false; }
                Keep();
                LogError($"[AutoWalk] {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>THE GAME SEES NO INPUT WHILE THE RAIL RUNS. A stick or key held under the rail moves his body against the game's
    /// collision at the same time: held while a rail ended in the slit behind 151_3's shelf, east, north and south left him INSIDE
    /// the shelf, west put him out through the corridor's wall into the void, as a tester's log showed (live, 2026-11-01). The
    /// mod's own keys read the real state, so the walk's stop key still works; a key still held stays hidden until let go.</summary>
    private void Keep()
    {
        bool want = _active;
        if (want == _holding) return;
        if (want) InputBlock.Block(InputBlock.AutoWalk); else InputBlock.Release(InputBlock.AutoWalk);
        _holding = want;
    }

    private void Tick()
    {
        if (!_active || !GameHasFocus()) return;

        Vector3 corner; int pc; bool issued, last; string name;
        lock (_lock)
        {
            if (!_active) return;
            (corner, pc, issued, name) = (_corners[_leg], _pc, _issued, _name);
            last = _leg == _corners.Count - 1;
        }

        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _field)
        { _active = false; return; }            // the area changed under us: the rail died with it, and the new field stands him
        // Same area, no position: end the walk and stand him (Halt skips itself without a position; MDL_ANIM finds the model
        // by id and returns when it is gone — mdl_anim_1025.out). A bare _active = false left the run motion playing.
        if (!Field.TryGetPlayerPosition(pc, out float x, out float y, out float z))
        {
            // getting in or out of Mementos' car changes the model he walks by: a walk asked for just after said "Walking to" and ended there, silently (the night of 2026-11-03). Once more with the handle asked again.
            long waited = Environment.TickCount64 - _startedAt;
            if (waited > HandleWaitMs) { Log($"[AutoWalk] no position for handle {pc} after {waited} ms: walk to '{name}' ended"); Stop(null); return; }
            if (Environment.TickCount64 - _askedHandleAt > HandleAskMs && Flow.TryPost(f => { int now = f.FLD_PC_GET_RESHND(0); Flow.Settle(); lock (_lock) _pc = now; }))
                _askedHandleAt = Environment.TickCount64;
            return;
        }
        // The game took Joker (a scene, a talk, the prologue's "Hide, Joker!"): end the rail where he stands and never turn him.
        // A walk that ran on 3 s into the casino's hiding tutorial, then turned Joker, was followed by the game's own cover
        // builtin (FUN_1411693B0) dereferencing a null cover — the game died (2026-10-18 night, RE_FINDINGS §73e).
        // INTO A LASER all the same (a beam the route did not cross, a laser line's end): the game plays his hit and waits for its motion to end. The walk ends with NO halt: the hit
        // ends the rail itself, and the halt (a rail to where he stands) over it froze him for good, keys dead, Shadows walking through him. Measured the night of 2026-11-03 on
        // 153_2's laser line, the same walk twice: with the halt, frozen; without, free a second later (RE_FINDINGS §115).
        if (Beams.JokerHit())
        {
            Log($"[AutoWalk] the walk to '{name}' went into a laser: ended, no halt, his motion left to the game");
            lock (_lock) _active = false;
            return;
        }
        if (!Field.JokerCanMove())
        {
            // a laser line's hit comes through its script: the game holds him first, the hit a moment later. The halt waits for that moment.
            long now = Environment.TickCount64;
            if (_heldSince == 0) _heldSince = now;
            if (now - _heldSince < HeldGraceMs) return;
            Log($"[AutoWalk] the game took Joker (scene / talk) — walk to '{name}' ended where he stands");
            Stop(null, stand: false);
            return;
        }
        _heldSince = 0;
        var here = new Vector3(x, y, z);

        if (!issued)
        {
            // face the corner, then run there; the first leg starts the run motion (it loops for the whole walk)
            float yaw = MathF.Atan2(corner.X - here.X, corner.Z - here.Z) * 180f / MathF.PI;
            bool first = _leg == 0;
            if (Flow.TryPost(f =>
                {
                    f.FLD_MODEL_SET_ROTATE(pc, 0f, yaw, 0f, TurnFrames); Flow.Settle();
                    if (first) { f.MDL_ANIM(pc, RunMotion, 1, MotionBlend, 1.0f); Flow.Settle(); }
                    f.FLD_MODEL_RUN_TRANSLATE(pc, corner.X, corner.Y, corner.Z); Flow.Settle();
                }))
                lock (_lock) { _issued = true; _lastSeen = here; _lastMovedAt = Environment.TickCount64; }
            return;
        }

        if (Vector3.Distance(here, _lastSeen) > 5f) { _lastSeen = here; _lastMovedAt = Environment.TickCount64; }

        // The game's own prompt for THIS target is up: that is "arrived", better than any distance. Not one he set off from: "Walking to Distorted Painting 2", and it ended at once with
        // Painting 1's prompt, of the same name, on a whole floor of them (a test run in 153_2, the night of 2026-11-03).
        bool promptUp = PromptMeans(CheckPrompt.CurrentName, name);
        // In the target's OWN trigger with its prompt up: arrived, whatever was up when the walk began. Haru set off from one "Sweets Shop" trigger
        // into Kichijoji's other (a 1.2 m strip from the counter's front to the back wall), the prompt up all the way, and the rail ran on to the
        // strip's middle, through the counter the walk map does not have; he was boxed in behind it (2026-11-09).
        bool inItsTrigger = promptUp && _zone is { HasArea: true } zone && zone.Contains(here.X, here.Z);
        if (_promptAtStart && !inItsTrigger) _promptAtStart = promptUp;
        else if (promptUp)
        {
            Log($"[AutoWalk] prompt '{name}' is up, leg {_leg + 1} of {_corners.Count} — stopping here");
            Stop(null);
            Audio.UiSounds.Arrival?.Play();
            return;
        }

        float left = MathF.Sqrt((here.X - corner.X) * (here.X - corner.X) + (here.Z - corner.Z) * (here.Z - corner.Z));
        if (left < Reached)
        {
            if (last) { _active = false; FaceGoal(pc, here, name); return; }
            lock (_lock) { _leg++; _issued = false; }
            return;
        }

        if (Environment.TickCount64 - _lastMovedAt > StuckMs)
        {
            Log($"[AutoWalk] stuck {left:F0} cm from corner {_leg + 1} of {_corners.Count} at ({here.X:F0}, {here.Y:F0}, {here.Z:F0})");
            Stop($"Auto walk stopped, something is in the way. {left / 100f:F1} meters short of the next turn.", byMovement: true);
        }
    }
}

// ── from WalkMap (Components\Navigation\WalkMap.cs), the rail's alone: its legs cut where the straight line leaves the floor ──
internal sealed partial class WalkMap
{
    private const float RailHeightCm = 30f;      // how far the rail's straight line may leave the ground before its leg is cut

    /// <summary>The corners as the RAIL runs them: a leg cut wherever its straight line leaves the ground by more than
    /// <see cref="RailHeightCm"/>. FLD_MODEL_RUN_TRANSLATE's height is a straight line between its ends, so a leg from a landing
    /// across a flight of stairs runs through the floor; stopped there (the game's prompt, a scene, a key) Joker stayed under it
    /// and fell (139 of 12,053 legs over all the Palaces ran more than 40 cm under, the worst 3.7 m). Only the rail: the words
    /// and the beacon keep the route's own corners.</summary>
    internal List<Vector3> RailLegs(Vector3 from, IReadOnlyList<Vector3> corners)
    {
        var legs = new List<Vector3>(corners.Count);
        Vector3 a = from;
        foreach (var b in corners)
        {
            SplitLeg(a, b, legs, 0);
            legs.Add(b);
            a = b;
        }
        return legs;
    }

    private void SplitLeg(Vector3 a, Vector3 b, List<Vector3> legs, int depth)
    {
        if (depth >= 6) return;
        int steps = Math.Max(1, (int)(Vector3.Distance(a, b) / _cell));
        float y = a.Y, worst = RailHeightCm;
        Vector3? cut = null;
        for (int s = 1; s < steps; s++)
        {
            var q = Vector3.Lerp(a, b, s / (float)steps);
            int i = CellX(q.X), j = CellZ(q.Z), l = Neighbour(i, j, y);
            if (l < 0) break;
            y = _heights[j * _w + i]![l];
            float off = MathF.Abs(y - q.Y);
            if (off > worst) (worst, cut) = (off, new Vector3(q.X, y, q.Z));
        }
        if (cut is not { } mid) return;
        SplitLeg(a, mid, legs, depth + 1);
        legs.Add(mid);
        SplitLeg(mid, b, legs, depth + 1);
    }
}
