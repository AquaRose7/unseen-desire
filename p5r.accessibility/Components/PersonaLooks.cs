namespace p5r.accessibility.Components;

/// <summary>
/// The PERSONA LOOKS' data — what each Persona, Shadow and boss looks like (Haru, 2026-11-05: "I want to hear how they look like";
/// plan <c>database\plans\2026-11-05-persona-looks.md</c>). Pure: parsed from two files shipped beside the mod —
/// <c>persona_looks.txt</c> (<c>&lt;model&gt;\t&lt;description&gt;</c>, written from pictures of the game's own models,
/// <c>database\tools\persona_render</c>) and <c>look_models.txt</c> (<c>persona|enemy &lt;id&gt; &lt;model&gt;</c>, generated from the
/// game's tables: an enemy draws the model UNIT.TBL names, a Persona its own id — RE_FINDINGS §118). Keyed by MODEL, so a Shadow's
/// other name never matters. The mod's readers ask <see cref="PersonaDescriptions"/>, which loads this once and obeys the setting.
/// </summary>
internal sealed class PersonaLooks
{
    private readonly Dictionary<int, string> _persona = new(), _enemy = new();
    private readonly Dictionary<string, string> _text = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Lines of either file that were not understood (logged once by the loader).</summary>
    internal int Skipped { get; private set; }

    internal static PersonaLooks Parse(string looks, string models) => Parse(looks, models, null);

    /// <summary>The same with each look passed through <paramref name="say"/> (DescWords.Say: the game's language).</summary>
    internal static PersonaLooks Parse(string looks, string models, Func<string, string>? say)
    {
        var p = new PersonaLooks();
        foreach (string raw in models.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 3 || !int.TryParse(f[1], out int id) || f[0] is not ("persona" or "enemy")) { p.Skipped++; continue; }
            (f[0] == "persona" ? p._persona : p._enemy)[id] = f[2];   // lang: id
        }
        foreach (string raw in looks.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Trim().Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            string text = tab > 0 ? line[(tab + 1)..].Trim() : "";
            if (text.Length == 0) { p.Skipped++; continue; }
            p._text[line[..tab].Trim()] = say != null ? say(text) : text;
        }
        return p;
    }

    /// <summary>What Persona <paramref name="id"/> looks like, or null (no model, no description yet).</summary>
    internal string? Persona(int id) => _persona.TryGetValue(id, out var m) && _text.TryGetValue(m, out var t) ? t : null;

    /// <summary>What enemy <paramref name="id"/> looks like (by the model the game draws for it), or null.</summary>
    internal string? Enemy(int id) => _enemy.TryGetValue(id, out var m) && _text.TryGetValue(m, out var t) ? t : null;

    /// <summary>A spoken line with the description LAST (Haru: "read with the other info at last"); the line alone without one.</summary>
    internal static string After(string line, string? look)
    {
        if (look is not { Length: > 0 }) return line;
        // "… 1 of 6" ends its sentence first; a closing quote or bracket after its own full stop already has one (review, the night
        // of 2026-11-06: '… "I am thou."' got a second) - the shared rule, Japanese and Chinese ends too (Describe.Sentences)
        string head = Describe.Sentences.Ended(line);
        return head.Length > 0 ? $"{head} {ModWords.Fill("persona.description", "Description. {s1}", ("s1", look))}" : ModWords.Fill("persona.description", "Description. {s1}", ("s1", look));
    }

    /// <summary>The description's sentences — the I J K L row's items, so J and L step through it a sentence at a time. A sentence
    /// ends at ". " before a capital letter ("a 1.5 meter staff" stays whole).</summary>
    internal static List<string> Sentences(string? look)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(look)) return list;
        int start = 0;
        for (int i = 0; i + 2 < look.Length; i++)
            if (look[i] == '.' && look[i + 1] == ' ' && char.IsUpper(look[i + 2]))
            {
                list.Add(look[start..(i + 1)].Trim());
                start = i + 2;
            }
        if (look[start..].Trim() is { Length: > 0 } last) list.Add(last);
        return list;
    }
}
