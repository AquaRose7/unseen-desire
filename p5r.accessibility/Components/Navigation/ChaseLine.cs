using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// WHERE THE CHASED ONE STOPPED (Haru, 2026-11-14, Futaba's bandit in 155_13: "Each time he runs … should the mod also say where he
/// stopped?" — "Yes"). The town's walk-in points send him running (FHIT_155_013_00's D04_POINT_*: FLD_NPC_SET_CURRENT_PATHNODE, then
/// FLD_NPC_STOP_PATHNODE = the node he stops at); a sighted player watches him go. When the game gives him a new stop (entry + 0xF4)
/// and he has reached it (his node, entry + 0xF0, is that stop), and Joker can move (a run that starts a scene ends behind it), one
/// queued line: "Bandit, north east, 30 meters." Only a person the mod names itself (<see cref="FieldNavigator.GivenName"/>): a town's
/// walkers would talk all day.
/// </summary>
internal sealed class ChaseLine
{
    private readonly Dictionary<int, Field.LiveNpc> _live = new();
    private readonly Dictionary<int, int> _stopOf = new();   // FBN id → the stop the game last gave
    private readonly HashSet<int> _running = new();
    private (int, int, int) _field = (-1, -1, -1);
    private const int EveryMs = 200;
    private const float HeightStep = 150f;   // cm: ", above" / ", below", as the scanner's

    internal ChaseLine()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.ChaseLine" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(EveryMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Chase] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || !Field.IsMetaverse(major))
        {
            Forget((-1, -1, -1));
            return;
        }
        if ((major, minor, div) != _field) Forget((major, minor, div));
        if (!Field.TryGetLiveNpcs(_live)) return;
        foreach (var (id, live) in _live)
        {
            if (live.StopNode < 0 || FieldNavigator.GivenName(live) is not { } name || live.Model is not { } at) continue;   // shown, his own place read
            if (!_stopOf.TryGetValue(id, out int was)) { _stopOf[id] = live.StopNode; continue; }   // first seen: where the field put him
            if (live.StopNode != was) { _stopOf[id] = live.StopNode; _running.Add(id); }
            if (!_running.Contains(id) || live.PathNode != live.StopNode || !Field.JokerCanMove()) continue;
            _running.Remove(id);
            if (!Field.TryGetDungeonPosition(out float x, out float y, out float z)) continue;
            float metres = MathF.Sqrt((at.X - x) * (at.X - x) + (at.Z - z) * (at.Z - z)) / 100f;
            string distance = ModWords.Meters(metres, metres < 10 ? "F1" : "F0");
            float dy = at.Y - y;
            string height = dy > HeightStep ? ModWords.Get("nav.chase.above", ", above") : dy < -HeightStep ? ModWords.Get("nav.chase.below", ", below") : "";
            string line = ModWords.Fill("nav.chase.line", "{s1}, {s2}, {s3}{s4}.", ("s1", NavNames.Say(name)), ("s2", Compass.Toward(at.X - x, at.Z - z)), ("s3", distance), ("s4", height));
            Speech.SayEventAsync(line);   // speak first, log after
            Log($"[Chase] {name} stopped at node {live.StopNode} ({at.X:F0}, {at.Y:F0}, {at.Z:F0}): {line}");
        }
    }

    private void Forget((int, int, int) field)
    {
        _field = field;
        _stopOf.Clear();
        _running.Clear();
    }
}
