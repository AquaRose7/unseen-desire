using System.Globalization;
using System.Text.RegularExpressions;

namespace p5r.accessibility.Components;

/// <summary>
/// A CUTSCENE DESCRIPTION script (pure; <see cref="CutsceneDescriptions"/> plays it). The P4G Access / FE3H Access format
/// (their SCENE_DESCRIPTIONS.md recipe):
///   # a comment
///   1:02.5 text           a cue at that time — the movie's own clock, or the in-engine scene's own clock
///   @fragment => text     what happens AFTER the game's line containing the fragment: said when the player moves on —
///                         before the next line, or once the dialogue window closes (an event that waits for input)
///   ^fragment => text     what is shown BEFORE or WITH that line: said first, then the line
/// (Haru, 2026-10-20: "if a thing happened before or with the dialog make it read then the dialog" — an "@" said as its line
/// appeared came before the thing itself in voice mode.)
/// In the text, [named|unnamed] picks by whether the player has named the protagonist (Haru: "one with not the player name and
/// one with"), and {player} is his given name. {kasumi} is her name as the game shows it now — Kasumi until the reveal, Sumire
/// after — for a scene the game plays on both sides of it (E840_221; Haru, 2026-11-12: "Sumire" in a June hangout).
/// </summary>
internal static class SceneScript
{
    internal readonly record struct Cue(double Seconds, string Text);
    /// <summary>A line-bound cue: <paramref name="Line"/> = the English piece of the line it waits for, <paramref name="Keys"/> = the game's
    /// message name and page of that line ("MSG_001_0_0#0"; Components\SceneKeys, database\gamedata\scene_keys.txt), the same in every
    /// language - null when none was found (English text only).</summary>
    internal readonly record struct Anchor(string Line, string Text, bool Before, string[]? Keys = null);

    /// <summary>A line is the anchor's: in English (<paramref name="textFallback"/>) it holds the anchor's piece of text, as it always did;
    /// in another language its message key is one of the anchor's. Never both: a key names a line only inside its own event's file
    /// ("MSG_000_0_0#0" is 786 anchors' key), so in English the next event's first lines matched an anchor of the scene before and an
    /// old cue came early (review, 2026-12-11).</summary>
    internal static bool Matches(Anchor anchor, string line, string? key, bool textFallback)
        => textFallback ? line.Contains(anchor.Line, StringComparison.OrdinalIgnoreCase)
                        : key != null && anchor.Keys != null && Array.IndexOf(anchor.Keys, key) >= 0;
    internal sealed record Script(List<Cue> Timed, List<Anchor> Anchored);

    private static readonly Regex TimeLine = new(@"^(\d+):(\d{1,2}(?:\.\d+)?)\s+(\S.*)$", RegexOptions.Compiled);
    private static readonly Regex Variant = new(@"\[([^\[\]|]*)\|([^\[\]|]*)\]", RegexOptions.Compiled);

