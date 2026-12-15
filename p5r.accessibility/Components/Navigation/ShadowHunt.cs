using System.Numerics;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE SHADOW HUNT (Haru's idea, 2026-11-24: "when you targeted a shadow and pressed P twice the camera will point at the shadow, so if you walk
/// ahead you'll be looking on it and the mod will steer you to it to hit from behind"; agreed: the camera along the ROUTE, 20 m; plan
/// database\plans\2026-11-25-shadow-hunt.md). On a Shadow row, P twice quickly: the P beacon's route to the Shadow goes on, to the spot BEHIND
/// it when the game's ambush rule wants the back (ShadowSight, RE_FINDINGS 138), and the CAMERA turns toward the point the beacon sounds
/// from (the next real turn), so holding forward walks the route. Lines, queued (movement never interrupts): its facing as it changes
/// ("Faces away."), the game's own state ("Suspicious.", "Spotted." - then it lets go), "Behind it." when a strike from here would
/// ambush, "Don't dash." when dashing inside its reach without Stealth Dash, "Hook reach." when Chaînés Hook's test passes, and another
/// Shadow within 20 m noticing him ("Another Shadow suspicious." / "Another Shadow spotted you."). Short words, "Targeting" (Haru, 2026-11-25). It lets go on any battle (after it the
/// route's "Shadow gone."), P (the beacon off), the player turning the camera, the field changing, or 30 m by route; the
/// camera then goes back to the player's hold (a north hold comes back; a free camera stays where it is).
/// </summary>
internal sealed class ShadowHunt
{
    internal const float StartCm = 2000f, LetGoCm = 3000f;      // Haru: 20 m
    // Mementos' open tunnels, driven in the car: 30 m (Haru, 2026-12-02: "in memontos to work bigger to 30m"), let go 10 m past it as above
    internal const float MementosStartCm = 3000f, MementosLetGoCm = 4000f;
    private const float BackCm = 150f;                          // the route's goal behind it
    private const float AimStepDeg = 10f, AimNearCm = 80f, ActionNearCm = 300f;
    private const float BehindCm = 400f, BehindLeaveCm = 600f, OthersCm = 2000f;
    private const long FacingHoldMs = 400, DashEveryMs = 6000;
    private const int EveryMs = 100;

    private readonly RouteGuide _guide;
    private readonly object _lock = new();
    private volatile int _slot = -1;
    private string _name = "";
    private (int, int, int) _field;
    private float _startCm = StartCm, _letGoCm = LetGoCm;   // this hunt's limits (Mementos' own)
    private float _savedHeld = float.NaN, _setYaw = float.NaN;
    private bool _lengthChecked;
    private int _facing = -1, _facingCandidate = -1;   // 0 you, 1 sideways, 2 away
    private long _facingSince;
    private int _lastState = -1;
    private bool _behindSaid, _hookSaid;
    private long _dashSaidAt, _startedAt;
    private string? _waitWhy;
    private bool _pausedOnAction;   // the player turned the camera on a leg to an action: steering waits until the leg ends
    private readonly List<Shadows.Symbol> _symbols = new();
    private readonly Dictionary<int, int> _others = new();   // another Shadow's last state, by slot
    private readonly SightZone[] _zones = new SightZone[ShadowSight.ZoneCount];
    // SHORT WORDS (Haru, 2026-11-25: "let's make it short words, and let's make the word for this targeting")
    private static string[] FacingWords => ModWords.List("nav.hunt.facing", "Faces you.", "Faces sideways.", "Faces away.");

    internal ShadowHunt(RouteGuide guide)
    {
        _guide = guide;
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.ShadowHunt" }.Start();
    }

    internal bool Active => _slot >= 0;

    /// <summary>The hunt on the Shadow in <paramref name="slot"/> (the P beacon already follows it). Speaks its first line (a key press):
    /// "Targeting Shadow 1. Faces away." - or, past 20 m (30 m in Mementos) by the route's line or the straight one, only "Shadow 1 too far, 34 meters." and no
    /// hunt (Haru, 2026-11-25: "Hunting X" then "too far" a second later - "these seconds can be fatal").</summary>
    internal void Start(int slot, string name, (int, int, int) field)
    {
        var now = new List<Shadows.Symbol>();   // its own list: the hunt's thread reads _symbols
        Shadows.Symbol? sym = Shadows.TryGet(now) && now.FindIndex(s => s.Slot == slot) is int at and >= 0 ? now[at] : null;
        bool here = Field.TryGetDungeonPosition(out float jx, out _, out float jz);
        float far = MathF.Max(_guide.LineCm ?? 0f, sym is { } s0 && here ? MathF.Sqrt((jx - s0.X) * (jx - s0.X) + (jz - s0.Z) * (jz - s0.Z)) : 0f);
        bool mementos = MementosFloor.IsGenerated(field.Item1, field.Item2);
        float startCm = mementos ? MementosStartCm : StartCm, letGoCm = mementos ? MementosLetGoCm : LetGoCm;
        if (far > startCm)
        {
            Speech.SayAsync(ModWords.Fill("nav.hunt.too_far", "{s1} too far, {s2}.", ("s1", name), ("s2", Metres(far))));
            Log($"[Hunt] {name} (slot {slot}): too far, {far / 100f:F1} m");
            return;
        }
        lock (_lock)
        {
            if (_slot >= 0) Release();
            (_slot, _name, _field) = (slot, name, field);
            (_startCm, _letGoCm) = (startCm, letGoCm);
            _savedHeld = Camera.OwnerHeldYaw;   // the player's own hold (a previous borrow already given back)
            _pausedOnAction = false;
            _setYaw = float.NaN;
            (_lengthChecked, _facing, _facingCandidate, _lastState, _behindSaid, _hookSaid, _dashSaidAt) = (false, -1, -1, -1, false, false, 0);
            (_startedAt, _waitWhy) = (Environment.TickCount64, null);
            _others.Clear();
            _guide.ShadowGoal = Goal;
        }
        string facing = "";
        if (sym is { } s1 && here)
        {
            int f = FacingOf(s1, jx, jz);
            lock (_lock) _facing = _facingCandidate = f;
            if (f >= 0) facing = " " + FacingWords[f];
        }
        Speech.SayAsync(ModWords.Fill("nav.hunt.targeting", "Targeting {s1}.{s2}", ("s1", name), ("s2", facing)));
        Log($"[Hunt] {name} (slot {slot}) in {field}: the camera along the route");
    }

    private void Release()
    {
        Log($"[Hunt] {_name} let go");
        _slot = -1;
        _guide.ShadowGoal = null;
        // the camera back to the player's own hold (NaN = free again) - unless the player took it themselves (their turn or camera keys end the
        // borrow and set their own: Camera.PlayerView, FieldNavigator.TurnCamera; review, 2026-11-25: a free camera stayed held)
        if (Camera.Borrowed) { Camera.GiveBack(); Camera.HoldYaw(_savedHeld); }
        _setYaw = float.NaN;
    }

    /// <summary>The route's goal on the Shadow: BEHIND it (its forward, 1.5 m back) when the game's rule wants a strike from behind, the
    /// Shadow itself at 0 % security or with Legendary Scoop (any side ambushes an unaware Shadow there).</summary>
    private Vector3 Goal(Shadows.Symbol s)
    {
        var at = new Vector3(s.X, s.Y, s.Z);
        float len = MathF.Sqrt(s.FacingX * s.FacingX + s.FacingZ * s.FacingZ);
        if (len < 1e-3f || Context() is { AnySide: true }) return at;
        return new Vector3(s.X - s.FacingX / len * BackCm, s.Y, s.Z - s.FacingZ / len * BackCm);
    }

    /// <summary>ShadowRules' context, read at most every half second: four ability scans each - the guide's thread asks every 50 ms through
    /// <see cref="Goal"/> (review, 2026-11-25). Null when unreadable.</summary>
    private ShadowRules.Context? Context()
    {
        long now = Environment.TickCount64;
        if (Volatile.Read(ref _context) is { } k && now - k.At < ContextMs) return k.Value;
        var fresh = ShadowRules.TryContext(out var c) ? new CachedContext(c, now) : new CachedContext(null, now);
        Volatile.Write(ref _context, fresh);
        return fresh.Value;
    }
    private sealed record CachedContext(ShadowRules.Context? Value, long At);
    private CachedContext? _context;
    private const long ContextMs = 500;

    private void Run()
    {
        int failures = 0;
        while (true)
        {
            Thread.Sleep(EveryMs);
            if (_slot < 0) continue;
            try { lock (_lock) { if (_slot >= 0) Tick(); } failures = 0; }
            catch (Exception ex)
            {
                LogError($"[Hunt] {ex.GetType().Name}: {ex.Message}");
                // a tick that keeps failing lets go (the camera back) rather than hold it for good (review, 2026-11-25)
                if (++failures >= 3) lock (_lock) { if (_slot >= 0) Release(); }
                Thread.Sleep(1000);
            }
        }
    }

    private void Tick()
    {
        // the route ended (P: "Beacon off."; the Shadow beaten or gone: "Shadow gone.") or follows something else: the hunt goes with it
        if (!_guide.Active || _guide.ShadowSlot != _slot || _guide.ForCursor) { Release(); return; }   // (the map cursor's route took the beacon)
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _field) { Release(); return; }
        // a battle - with this Shadow or another that caught him - ends it (Haru: "it ends on ... a battle"); the battle's lines speak
        if (BattleState.InBattle) { Release(); return; }
        string? wait = !Field.JokerCanMove() ? "Joker held" : Field.InAction() ? "an action" : Cover.TryGet(out var cover) && cover.Hidden ? "in cover"
            : !Shadows.TryGet(_symbols) ? "no Shadow table" : null;
        int i = wait == null ? _symbols.FindIndex(sym => sym.Slot == _slot) : -1;
        if (wait == null && i < 0) wait = "the Shadow not listed";   // the guide says "Shadow gone." on its own tick
        float jx = 0, jy = 0, jz = 0;
        if (wait == null && !Field.TryGetDungeonPosition(out jx, out jy, out jz)) wait = "no position";
        if (wait != null)
        {
            if (wait != _waitWhy) { _waitWhy = wait; LogDebug($"[Hunt] waiting: {wait}"); }
            return;
        }
        _waitWhy = null;
        var s = _symbols[i];
        float straight = MathF.Sqrt((jx - s.X) * (jx - s.X) + (jz - s.Z) * (jz - s.Z));
        int before = _lastState;

        // the game's own state: noticed = let go (spoken first, logged after: the line that matters most)
        if (s.State is 4 or 19) { Stop2(ModWords.Get("nav.hunt.spotted", "Spotted.")); LogState(before, s, straight, jx, jz); return; }
        // 5 suspicious, 6 turning to look (seen live going on to 4 within a second): both "Suspicious.", once
        if (s.State is 5 or 6 && before is not (5 or 6)) Speech.SayEventAsync(ModWords.Get("nav.hunt.suspicious", "Suspicious."));
        _lastState = s.State;
        if (s.State != before) LogState(before, s, straight, jx, jz);
        // ANOTHER Shadow near noticing him (the test of 11-25: a second Shadow turned at its patrol's end and caught him unannounced)
        foreach (var o in _symbols)
        {
            if (o.Slot == _slot) continue;
            int was = _others.TryGetValue(o.Slot, out int w) ? w : -1;
            _others[o.Slot] = o.State;
            if (o.State == was || MathF.Sqrt((jx - o.X) * (jx - o.X) + (jz - o.Z) * (jz - o.Z)) > OthersCm) continue;
            if (o.State is 4 or 19 && was is not (4 or 19)) Speech.SayEventAsync(ModWords.Get("nav.hunt.another_shadow_spotted_you", "Another Shadow spotted you."));
            else if (o.State is 5 or 6 && was is not (5 or 6)) Speech.SayEventAsync(ModWords.Get("nav.hunt.another_shadow_suspicious", "Another Shadow suspicious."));
        }

        // HOW FAR: the route left, but never under the straight line (on a leg to an action the route left ends at the action)
        var aim = _guide.Aim;
        float left = MathF.Max(aim?.RemainingCm ?? 0f, straight);
        if (!_lengthChecked && (aim != null || Environment.TickCount64 - _startedAt > 1000))
        {
            _lengthChecked = true;
            if (left > _startCm) { Stop2(ModWords.Fill("nav.hunt.target_too_far", "Target too far, {s1}.", ("s1", Metres(left)))); return; }
        }
        if (left > _letGoCm) { Stop2(ModWords.Get("nav.hunt.target_too_far_2", "Target too far.")); return; }

        // THE CAMERA: the player's own turn (or Shift + I J K L, "Camera free") ended the borrow or moved the hold = they took it - "Target off.";
        // on a leg to an action the camera is the action's (the hook's anchor, which the player turns to): steering pauses until the leg ends
        if (Camera.PlayerTurning) return;
        if (!float.IsNaN(_setYaw) && (!Camera.Borrowed || !SameYaw(Camera.HeldYaw, _setYaw)))
        {
            if (!_guide.OnActionLeg) { Stop2(ModWords.Get("nav.hunt.target_off", "Target off.")); return; }
            if (Camera.Borrowed) { Camera.GiveBack(); Camera.HoldYaw(_savedHeld); }
            _setYaw = float.NaN;
            _pausedOnAction = true;
        }
        if (_pausedOnAction && !_guide.OnActionLeg) _pausedOnAction = false;
        // along the route, also to an action - except its last 3 m, where the action's own facing (the hook's anchor) is the guide's
        if (aim is { } a && !_pausedOnAction && !(_guide.OnActionLeg && a.RemainingCm < ActionNearCm))
        {
            float dx = a.At.X - jx, dz = a.At.Z - jz;
            if (dx * dx + dz * dz > AimNearCm * AimNearCm)
            {
                float yaw = (MathF.Atan2(dx, dz) * 180f / MathF.PI + 360f) % 360f;   // game yaw: 0 along +z, 90 along +x
                if (float.IsNaN(_setYaw) || MathF.Abs(Delta(yaw, _setYaw)) > AimStepDeg)
                {
                    if (!Camera.Borrowed) Camera.Borrow(_savedHeld);
                    _setYaw = yaw;
                    Camera.HoldYaw(yaw);
                    LogDebug($"[Hunt] camera {yaw:F0} toward ({a.At.X:F0}, {a.At.Z:F0}), {a.RemainingCm / 100f:F1} m left; the Shadow {ShadowSight.AngleOff(s.FacingX, s.FacingZ, jx - s.X, jz - s.Z):F0}° off its forward, state {s.State}");
                }
            }
        }

        // ITS FACING, said once it has held
        int facing = FacingOf(s, jx, jz);
        long now = Environment.TickCount64;
        if (facing != _facingCandidate) { _facingCandidate = facing; _facingSince = now; }
        else if (facing >= 0 && facing != _facing && now - _facingSince >= FacingHoldMs) { _facing = facing; Speech.SayEventAsync(FacingWords[facing]); }

        // THE GAME'S RULES: where a strike ambushes, the dash, Chaînés Hook
        float sx = jx - s.X, sz = jz - s.Z, dist = straight;
        bool unaware = s.State is not (4 or 5 or 6 or 19);
        if (Context() is not { } c) return;
        bool behind = unaware && dist <= BehindCm && MathF.Abs(jy - s.Y) < 200f && ShadowSight.StrikeAmbushes(s.FacingX, s.FacingZ, sx, sz, c.WedgeDeg, c.AnySide);
        if (behind && !_behindSaid) { _behindSaid = true; Speech.SayEventAsync(ModWords.Get("nav.hunt.behind_it", "Behind it.")); }
        else if (_behindSaid && (dist > BehindLeaveCm || !ShadowSight.StrikeAmbushes(s.FacingX, s.FacingZ, sx, sz, c.WedgeDeg, c.AnySide))) _behindSaid = false;
        if (c.Dashing && !c.StealthDash && now - _dashSaidAt > DashEveryMs && ShadowRules.TryZones(s.Slot, s.Kind, s.MaxLevel, c, _zones)
            && dist <= _zones[1].DistCm)
        {
            _dashSaidAt = now;
            Speech.SayEventAsync(ModWords.Get("nav.hunt.don_t_dash", "Don't dash."));
        }
        if (c.ChainesHook && unaware && c.HookMaxCm > 0 && Field.TryGetPlayerFacing(out float jfx, out float jfz))
        {
            bool reach = ShadowSight.HookReach(jfx, jfz, -sx, s.Y - jy, -sz, s.FacingX, s.FacingZ, c.HookMinCm, c.HookMaxCm, c.HookWidthCm, c.WedgeDeg);
            if (reach && !_hookSaid) { _hookSaid = true; Speech.SayEventAsync(ModWords.Get("nav.hunt.hook_reach", "Hook reach.")); }
            else if (!reach) _hookSaid = false;
        }
    }

    /// <summary>Stop from the hunt's own tick (the lock is held): spoken first, then let go (Release logs).</summary>
    private void Stop2(string say)
    {
        Speech.SayEventAsync(say);
        Release();
    }

    private void LogState(int was, Shadows.Symbol s, float straight, float jx, float jz)
        => LogDebug($"[Hunt] its state {was} -> {s.State} at {straight / 100f:F1} m, {ShadowSight.AngleOff(s.FacingX, s.FacingZ, jx - s.X, jz - s.Z):F0}° off its forward");

    /// <summary>0 it faces Joker (under 50° between its forward and the line to him), 2 away (over 130°), 1 sideways - the list's words; -1
    /// when its facing is unknown (said as nothing, as the list says nothing).</summary>
    private static int FacingOf(Shadows.Symbol s, float jx, float jz)
    {
        float a = ShadowSight.AngleOff(s.FacingX, s.FacingZ, jx - s.X, jz - s.Z);
        return float.IsNaN(a) ? -1 : a < 50f ? 0 : a > 130f ? 2 : 1;
    }

    private static bool SameYaw(float a, float b) => !float.IsNaN(a) && !float.IsNaN(b) && MathF.Abs(Delta(a, b)) < 0.5f;
    private static float Delta(float a, float b) => ((a - b) % 360f + 540f) % 360f - 180f;
    private static string Metres(float cm) => ModWords.Meters(cm / 100f, cm < 1000f ? "0.#" : "0");
}
