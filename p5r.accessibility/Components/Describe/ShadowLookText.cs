namespace p5r.accessibility.Components.Describe;

/// <summary>
/// shadow_looks.txt, PURE (the tests compile it): what each patrolling Shadow is called and what it looks like, by the guard MODEL the
/// game draws it as (its symbol record + 0x0A, `SYM&lt;n&gt;.GMD`; plan database\plans\2026-11-27-shadow-looks.md).
///   SYM510&lt;TAB&gt;knight Shadow&lt;TAB&gt;A knight in battered black armor, …
/// The name is said whole ("Reaper" has no "Shadow"); the Third Eye's colour goes before it while the eye is held (Haru, 2026-11-27:
/// "blue knight, blue golden knight") - so no name uses the eye's words (blue, green, yellow, red). '#' starts a comment line.
/// </summary>
internal sealed class ShadowLookTable
{
    internal readonly record struct Row(string Name, string Look);

    private readonly Dictionary<int, Row> _rows = new();

    internal int Count => _rows.Count;

    internal static ShadowLookTable Parse(string text) => Parse(text, null);

    /// <summary>The same with each name and look passed through <paramref name="say"/> (DescWords.Say: the game's language).</summary>
    internal static ShadowLookTable Parse(string text, Func<string, string>? say)
    {
        var t = new ShadowLookTable();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            string[] parts = line.Split('\t');
            if (parts.Length < 3 || !parts[0].StartsWith("SYM", StringComparison.Ordinal)   // lang: id
                || !int.TryParse(parts[0].AsSpan(3), out int model)) continue;
            string name = parts[1].Trim(), look = parts[2].Trim();
            if (name.Length == 0) continue;
            if (say != null) { name = say(name); if (look.Length > 0) look = say(look); }
            t._rows[model] = new Row(name, look);
        }
        return t;
    }

    /// <summary>The spoken name of a guard model ("knight Shadow", "Reaper"), null when the file has none.</summary>
    internal string? Name(int model) => _rows.TryGetValue(model, out var r) ? r.Name : null;

    /// <summary>Its look, null when none is written.</summary>
    internal string? Look(int model) => _rows.TryGetValue(model, out var r) && r.Look.Length > 0 ? r.Look : null;
}
