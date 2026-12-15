using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// STANDING STILL HIDES YOU (Haru, 2026-12-05: "a lot of players are complaining from how shadows can take them off guard ... when you stand in a
/// palace, not moving, shadows won't be able to see you, but if you move it's normal, and if a shadow sees you and you stand they will still be
/// able to see you"; "stop for say 100ms"; on by default, no sound; "not heavy at all on the mod, game or PC"). In a Palace, once Joker has
/// stood still 100 ms, every Shadow within 50 m that has not SPOTTED him - not found (4), chasing (19) nor searching for him (22), RE §138; a
/// suspicious one (5, 6) loses him too (Haru, 2026-12-06: "let's make it so suspicious can lose you when you stand") - gets the
/// game's own FLD_SET_ENEMY_IGNORE (the grace its scripts give after a scene: a countdown in seconds at symbol + 0x668 → + 0x50, its argument in frames / 30,
/// FUN_141175FE0). The ignore only stops a Shadow NOTICING him (the patrol's test): a suspicious one went on to find him under it (live,
/// 2026-12-06). So a suspicious Shadow more than 3 m off gets FLD_SET_ENEMY_ORNAMENT(.., 1) instead (symbol + 0x5FC bit 9: every sight test
/// fails, so it gives up; RE §138) until it is back on its patrol (then the ignore) - never STARTED within 3 m: the same bit stops any contact battle,
/// and a strike from behind must land (while one of ours is within 6 m the poll runs every 20 ms, so his strike's first step clears it at
/// once). The first move sets each of OURS back (ignore 0, ornament 0) - never one the game gave: a Shadow already under the game's own
/// countdown (after a scene or a battle) is left alone. Light: Joker's position is one memory read every 50 ms; the Shadows are read as he
/// stops and every 250 ms while he stands; a game command only when a Shadow's state must change (one game frame each, on the Flow worker,
/// quiet when the scripts are not ready). Off with the mod menu's row.
/// The first ignore comes 0.5 s after Joker is free in a new area (its Shadows set up): stepping out of a safe room, 5 s left him seen (Haru,
/// 2026-12-06). The BGME crash (RE §150) is not served by waiting longer: the scanner's own builtins run at once on an area load.
/// </summary>
internal sealed class StillHidden
{
    internal const string Key = "still_hidden";
    internal static bool On => ModSettings.GetBool(Key, Defaults.StillHidden);

    private const int PollMs = 50, NearPollMs = 20, StillMs = 100, ReadEveryMs = 250, AreaSettleMs = 500, DroppedAfterMs = 250;
    // a move = 1.5 cm from where he last stood: a slow creep adds up (a 50 ms step test missed anything under 0.6 m/s - review 24)
    private const float MovedCm = 1.5f, ReachCm = 5000f, StrikeCm = 300f, NearCm = 600f, GameGraceSeconds = 0.5f;
    // the builtin counts in FRAMES of 30 a second (its countdown = n / 30 s; live: 10 lasted a third of a second)
    private const int IgnoreFrames = 10 * 30, RenewAfterMs = 7000;
    private static readonly int[] Noticed = { 4, 19, 22 };   // found, the chase, searching (RE §138); suspicious 5 / 6 lose him (Haru, 2026-12-06)
    private static bool Suspicious(int state) => state is 5 or 6;

    private readonly List<Shadows.Symbol> _symbols = new();
    // the Shadows WE gave the ignore, by the builtin's (kind, id), and when; the ornament bits are kept by Shadows (ModBlind), which its
    // insta-kill test reads. Written on the poll thread and by the jobs; _gen drops what a job records after the area changed.
    private readonly Dictionary<(int Kind, int Id), long> _ours = new();
    private readonly object _lock = new();
    private int _jobRunning, _gen;
    private long _jobPostedAt;
    private volatile bool _blindNear;

    internal StillHidden() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.StillHidden" }.Start();

