using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// THE MOD'S OWN WORDS in the game's language (plan database\plans\2026-12-12-mod-words.md): English is the code's own text; a
// translation carries the fingerprint of the English it was written from, and an out-of-date one is not spoken (Haru, 2026-12-12).
public class ModWordsTests
{
    private static string Line(string key, string lang, string english, string text) => $"{key}\t{lang}\t{ModWords.Fingerprint(english)}\t{text}";

    private static readonly string File = string.Join("\n",
        "# a comment",
        Line("mod.of", "FR", "{i} of {n}", "{i} sur {n}"),
        Line("nav.walking", "FR", "Walking to {place}, {n} meters.", "Je vais vers {place}, {n} mètres."),
        Line("battle.hits.one", "FR", "hit", "coup"),
        Line("battle.hits.other", "FR", "hits", "coups"),
        Line("mod.meter.one", "FR", "{n} meter", "{n} mètre"),
        Line("mod.meter.other", "FR", "{n} meters", "{n} mètres"),
        Line("compass.1", "FR", "north east", "nord-est"),
        Line("help." + ModWords.Fingerprint("The previous or next category."), "FR", "The previous or next category.", "La catégorie précédente ou suivante."),
        "old.key\tFR\t00000000\tUne vieille phrase",
        "");

    private static readonly Dictionary<(string Key, string Lang), (string Fp, string Text)> Table = ModWords.Parse(File);

    [Fact]
    public void Fingerprint_IsFnv1a32_OfTheText() => Assert.Equal("e40c292c", ModWords.Fingerprint("a"));

    [Fact]
    public void Get_ATranslation_OfTheSameEnglish() => Assert.Equal("{i} sur {n}", ModWords.Get("mod.of", "{i} of {n}", "FR", Table));

    [Fact]   // the English was fixed since: the new English, not the old French
    public void Get_AnOutOfDateTranslation_IsTheNewEnglish() => Assert.Equal("{i} out of {n}", ModWords.Get("mod.of", "{i} out of {n}", "FR", Table));

    [Fact]
    public void Get_English_IsTheCodesOwn() => Assert.Equal("{i} of {n}", ModWords.Get("mod.of", "{i} of {n}", "EN", Table));

    [Fact]
    public void Get_AKeyNotWrittenYet_IsTheEnglish() => Assert.Equal("Done!", ModWords.Get("retro.done", "Done!", "FR", Table));

    [Fact]
    public void Fill_PutsTheSlotsInTheLanguagesOrder() =>
        Assert.Equal("Je vais vers Abri, 12 mètres.",
            ModWords.Fill("nav.walking", "Walking to {place}, {n} meters.", "FR", Table, ("place", "Abri"), ("n", 12)));

    [Fact]
    public void Fill_English_KeepsItsGroupSeparator() =>
        Assert.Equal("139,442 yen", ModWords.Fill("x", "{n} yen", "EN", Table, ("n", 139442)));

    [Theory]   // a screen reader reads a plain number whole in every language ("139,442" is "139 virgule 442" to a French voice)
    [InlineData("FR")]
    [InlineData("DE")]
    [InlineData("JP")]
    public void Number_OtherLanguages_HaveNoGroupSeparator(string lang) => Assert.Equal("139442", ModWords.Number(139442, lang));

    [Fact]
    public void Fill_ASlotNotGiven_StaysAsWritten() => Assert.Equal("{a} and 2", ModWords.Fill("x", "{a} and {b}", "EN", Table, ("b", 2)));

    [Theory]
    [InlineData("EN", 1, "hit")]
    [InlineData("EN", 2, "hits")]
    [InlineData("EN", 0, "hits")]
    [InlineData("FR", 0, "coup")]   // French counts 0 and 1 as one
    [InlineData("FR", 1, "coup")]
    [InlineData("FR", 3, "coups")]
    public void Plural_ByTheLanguagesRule(string lang, int n, string word) =>
        Assert.Equal(word, ModWords.Plural("battle.hits", n, "hit", "hits", lang, Table));

    [Fact]   // no plural form: the "other" form, always
    public void Plural_Japanese_IsTheOtherForm() => Assert.Equal("hits", ModWords.Plural("battle.hits", 1, "hit", "hits", "JP", Table));

    [Fact]
    public void Of_IsTheTemplate() => Assert.Equal("3 sur 10", ModWords.Of(3, 10, "FR", Table));

