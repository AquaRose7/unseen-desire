namespace p5r.accessibility.Components.Describe;

/// <summary>
/// database\field_moments\Fmmm_nnn.txt, PURE (the tests compile it): the descriptions of a field's MOMENTS - what a field script shows
/// when it takes the camera and moves someone (Joker lies down on the Velvet Room's bunk), written from the moment's drawings
/// (database\tools\field_moments; plan database\plans\2026-11-28-field-moments.md).
///   == MAIN_02_BET
///   ^fragment of a game line => said before that line
///   @fragment of a game line => said after it
///   end => said as the moment lets Joker go (what plays after its last line: he gets up)
///   start count 16 -> 104102 => said when the flowscript's COUNT[16] CHANGES to that value after the field loaded - what the
///   start flag 111 -> 1 if count 16 = 650101 =>   script sets as its scene begins (a script flag the same way, "if" a guard that
///     must hold then): a moment whose picture comes BEFORE any line - Yongen-Jaya's first walk, Kichijoji's first sweep (Haru,
///     2026-12-14: said "as the field loads" it came during the loading screen, ~5 s before the walk)
///   pose 1662 -> 1 if pose 1611 = 0 => said EACH time the live animation of the field's part 1662 (its res id, as MovingCollision
///     reads it) turns to 1, part 1611's being 0 then: a thing the game ANIMATES on the player's doing - the prison's Pull Jaw and its
///     drawbridge (Haru, 2026-12-15). No window, no once: every pull.
/// A "== PROC" line starts a moment (the script procedure that plays it); its lines are SceneScript's anchored lines (?n / !n,
/// [named|unnamed], {player}, {kasumi}). '#' starts a comment; anything before the first "==" belongs to no moment. A moment
/// starts on ANY of its anchors' lines (a reload or a skipped line can join it late); database\tools\field_moments\check.py keeps
/// every anchor unique in its field.
/// </summary>
internal static class FieldMomentText
{
    internal sealed record Moment(string Proc, List<SceneScript.Anchor> Anchors, List<string> End, StartRule? Start = null, List<PoseRule>? Poses = null);

    /// <summary>What a start rule watches: a script FLAG (its script number: 1 = set, 0 = clear) or the flowscript's COUNT[n].</summary>
    internal sealed record Source(bool Flag, int Number);

    /// <summary>What must hold as well when the rule's source changes (the scene's own test: its count).</summary>
    internal sealed record Guard(Source Source, int Value);

    /// <summary>A moment said when <paramref name="Watch"/> CHANGES to <paramref name="Value"/> after its field loaded, <paramref name="If"/> holding.</summary>
    internal sealed record StartRule(Source Watch, int Value, Guard? If, string Say);

    /// <summary>A line said EACH time part <paramref name="Res"/>'s live animation turns to <paramref name="Value"/>, part <paramref name="IfRes"/>'s
    /// being <paramref name="IfValue"/> then (none: no guard).</summary>
    internal sealed record PoseRule(int Res, int Value, int? IfRes, int IfValue, string Say);

