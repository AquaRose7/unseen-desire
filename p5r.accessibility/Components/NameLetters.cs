namespace p5r.accessibility.Components;

/// <summary>
/// THE NAME PICKER'S LETTERS for the game's language (Haru, 2026-12-10: "let's make a menu in the name field for the other languages keys so
/// they can type freely as well"). Every language: the small letters, then the capitals (Haru's two columns, 2026-12-06).
///   French, Italian, German, Spanish add the accented letters their font draws (P5R_EFIGS has them all; typed into the box as WM_CHAR like
///     any letter - measured: "Hélèneßñ" in the French game) - the language's own first, then the other three's (a name may come from
///     anywhere), ß last as it has no capital, so the accented capitals line up with the accented letters.
///   Japanese puts hiragana and katakana first (its font draws every kana; ヴ last, the font has no ゔ). Korean puts the syllable builder
///     first (<see cref="HangulBuilder"/>: the first sound, the vowel, the last sound - only syllables the font draws, its 2,350). Chinese
///     keeps the Latin letters (its thousands of characters are the keyboard's input method's).
///   The Japanese box takes no typed character, only an input method's finished text (RE §152): its letters, and Korean syllables, go in
///     through Input.ImeText (<see cref="ThroughInputMethod"/>); the Korean and Chinese boxes take typed Latin letters.
/// Pure.
/// </summary>
internal static class NameLetters
{
    internal sealed record Column(string Name, string Letters, bool Hangul = false);

    private const string Small = "abcdefghijklmnopqrstuvwxyz";
    /// <summary>Each European language's own accented letters, in its own order.</summary>
    private static readonly Dictionary<string, string> Own = new()
    {
        ["FR"] = "àâæçéèêëîïôœùûüÿ", ["IT"] = "àèéìíîòóùú", ["DE"] = "äöü", ["ES"] = "áéíñóúü",
    };
    private const string AllAccented = "àáâäæçèéêëìíîïñòóôöœùúûüÿ";
    /// <summary>The kana in the order of the syllabary, then the voiced, the half-voiced, the small ones and the long vowel mark.</summary>
    private const string Hiragana = "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん"
                                  + "がぎぐげござじずぜぞだぢづでどばびぶべぼぱぴぷぺぽぁぃぅぇぉっゃゅょゎー";

    /// <summary>The picker's columns, left to right, for a GameLanguage code.</summary>
    internal static IReadOnlyList<Column> For(string code)
    {
        var latin = new List<Column> { new("small letters", Small), new("capitals", Small.ToUpperInvariant()) };
        if (code == "JP")   // lang: id
        {
            string katakana = new string(Hiragana.Select(c => c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c).ToArray()) + "ヴ";
            return new[] { new Column("hiragana", Hiragana), new Column("katakana", katakana) }.Concat(latin).ToList();
        }
        if (code == "KR") return new[] { new Column("Korean", "", Hangul: true) }.Concat(latin).ToList();   // lang: id
        if (!Own.TryGetValue(code, out string? own)) return latin;
        string accented = own + new string(AllAccented.Where(c => !own.Contains(c)).ToArray());
        latin.Add(new("accented letters", accented + "ß"));
        latin.Add(new("accented capitals", accented.ToUpperInvariant()));
        return latin;
    }

    /// <summary>These letters go into the game's box as an input method's finished text, not as typed characters (measured, RE §152): all
    /// of Japanese (its box takes nothing typed), a Korean syllable (the way a Korean keyboard sends it); the Korean and Simplified Chinese
    /// boxes take a typed Latin letter - and through the input method the Chinese one dropped a character and misplaced its cursor.</summary>
    internal static bool ThroughInputMethod(string code, string text)
        => code == "JP" || code == "KR" && text.Any(c => c is >= '\uAC00' and <= '\uD7A3');   // lang: id

    /// <summary>A letter as the picker and the name line say it: "a", "cap H", "e acute", "cap E acute", "sharp s"; another character
    /// (a kana, a syllable) as it is.</summary>
    internal static string Say(char c)
    {
        if (c is >= 'a' and <= 'z') return c.ToString();
        if (c is >= 'A' and <= 'Z') return ModWords.Fill("name.cap", "cap {s1}", ("s1", c.ToString()));
        if (Input.KeyWords.LetterName(c) is { } name) return char.IsUpper(c) ? ModWords.Fill("name.cap", "cap {s1}", ("s1", name)) : name.ToLowerInvariant();
        return c.ToString();
    }
}

/// <summary>
/// A KOREAN SYLLABLE IN THREE PICKS (the name picker, 2026-12-10): up and down through the first sounds, A; through the vowels, each said as
/// its open syllable (가 개 갸 ...), A; through the last sounds, none first (가 각 간 ...), A types the syllable and starts again. B goes back
/// a pick. Only choices that make a syllable the game's font draws are offered (<paramref name="draws"/>: its table holds 2,350). Pure.
/// </summary>
internal sealed class HangulBuilder
{
    private const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private const int Vowels = 21, Finals = 28;
    private readonly Func<char, bool> _draws;
    private int _initial, _vowel, _final;

    internal HangulBuilder(Func<char, bool> draws)
    {
        _draws = draws;
        _initial = Next(-1, +1, Initials.Length, HasInitial);
    }

    /// <summary>0 the first sound, 1 the vowel, 2 the last sound.</summary>
    internal int Stage { get; private set; }

    private static char Compose(int initial, int vowel, int final) => (char)(0xAC00 + (initial * Vowels + vowel) * Finals + final);
    private bool HasVowel(int v) => Enumerable.Range(0, Finals).Any(f => _draws(Compose(_initial, v, f)));
    private bool HasInitial(int i) => Enumerable.Range(0, Vowels).Any(v => Enumerable.Range(0, Finals).Any(f => _draws(Compose(i, v, f))));
    private bool HasFinal(int f) => _draws(Compose(_initial, _vowel, f));

    /// <summary>The next offered choice from <paramref name="from"/> in the direction, wrapping; <paramref name="from"/> when none is.</summary>
    private static int Next(int from, int by, int count, Func<int, bool> offered)
    {
        for (int step = 1; step <= count; step++)
        {
            int at = ((from + by * step) % count + count) % count;
            if (offered(at)) return at;
        }
        return Math.Max(from, 0);
    }

    /// <summary>What is said now: the first sound's letter, then the syllable so far.</summary>
    internal string Said => Stage switch
    {
        0 => Initials[_initial].ToString(),
        1 => Compose(_initial, _vowel, 0).ToString(),
        _ => Compose(_initial, _vowel, _final).ToString(),
    };

    /// <summary>Up (-1) or down (+1) through the stage's choices.</summary>
    internal void Move(int by)
    {
        if (Stage == 0) _initial = Next(_initial, by, Initials.Length, HasInitial);
        else if (Stage == 1) _vowel = Next(_vowel, by, Vowels, HasVowel);
        else _final = Next(_final, by, Finals, HasFinal);
    }

    /// <summary>A: on to the next pick - or, on the last sound, the syllable to type (then the builder starts again).</summary>
    internal char? Pick()
    {
        if (Stage == 0) { Stage = 1; _vowel = Next(-1, +1, Vowels, HasVowel); return null; }
        if (Stage == 1) { Stage = 2; _final = Next(-1, +1, Finals, HasFinal); return null; }
        char syllable = Compose(_initial, _vowel, _final);
        Stage = 0;
        return syllable;
    }

    /// <summary>B: back one pick; false on the first sound (the picker deletes a letter then).</summary>
    internal bool Back()
    {
        if (Stage == 0) return false;
        Stage--;
        return true;
    }
}