    [Theory]   // a decimal as the language writes it (a French voice reads "4.3" wrongly), singular for exactly 1
    [InlineData("EN", 4.3, "F1", "4.3 meters")]
    [InlineData("EN", 1.0, "F0", "1 meter")]
    [InlineData("EN", 12.0, "F0", "12 meters")]
    [InlineData("EN", 1.0, "F1", "1.0 meters")]   // English said "meters" after a decimal (review 2026-12-13): singular only for a bare 1
    [InlineData("FR", 1.0, "F1", "1,0 mètre")]
    [InlineData("FR", 4.3, "F1", "4,3 mètres")]
    [InlineData("FR", 1.0, "F0", "1 mètre")]
    [InlineData("FR", 0.9, "F1", "0,9 mètre")]    // French: singular below 2 (heard live "0,9 mètres", 2026-12-12)
    [InlineData("FR", 1.5, "F1", "1,5 mètre")]
    [InlineData("FR", 2.0, "F0", "2 mètres")]
    [InlineData("DE", 4.3, "F1", "4,3 meters")]   // no German line written in this table: the English words, the German comma
    [InlineData("JP", 4.3, "F1", "4.3 meters")]
    public void Meters_ByTheLanguage(string lang, double m, string format, string said) =>
        Assert.Equal(said, ModWords.Meters(m, format, lang, Table));

    [Fact]   // a run of words under one key: key.0, key.1 ...
    public void List_EachWordItsOwnLine() =>
        Assert.Equal(new[] { "north", "nord-est" }, ModWords.List("compass", "FR", Table, "north", "north east"));

    [Fact]   // the help (help_content.json): each text keyed by its own English, so an edited English has no line until it is written again
    public void Help_KeyedByItsOwnEnglish()
    {
        Assert.Equal("La catégorie précédente ou suivante.", ModWords.Help("The previous or next category.", "FR", Table));
        Assert.Equal("The previous or next category, nearest first.", ModWords.Help("The previous or next category, nearest first.", "FR", Table));
        Assert.Equal("The previous or next category.", ModWords.Help("The previous or next category.", "EN", Table));
    }

