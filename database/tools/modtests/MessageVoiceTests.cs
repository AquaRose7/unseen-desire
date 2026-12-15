using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// Voice mode silences only VOICED lines (Haru, 2026-10-19: popups like load and save went silent with dialogue reading off;
// 2026-10-20: "the protagonist and the silent text still don't read"). A voiced message holds the voice-play function F7 61
// (table 3, function 1, six 2-byte arguments, each byte + 1) with a cue (argument 4) that is not 0, from a bank (argument 2)
// that is not the single-word grunts (2).
public class MessageVoiceTests
{
    // "Sign here." from E101_001.BMD: func_0_5(65278), func_2_1(), vp(6,0,0,25,6,0), the text, a newline, func_1_2(55)
    private static readonly byte[] Voiced = Convert.FromHexString(
        "F205FFFF" + "F141" + "F761" + "070101010101" + "1A0107010101" + "5369676E20686572652E" + "0A" + "F2223801" + "00");

    private static byte[] Vp(string args) => Convert.FromHexString("F141" + "F761" + args + "4869" + "00");

    [Fact]
    public void AVoicedLine_HasTheVoiceFunction() => Assert.True(MessageVoice.HasVoice(Voiced));

    [Fact]
    public void ASystemLine_HasNone()
        => Assert.False(MessageVoice.HasVoice(Convert.FromHexString("F205FFFF" + "F141" + "46696C652066696E6973686564206C6F6164696E672E" + "00")));

    [Fact]
    public void ALetterA_AfterAGlyph_IsNotAFunction()
        // a two-byte glyph (0x81 0xF7) followed by the letter "a" (0x61): the glyph's second byte must not start a function
        => Assert.False(MessageVoice.HasVoice(new byte[] { 0x81, 0xF7, 0x61, 0x62, 0x00 }));

    [Fact]
    public void ArgumentBytes_AreSkipped()
        // func_0_5 whose argument bytes are F7 61: still not a voice
        => Assert.False(MessageVoice.HasVoice(new byte[] { 0xF2, 0x05, 0xF7, 0x61, 0x41, 0x00 }));

    [Fact]
    public void AThought_CueZero_IsNotVoiced()
        // Joker's thought: vp(1,0,0,0,0,0) and vp(8,2,65535,0,0,0) — the cue 0 plays nothing
        => Assert.False(MessageVoice.HasVoice(Vp("020101010101" + "010101010101")) || MessageVoice.HasVoice(Vp("090103010000" + "010101010101")));

    [Fact]
    public void AGrunt_FromTheSingleWordBank_IsNotVoiced()
        // a passer-by's chatter: vp(9,2,65535,45401,0,0) — a 0.9 s murmur from VOICE_SINGLEWORD, not the line
        => Assert.False(MessageVoice.HasVoice(Vp("0A0103010000" + "5AB201010101")));

    [Fact]
    public void TheApril9Officer_IsNotVoiced()
        // vp(8,2,1,0,850,0) on every one of his lines: cue 0
        => Assert.False(MessageVoice.HasVoice(Vp("090103010201" + "010153040101")));

    [Fact]
    public void ACueTheScenesBankLacks_IsNotVoiced()
    {
        Assert.False(MessageVoice.HasVoice(Voiced, cue => cue == 25));
        Assert.True(MessageVoice.HasVoice(Voiced, cue => cue == 26));
    }

    // Madarame's painting line (FHIT_153_007): vp(8,1,65535,31,0,0) — the Palace bank's D02_BOSS_031, 1.6 s under the whole line
    private static readonly byte[] PalaceBark = Vp("090102010000" + "200101010101");

    [Fact]
    public void APalaceBossBark_UnderALongLine_IsNotVoiced()
    {
        Assert.True(MessageVoice.HasVoice(PalaceBark));                                       // no list: voiced, as before
        Assert.False(MessageVoice.HasVoice(PalaceBark, palaceCueShort: cue => cue == 31));     // the field's list names it
        Assert.True(MessageVoice.HasVoice(PalaceBark, palaceCueShort: cue => cue == 30));
        // the Palace list never touches a scene's bank-0 cue
        Assert.True(MessageVoice.HasVoice(Voiced, palaceCueShort: cue => cue == 25));
    }

