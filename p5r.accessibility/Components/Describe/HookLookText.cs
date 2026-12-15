using System.Globalization;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// database\gamedata\hook_looks.txt, PURE (the tests compile it): the SPECIAL grappling hooks - those the game plays its own cinematic for
/// (FIELD\FTD\FLDWIREANIMDATA.FTD; an anchor's FBN row carries the hook's id at + 0x06) - each described from the game's own shots, captured
/// live (database\tools\field_moments\hook_live.py; Haru, 2026-11-28: "the grappling hook descriptions don't sound as a description at all").
/// A row is keyed on the field and the ANCHOR's id (FBN block 25 + 0x28, 0xFAnn): two hooks can share one anchor spot (Madarame's treasure
/// hall, 202 there and 203 back) and only the zone Joker stands in names which (block 26 + 0x08, live: <see cref="Native.HookZones"/>).
///   id &lt;TAB&gt; Fmmm_nnn &lt;TAB&gt; anchor id (hex) &lt;TAB&gt; text      ('#' starts a comment)
/// </summary>
internal static class HookLookText
{
    internal sealed record Row(int Id, string Field, ushort Anchor, string Text);

    internal static List<Row> Parse(string text)
    {
        var rows = new List<Row>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split('\t');
            if (p.Length < 4 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                || !ushort.TryParse(p[2].Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort anchor)) continue;
            string say = p[3].Trim();
            if (say.Length > 0) rows.Add(new Row(id, p[1].Trim(), anchor, say));
        }
        return rows;
    }

    /// <summary>The special hook of the zone Joker stands in (its field, its anchor's id), or null: a normal hook has no row.</summary>
    internal static Row? Find(List<Row> rows, string field, ushort anchor)
    {
        foreach (var r in rows)
            if (r.Anchor == anchor && r.Field == field) return r;
        return null;
    }
}