    [Theory]   // the controller help's "A stays the game's": on a PlayStation pad the button is renamed in every language (review
    [InlineData("FR")]   // 2026-12-13: a sentence opening on "A" + a lowercase word is taken for the English article and kept)
    [InlineData("IT")]
    [InlineData("DE")]
    [InlineData("ES")]
    public void ShippedPadHelp_ARenamedForAPlayStationPad(string lang)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "gamedata", "mod_words.txt");
        var table = ModWords.Parse(System.IO.File.ReadAllText(path));
        string english = "Hold LT to use these keys. Both triggers held work the same. A stays the game's, so you can act while the Third Eye is on.";
        string cross = new Dictionary<string, string> { ["FR"] = "Croix", ["IT"] = "Croce", ["DE"] = "Kreuz", ["ES"] = "Equis" }[lang];
        Assert.Contains(cross, p5r.accessibility.Input.PadWords.Translate(ModWords.Help(english, lang, table), lang));
    }

    [Fact]   // the shipped file: each key written from ONE English (one fingerprint) in all eight languages, the same {slots} and <key>
    public void TheShippedFile_EachKeyIsOneEnglishInEveryLanguage()   // tokens in each (review 2026-12-13: only the checker knew)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "gamedata", "mod_words.txt");
        var keys = new Dictionary<string, List<(string Lang, string Fp, string Marks)>>();
        foreach (string raw in System.IO.File.ReadAllLines(path))
        {
            if (raw.Length == 0 || raw.StartsWith("#")) continue;
            string[] p = raw.Split('\t');
            string marks = string.Join(" ", System.Text.RegularExpressions.Regex.Matches(p[3], @"\{[a-z0-9_]+\}|<[A-Za-z]+>").Select(m => m.Value).OrderBy(m => m, StringComparer.Ordinal));
            (keys.TryGetValue(p[0], out var l) ? l : keys[p[0]] = new()).Add((p[1], p[2], marks));
        }
        foreach (var (key, lines) in keys)
        {
            Assert.True(lines.Count == 8, $"{key}: {lines.Count} languages");
            Assert.True(lines.Select(l => l.Fp).Distinct().Count() == 1, $"{key}: written from two Englishes");
            Assert.True(lines.Select(l => l.Marks).Distinct().Count() == 1, $"{key}: slots differ: " + string.Join(" / ", lines.Select(l => $"{l.Lang} {l.Marks}")));
        }
    }

    [Fact]   // the shipped file: four columns, one of the eight languages, a fingerprint, words; no key twice for a language
    public void TheShippedFile_IsWellFormed()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "gamedata", "mod_words.txt");
        var seen = new HashSet<(string, string)>();
        foreach (string raw in System.IO.File.ReadAllLines(path))
        {
            if (raw.Length == 0 || raw.StartsWith("#")) continue;
            string[] p = raw.Split('\t');
            Assert.True(p.Length == 4, raw);
            Assert.Contains(p[1], new[] { "FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC" });
            Assert.Matches("^[0-9a-f]{8}$", p[2]);
            Assert.False(string.IsNullOrWhiteSpace(p[3]), raw);
            Assert.True(seen.Add((p[0], p[1])), $"twice: {p[0]} {p[1]}");
        }
    }

    [Theory]   // Korean picks a particle by the word before it: a final consonant (batchim) or not; (으)로 also takes 로 after ㄹ
    [InlineData("안이(가) 4 페어을(를) 냈다.", "안이 4 페어를 냈다.")]
    [InlineData("모르가나이(가) 패스.", "모르가나가 패스.")]
    [InlineData("북쪽(으)로", "북쪽으로")]
    [InlineData("서울(으)로", "서울로")]
    [InlineData("학교(으)로", "학교로")]
    [InlineData("책은(는) 책와(과) 사과와(과)", "책은 책과 사과와")]
    [InlineData("3(으)로 1(으)로 2(으)로", "3으로 1로 2로")]
    [InlineData("P(으)로 안내합니다", "P로 안내합니다")]
    [InlineData("L(으)로, M을(를)", "L로, M을")]
    [InlineData("「안」이(가) 왔다.", "「안」이 왔다.")]   // a closing bracket or quote is skipped: the word inside decides (review 2026-12-13)
    [InlineData("\"모르가나\"이(가) 패스.", "\"모르가나\"가 패스.")]
    [InlineData("Tab을(를) 누르세요", "Tab을 누르세요")]   // a Latin word by how Korean says it: 탭, 홈, 엔터, 서클, 다운
    [InlineData("Home(으)로", "Home으로")]
    [InlineData("Enter을(를)", "Enter를")]
    [InlineData("Circle을(를)", "Circle을")]
    [InlineData("Page Down을(를)", "Page Down을")]
    [InlineData("Ctrl(으)로", "Ctrl로")]
    [InlineData("LB을(를) 누르세요", "LB를 누르세요")]   // an abbreviation by its last letter's name
    [InlineData("F2을(를)", "F2를")]
    public void Korean_ParticlesFollowTheWordBefore(string written, string said) => Assert.Equal(said, ModWords.KoreanParticles(written));

    [Fact]   // Fill resolves them in Korean only
    public void Fill_Korean_ResolvesParticles()
    {
        var table = ModWords.Parse(Line("ty.plays", "KR", "{s1} plays {s2}.", "{s1}이(가) {s2}을(를) 냈다."));
        Assert.Equal("안이 4 페어를 냈다.", ModWords.Fill("ty.plays", "{s1} plays {s2}.", "KR", table, ("s1", "안"), ("s2", "4 페어")));
        Assert.Equal("x(으)로", ModWords.Fill("k", "{s1}(으)로", "EN", table, ("s1", "x")));
    }

    [Fact]   // a decimal slot takes the language's decimal mark, not the PC's culture (review 2026-12-13)
    public void Fill_Decimal_TakesTheLanguagesMark()
    {
        Assert.Equal("4,5 m", ModWords.Fill("k", "{s1} m", "FR", Table, ("s1", 4.5)));
        Assert.Equal("4.5 m", ModWords.Fill("k", "{s1} m", "EN", Table, ("s1", 4.5)));
        Assert.Equal("2,25 m", ModWords.Fill("k", "{s1} m", "DE", Table, ("s1", 2.25f)));
    }

    [Fact]   // one pass: a slot's value that holds another slot's name stays as it is
    public void Fill_ReplacesEachSlotOnce()
        => Assert.Equal("{s2} and x", ModWords.Fill("k", "{s1} and {s2}", "EN", Table, ("s1", "{s2}"), ("s2", "x")));

    [Fact]   // a table of words is built once per language, again when the language changes
    public void PerLanguage_BuildsOncePerLanguage()
    {
        string lang = "EN";
        int builds = 0;
        var words = new PerLanguage<string>(() => $"{lang}{++builds}", () => lang);
        Assert.Equal("EN1", words.Value);
        Assert.Equal("EN1", words.Value);
        lang = "FR";
        Assert.Equal("FR2", words.Value);
        Assert.Equal("FR2", words.Value);
    }

    [Fact]   // English never reads the 1.2 MB table
    public void English_NeedsNoTable() => Assert.Empty(ModWords.For("EN"));

    [Fact]   // the same vector as mod_words_check.py's own check: UTF-16 units, a surrogate pair, accents
    public void Fingerprint_MatchesThePythonChecker_NonAscii() => Assert.Equal("5e4d47e0", ModWords.Fingerprint("Café — 日本 😀 Señor"));

    [Fact]
    public void KeyWords_FollowTheLanguage()
    {
        Assert.Equal("et", p5r.accessibility.Input.KeyWords.LanguageWords("FR")!["and"]);
        Assert.Null(p5r.accessibility.Input.KeyWords.LanguageWords("EN"));
    }
}