    internal static Script Parse(string text)
    {
        var timed = new List<Cue>();
        var anchored = new List<Anchor>();
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] is '@' or '^')
            {
                int arrow = line.IndexOf("=>", StringComparison.Ordinal);
                if (arrow < 0) continue;
                string at = line[1..arrow].Trim(), say = line[(arrow + 2)..].Trim();
                if (at.Length > 0 && say.Length > 0) anchored.Add(new Anchor(at, say, Before: line[0] == '^'));
                continue;
            }
            var m = TimeLine.Match(line);
            if (!m.Success) continue;
            double secs = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60
                        + double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            timed.Add(new Cue(secs, m.Groups[3].Value.Trim()));
        }
        timed.Sort((a, b) => a.Seconds.CompareTo(b.Seconds));
        return new Script(timed, anchored);
    }

    /// <summary>A line's CONDITIONS on the game's flags, written first in its text: "?n" = only while flag n is on, "!n" = only while it is
    /// off (n = the script's flag number, BIT_CHK's). A scene that plays different pictures by its flags (E760_401, the attic workout:
    /// pull-ups, then with Morgana hanging on, then upside-down sit-ups as the workouts add up - Haru, 2026-11-15: "the mod describes the
    /// scene with the old one") gives each picture its own line. The text without them, or null when one fails or cannot be read (silence
    /// beats a wrong picture).</summary>
    internal static string? Conditioned(string text, Func<int, bool?> isSet)
    {
        string rest = text;
        while (rest.Length > 1 && rest[0] is '?' or '!' && char.IsDigit(rest[1]))
        {
            int end = 1;
            while (end < rest.Length && char.IsDigit(rest[end])) end++;
            if (!int.TryParse(rest[1..end], NumberStyles.None, CultureInfo.InvariantCulture, out int flag)) return null;
            if (isSet(flag) is not bool set || set != (rest[0] == '?')) return null;
            rest = rest[end..].TrimStart();
        }
        return rest;
    }

    internal const string KasumiToken = "{kasumi}";

    /// <summary>The line as spoken: [named|unnamed] by whether <paramref name="player"/> is known, then {player}, then {kasumi}
    /// (<paramref name="sumire"/> = past her reveal).</summary>
    internal static string Render(string text, string? player, bool sumire = false)
        => Render(text, player, sumire, "Joker", "Kasumi", "Sumire");   // lang: mod text (the English names)

    /// <summary>The same with the names in the game's language (SceneCues: the codename and her two names as that game writes them).</summary>
    internal static string Render(string text, string? player, bool sumire, string playerFallback, string kasumi, string sumireName)
    {
        string s = Variant.Replace(text, m => player != null ? m.Groups[1].Value : m.Groups[2].Value);
        return s.Replace("{player}", player ?? playerFallback).Replace(KasumiToken, sumire ? sumireName : kasumi);   // lang: id (the tokens)
    }

    /// <summary>
    /// A new game LINE against the line-bound descriptions: <c>Ahead</c> = what is said now, before the line — the previous line's
    /// "@" (<paramref name="pendingAfter"/>, it was not said yet), then this line's "^"; <c>After</c> = this line's "@", kept until
    /// the player moves on. The first pending anchor the line contains is taken, and the one right after it if it holds the same
    /// line (a "^" and an "@" on one line); an anchor skipped over — a branch not taken — stays unsaid.
    /// </summary>
    internal static (List<string> Ahead, string? After, int Next) OnLine(List<Anchor> anchors, int next, string line, string? pendingAfter)
        => OnLine(anchors, next, line, null, true, pendingAfter);

    /// <summary><see cref="OnLine(List{Anchor}, int, string, string?)"/> with the line's message <paramref name="key"/> (null: unknown) and
    /// whether its English text may decide (<see cref="Matches"/>).</summary>
    internal static (List<string> Ahead, string? After, int Next) OnLine(List<Anchor> anchors, int next, string line, string? key, bool textFallback,
                                                                        string? pendingAfter)
    {
        var ahead = new List<string>();
        if (pendingAfter != null) ahead.Add(pendingAfter);
        string? after = null;
        int i = next;
        while (i < anchors.Count && !Matches(anchors[i], line, key, textFallback)) i++;
        if (i == anchors.Count) return (ahead, null, next);
        if (anchors[i].Before)
        {
            ahead.Add(anchors[i].Text);
            i++;
            if (i < anchors.Count && !anchors[i].Before && Matches(anchors[i], line, key, textFallback))
                after = anchors[i++].Text;
        }
        else after = anchors[i++].Text;
        return (ahead, after, i);
    }

    /// <summary>
    /// <see cref="OnLine"/> for a FIELD moment: a waiting "@" is NOT said ahead of the next line - it waits for the dialogue window to
    /// close (the field script plays its action after MSG_WND_CLS), so another page or line in the same window cannot pull it early
    /// (Haru, 2026-11-28: Caroline's second page "Hurry back to your prison!" came before the Velvet door's animation and the
    /// description with it). A second "@" in the same window joins the first. The "^" lines go ahead as usual.
    /// <paramref name="windowReopened"/> = a window OPENED since the "@" was kept: its window closed in between (the bed: the
    /// screen goes dark and the voice's window opens in under half a second), so it goes ahead of this line as <see cref="OnLine"/> does.
    /// </summary>
    internal static (List<string> Ahead, string? After, int Next) OnLineHeld(List<Anchor> anchors, int next, string line, string? pendingAfter,
                                                                            bool windowReopened)
        => OnLineHeld(anchors, next, line, null, true, pendingAfter, windowReopened);

    internal static (List<string> Ahead, string? After, int Next) OnLineHeld(List<Anchor> anchors, int next, string line, string? key, bool textFallback,
                                                                            string? pendingAfter, bool windowReopened)
    {
        if (windowReopened) return OnLine(anchors, next, line, key, textFallback, pendingAfter);
        var (ahead, after, n) = OnLine(anchors, next, line, key, textFallback, null);
        if (pendingAfter != null) after = after == null ? pendingAfter : pendingAfter + " " + after;
        return (ahead, after, n);
    }

    /// <summary>The cues due at <paramref name="now"/> from index <paramref name="next"/> on, and the new index. On the first look
    /// at a scene (joined late, or a reload) cues more than 1 s late are passed by unspoken — FE3H Access's rule.</summary>
    internal static (List<Cue> Due, int Next) Due(List<Cue> cues, int next, double now, bool firstLook)
    {
        var due = new List<Cue>();
        while (next < cues.Count && cues[next].Seconds <= now)
        {
            if (!(firstLook && now - cues[next].Seconds > 1.0)) due.Add(cues[next]);
            next++;
        }
        return (due, next);
    }

    private static readonly Regex EventFile = new(@"(?:^|/)e(\d{3})_(\d{3})\.evt$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The scene code of an event FILE, "event/e000/e090/e090_001.EVT" → "E090_001", else null. The Velvet Room's
    /// executions run as events with no id, only their file (RE_FINDINGS §80, 2026-10-24).</summary>
    internal static string? CodeFromEventPath(string path)
    {
        var m = EventFile.Match(path);
        return m.Success ? $"E{m.Groups[1].Value}_{m.Groups[2].Value}" : null;
    }
}

/// <summary>
/// When a dialogue window OPENED, from DialogueReader's draw hook - called every game frame, the window drawn or not. An opening = a draw
/// after the window was gone for at least <see cref="GoneFrames"/> frames AND <see cref="GoneMs"/>: on time alone a stutter of the game
/// between two pages of ONE window (a voice load, a pause while unfocused: no frames at all) looked like a new window and released a
/// held field-moment "@" early (the end review, 2026-11-29). PURE (the tests compile it); one writer, the game's thread.
/// </summary>
internal struct WindowWatch
{
    internal const int GoneFrames = 3;
    internal const long GoneMs = 120;

    private int _goneFrames;
    private long _lastDrawn;
    private bool _seen;

    /// <summary>A frame with the window drawn; true when this draw is a window OPENING.</summary>
    internal bool Drawn(long tick)
    {
        bool opened = !_seen || _goneFrames >= GoneFrames && tick - _lastDrawn > GoneMs;
        (_seen, _goneFrames, _lastDrawn) = (true, 0, tick);
        return opened;
    }

    /// <summary>A frame with no window.</summary>
    internal void NotDrawn()
    {
        if (_goneFrames < int.MaxValue) _goneFrames++;
    }
}
