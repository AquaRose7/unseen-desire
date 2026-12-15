using p5r.accessibility.Native;

namespace p5r.accessibility.Components;

/// <summary>
/// The LINE-BOUND cutscene descriptions of the scene playing now, shared between <see cref="CutsceneDescriptions"/> (which loads
/// the scene's script and says an "@" once the dialogue window has closed) and <see cref="DialogueReader"/> (which takes them at
/// each game line, so their order against the line is exact — Haru, 2026-10-20: "if a thing happened before or with the dialog
/// make it read then the dialog"). The matching rules: <see cref="SceneScript.OnLine"/>.
/// </summary>
internal static class SceneCues
{
    private static readonly object Lock = new();
    private static List<SceneScript.Anchor>? _anchors;
    private static int _next;
    private static string? _after;     // the last line's "@", not said yet
    private static int _afterSerial;   // bumped each time a new one is kept
    private static bool _paused;       // a movie plays inside the event: its lines are the movie's
    private static string? _day;       // the day's weather / evening (Describe.SceneWeather): follows the scene's first description
    private static bool _holdAfter;    // a field moment's lines: an "@" waits for the window to close
    private static long _afterKeptAt;  // when the waiting "@" was kept (a window opening after it = its window closed)
    private const long ReopenMarginMs = 250;

    /// <param name="holdAfter">A FIELD moment's: an "@" waits for the dialogue window to close, never goes ahead of the next line
    /// (<see cref="SceneScript.OnLineHeld"/>; Describe.FieldMoments says it on the close).</param>
    internal static void Start(List<SceneScript.Anchor>? anchors, string? day = null, bool holdAfter = false)
    {
        lock (Lock) { _anchors = anchors is { Count: > 0 } ? anchors : null; _next = 0; _after = null; _paused = false; _day = day; _holdAfter = holdAfter; }
    }

    /// <summary>The day's line, once: said after the scene's first description (the place first, then its weather).</summary>
    internal static string? TakeDay()
    {
        lock (Lock) { string? d = _day; _day = null; return d; }
    }

    internal static void Clear() => Start(null);

    /// <summary>Whether <paramref name="anchors"/> are the lines playing now: a field moment checks its lines are still its own (an
    /// event's Start replaces them; Describe.FieldMoments).</summary>
    internal static bool Running(List<SceneScript.Anchor> anchors)
    {
        lock (Lock) return _anchors != null && ReferenceEquals(_anchors, anchors);
    }

    internal static void Pause(bool paused) { lock (Lock) _paused = paused; }

    /// <summary>A game line: the descriptions to say ahead of it, in order (empty almost always).</summary>
    /// <param name="key">The line's message name and page (DialogueReader.MessageKey), null when unread: a keyed cue matches it in every
    /// language; English text decides only while the game is in English (all the game's languages, 2026-12-10).</param>
    internal static List<string> OnLine(string line, string? key = null)
    {
        lock (Lock)
        {
            if (_anchors == null || _paused) return new List<string>();
            // a window that OPENED after the held "@" was kept means its own window closed in between: it goes ahead of this line. The
            // margin: a new message's record can be drawn a frame or two after its line is set (the stamp lands just after the keep)
            bool reopened = _after != null && DialogueReader.WindowOpenedAt > _afterKeptAt + ReopenMarginMs;
            bool english = GameLanguage.IsEnglish;
            var (ahead, after, next) = _holdAfter ? SceneScript.OnLineHeld(_anchors, _next, line, key, english, _after, reopened)
                                                  : SceneScript.OnLine(_anchors, _next, line, key, english, _after);
            _next = next;
            if (after != null && after != _after) _afterSerial++;   // a held "@" still waiting keeps its serial (its window is the same)
            if (after != null && _after == null || reopened) _afterKeptAt = Environment.TickCount64;
            _after = after;
            var said = new List<string>(ahead.Count);
            foreach (string a in ahead) if (Render(a) is { } s) said.Add(s);
            if (said.Count > 0 && _day != null) { said[0] += " " + _day; _day = null; }
            return said;
        }
    }

    /// <summary>Which "@" is waiting (0 = none yet): the window must be seen ON after it was kept before a close says it.</summary>
    internal static int AfterSerial { get { lock (Lock) return _after == null ? 0 : _afterSerial; } }

    /// <summary>The waiting "@" — once, and only the one <paramref name="serial"/> names.</summary>
    internal static string? TakeAfter(int serial)
    {
        lock (Lock)
        {
            if (_after == null || serial != _afterSerial) return null;
            string text = _after;
            _after = null;
            return Render(text);
        }
    }

    /// <summary>[named|unnamed], {player} and {kasumi} as the save stands NOW (he signs his name in the middle of the interrogation).
    /// {kasumi} follows the game's own name for her, flag 0x849 (her name tag's: FieldMap, DartsPartners); unread = Kasumi, never
    /// the spoiler. Null when the line's flag conditions do not hold now (SceneScript.Conditioned: "?3839 ...", "!66 ...").</summary>
    internal static string? Render(string text)
    {
        if (SceneScript.Conditioned(text, Flag) is not { } english) return null;
        string rest = Describe.DescWords.Say(english);   // the cue in the game's language (the English when it has none)
        string? given = PlayerName.Given;
        bool sumire = rest.Contains(SceneScript.KasumiToken, StringComparison.Ordinal) && GameFlags.IsSet(0x849) == true;
        return Describe.DescWords.Korean(SceneScript.Render(rest, given is null or "" or "Protagonist" ? null : given, sumire,
                                  ModWords.Get("party.codename.0", "Joker"), ModWords.Get("scene.kasumi", "Kasumi"), ModWords.Get("scene.sumire", "Sumire")),
                                  GameLanguage.Code);   // Korean: the particle after the name the player gave
    }

    /// <summary>A script flag number read from memory (the game's sectioned id, MementosGates.FullId); null when it cannot be read.</summary>
    private static bool? Flag(int script) => Navigation.MementosGates.FullId(script) is var id && id != uint.MaxValue ? GameFlags.IsSet(id) : null;
}
