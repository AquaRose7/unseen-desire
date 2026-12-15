using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A HIDDEN TEST SWITCH (Haru, 2026-11-04: "please make me invisible … I don't want to get encounter"; no menu row, as the teleport):
/// with <c>"shadows_ignore": true</c> in mod_settings.json every Shadow of a Palace field ignores Joker and stands where it is, by the
/// game's own builtins — FLD_SET_ENEMY_IGNORE(kind, id, seconds), which the game's scripts give each Shadow for 20 s after a scene,
/// and FLD_PAUSE_ENEMY_MOVE(kind, id) (FUN_141175FE0 / FUN_1411757C0, enemy_ignore_1104.out: both find the Shadow by its record's
/// + 0x20 / + 0x30 and return 1 at once). Given again every few seconds while Joker can move; turned off, every Shadow it paused
/// walks again (FLD_RESUME_ENEMY_MOVE). Walking straight into a standing Shadow is still the game's to decide.
/// </summary>
internal sealed class ShadowsIgnore
{
    internal const string Key = "shadows_ignore";
    private const int Seconds = 30, Frames = Seconds * 30;   // the builtin counts in frames of 30 a second (live, 2026-12-05: 30 was ONE second)
    private const int EveryMs = 4000;
    private readonly List<Shadows.Symbol> _symbols = new();
    // what a job has REALLY paused, written by the job on the Flow worker (a queued job can be dropped while the scripts are not ready:
    // counted at the post, a Shadow never paused was "resumed" and the log said on when nothing ran — the merge review, 2026-11-04)
    private readonly object _lock = new();
    private readonly HashSet<(int Field, int Kind, int Id)> _paused = new();
    private bool _logged;

    internal ShadowsIgnore() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.ShadowsIgnore" }.Start();

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(EveryMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[ShadowsIgnore] {ex.GetType().Name}: {ex.Message}"); }
        }
    }

    private void Tick()
    {
        bool on = ModSettings.GetBool(Key, false);
        if (!Field.TryGetCurrent(out int major, out int minor, out _) || !Field.IsMetaverse(major) || !Field.JokerCanMove()) return;
        int field = major * 1000 + minor;
        if (!on)
        {
            // turned off: those it stopped in this field walk again; another field's went with that field (a load sets its Shadows anew)
            List<(int Kind, int Id)> resume;
            lock (_lock)
            {
                _paused.RemoveWhere(p => p.Field != field);
                resume = _paused.Select(p => (p.Kind, p.Id)).ToList();
                _logged = false;
            }
            if (resume.Count == 0) return;
            Flow.TryPostQuiet(f =>
            {
                // FLD_RESUME_ENEMY_MOVE clears the pause bit and returns 1 at once (FUN_141175770, enemy_resume_1104.out)
                foreach (var (k, id) in resume) { f.FLD_RESUME_ENEMY_MOVE(k, id); Flow.Settle(); }
                lock (_lock) foreach (var (k, id) in resume) _paused.Remove((field, k, id));
                Log($"[ShadowsIgnore] off: {resume.Count} Shadow(s) walk again");
            });
            return;
        }
        if (!Shadows.TryGet(_symbols)) return;
        // the builtin's first argument: 0 finds a record + 0x20 of 1, 1 one of 2 (DAT_1419994DC)
        var targets = _symbols.Where(s => s.ScriptId >= 0 && s.ScriptKind is 1 or 2).Select(s => (Kind: s.ScriptKind - 1, s.ScriptId)).Distinct().ToList();
        if (targets.Count == 0) return;
        Flow.TryPostQuiet(f =>
        {
            foreach (var (k, id) in targets)
            {
                f.FLD_SET_ENEMY_IGNORE(k, id, Frames); Flow.Settle();
                f.FLD_PAUSE_ENEMY_MOVE(k, id); Flow.Settle();
            }
            bool first;
            lock (_lock)
            {
                foreach (var (k, id) in targets) _paused.Add((field, k, id));
                first = !_logged;
                _logged = true;
            }
            if (first) Log($"[ShadowsIgnore] on: {targets.Count} Shadow(s) ignore Joker and stand still");
        });
    }
}
