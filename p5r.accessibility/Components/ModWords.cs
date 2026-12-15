using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE MOD'S OWN WORDS in the game's language (Haru, 2026-12-12: "make the mod work in all the other langwiges", following the game's
/// Steam language; plan database\plans\2026-12-12-mod-words.md). English is the code's own text, always the source:
/// <c>ModWords.Get("nav.walking", "Walking to {place}.")</c>. database\gamedata\mod_words.txt holds the other languages:
/// KEY TAB LANG TAB FP TAB text, FP = <see cref="Fingerprint"/> of the English the line was written from. When the English is fixed
/// later its fingerprint changes and the old translation is NOT spoken - the new English is, until the line is rewritten (Haru: a
/// correct English line beats a wrong one; a spoiler fix above all). database\tools\lang\mod_words_check.py lists such lines.
/// Templates take named slots ({place}, {n}) so a language orders its own words; numbers go in through <see cref="Number"/>.
/// The game's own words drawn as pictures are <see cref="ScreenWords"/>, not these.
/// </summary>
internal static class ModWords
{
    private static readonly object Lock = new();
    private static Dictionary<(string Key, string Lang), (string Fp, string Text)>? _table;

    private static Dictionary<(string Key, string Lang), (string Fp, string Text)> Table()
    {
        lock (Lock)
        {
            if (_table != null) return _table;
            try
            {
                string path = DataPath("mod_words.txt", "gamedata");
                _table = File.Exists(path) ? Parse(File.ReadAllText(path)) : new();
                Log($"[ModWords] {_table.Count} lines of the mod's words in other languages");
            }
            catch (Exception ex)
            {
                LogError($"[ModWords] {ex.GetType().Name}: {ex.Message}");
                _table = new();
            }
            return _table;
        }
    }

    private static readonly Dictionary<(string Key, string Lang), (string Fp, string Text)> NoTable = new();

    /// <summary>The table a language reads: none for English (its words are the code's own: the 1.2 MB file is never loaded).</summary>
    internal static Dictionary<(string Key, string Lang), (string Fp, string Text)> For(string lang) => lang == "EN" ? NoTable : Table();   // lang: id

    /// <summary>KEY TAB LANG TAB FP TAB text; '#' lines and empty ones skipped.</summary>
    internal static Dictionary<(string Key, string Lang), (string Fp, string Text)> Parse(string text)
    {
        var table = new Dictionary<(string, string), (string, string)>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split('\t');
            if (p.Length == 4 && p[3].Length > 0) table[(p[0], p[1])] = (p[2], p[3]);
        }
        return table;
    }

    /// <summary>FNV-1a 32 over the text's UTF-16 units, 8 lower-case hex digits: what a translation was written from.</summary>
    internal static string Fingerprint(string english)
    {
        uint h = 2166136261;
        foreach (char c in english) { h ^= c; h *= 16777619; }
        return h.ToString("x8");
    }

    /// <summary>The words for <paramref name="key"/> in the game's language; the English when it has none or it is out of date.</summary>
    internal static string Get(string key, string english) { string lang = GameLanguage.Code; return Get(key, english, lang, For(lang)); }

    internal static string Get(string key, string english, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
        => lang != "EN" && table.TryGetValue((key, lang), out var line) && line.Fp == Fingerprint(english) ? line.Text : english;   // lang: id

    private static readonly System.Text.RegularExpressions.Regex Particle =
        new(@"(?<before>.)(?<p>이\(가\)|을\(를\)|은\(는\)|와\(과\)|\(으\)로)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Korean's particles written for any word ("이(가)", "을(를)", "은(는)", "와(과)", "(으)로") picked by the word before them:
    /// the first form after a final consonant (batchim), the second after a vowel; "(으)로" is 로 after a vowel or ㄹ. A digit or a
    /// Latin letter goes by how Korean says it (3 삼, 1 일; L 엘, M 엠); anything else keeps the vowel form.</summary>
    internal static string KoreanParticles(string text)
        => text.IndexOf('(') < 0 ? text : Particle.Replace(text, m =>
        {
            int final = FinalBefore(text, m.Index + 1);   // 0 none, 8 ㄹ, other: another consonant
            string p = m.Groups["p"].Value;
            string chosen = p switch
            {
                "이(가)" => final != 0 ? "이" : "가",
                "을(를)" => final != 0 ? "을" : "를",
                "은(는)" => final != 0 ? "은" : "는",
                "와(과)" => final != 0 ? "과" : "와",
                _ => final != 0 && final != 8 ? "으로" : "로",
            };
            return m.Groups["before"].Value + chosen;
        });

    private const string Closers = ")]}」』》〉\"'”’.";

    /// <summary>The final consonant of how Korean says the word that ends at <paramref name="end"/> (exclusive), past a closing bracket,
    /// quote or period ("「안」이" judges 안, review 2026-12-13): a Hangul syllable's own; a digit's (0 영 ㅇ, 1 일 ㄹ, 3 삼 ㅁ, 6 육 ㄱ,
    /// 7 칠 ㄹ, 8 팔 ㄹ); one Latin letter or an abbreviation by the last letter's name (L 엘 ㄹ, M 엠 ㅁ, N 엔 ㄴ, R 알 ㄹ; LB 비); a Latin
    /// word as Korean writes it (Tab 탭, Home 홈, Enter 엔터); else none.</summary>
    private static int FinalBefore(string text, int end)
    {
        int i = end - 1;
        while (i > 0 && Closers.IndexOf(text[i]) >= 0) i--;
        if (i < 0) return 0;
        char c = text[i];
        if (c >= '\uAC00' && c <= '\uD7A3') return (c - 0xAC00) % 28;
        if (!IsLatin(c)) return Letter(c);
        int start = i;
        while (start > 0 && IsLatin(text[start - 1])) start--;
        string word = text.Substring(start, i - start + 1);
        if (word.Length == 1 || word.ToUpperInvariant() == word) return Letter(c);   // L, LB, NVDA: letter by letter
        return LatinWordFinal(word);
    }

    private static bool IsLatin(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

    private static int Letter(char c) => char.ToUpperInvariant(c) switch
    {
        '0' => 21, '1' or '7' or '8' or 'L' or 'R' => 8, '3' or 'M' => 16, '6' => 1, 'N' => 4,
        _ => 0,
    };

    /// <summary>The keys' and the pads' names as Korean writes them (the mod says them in a Korean line); another word by its end: a final
    /// m, n, ng, l is a batchim (홈, 다운, 서클), a vowel-led b, p, k too (탭, 업, 백); the rest end on a vowel (엔터, 스페이스, 시프트).</summary>
    private static readonly Dictionary<string, int> LatinWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Tab"] = 17, ["Home"] = 16, ["End"] = 0, ["Enter"] = 0, ["Space"] = 0, ["Shift"] = 0, ["Ctrl"] = 8, ["Alt"] = 0, ["Esc"] = 0,
        ["Escape"] = 0, ["Delete"] = 0, ["Backspace"] = 0, ["Insert"] = 0, ["Up"] = 17, ["Down"] = 4, ["Left"] = 0, ["Right"] = 0,
        ["Options"] = 4, ["Cross"] = 0, ["Circle"] = 8, ["Square"] = 0, ["Triangle"] = 8, ["Touchpad"] = 0, ["Start"] = 0, ["Back"] = 1,
        ["Select"] = 0, ["View"] = 0, ["Menu"] = 0, ["Steam"] = 16, ["Xbox"] = 0, ["PlayStation"] = 21, ["Joker"] = 0,
    };

    private static int LatinWordFinal(string word)
    {
        if (LatinWords.TryGetValue(word, out int known)) return known;
        string w = word.ToLowerInvariant();
        bool silentE = w.Length > 2 && w[^1] == 'e' && !"aeiou".Contains(w[^2]);
        if (silentE) w = w[..^1];   // "Cube" 큐브, "Tone" 톤: a long vowel before it
        if (w.EndsWith("ng")) return 21;   // lang: id (a Latin spelling, not the game's text)
        char last = w[^1], before = w.Length > 1 ? w[^2] : ' ';
        return last switch
        {
            'm' => 16, 'n' => 4, 'l' => 8,
            'b' or 'p' when !silentE && "aeiou".Contains(before) => 17,
            'k' when !silentE && "aeiouc".Contains(before) => 1,
            _ => 0,
        };
    }

    /// <summary>A text of the mod menu's help (help_content.json) in the game's language: its key is "help." + the fingerprint of its
    /// own English, so a text edited in the file has no translation until one is written for the new English (the checker lists it).</summary>
    internal static string Help(string english) { string lang = GameLanguage.Code; return Help(english, lang, For(lang)); }

    internal static string Help(string english, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
        => english.Length == 0 ? english : Get("help." + Fingerprint(english), english, lang, table);

    /// <summary>The template for <paramref name="key"/> with its {slots} filled; a number goes in as <see cref="Number"/> writes it.</summary>
    internal static string Fill(string key, string english, params (string Name, object? Value)[] slots)
    { string lang = GameLanguage.Code; return Fill(key, english, lang, For(lang), slots); }

    internal static string Fill(string key, string english, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table,
        params (string Name, object? Value)[] slots)
    {
        string text = Get(key, english, lang, table);
        if (slots.Length > 0)   // one pass: a value that holds "{s2}" is not filled again by a later slot (review 2026-12-13)
            text = Slot.Replace(text, m =>
            {
                foreach (var (name, value) in slots)
                    if (name == m.Groups[1].Value) return Said(value, lang);
                return m.Value;   // a placeholder the caller fills itself ("{n}")
            });
        return lang == "KR" ? KoreanParticles(text) : text;   // lang: id (the language code)
    }

    private static readonly System.Text.RegularExpressions.Regex Slot = new(@"\{([A-Za-z0-9_]+)\}", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>A slot's value as said: a whole number as <see cref="Number"/> writes it, a decimal with the language's mark (not the
    /// PC's culture), anything else as it is.</summary>
    private static string Said(object? value, string lang) => value switch
    {
        int i => Number(i, lang), long l => Number(l, lang), uint u => Number(u, lang), short s => Number(s, lang),
        ushort us => Number(us, lang), byte b => Number(b, lang),
        double d => Decimal(d, "G", lang), float f => Mark(f.ToString("G", System.Globalization.CultureInfo.InvariantCulture), lang),
        _ => value?.ToString() ?? "",
    };

    /// <summary>A whole number as the language reads it: English with its comma ("139,442"); any other without a group separator
    /// ("139442") - a screen reader reads a plain number whole in every language, a comma, space or dot splits it.</summary>
    internal static string Number(long n) => Number(n, GameLanguage.Code);

    internal static string Number(long n, string lang)
        => lang == "EN" ? n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)   // lang: id
                        : n.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The word for a count: <paramref name="key"/>.one or .other by the language's rule (English, Italian, German, Spanish:
    /// one is 1; French: 0 and 1; Japanese, Korean, Chinese: no plural, always .other).</summary>
    internal static string Plural(string key, long n, string one, string other) { string lang = GameLanguage.Code; return Plural(key, n, one, other, lang, For(lang)); }

    internal static string Plural(string key, long n, string one, string other, string lang,
        Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
    {
        bool isOne = lang switch   // lang: id
        {
            "FR" => n is 0 or 1,
            "JP" or "KR" or "SC" or "TC" => false,
            _ => n == 1,
        };
        return isOne ? Get(key + ".one", one, lang, table) : Get(key + ".other", other, lang, table);
    }

    /// <summary>A distance: the number as the language writes a decimal (a comma in French, Italian, German, Spanish - a French voice
    /// reads "4.3" wrongly), "meter" for exactly 1. <paramref name="format"/> as ToString's ("F1", "F0", "0.#").</summary>
    internal static string Meters(double m, string format) { string lang = GameLanguage.Code; return Meters(m, format, lang, For(lang)); }

    internal static string Meters(double m, string format, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
    {
        string number = Decimal(m, format, lang);
        // French keeps the singular below 2 ("0,9 mètre", "1,5 mètre"); the others only for a bare 1 ("1.0 meters": English said
        // "meters" after a decimal before the phrase table, review 2026-12-13)
        bool one = lang == "FR" ? Math.Abs(m) < 2 && number != Decimal(2.0, format, lang) : number == "1";   // lang: id
        return Plural("mod.meter", one ? 1 : 2, "{n} meter", "{n} meters", lang, table).Replace("{n}", number);   // lang: id (a slot)
    }

    /// <summary>A decimal number with the language's decimal mark: a comma in the four European languages, a point elsewhere.</summary>
    internal static string Decimal(double value, string format) => Decimal(value, format, GameLanguage.Code);

    internal static string Decimal(double value, string format, string lang)
        => Mark(value.ToString(format, System.Globalization.CultureInfo.InvariantCulture), lang);

    private static string Mark(string number, string lang)
        => lang is "FR" or "IT" or "DE" or "ES" ? number.Replace('.', ',') : number;   // lang: id

    /// <summary>A run of words under one key (key.0, key.1 ...): an array the code keeps, in the game's language.</summary>
    internal static string[] List(string key, params string[] english) { string lang = GameLanguage.Code; return List(key, lang, For(lang), english); }

    internal static string[] List(string key, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table,
        params string[] english)
    {
        var words = new string[english.Length];
        for (int i = 0; i < english.Length; i++) words[i] = Get($"{key}.{i}", english[i], lang, table);
        return words;
    }

    /// <summary>"3 of 10" - a row's place in its list.</summary>
    internal static string Of(long i, long n) { string lang = GameLanguage.Code; return Of(i, n, lang, For(lang)); }

    internal static string Of(long i, long n, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
        => Fill("mod.of", "{i} of {n}", lang, table, ("i", i), ("n", n));
}

/// <summary>A table of the mod's words built ONCE PER LANGUAGE: a static readonly one would freeze English if its class were first
/// touched before the language is known, and one built on every use costs a table a line (review 2026-12-13). Rebuilt when the
/// language changes (a test switch); one reference swap, safe from any thread.</summary>
internal sealed class PerLanguage<T>
{
    private sealed record Built(string Lang, T Value);
    private readonly Func<T> _build;
    private readonly Func<string> _lang;
    private volatile Built? _built;

    internal PerLanguage(Func<T> build, Func<string>? lang = null) { _build = build; _lang = lang ?? (() => GameLanguage.Code); }

    internal T Value
    {
        get
        {
            string lang = _lang();
            if (_built is { } b && b.Lang == lang) return b.Value;
            var built = new Built(lang, _build());
            _built = built;
            return built.Value;
        }
    }
}
