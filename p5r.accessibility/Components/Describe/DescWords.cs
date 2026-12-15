using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// THE DESCRIPTIONS IN THE GAME'S LANGUAGE (plan database\plans\2026-12-13-descriptions.md): a scene's cues, the looks. One table a
/// language, database\gamedata\desc_&lt;LANG&gt;.txt, lines <c>FP TAB text</c>; FP = <see cref="Fingerprint"/> of the ENGLISH line, so the
/// same English shares one translation everywhere, and an English line fixed later is said in English until it is translated again
/// (a correct English line beats a wrong translation). Made with database\tools\lang\desc_lines.py. Tokens stay as written:
/// "[{player}|少年]" is filled later (SceneScript.Render). Pure but for the file's loading.
/// </summary>
internal static class DescWords
{
    private static readonly PerLanguage<Dictionary<ulong, string>> Table = new(() => Load(GameLanguage.Code));

    /// <summary>The description in the game's language: the translation of <paramref name="english"/>, else the English.</summary>
    internal static string Say(string english) => Say(english, GameLanguage.Code, Table.Value);

    internal static string Say(string english, string lang, IReadOnlyDictionary<ulong, string> table)
        => lang == "EN" || english.Length == 0 ? english   // lang: id (the language code)
         : table.TryGetValue(Fingerprint(english), out var said) ? said : english;

    /// <summary>A description written in the CODE with named slots ("{plate} holds {name}"): the template in the game's language, each
    /// slot filled once (a value holding "{x}" is not filled again). desc_lines.py reads the template from the call.</summary>
    internal static string Fill(string english, params (string Name, string Value)[] slots)
        => Fill(english, GameLanguage.Code, Table.Value, slots);

    internal static string Fill(string english, string lang, IReadOnlyDictionary<ulong, string> table, params (string Name, string Value)[] slots)
    {
        string text = Say(english, lang, table);
        return Korean(slots.Length == 0 ? text : Slot.Replace(text, m =>
        {
            foreach (var (name, value) in slots)
                if (name == m.Groups[1].Value) return value;
            return m.Value;
        }), lang);
    }

    /// <summary>A Korean line once its names are in: a particle written for any word ("{name}이(가)", "[{player}|소년]을(를)") becomes the
    /// one the word before it takes (ModWords.KoreanParticles) - the player's name is his own, so the translation cannot pick it.</summary>
    internal static string Korean(string text, string lang)
        => lang == "KR" ? p5r.accessibility.Components.ModWords.KoreanParticles(text) : text;   // lang: id (the language code)

    private static readonly System.Text.RegularExpressions.Regex Slot = new(@"\{([A-Za-z0-9_]+)\}", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>MARKS an English description kept in a table of the code (a dictionary, an array): returns it unchanged, so desc_lines.py
    /// can read it; it is translated where it is said (<see cref="Say"/>).</summary>
    internal static string En(string english) => english;

    /// <summary>FNV-1a 64 over the text's UTF-16 units (desc_lines.py computes the same).</summary>
    internal static ulong Fingerprint(string text)
    {
        ulong h = 0xcbf29ce484222325UL;
        foreach (char c in text) { h ^= c; h *= 0x100000001b3UL; }
        return h;
    }

    /// <summary><c>FP TAB text</c> lines; '#' and malformed lines skipped.</summary>
    internal static Dictionary<ulong, string> Parse(string text)
    {
        var table = new Dictionary<ulong, string>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length < 18 || line[0] == '#' || line[16] != '\t') continue;
            if (ulong.TryParse(line.AsSpan(0, 16), System.Globalization.NumberStyles.HexNumber, null, out ulong fp) && line.Length > 17)
                table[fp] = line[17..];
        }
        return table;
    }

    private static Dictionary<ulong, string> Load(string lang)
    {
        if (lang == "EN") return new Dictionary<ulong, string>();   // lang: id (English is the files' own text)
        try
        {
            string path = DataPath($"desc_{lang}.txt", "gamedata");
            if (!File.Exists(path)) return new Dictionary<ulong, string>();
            var t = Parse(File.ReadAllText(path));
            Log($"[DescWords] {t.Count} description lines in {lang}");
            return t;
        }
        catch (Exception ex)
        {
            LogError($"[DescWords] {ex.GetType().Name}: {ex.Message}");
            return new Dictionary<ulong, string>();
        }
    }
}
