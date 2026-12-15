using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE CHASE IS OVER (Haru, 2026-11-25: "when he looks, finds you, then loses you, we want to make it do a sound, a chain sound can be good when no
/// Shadows chase you"): while one or more Shadows have found Joker - the game's own states 4 (found) and 19 (the chase; RE_FINDINGS 138) -
/// and then none has for <see cref="ClearMs"/> with no battle begun (a catch is a battle: no sound), a rattle of chain links falling free
/// plays (<see cref="MenuSounds.ChaseLost"/>; the Sounds row "Lost you sound"). Palaces and Mementos alike. A free read every
/// <see cref="EveryMs"/>; each chasing Shadow's next state is logged, to learn the game's after-chase states.
/// </summary>
internal sealed class ChaseWatch
{
    private const int EveryMs = 150;
    private const long ClearMs = 1200;
    private readonly List<Shadows.Symbol> _symbols = new();
    private readonly Dictionary<int, int> _chasing = new();   // slot -> its state while chasing
    private (int, int, int) _field = (-1, -1, -1);
    private bool _armed;
    private long _clearSince;

    internal ChaseWatch() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.ChaseWatch" }.Start();

    internal static bool Chasing(int state) => state is 4 or 19;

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
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || !Field.IsMetaverse(major)) { Reset(); return; }
        if ((major, minor, div) != _field) { Reset(); _field = (major, minor, div); return; }
        if (BattleState.InBattle) { Reset(); return; }               // caught (or any battle): not "lost you"
        if (!Field.JokerCanMove() || !Shadows.TryGet(_symbols)) return;
        int now = 0;
        foreach (var s in _symbols)
        {
            if (Chasing(s.State)) { now++; _chasing[s.Slot] = s.State; continue; }
            if (_chasing.Remove(s.Slot)) LogDebug($"[Chase] slot {s.Slot} stopped chasing: state {s.State}");
        }
        foreach (int gone in _chasing.Keys.Where(k => _symbols.All(s => s.Slot != k)).ToList())
        {
            _chasing.Remove(gone);
            LogDebug($"[Chase] slot {gone} stopped chasing: gone");
        }
        long t = Environment.TickCount64;
        if (now > 0) { _armed = true; _clearSince = 0; return; }
        if (!_armed) return;
        if (_clearSince == 0) { _clearSince = t; return; }
        if (t - _clearSince < ClearMs) return;
        _armed = false;
        _clearSince = 0;
        MenuSounds.ChaseLost?.Play();
        Log("[Chase] no Shadow chases Joker any more: the chains");
    }

    private void Reset()
    {
        _armed = false;
        _clearSince = 0;
        _chasing.Clear();
    }
}
