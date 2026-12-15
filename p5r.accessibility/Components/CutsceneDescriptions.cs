using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// CUTSCENE DESCRIPTIONS (overnight list 2026-10-18: "descriptions like Persona 4 Golden's new descriptions"; RE_FINDINGS §73g).
/// The P4G Access / FE3H Access player: one script per scene (<see cref="SceneScript"/>), its lines QUEUED behind whatever is
/// being said (never interrupting — slow NVDA speeds read everything), the game's own voices and subtitles untouched.
///   ANIME MOVIES — the movie playing and its clock: <see cref="Movie.Now"/> (task <c>scrMoviePlayProc</c>, the boot opening on
///     MOVIE_DRAW). Script: database\scenes\MOV040.txt, timed from the movie's own frames.
///   IN-ENGINE EVENTS — SequenceTracker.LastEvent (the game's own event id: 480_40 = Kasumi's rescue, 101_1 the interrogation);
///     timed lines run on the scene's own clock (else focused time since its start); the line-bound "^" / "@" lines go through
///     SceneCues: the dialogue reader says them ahead of a line, this player says a waiting "@" once the dialogue window has
///     closed (the action after the line plays). Script: database\scenes\E480_040.txt.
/// [named|unnamed] variants: named once the protagonist has a name in the save (the prologue's placeholder is "Protagonist").
/// Mod menu: "Cutscene descriptions".
/// </summary>
internal sealed class CutsceneDescriptions
{
    internal const string EnabledKey = "cutscene_descriptions";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.CutsceneDescriptions);

    private readonly Dictionary<string, SceneScript.Script?> _scripts = new();
    private string _scene = "";
    private SceneScript.Script? _script;
    private int _next;
    private bool _firstLook;
    private int _afterSerial;              // the "@" waiting in SceneCues, and whether its line's window was seen up since
    private bool _afterWindowSeen;
    private bool _clockMoving;             // the scene's clock moved this tick: it plays (not waiting on a line or a menu)
    private double _eventClock;            // the event's own frame / 30 (EventSeconds), else seconds of focused time since it began
    private (int Major, int Minor) _event;
    private bool _ownClockSeen;            // this scene's own task was seen running
    private long _ownClockLostAt;          // when it went missing (0 = running)
    private const long OwnClockGoneEndsMs = 1000;
    private const double SkipJumpSeconds = 2.0;   // the clock moving this far in one 100 ms tick = a skip
    private const string EventTask = "event_proc";
    private const double EventFps = 30;   // every scene file's rate byte (EVT + 0x20)
    private long _lastTick;
    private int _eventSeen;
    private bool _quietSeen;               // a scene with no id (the Velvet Room's executions) was running at the last tick
    private long _freeSince;               // when Joker last became free to walk during an event (0 = held)
    private (string Scene, SceneScript.Script Script, int Next)? _beforeMovie;   // an event waiting for its movie
    private const long FreeEndsEventMs = 1500;

    internal CutsceneDescriptions()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.Cutscenes" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(100);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Cutscene] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private unsafe void Tick()
    {
        long now = Environment.TickCount64;
        long step = _lastTick == 0 ? 0 : now - _lastTick;
        _lastTick = now;
        if (!Enabled) { _scene = ""; _script = null; _beforeMovie = null; SceneCues.Clear(); return; }

        // A movie wins: it plays inside events too. The event's script WAITS for it — its place kept, its clock paused — and
        // goes on when the movie ends (the session review, 2026-10-18: a movie inside an event ended the event's script).
        if (Movie.Now() is { } movie)
        {
            if (movie.Code != _scene)
            {
                if (_script != null && _scene.StartsWith("E", StringComparison.Ordinal))   // lang: id
                {
                    _beforeMovie = (_scene, _script, _next);
                    SceneCues.Pause(true);   // the lines during the movie are the movie's
                }
                else if (_beforeMovie == null) SceneCues.Clear();
                Begin(movie.Code);
            }
            Play(movie.Seconds);
            return;
        }
        if (_scene.StartsWith("MOV", StringComparison.Ordinal) || _scene == "OPENING")   // a movie ended (the opening plays again); lang: id
        {
            _scene = ""; _script = null;
            if (_beforeMovie is { } b)
            {
                (_scene, _script, _next) = b;
                SceneCues.Pause(false);
                _freeSince = 0;
                Log($"[Cutscene] {_scene}: on after the movie, at {_eventClock:F1} s");
            }
            _beforeMovie = null;
        }

        var ev = SequenceTracker.LastEvent;
        if (ev.Serial != _eventSeen)
        {
            _eventSeen = ev.Serial;
            _beforeMovie = null;
            Begin($"E{ev.Major:000}_{ev.Minor:000}");
            _eventClock = 0;
            _event = (ev.Major, ev.Minor);
        }
        // A scene the game plays WITHOUT announcing it: the Velvet Room's executions (the guillotine of every fusion) run in
        // event_proc with no id, only their file - begun once per run, by the file's name (a live fusion, 2026-10-24).
        string? quiet = QuietEventNow();
        if (quiet != null && !_quietSeen)
        {
            _beforeMovie = null;
            Begin(quiet);
            _eventClock = 0;
            _event = (-1, -1);
        }
        _quietSeen = quiet != null;
        if (_script == null || !_scene.StartsWith("E", StringComparison.Ordinal)) return;   // lang: id
        // The event is OVER once Joker has been free to walk for a moment: its clock would run on and speak the cues left over
        // the field the player walks in (the session review, 2026-10-18: a skipped or short event).
        if (Field.JokerCanMove())
        {
            if (_freeSince == 0) _freeSince = now;
            else if (now - _freeSince >= FreeEndsEventMs)
            {
                End("Joker free");
                _freeSince = 0;
                return;
            }
        }
        else _freeSince = 0;
        // the scene's OWN clock when its task runs (it stops while a line waits: a cue never drifts), else focused time
        if (EventSeconds(_event.Major, _event.Minor, _scene) is { } own)
        {
            // a jump forward is the player's SKIP: the cues jumped over pass unsaid, as on a first look
            if (own - _eventClock > SkipJumpSeconds) _firstLook = true;
            _clockMoving = own > _eventClock;
            _eventClock = own;
            _ownClockSeen = true;
            _ownClockLostAt = 0;
        }
        else if (_ownClockSeen)
        {
            // the scene's task is GONE: it ended or was skipped (Haru, 2026-10-19: the masked girl's scene skipped into a
            // battle went on describing through the fight — Joker never walked free)
            if (_ownClockLostAt == 0) _ownClockLostAt = now;
            else if (now - _ownClockLostAt >= OwnClockGoneEndsMs)
            {
                End("its scene ended");
                _ownClockSeen = false;
                return;
            }
        }
        else if (GameHasFocus()) { _eventClock += step / 1000.0; _clockMoving = true; }
        Play(_eventClock);
        AfterLeft();
    }

    private void Begin(string code)
    {
        _scene = code;
        _next = 0;
        _freeSince = 0;
        _firstLook = true;
        _ownClockSeen = false;
        _ownClockLostAt = 0;
        if (!_scripts.TryGetValue(code, out _script))
        {
            string path = DataPath(code + ".txt", "scenes");
            _script = File.Exists(path) ? SceneScript.Parse(File.ReadAllText(path)) : null;
            // the cues' message keys (SceneKeys): they match in every language, not only on English text
            if (_script != null) _script = _script with { Anchored = SceneKeys.Attach(code, _script.Anchored, SceneKeys.Load()) };
            _scripts[code] = _script;
        }
        if (code.StartsWith("E", StringComparison.Ordinal)) SceneCues.Start(_script?.Anchored, Describe.SceneWeather.For(code));   // lang: id
        _afterSerial = 0;
        int before = _script?.Anchored.Count(a => a.Before) ?? 0;
        Log($"[Cutscene] {code}: {(_script == null ? "no description" : $"{_script.Timed.Count} timed, {before} before-line, {_script.Anchored.Count - before} after-line")}");
    }

    private void End(string why)
    {
        string left = SceneCues.AfterSerial != 0 ? ", an after-line description left unsaid" : "";
        Log($"[Cutscene] {_scene}: over ({why}), {_script!.Timed.Count - _next} timed lines left unsaid{left}");
        // only the scene's OWN lines: a field moment can start in the second its end takes (Describe.FieldMoments; the review, 2026-11-28)
        bool own = SceneCues.Running(_script.Anchored);
        _script = null; _scene = "";
        if (own) SceneCues.Clear();
    }

    private void Play(double seconds)
    {
        if (_script == null) return;
        var (due, next) = SceneScript.Due(_script.Timed, _next, seconds, _firstLook);
        _firstLook = false;
        _next = next;
        foreach (var cue in due) Say(cue.Text);
    }

    /// <summary>"@fragment => text" = what happens after that line: the next line takes it ahead of itself (SceneCues); when the
    /// dialogue window closes first and the scene's clock MOVES — the player moved on and the action plays — it is said here.
    /// Only after that line's window was seen up (the line can reach SceneCues a frame before its window is drawn), and never
    /// while the clock stands still: a menu the scene opens after a line (the difficulty, the name) would hear it otherwise.</summary>
    private void AfterLeft()
    {
        int serial = SceneCues.AfterSerial;
        if (serial == 0) return;
        if (serial != _afterSerial) { _afterSerial = serial; _afterWindowSeen = false; }
        if (DialogueReader.DialogueOnScreen) _afterWindowSeen = true;
        else if (_afterWindowSeen && _clockMoving && SceneCues.TakeAfter(serial) is { } text) Speech.SayDescriptionAsync(text);
    }

    private static void Say(string text)
    {
        if (SceneCues.Render(text) is not { } said) return;
        if (SceneCues.TakeDay() is { } day) said += " " + day;   // an outdoor any-day scene: today's rain, snow or evening
        Speech.SayDescriptionAsync(said);
    }

    /// <summary>The in-engine scene's OWN time (RE_FINDINGS §80): task <c>event_proc</c>, work + 4 / + 8 the scene's major /
    /// minor, + 0x428 its frame — 30 a second while it plays, standing still while a line waits for the player (E104_001 ran to
    /// frame 803 of the 808 its file declares). Null when that scene's task is not running. A scene with no id (-1) is known by
    /// its file instead.</summary>
    private static unsafe double? EventSeconds(int major, int minor, string scene)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(EventTask));
        if (work == 0) return null;
        long id = 0;
        int frame = 0;
        if (!TryReadRaw(work + 4, &id, 8) || (int)id != major || (int)(id >> 32) != minor
            || (major < 0 && FileCode(work) != scene)
            || !TryReadRaw(work + 0x428, &frame, 4) || frame < 0) return null;
        return frame / EventFps;
    }

    /// <summary>The scene the game plays WITHOUT an id (the Velvet Room's executions): event_proc's id is -1 / -1 and its file, at
    /// work + 0x0C, names it ("event/e000/e090/e090_001.EVT" → "E090_001"). Null otherwise.</summary>
    private static unsafe string? QuietEventNow()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(EventTask));
        long id = 0;
        if (work == 0 || !TryReadRaw(work + 4, &id, 8) || id != -1L) return null;
        return FileCode(work);
    }

    /// <summary>The scene code of the file event_proc plays (work + 0x0C), or null.</summary>
    private static unsafe string? FileCode(nint work)
    {
        byte* name = stackalloc byte[0x40];
        if (!TryReadRaw(work + 0x0C, name, 0x40)) return null;
        int len = 0;
        while (len < 0x40 && name[len] != 0) len++;
        return SceneScript.CodeFromEventPath(System.Text.Encoding.ASCII.GetString(name, len));
    }

    /// <summary>The in-engine scene playing now (task <c>event_proc</c>, work + 4 / + 8), or null — for voice mode's check of
    /// the scenes whose voice bank lacks a line's cue (DialogueReader, MessageVoice).</summary>
    internal static unsafe (int Major, int Minor)? EventNow()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(EventTask));
        long id = 0;
        if (work == 0 || !TryReadRaw(work + 4, &id, 8)) return null;
        return ((int)id, (int)(id >> 32));
    }
}
