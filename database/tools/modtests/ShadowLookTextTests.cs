using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

public class ShadowLookTextTests
{
    private static string Shipped() => File.ReadAllText(Path.Combine(TestPaths.Repo, "database", "gamedata", "shadow_looks.txt"));

    [Fact]
    public void Parse_NameAndLook_ByModel()
    {
        var t = ShadowLookTable.Parse("# a comment\r\nSYM510\tknight Shadow\tA knight.\r\nSYM200\tReaper\t\r\n");
        Assert.Equal(2, t.Count);
        Assert.Equal("knight Shadow", t.Name(510));
        Assert.Equal("A knight.", t.Look(510));
        Assert.Equal("Reaper", t.Name(200));
        Assert.Null(t.Look(200));          // no look written: silent, not an empty line
        Assert.Null(t.Name(999));
    }

    [Fact]
    public void Parse_BadLines_Skipped()
    {
        var t = ShadowLookTable.Parse("SYMxx\tname\tlook\nPS0001\tname\tlook\nSYM5\t\tlook\nSYM6\tonly a name\n");
        Assert.Equal(0, t.Count);
    }

    [Fact]
    public void Shipped_EveryModelNamed_NoEyeColourInAName()
    {
        // the Third Eye's colour goes before the name (Haru, 2026-11-27): "Red red guard" must never happen
        var t = ShadowLookTable.Parse(Shipped());
        Assert.Equal(34, t.Count);
        foreach (int m in new[] { 100, 200, 510, 511, 530, 531, 533, 540, 541, 543, 550, 551, 553, 560, 561, 563, 570, 571, 572, 573,
                                  590, 591, 592, 600, 603, 610, 613, 620, 621, 622, 623, 625, 900, 901 })
        {
            string? name = t.Name(m);
            Assert.False(string.IsNullOrEmpty(name), $"SYM{m}");
            Assert.NotNull(t.Look(m));
            foreach (string w in name!.Split(' '))
                Assert.DoesNotContain(w.ToLowerInvariant(), new[] { "blue", "green", "yellow", "red" });
        }
        Assert.Equal("Reaper", t.Name(200));
    }
}