    private void Run()
    {
        (int, int, int) area = (-1, -1, -1);
        long areaFreeAt = 0, lastMoveAt = 0, lastRead = 0;
        float ax = 0, az = 0;   // where he last stood
        bool hadPosition = false, wasBattle = false;
        while (true)
        {
            Thread.Sleep(_blindNear ? NearPollMs : PollMs);
            try
            {
                long now = Environment.TickCount64;
                // a posted job that never ran (dropped: the scripts not ready) lets go of the flag: nothing queued and it is still set
                if (Volatile.Read(ref _jobRunning) == 1 && Flow.IsIdle && now - Volatile.Read(ref _jobPostedAt) > DroppedAfterMs) Volatile.Write(ref _jobRunning, 0);

                if (!Field.TryGetCurrent(out int major, out int minor, out int div) || !Field.IsMetaverse(major) || WalkMap.IsAssembled(major))
                {
                    if (area != (-1, -1, -1)) Forget(blinds: true);   // another field's Shadows went with it
                    area = (-1, -1, -1);
                    continue;
                }
                if ((major, minor, div) != area)
                {
                    (area, areaFreeAt, hadPosition, lastRead) = ((major, minor, div), 0, false, 0);
                    Forget(blinds: true);
                }
                bool battle = BattleState.InBattle;
                // a battle: our ignores run out by themselves (10 s at most); zeroing them after it would take the game's own grace away
                if (battle && !wasBattle) Forget(blinds: false);
                wasBattle = battle;
                if (!Field.JokerCanMove()) continue;   // a menu, a talk, a scene, a battle: nothing changes
                if (areaFreeAt == 0) areaFreeAt = now;
                if (!Field.TryGetDungeonPosition(out float x, out _, out float z)) continue;

                bool moved = !hadPosition || Field.InAction() || (x - ax) * (x - ax) + (z - az) * (z - az) > MovedCm * MovedCm;
                if (moved) (ax, az, hadPosition, lastMoveAt) = (x, z, true, now);
                bool still = now - lastMoveAt >= StillMs;
                bool on = On && !ModSettings.GetBool(ShadowsIgnore.Key, false);   // the hidden test switch covers everything itself

                if (!still || !on)
                {
                    CancelOurs();
                    continue;
                }
                if (now - areaFreeAt < AreaSettleMs) continue;
                // standing still: the Shadows read as he stops (or as the settle ends), then every 250 ms (a suspicious one finds him in ~2 s)
                if (lastRead != 0 && now - lastRead < ReadEveryMs && !JustStopped(now, lastMoveAt)) continue;
                lastRead = now;
                HideFrom(x, z, now);
            }
            catch (Exception ex)
            {
                LogError($"[StillHidden] {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    // the first poll after the 100 ms: read at once, not up to 250 ms later
    private static bool JustStopped(long now, long lastMoveAt) => now - lastMoveAt < StillMs + PollMs;

    /// <summary>Drop the record of what we set, sending nothing: the area's Shadows are gone (and the ornament bits with them), or a battle
    /// began (the ignores only; they run out by themselves).</summary>
    private void Forget(bool blinds)
    {
        lock (_lock)
        {
            _ours.Clear();
            if (blinds) { Shadows.ClearModBlind(); _blindNear = false; _gen++; }
        }
    }

    /// <summary>Each nearby Shadow that has not spotted him: the ignore when it is on its patrol and not ignored by us lately (a new one, or
    /// ours near its end) and not under the game's own countdown; the ornament bit when it is suspicious and more than 3 m off; the bit back
    /// off once it is on its patrol again.</summary>
    private void HideFrom(float x, float z, long now)
    {
        if (Volatile.Read(ref _jobRunning) == 1 || !Shadows.TryGet(_symbols)) return;
        var give = new List<(int Kind, int Id)>();
        var blind = new List<(int Kind, int Id)>();
        var unblind = new List<(int Kind, int Id)>();
        bool near = false;
        int gen;
        lock (_lock)
        {
            gen = _gen;
            foreach (var s in _symbols)
            {
                if (s.ScriptId < 0 || s.ScriptKind is not (1 or 2)) continue;
                var key = (s.ScriptKind - 1, s.ScriptId);
                float d2 = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z);
                bool ours = Shadows.IsModBlind(key);
                if (Array.IndexOf(Noticed, s.State) >= 0 || d2 > ReachCm * ReachCm)
                {
                    if (ours) unblind.Add(key);   // never left blind past the reach or once it found him some other way
                    continue;
                }
                if (Suspicious(s.State))
                {
                    // started only beyond 3 m (a strike from behind must land); one blinded farther off stays blind as it comes to look
                    // (live: it walked from 13 m to 4 m of him, then gave up) - his own move ends it
                    if (!ours && !s.Blind && d2 > StrikeCm * StrikeCm) { blind.Add(key); ours = true; }   // a bit the game set is the game's
                    near |= ours && d2 <= NearCm * NearCm;
                    continue;
                }
                if (ours) unblind.Add(key);   // on its patrol again: the ignore holds it from here
                if (!ours && _ours.TryGetValue(key, out long at) && now - at < RenewAfterMs) continue;
                if (!_ours.ContainsKey(key) && Shadows.IgnoreSecondsLeft(s.Slot) > GameGraceSeconds) continue;   // the game's own grace
                give.Add(key);
            }
        }
        _blindNear = near;
        if (give.Count + blind.Count + unblind.Count == 0) return;
        Post(f =>
        {
            // recorded BEFORE each command: a command that throws leaves a record the next cancel clears, never a bit nobody knows of
            foreach (var key in blind)
            {
                lock (_lock) { if (gen != _gen) return; Shadows.SetModBlind(key, true); }
                f.FLD_SET_ENEMY_ORNAMENT(key.Kind, key.Id, 1); Flow.Settle();
            }
            foreach (var key in give)
            {
                lock (_lock) { if (gen != _gen) return; _ours[key] = Environment.TickCount64; }
                f.FLD_SET_ENEMY_IGNORE(key.Kind, key.Id, IgnoreFrames); Flow.Settle();
            }
            foreach (var key in unblind)
            {
                lock (_lock) if (gen != _gen) return;
                f.FLD_SET_ENEMY_ORNAMENT(key.Kind, key.Id, 0); Flow.Settle();
                Shadows.SetModBlind(key, false);
            }
        });
    }

    /// <summary>He moved (or the row was turned off): each Shadow WE gave the ignore or the ornament bit sees him again at once.</summary>
    private void CancelOurs()
    {
        List<(int Kind, int Id)> back, sight;
        int gen;
        lock (_lock)
        {
            sight = Shadows.ModBlindKeys();
            if (_ours.Count == 0 && sight.Count == 0) return;
            back = _ours.Keys.ToList();
            gen = _gen;
        }
        if (Volatile.Read(ref _jobRunning) == 1) return;   // the next poll, once the job running now is done
        _blindNear = false;
        Post(f =>
        {
            foreach (var key in sight)
            {
                lock (_lock) if (gen != _gen) return;
                f.FLD_SET_ENEMY_ORNAMENT(key.Kind, key.Id, 0); Flow.Settle();
                Shadows.SetModBlind(key, false);
            }
            foreach (var key in back)
            {
                lock (_lock) if (gen != _gen) return;
                f.FLD_SET_ENEMY_IGNORE(key.Kind, key.Id, 0); Flow.Settle();
                lock (_lock) _ours.Remove(key);
            }
        });
    }

    private void Post(Action<p5rpc.lib.interfaces.IFlowCaller> work)
    {
        Volatile.Write(ref _jobPostedAt, Environment.TickCount64);
        Volatile.Write(ref _jobRunning, 1);
        bool posted = Flow.TryPostQuiet(f =>
        {
            try { work(f); }
            finally { Volatile.Write(ref _jobRunning, 0); }
        });
        if (!posted) Volatile.Write(ref _jobRunning, 0);
    }
}
