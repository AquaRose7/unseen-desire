using p5r.accessibility.Input;
using Xunit;

namespace modtests;

// Keys by POSITION (Haru, 2026-12-10: "let's make it yes by position not letter"): the game reads its keys by where they sit (DirectInput's
// key table); the mod's keys keep their place on a US keyboard and are NAMED by what the player's keyboard prints there.
public class KeyPositionsTests
{
    [Theory]
    [InlineData(0xBD, 0x0C)]   // minus
    [InlineData(0xBB, 0x0D)]   // equals
    [InlineData(0x51, 0x10)]   // Q
    [InlineData(0x50, 0x19)]   // P
    [InlineData(0xDB, 0x1A)]   // left bracket
    [InlineData(0xDD, 0x1B)]   // right bracket
    [InlineData(0x41, 0x1E)]   // A
    [InlineData(0xBA, 0x27)]   // semicolon
    [InlineData(0xDE, 0x28)]   // apostrophe
    [InlineData(0xC0, 0x29)]   // grave
    [InlineData(0xDC, 0x2B)]   // backslash
    [InlineData(0x5A, 0x2C)]   // Z
    [InlineData(0x4D, 0x32)]   // M
    [InlineData(0xBC, 0x33)]   // comma
    [InlineData(0xBE, 0x34)]   // period
    [InlineData(0xBF, 0x35)]   // slash
    [InlineData(0x31, 0x02)]   // 1
    [InlineData(0x30, 0x0B)]   // 0
    [InlineData(0xE2, 0x56)]   // the 102nd key
    public void ScanOf_CharacterKeys(int usVk, int scan) => Assert.Equal(scan, KeyPositions.ScanOf(usVk));

    [Theory]
    [InlineData(0x71)]   // F2
    [InlineData(0x08)]   // Backspace
    [InlineData(0x24)]   // Home
    [InlineData(0x26)]   // Up arrow
    [InlineData(0x10)]   // Shift
    [InlineData(0x0D)]   // Enter
    public void ScanOf_NamedKeys_IsZero(int vk) => Assert.Equal(0, KeyPositions.ScanOf(vk));

    [Theory]
    [InlineData(0x1A, 0x57)]   // W
    [InlineData(0x04, 0x41)]   // A
    [InlineData(0x16, 0x53)]   // S
    [InlineData(0x07, 0x44)]   // D
    [InlineData(0x52, 0x26)]   // Up arrow
    [InlineData(0x51, 0x28)]   // Down arrow
    [InlineData(0x50, 0x25)]   // Left arrow
    [InlineData(0x4F, 0x27)]   // Right arrow
    [InlineData(0x1E, 0x31)]   // 1
    [InlineData(0x27, 0x30)]   // 0
    [InlineData(0x2C, 0x20)]   // Space
    [InlineData(0x2D, 0xBD)]   // minus
    [InlineData(0x2E, 0xBB)]   // equals
    [InlineData(0x2F, 0xDB)]   // left bracket
    [InlineData(0x30, 0xDD)]   // right bracket
    [InlineData(0x31, 0xDC)]   // backslash
    [InlineData(0x33, 0xBA)]   // semicolon
    [InlineData(0x34, 0xDE)]   // apostrophe
    [InlineData(0x35, 0xC0)]   // grave
    [InlineData(0x36, 0xBC)]   // comma
    [InlineData(0x37, 0xBE)]   // period
    [InlineData(0x38, 0xBF)]   // slash
    [InlineData(0x64, 0xE2)]   // the 102nd key
    public void UsVkOfHid(int usage, int vk) => Assert.Equal(vk, KeyPositions.UsVkOfHid((ushort)usage));

    [Fact] public void UsVkOfHid_Unknown_IsZero() => Assert.Equal(0, KeyPositions.UsVkOfHid(0x99));

    [Fact]
    public void SampleLayouts_PutTheirKeysWhereTheySit()
    {
        // AZERTY: the key where a US keyboard has Q prints A, and its virtual key is A's; German: Y and Z change places
        Assert.Equal((0x41, "a", "A"), SampleLayouts.At("FR", 0x10));
        Assert.Equal((0xDB, ")", "°"), SampleLayouts.At("FR", 0x0C));
        Assert.Equal((0x5A, "z", "Z"), SampleLayouts.At("DE", 0x15));
        Assert.Equal((0xBD, "-", "_"), SampleLayouts.At("US", 0x0C));
        Assert.Null(SampleLayouts.At("FR", 0x3B));   // F1 is not a character key
    }

    [Fact]
    public void SampleLayouts_EveryUsCharacterKeyHasAPlace()
    {
        foreach (string layout in new[] { "US", "FR", "DE" })
            foreach (int vk in KeyPositions.CharacterKeys)
                Assert.NotNull(SampleLayouts.At(layout, KeyPositions.ScanOf(vk)));
    }
}