    [Fact]
    public void ThePalaceList_ParsesFieldsAndCues()
    {
        var map = MessageVoice.ParsePalaceUnvoiced("# comment\nF153 30 31 33\r\nF154 36\nE108_001 *\nF15 1\nF155\n");
        Assert.Equal(2, map.Count);
        Assert.Equal(new HashSet<int> { 30, 31, 33 }, map[153]);
        Assert.Equal(new HashSet<int> { 36 }, map[154]);
    }

    [Fact]
    public void TheShippedPalaceList_HasMadaramesPaintingLines()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "gamedata", "palace_unvoiced.txt");
        if (!File.Exists(path)) return;
        var map = MessageVoice.ParsePalaceUnvoiced(File.ReadAllText(path));
        Assert.True(map.TryGetValue(153, out var cues) && cues.IsSupersetOf(new[] { 30, 31, 33, 35, 44 }));
    }

    [Fact]
    public void TheSceneList_ParsesWholeScenesAndCues()
    {
        var map = MessageVoice.ParseUnvoiced("# comment\nE108_001 *\r\nE450_101 38 39\n\nbad line\n");
        Assert.Equal(2, map.Count);
        Assert.Null(map[(108, 1)]);
        Assert.Equal(new HashSet<int> { 38, 39 }, map[(450, 101)]);
    }

    [Fact]
    public void TheRealFile_SignHereIsVoiced()
    {
        const string path = @"D:\P5R_Extracted\EN\EVENT_DATA\MESSAGE\E100\E101_001.BMD";
        if (!File.Exists(path)) return;
        var d = File.ReadAllBytes(path);
        Assert.True(MessageVoice.HasVoice(d.AsSpan(d.AsSpan().IndexOf("Sign here"u8) - 20, 40)));
    }

    // Mishima's Shadow (E718_071; Haru, 2026-11-15: "its lines aren't voiced but the mod doesn't read them"): a message opens on a voiced
    // page and goes on in pages whose own vp has cue 0 - each page is judged by its own token; a page with none leaves it to the message
    [Fact]
    public void APage_IsJudgedByItsOwnToken()
    {
        Assert.True(MessageVoice.PageVoice(Voiced));
        Assert.False(MessageVoice.PageVoice(Vp("090101010101" + "010101010101")));    // vp(8,0,0,0,0,0): the cue-0 page after a voiced one
        Assert.Null(MessageVoice.PageVoice(Convert.FromHexString("F205FFFF" + "F141" + "4869" + "00")));   // no vp: the message decides
    }

    [Theory]
    [InlineData("Wh-Who are you!?", true)]                  // cue 1, a 0.9 s clip
    [InlineData("Could you be... the Phantom", false)]      // cue 0
    [InlineData("This is all your fault...", true)]         // cue 3
    [InlineData("Before you came along, I knew my", false)] // cue 0
    [InlineData("I had accepted that I was", false)]        // cue 0
    public void MishimasShadow_PageByPage(string line, bool voiced)
    {
        const string path = @"D:\P5R_Extracted\EN\EVENT_DATA\MESSAGE\E700\E718_071.BMD";
        if (!File.Exists(path)) return;
        var d = File.ReadAllBytes(path);
        int at = d.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(line));
        Assert.True(at >= 14);
        Assert.Equal(voiced, MessageVoice.PageVoice(d.AsSpan(at - 14, 14 + line.Length)));
    }

    // Haru's April 9 walk (2026-10-20 log): the lines the game showed with no voice, and one it voices
    [Theory]
    [InlineData(@"EN\FIELD\INIT\FINI_009_002.BF", "Starting today, ", false)]
    [InlineData(@"EN\FIELD\HIT\FHIT_009_002_00.BF", "The nameplate here", false)]
    [InlineData(@"EN\FIELD\NPC\FNPC009_002_00.BF", "The police are so lazy", false)]
    [InlineData(@"EN\FIELD\KF_EVENT\NPC\ENPC104_102_00.BF", "What was that?", false)]
    [InlineData(@"EN\EVENT_DATA\MESSAGE\E100\E105_001.BMD", "How frightening.", true)]
    public void TheRealFiles(string file, string line, bool voiced)
    {
        string path = Path.Combine(@"D:\P5R_Extracted", file);
        if (!File.Exists(path)) return;
        var d = File.ReadAllBytes(path);
        int at = d.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(line));
        Assert.True(at >= 14);
        Assert.Equal(voiced, MessageVoice.HasVoice(d.AsSpan(at - 14, 14 + line.Length)));
    }
}