    private static readonly System.Text.RegularExpressions.Regex PoseLine = new(
        @"^pose\s+(\d+)\s*->\s*(-?\d+)(?:\s+if\s+pose\s+(\d+)\s*=\s*(-?\d+))?\s*=>\s*(\S.*)$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static PoseRule? ReadPose(string line)
    {
        if (PoseLine.Match(line) is not { Success: true } m) return null;
        if (!int.TryParse(m.Groups[1].Value, out int res) || !int.TryParse(m.Groups[2].Value, out int value)) return null;
        int? ifRes = null;
        int ifValue = 0;
        if (m.Groups[3].Success)
        {
            if (!int.TryParse(m.Groups[3].Value, out int r) || !int.TryParse(m.Groups[4].Value, out ifValue)) return null;
            ifRes = r;
        }
        return new PoseRule(res, value, ifRes, ifValue, m.Groups[5].Value.Trim());
    }

    private static readonly System.Text.RegularExpressions.Regex StartLine = new(
        @"^start\s+(count|flag)\s+(\d+)\s*->\s*(-?\d+)(?:\s+if\s+(count|flag)\s+(\d+)\s*=\s*(-?\d+))?\s*=>\s*(\S.*)$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static StartRule? ReadStart(string line)
    {
        if (StartLine.Match(line) is not { Success: true } m) return null;
        if (!int.TryParse(m.Groups[2].Value, out int number) || !int.TryParse(m.Groups[3].Value, out int value)) return null;
        Guard? guard = null;
        if (m.Groups[4].Success)
        {
            if (!int.TryParse(m.Groups[5].Value, out int gNumber) || !int.TryParse(m.Groups[6].Value, out int gValue)) return null;
            guard = new Guard(new Source(m.Groups[4].Value == "flag", gNumber), gValue);   // lang: id
        }
        return new StartRule(new Source(m.Groups[1].Value == "flag", number), value, guard, m.Groups[7].Value.Trim());   // lang: id
    }

    internal static List<Moment> Parse(string text)
    {
        var moments = new List<Moment>();
        string? proc = null;
        var body = new System.Text.StringBuilder();
        var end = new List<string>();
        StartRule? start = null;
        var poses = new List<PoseRule>();
        void Flush()
        {
            if (proc == null) return;
            var anchors = SceneScript.Parse(body.ToString()).Anchored;
            if (anchors.Count > 0 || end.Count > 0 || start != null || poses.Count > 0)
                moments.Add(new Moment(proc, anchors, new List<string>(end), start, poses.Count > 0 ? new List<PoseRule>(poses) : null));
        }
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("==", StringComparison.Ordinal))
            {
                Flush();
                proc = line[2..].Trim();
                body.Clear();
                end.Clear();
                start = null;
                poses.Clear();
                continue;
            }
            if (proc != null && line.StartsWith("pose ", StringComparison.Ordinal))   // lang: id
            {
                if (ReadPose(line) is { } pose) poses.Add(pose);   // a broken rule is dropped, never read as a scene line
                continue;
            }
            if (proc != null && line.StartsWith("start ", StringComparison.Ordinal))   // lang: id ("startled ..." is no rule)
            {
                start = ReadStart(line) ?? start;   // a broken rule is dropped, never read as a scene line
                continue;
            }
            if (proc != null && line.StartsWith("end", StringComparison.Ordinal) && line[3..].TrimStart().StartsWith("=>", StringComparison.Ordinal))   // lang: id
            {
                string say = line[(line.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim();
                if (say.Length > 0) end.Add(say);
                continue;
            }
            if (proc != null) body.Append(line).Append('\n');
        }
        Flush();
        return moments;
    }

    /// <summary>The moment whose START RULE fires now: its source read <paramref name="atLoad"/> as something else (read, not null) and
    /// <paramref name="now"/> as its value, its guard holding now. Null = none.</summary>
    internal static Moment? Started(IEnumerable<Moment> moments, Func<Source, int?> atLoad, Func<Source, int?> now)
    {
        foreach (var m in moments)
            if (m.Start is { } s && now(s.Watch) == s.Value && atLoad(s.Watch) is int was && was != s.Value
                && (s.If is not { } g || now(g.Source) == g.Value))
                return m;
        return null;
    }

    /// <summary>
    /// THE POLL'S WATCH over the start rules (review, 2026-12-14): the change is told from ONE poll's reading to the next, not from the
    /// field's load - a value left over from the field before (Kichijoji's flag 111 still on as it loads, cleared, then set by the sweep)
    /// still fires, and a change while <c>hold</c> (an event playing) is used up, never said late. An unreadable source keeps its last reading.
    /// </summary>
    internal sealed class StartWatch
    {
        private readonly Dictionary<Source, int> _last = new();

        internal void Reset() => _last.Clear();

        internal Moment? Step(List<Moment> moments, Func<Source, int?> read, bool hold)
        {
            var now = new Dictionary<Source, int?>();
            foreach (var s in StartSources(moments)) now[s] = read(s);
            var fired = hold ? null : Started(moments, s => _last.TryGetValue(s, out int v) ? v : null, s => now.TryGetValue(s, out var v) ? v : null);
            foreach (var (s, v) in now) if (v is int value) _last[s] = value;
            return fired;
        }
    }

    /// <summary>
    /// THE POLL'S WATCH over the pose rules: a part's live animation told from ONE poll's reading to the next - its first reading is no
    /// change, a change while <c>hold</c> (an event playing) is used up, never said late, and an unreadable part keeps its last reading.
    /// Every rule whose part turned to its value, its guard part at its value in the same reading.
    /// </summary>
    internal sealed class PoseWatch
    {
        private readonly Dictionary<int, int> _last = new();

        internal void Reset() => _last.Clear();

        internal List<PoseRule> Step(List<Moment> moments, Func<int, int?> read, bool hold)
        {
            var now = new Dictionary<int, int?>();
            foreach (var m in moments)
                if (m.Poses != null)
                    foreach (var r in m.Poses)
                    {
                        if (!now.ContainsKey(r.Res)) now[r.Res] = read(r.Res);
                        if (r.IfRes is int g && !now.ContainsKey(g)) now[g] = read(g);
                    }
            var fired = new List<PoseRule>();
            if (!hold)
                foreach (var m in moments)
                    if (m.Poses != null)
                        foreach (var r in m.Poses)
                            if (now[r.Res] == r.Value && _last.TryGetValue(r.Res, out int was) && was != r.Value
                                && (r.IfRes is not int g || now[g] == r.IfValue))
                                fired.Add(r);
            foreach (var (res, v) in now) if (v is int value) _last[res] = value;
            return fired;
        }
    }

    /// <summary>Every source the moments' start rules read (their watched values and guards), each once.</summary>
    internal static List<Source> StartSources(IEnumerable<Moment> moments)
    {
        var list = new List<Source>();
        foreach (var m in moments)
            if (m.Start is { } s)
            {
                if (!list.Contains(s.Watch)) list.Add(s.Watch);
                if (s.If is { } g && !list.Contains(g.Source)) list.Add(g.Source);
            }
        return list;
    }

    /// <summary>Whether a running moment goes on with a newly loaded list: a field event starting or ending loads the same cached
    /// files again (the same Moment objects); another field's list does not hold it (the review, 2026-11-28).</summary>
    internal static bool Keeps(List<Moment> moments, Moment running)
    {
        foreach (var m in moments) if (ReferenceEquals(m, running)) return true;
        return false;
    }

    internal enum Verdict { Wait, Finish, Drop }

    /// <summary>When a running moment ENDS (the review, 2026-11-28): once the script has HELD Joker and then let him walk for
    /// <see cref="FreeEndsMs"/> = Finish (its "end" lines are said); free that long without ever being held = Drop, silently - a reload
    /// mid-moment or a line shown while he walks has no "end" to say.</summary>
    internal sealed class Watch
    {
        internal const long FreeEndsMs = 400;
        private bool _held;
        private long _freeSince = -1;

        internal void Start() { _held = false; _freeSince = -1; }

        internal Verdict Step(bool free, long nowMs)
        {
            if (!free) { _held = true; _freeSince = -1; return Verdict.Wait; }
            if (_freeSince < 0) { _freeSince = nowMs; return Verdict.Wait; }
            if (nowMs - _freeSince < FreeEndsMs) return Verdict.Wait;
            return _held ? Verdict.Finish : Verdict.Drop;
        }
    }

    /// <summary>The moment one of whose anchors the game line contains (case ignored), or null.</summary>
    internal static Moment? Find(List<Moment> moments, string line) => Find(moments, line, null, true);

    /// <summary>The moment one of whose anchors is this line: by the line's message key in any language, by English text where it may
    /// decide (SceneScript.Matches; all the game's languages, 2026-12-10).</summary>
    internal static Moment? Find(List<Moment> moments, string line, string? key, bool textFallback)
    {
        foreach (var m in moments)
            foreach (var a in m.Anchors)
                if (SceneScript.Matches(a, line, key, textFallback)) return m;
        return null;
    }
}