public class KeyWordsTests
{
    private static Func<int, (string Plain, string Shifted)> Printed(string layout) => SampleLayouts.Printed(layout);

    [Theory]
    [InlineData("-", "_", "minus")]
    [InlineData("=", "+", "equals")]
    [InlineData("[", "{", "left bracket")]
    [InlineData("]", "}", "right bracket")]
    [InlineData("\\", "|", "backslash")]
    [InlineData(";", ":", "semicolon")]
    [InlineData("'", "\"", "apostrophe")]
    [InlineData(",", "<", "comma")]
    [InlineData(".", ">", "period")]
    [InlineData("/", "?", "slash")]
    [InlineData("p", "P", "P")]
    [InlineData("1", "!", "1")]
    [InlineData("&", "1", "1")]          // AZERTY's number row prints its digit with Shift
    [InlineData(")", "°", "right parenthesis")]
    [InlineData("^", "¨", "circumflex")]
    [InlineData("$", "£", "dollar")]
    [InlineData("ù", "%", "U grave")]
    [InlineData("ß", "?", "sharp S")]
    [InlineData("ü", "Ü", "U umlaut")]
    [InlineData("ñ", "Ñ", "N tilde")]
    [InlineData("", "°", "degree")]      // a key that prints only with Shift
    public void Word_FromWhatTheKeyPrints(string plain, string shifted, string word) => Assert.Equal(word, KeyWords.Word(plain, shifted));

    [Fact] public void Word_NonLatinLetter_IsNull() => Assert.Null(KeyWords.Word("ф", "Ф"));
    [Fact] public void Word_Nothing_IsNull() => Assert.Null(KeyWords.Word("", ""));

    // the darts' keys line as the mod says it today: a US keyboard renders it word for word
    private const string Darts = "Mod keys: <minus> and <equals>, the target's ring; <brackets>, its number; <comma>, where the oval is; <I> and <K>, the rows.";

    [Fact]
    public void Render_UsKeyboard_IsTodaysLine() =>
        Assert.Equal("Mod keys: minus and equals, the target's ring; the brackets, its number; comma, where the oval is; I and K, the rows.",
                     KeyWords.Render(Darts, Printed("US")));

    [Fact]
    public void Render_Azerty_NamesThePlayersKeys() =>
        Assert.Equal("Mod keys: right parenthesis and equals, the target's ring; circumflex and dollar, its number; semicolon, where the oval is; I and K, the rows.",
                     KeyWords.Render(Darts, Printed("FR")));

    [Fact]
    public void Render_Qwertz_SwapsYAndZ() =>
        Assert.Equal("Z, the description. Sharp S, O umlaut and minus.", KeyWords.Render("<Y>, the description. <Minus>, <semicolon> and <slash>.", Printed("DE")));

    [Fact]
    public void Render_CapitalToken_CapitalizesTheFirstLetter()
    {
        Assert.Equal("Minus, equals and the brackets, the scanner.", KeyWords.Render("<Minus>, <equals> and <brackets>, the scanner.", Printed("US")));
        Assert.Equal("The brackets.", KeyWords.Render("<Brackets>.", Printed("US")));
        Assert.Equal("Circumflex and dollar.", KeyWords.Render("<Brackets>.", Printed("FR")));
    }

    [Theory]
    [InlineData("<Lrbracket>, or Page Up", "Left and right bracket, or Page Up", "Circumflex and dollar, or Page Up")]
    [InlineData("<Lrbrackets>", "Left and right brackets", "Circumflex and dollar")]
    [InlineData("Shift and the <lorrbracket>", "Shift and the left or right bracket", "Shift and the circumflex or dollar")]
    [InlineData("Shift and <abracket>, the first", "Shift and a bracket, the first", "Shift and circumflex or dollar, the first")]
    public void Render_BracketPhrases(string template, string us, string fr)
    {
        Assert.Equal(us, KeyWords.Render(template, Printed("US")));
        Assert.Equal(fr, KeyWords.Render(template, Printed("FR")));
    }

    [Theory]
    [InlineData("brackets")] [InlineData("Lrbracket")] [InlineData("abracket")] [InlineData("Minus")] [InlineData("P")]
    public void IsKnown_Tokens(string token) => Assert.True(KeyWords.IsKnown(token));

    [Theory]
    [InlineData("Minsu")] [InlineData("foo")] [InlineData("p")]
    public void IsKnown_NotTokens(string token) => Assert.False(KeyWords.IsKnown(token));

