using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// FIELD MOMENTS (Haru, 2026-11-28: "a lot of in engine animations I wish if we could describe them"; plan
/// database\plans\2026-11-28-field-moments.md): what a FIELD SCRIPT shows when it takes the camera and moves someone - Joker lies
/// down on the Velvet Room's bunk - described from drawings of the game's own data (database\tools\field_moments), one file per
/// field (database\field_moments\Fmmm_nnn.txt, a field event's Kmmm_nnn.txt; shipped as moments_&lt;name&gt;.txt), parsed by
/// <see cref="FieldMomentText"/>.
/// A game line that one of the field's moments anchors on STARTS that moment: its lines go to <see cref="SceneCues"/> (the dialogue
/// reader says each "^" ahead of its line, the last line's "@" ahead of the next); this poll says a waiting "@" once its window has
/// closed, and the moment's "end" lines as the script lets Joker go (<see cref="Field.JokerCanMove"/>). An EVT scene owns SceneCues
/// (<see cref="CutsceneDescriptions"/>): no moment starts while one plays, and a moment whose lines an event replaced is dropped.
/// Under the "Cutscene descriptions" setting.
/// </summary>
internal sealed class FieldMoments
{
    private static readonly object Lock = new();
    private static readonly Dictionary<string, List<FieldMomentText.Moment>> Files = new();
    private static string _key = "";
    private static List<FieldMomentText.Moment> _moments = new();
    private static FieldMomentText.Moment? _running;
    private static readonly FieldMomentText.Watch Watch = new();   // when the running moment ends (under Lock)
    private static int _afterSerial;
    private static bool _afterWindowSeen;
    private static string? _startedNote;

