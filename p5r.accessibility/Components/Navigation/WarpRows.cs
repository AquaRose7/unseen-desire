using System.Globalization;
using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A PALACE's WARPS inside one field (Madarame's paintings and Sayuri warps; RE_FINDINGS §117d; Haru, 2026-11-04: "Painting" / "Warp"):
/// nameless walk-in triggers whose script moves Joker to another place in the same field. One row of navmesh\palace_warps.txt
/// (tools\palace_warps.py, then walktest --door-reach puts its points on the walk map):
/// <c>F153_008 7 Warp -2702.0 1123.0 -2776.0 7091=1 -881.7 1100.0 -269.6 * 1663.2 523.1 -1618.4</c> = field, hit, word, a place to stand
/// in its trigger, then the cases, first match wins: a condition (<c>*</c> = always; <c>7123=1&amp;7124=0</c> = story flags, as its
/// script tests them) and where it lands him. Pure: parsing and choosing the case.
/// A word may carry a second after a bar, its LIT name (<c>Warp|Golden_warp</c>, an underscore for a space): said while the first case's flags
/// hold — a Sayuri warp's gate light turns from blue to gold when its stage's real painting is found (M053_081's animation 1 → 0, set by
/// FINI_153_008 / D02_08_LIGHT_MOVE; Haru, 2026-11-05: "mark them when they change … to golden", the blue ones as before).
/// A condition may name a LIFT (<c>L7</c>: the laid-out model resId 7): the case holds only while that model WAITS at this row's station (within
/// <see cref="LiftNearCm"/> of its stand). Okumura's 156_4 lift rides from the station it waits at; the other station's switch stands behind a
/// barrier its script raises until the lift comes (FINI_156_004 LIFT_SET, the rides' FLD_OBJ_MODEL_COLLIS of 64013 / 64014; a player's log of
/// 2026-11-21: "Lift Switch 2, 73 meters, no walking route").
/// A condition may be the game's on-screen TIMER (<c>T</c>): the case holds only while it is shown and above 0 — the test of Okumura's press
/// crossings (FSCR0156_008_020 - 040, FSCR0156_009_020 / 030: TIMER_GET_VISIBLE() == 1 &amp;&amp; TIMER_GET_TIME() &gt; 0), whose timer a console's
/// shift starts (Break about 5 s, Lunch about 30 s).
/// </summary>
internal static class WarpRows
{
    /// <summary>A lift waits at a station when its model stands this near the row's stand (156_4's stations are 73 m apart; its deck 9.7 m long).</summary>
    internal const float LiftNearCm = 2000f;

    internal sealed record Case((uint Flag, bool On)[] When, Vector3 Land, int Lift = 0, bool Timer = false);
    internal sealed record Row(string Field, int Hit, string Word, Vector3 Stand, Case[] Cases, string? Lit = null);

    /// <summary>One line, or null for a comment or a line that does not read whole.</summary>
    internal static Row? Parse(string line)
    {
        if (line.StartsWith('#')) return null;
        var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 10 || (p.Length - 6) % 4 != 0) return null;
        if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hit) || p[2].Length == 0) return null;
        if (V(p, 3) is not { } stand) return null;
        var cases = new List<Case>();
        for (int i = 6; i + 3 < p.Length; i += 4)
        {
            if (V(p, i + 1) is not { } land) return null;
            if (p[i] == "*") { cases.Add(new(Array.Empty<(uint, bool)>(), land)); continue; }
            var when = new List<(uint, bool)>();
            int lift = 0;
            bool timer = false;
            foreach (var c in p[i].Split('&'))
            {
                if (c == "T")   // lang: id
                {
                    if (timer) return null;
                    timer = true;
                    continue;
                }
                if (c.Length > 1 && c[0] == 'L')
                {
                    if (lift != 0 || !int.TryParse(c.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out lift) || lift <= 0) return null;
                    continue;
                }
                var kv = c.Split('=');
                if (kv.Length != 2 || !uint.TryParse(kv[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint flag) || kv[1] is not ("0" or "1")) return null;
                when.Add((flag, kv[1] == "1"));
            }
            cases.Add(new(when.ToArray(), land, lift, timer));
        }
        var words = p[2].Split('|');
        if (words.Length > 2 || words.Any(w => w.Length == 0)) return null;
        return new Row(p[0], hit, words[0], stand, cases.ToArray(), words.Length == 2 ? words[1].Replace('_', ' ') : null);
    }

    /// <summary>The row's name now: its lit name while its first case's flags all hold (and it has flags), else its word. A flag that cannot be
    /// read keeps the word.</summary>
    internal static string NameNow(Row row, Func<uint, bool?> isSet)
    {
        if (row.Lit is null || row.Cases.Length == 0 || row.Cases[0].When.Length == 0) return row.Word;
        foreach (var (flag, on) in row.Cases[0].When)
            if (isSet(flag) != on) return row.Word;
        return row.Lit;
    }

    /// <summary>Where the warp lands Joker now: the first case whose flags all hold (and whose lift waits at this station: <paramref name="liftAt"/>
    /// = where that laid-out model stands now; and whose timer runs: <paramref name="timerRuns"/>; none given = an offline tool, which takes every
    /// lift as waiting and every timer as running). Null when a flag or a lift cannot be read (silence beats a wrong way) or no case matches.</summary>
    internal static Vector3? Landing(Row row, Func<uint, bool?> isSet, Func<int, Vector3?>? liftAt = null, Func<bool>? timerRuns = null)
    {
        foreach (var c in row.Cases)
        {
            bool all = true;
            foreach (var (flag, on) in c.When)
            {
                if (isSet(flag) is not { } value) return null;
                if (value != on) { all = false; break; }
            }
            if (all && c.Timer && timerRuns != null) all = timerRuns();
            if (all && c.Lift != 0 && liftAt != null)
            {
                if (liftAt(c.Lift) is not { } at) return null;
                float dx = at.X - row.Stand.X, dz = at.Z - row.Stand.Z;
                all = dx * dx + dz * dz <= LiftNearCm * LiftNearCm;
            }
            if (all) return c.Land;
        }
        return null;
    }

    /// <summary>Every flag a row's cases ask.</summary>
    internal static IEnumerable<uint> Flags(Row row) => row.Cases.SelectMany(c => c.When.Select(w => w.Flag)).Distinct();

    private static Vector3? V(string[] p, int i)
        => float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
           && float.TryParse(p[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
           && float.TryParse(p[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z) ? new Vector3(x, y, z) : null;

    /// <summary>A row written back with new points (walktest --door-reach): the stand and each case's landing, one decimal.</summary>
    internal static string Format(Row row)
    {
        static string N(float v) => v.ToString("F1", CultureInfo.InvariantCulture);
        static string P(Vector3 v) => $"{N(v.X)} {N(v.Y)} {N(v.Z)}";
        var cases = row.Cases.Select(c =>
        {
            var parts = new List<string>();
            if (c.Timer) parts.Add("T");
            parts.AddRange(c.When.Select(w => $"{w.Flag}={(w.On ? 1 : 0)}"));
            if (c.Lift != 0) parts.Add($"L{c.Lift}");
            return (parts.Count == 0 ? "*" : string.Join('&', parts)) + " " + P(c.Land);
        });
        string word = row.Lit is null ? row.Word : $"{row.Word}|{row.Lit.Replace(' ', '_')}";
        return $"{row.Field} {row.Hit} {word} {P(row.Stand)} {string.Join(' ', cases)}";
    }
}