    // a tutorial page in its own language (database\tutorial\key_words.txt, generated into GameTutorialPages.Words)
    private static readonly Dictionary<string, string> French = new()
    {
        ["pair"] = "les crochets", ["and"] = "et", ["or"] = "ou", ["-"] = "moins", ["="] = "égal", ["/"] = "barre oblique", [")"] = "parenthèse fermante",
        ["^"] = "accent circonflexe", ["$"] = "dollar", [";"] = "point-virgule", ["ù"] = "u accent grave",
    };
    private static readonly Dictionary<string, string> Japanese = new()
    {
        ["space"] = "no", ["pair"] = "角かっこ", ["and"] = "と", ["or"] = "か", ["-"] = "マイナス", ["^"] = "キャレット", ["$"] = "ドル",
    };

    [Fact]
    public void Render_PageLanguage_UsKeyboard() =>
        Assert.Equal("moins et égal, les crochets. Barre oblique le répète.",
                     KeyWords.Render("<minus> et <equals>, <brackets>. <Slash> le répète.", Printed("US"), French));

    [Fact]
    public void Render_PageLanguage_Azerty() =>
        Assert.Equal("parenthèse fermante et égal, accent circonflexe et dollar. M, u accent grave.",
                     KeyWords.Render("<minus> et <equals>, <brackets>. <semicolon>, <apostrophe>.", Printed("FR"), French));

    [Fact]
    public void Render_PageLanguage_JoinsWithoutSpaces() =>
        Assert.Equal("キャレットとドルで選びます", KeyWords.Render("<brackets>で選びます", Printed("FR"), Japanese));

    [Fact]
    public void Render_PageLanguage_MissingWord_IsEnglish() =>
        Assert.Equal("equals", KeyWords.Render("<equals>", Printed("US"), Japanese));

    [Fact]
    public void ForPlayer_UsKeyboard_IsNull_ThePageAsDrawnIsRight() =>
        Assert.Null(KeyWords.ForPlayer("Appuyez sur <slash> pour entendre.", Printed("US"), French));

    [Fact]
    public void ForPlayer_Azerty_SaysTheirKeys() =>
        Assert.Equal("Appuyez sur exclamation mark pour entendre.", KeyWords.ForPlayer("Appuyez sur <slash> pour entendre.", Printed("FR"), French));

    [Fact]
    public void ForPlayer_KeysThatDidNotMove_IsNull() => Assert.Null(KeyWords.ForPlayer("<I> et <K>", Printed("FR"), French));

    // every page of ours that names a mod key, in every language: its tokens are keys (GameTutorialPages, generated by build_tutorial.py)
    [Fact]
    public void TutorialTemplates_EveryTokenIsAKey()
    {
        int pages = 0;
        foreach (var (code, table) in p5r.accessibility.Components.GameTutorialPages.Keyboard)
            foreach (var (where, template) in table)
            {
                pages++;
                Assert.NotEmpty(KeyWords.Tokens(template));
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(template, "<([A-Za-z]+)>"))
                    Assert.True(KeyWords.IsKnown(m.Groups[1].Value), $"{code} {where}: <{m.Groups[1].Value}>");
            }
        Assert.Equal(9 * 27, pages);
    }

    [Fact]
    public void Render_OneBracket() =>
        Assert.Equal("left bracket, right bracket", KeyWords.Render("<lbracket>, <rbracket>", Printed("US")));

    [Fact]
    public void Render_UnknownToken_StaysAsWritten() => Assert.Equal("a <foo> b", KeyWords.Render("a <foo> b", Printed("FR")));

    [Fact]
    public void Render_NonLatinLetter_FallsBackToTheUsName() =>
        Assert.Equal("P", KeyWords.Render("<P>", vk => vk == 0x50 ? ("з", "З") : ("", "")));

    // the mod menu's help names its keys as tokens (said with the player's keys): a misspelt one would be read out as written
    [Fact]
    public void Help_EveryTokenIsAKey()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "help_content.json");
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        int tokens = 0;
        foreach (var group in doc.RootElement.EnumerateObject())
            foreach (var section in group.Value.EnumerateArray())
                foreach (var item in section.GetProperty("items").EnumerateArray())
                    foreach (var field in item.EnumerateObject())
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(field.Value.GetString()!, "<([A-Za-z]+)>"))
                        {
                            Assert.True(KeyWords.IsKnown(m.Groups[1].Value), $"{group.Name}: <{m.Groups[1].Value}> in {field.Value.GetString()}");
                            Assert.NotEqual("controller", group.Name);   // the pad's words name buttons, never keyboard keys
                            tokens++;
                        }
        Assert.True(tokens > 100);
    }

    [Fact]
    public void Tokens_AreFoundInAText() => Assert.Equal(new[] { "minus", "Brackets", "P" }, KeyWords.Tokens("<minus>, <Brackets> or <P> <foo>"));
}