    internal FieldMoments()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.FieldMoments" }.Start();
    }

    /// <summary>A game line, on the dialogue reader's resolver thread BEFORE <see cref="SceneCues.OnLine"/>: the moment it belongs to
    /// starts (a moment already running goes on unless the line is another moment's).</summary>
    internal static void BeforeLine(string line, string? key = null)
    {
        if (!CutsceneDescriptions.Enabled || Volatile.Read(ref _moments).Count == 0) return;
        // the event check reads the game: outside the lock, so the poll is never held up by it (the review, 2026-11-28)
        if (CutsceneDescriptions.EventNow() != null) return;
        FieldMomentText.Moment? m;
        lock (Lock)
        {
            m = FieldMomentText.Find(_moments, line, key, Native.GameLanguage.IsEnglish);
            if (m == null || ReferenceEquals(m, _running) && SceneCues.Running(m.Anchors)) return;
            _running = m;
            Watch.Start();
            SceneCues.Start(m.Anchors, holdAfter: true);   // an "@" waits for the window to close (Caroline's second page, Haru)
            _startedNote = $"[FieldMoment] {_key} {m.Proc}: started on \"{line}\"";   // logged by the poll: the line is spoken first
        }
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(100);
            try { Tick(); }
            catch (Exception ex) { LogError($"[FieldMoment] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private static void Tick()
    {
        if (Interlocked.Exchange(ref _startedNote, null) is { } note) Log(note);
        FieldMomentText.Moment? running;
        lock (Lock) running = _running;
        string key;
        // a BATTLE's moments: its event script's cutscenes, one file per script (database\battle_moments\B<script hex>.txt; Haru,
        // 2026-11-29: "the animation in special battles and boss fights"; plan 2026-11-29-battle-moments.md) - the battle's own lines
        // anchor them as a field's do. Keyed on the SCRIPT, not the encounter: Royal's Kamoshida is encounter 0x347 and plays 0x301's.
        // The field still reports its map in a battle: the battle is asked first
        if (BattleState.InBattle && BattleState.EventScript is var script and > 0) key = $"B{script:X4}";
        else if (Field.TryGetCurrent(out int major, out int minor, out _))
        {
            key = $"F{major:000}_{minor:000}";
            if (Field.TryGetFieldEvent(out int evMajor, out int evMinor) && evMajor > 0) key += $"+K{evMajor:000}_{evMinor:000}";
        }
        else
        {
            if (running != null) Drop(running);   // no field (a load, the title): the moment is gone, unsaid
            // and the next field loads anew, the same one too (the title, a save loaded into the field left): its start rules re-arm
            // (review, 2026-12-14) - harmless, a start rule fires only on a change it sees
            lock (Lock) _key = "";
            _startField = "";
            return;
        }
        if (key != _key) Load(key);
        TryStart();
        TryPoses();
        lock (Lock) running = _running;
        if (running == null) return;
        if (!CutsceneDescriptions.Enabled || !SceneCues.Running(running.Anchors)) { Drop(running); return; }   // an event took its lines
        AfterLeft();
        bool free = Field.JokerCanMove();
        FieldMomentText.Verdict verdict;
        lock (Lock) verdict = ReferenceEquals(_running, running) ? Watch.Step(free, Environment.TickCount64) : FieldMomentText.Verdict.Wait;
        if (verdict == FieldMomentText.Verdict.Finish) Finish(running);
        else if (verdict == FieldMomentText.Verdict.Drop)
        {
            Drop(running);
            Log($"[FieldMoment] {_key} {running.Proc}: dropped (Joker was never held: not the script's moment)");
        }
    }

    /// <summary>A START RULE (<see cref="FieldMomentText.StartRule"/>): a moment whose picture comes before any line - Yongen-Jaya's first
    /// walk, Kichijoji's first sweep (Haru, 2026-12-14, option 2). Each poll within <see cref="StartWindowMs"/> of the field's load reads the
    /// values its rules watch (<see cref="FieldMomentText.StartWatch"/>): when one CHANGES to its value since the last poll - what the script
    /// sets as the scene begins (Yongen-Jaya's count, its first act; Kichijoji's place-card flag, 1 s into the sweep) - the line is said,
    /// once. "As the field loads" was the loading screen, ~5 s before the walk (Haru: "played after the animation"). Free reads.</summary>
    private static void TryStart()
    {
        if (_startDone) return;
        List<FieldMomentText.Moment> moments;
        lock (Lock) moments = _moments;
        if (!moments.Exists(x => x.Start != null) || Environment.TickCount64 - _loadedAt > StartWindowMs || !CutsceneDescriptions.Enabled) { _startDone = true; return; }
        var m = StartWatch.Step(moments, Read, hold: CutsceneDescriptions.EventNow() != null);
        if (m?.Start is not { } rule) return;
        _startDone = true;
        if (SceneCues.Render(rule.Say) is not { } said)
        {
            Log($"[FieldMoment] {_key} {m.Proc}: started, its line not said (a condition on it is not met)");
            return;
        }
        Speech.SayDescriptionAsync(said);
        Log($"[FieldMoment] {_key} {m.Proc}: started ({(rule.Watch.Flag ? "flag" : "count")} {rule.Watch.Number} -> {rule.Value})");   // lang: id
    }

    /// <summary>A POSE RULE (<see cref="FieldMomentText.PoseRule"/>): a part of the field the game animates, said EACH time its live animation
    /// turns to the rule's value - the prison's drawbridges on a pull of their Pull Jaw (Haru, 2026-12-15: "can we describe the bridge when it
    /// moves up and down"). The parts' animations as MovingCollision reads them (every 300 ms, WalkMap.LivePoses); not while an event plays.</summary>
    private static void TryPoses()
    {
        List<FieldMomentText.Moment> moments;
        lock (Lock) moments = _moments;
        if (!CutsceneDescriptions.Enabled || !moments.Exists(m => m.Poses != null)) return;
        var live = Navigation.WalkMap.LivePoses;
        if (!Field.TryGetCurrent(out int major, out int minor, out _) || live.Major != major || live.Minor != minor) return;
        foreach (var rule in PoseWatch.Step(moments, res => live.AnimByRes.TryGetValue(res, out int anim) ? anim : null, hold: CutsceneDescriptions.EventNow() != null))
        {
            if (SceneCues.Render(rule.Say) is not { } said) continue;
            Speech.SayDescriptionAsync(said);
            Log($"[FieldMoment] {_key}: part {rule.Res} -> {rule.Value}, its line said");   // lang: id
        }
    }
    private static readonly FieldMomentText.PoseWatch PoseWatch = new();   // the poll's alone

    /// <summary>A start rule's source now: a script flag (1 / 0, by its script number) or COUNT[n]; null when it cannot be read.</summary>
    private static int? Read(FieldMomentText.Source s)
    {
        if (!s.Flag) return GameFlags.Count(s.Number);
        uint id = Navigation.MementosGates.FullId(s.Number);
        return id != uint.MaxValue && GameFlags.IsSet(id) is bool set ? (set ? 1 : 0) : null;
    }
    private const long StartWindowMs = 30000;
    private static long _loadedAt;
    private static bool _startDone = true;
    private static string _startField = "";
    private static readonly FieldMomentText.StartWatch StartWatch = new();   // the poll's alone

    /// <summary>A line's "@" (what plays after it) once that line's window has been seen and has closed: the action plays then.
    /// Its two fields are the POLL's alone (SceneCues' serial tells a new "@" from the last one).</summary>
    private static void AfterLeft()
    {
        int serial = SceneCues.AfterSerial;
        if (serial == 0) return;
        if (serial != _afterSerial) { _afterSerial = serial; _afterWindowSeen = false; }
        if (DialogueReader.DialogueOnScreen) _afterWindowSeen = true;
        else if (_afterWindowSeen && SceneCues.TakeAfter(serial) is { } text) Speech.SayDescriptionAsync(text);
    }

    /// <summary>The script let Joker go: a waiting "@" (said at the latest as its moment ends), then the "end" lines - only while the
    /// moment is still the one running with its own lines in SceneCues (a new moment's line can start it in between: the review).</summary>
    private static void Finish(FieldMomentText.Moment m)
    {
        string? after = null;
        lock (Lock)
        {
            if (!ReferenceEquals(_running, m) || !SceneCues.Running(m.Anchors)) return;
            if (SceneCues.AfterSerial is var serial and not 0) after = SceneCues.TakeAfter(serial);
        }
        if (after != null) Speech.SayDescriptionAsync(after);
        foreach (string end in m.End)
            if (SceneCues.Render(end) is { } said) Speech.SayDescriptionAsync(said);
        Drop(m);
        Log($"[FieldMoment] {_key} {m.Proc}: over (Joker free)");
    }

    private static void Drop(FieldMomentText.Moment m)
    {
        lock (Lock)
        {
            if (!ReferenceEquals(_running, m)) return;
            _running = null;
            if (SceneCues.Running(m.Anchors)) SceneCues.Clear();
        }
    }

    private static void Load(string key)
    {
        var list = new List<FieldMomentText.Moment>();
        foreach (string part in key.Split('+'))
        {
            if (!Files.TryGetValue(part, out var ms))
            {
                ms = new List<FieldMomentText.Moment>();
                try
                {
                    string path = DataPath($"moments_{part}.txt");
                    if (!File.Exists(path)) path = DataPath(part + ".txt", part.StartsWith("B") ? "battle_moments" : "field_moments");   // lang: id
                    if (File.Exists(path)) ms = FieldMomentText.Parse(File.ReadAllText(path));
                    // the cues' message keys (SceneKeys: every language), the occurrences counted over the whole file
                    var seen = new Dictionary<string, int>();
                    ms = ms.Select(m => m with { Anchors = SceneKeys.Attach(part, m.Anchors, SceneKeys.Load(), seen) }).ToList();
                    if (ms.Count > 0) Log($"[FieldMoment] {part}: {ms.Count} moments");
                }
                catch (Exception ex) { LogError($"[FieldMoment] {part}: unreadable ({ex.GetType().Name}: {ex.Message})"); }
                Files[part] = ms;   // read once: a file that fails is not tried again every poll (the review)
            }
            list.AddRange(ms);
        }
        // a NEW FIELD (not a field event starting on the same one, which loads its files too) asks its start rules once
        string field = key.Split('+')[0];
        if (field != _startField) { _startField = field; _loadedAt = Environment.TickCount64; _startDone = false; StartWatch.Reset(); PoseWatch.Reset(); }
        FieldMomentText.Moment? was;
        lock (Lock) { was = _running; _key = key; _moments = list; }
        // a field event starting or ending mid-moment loads the same files again: the moment goes on (the review, 2026-11-28)
        if (was != null && !FieldMomentText.Keeps(list, was)) Drop(was);
    }
}
