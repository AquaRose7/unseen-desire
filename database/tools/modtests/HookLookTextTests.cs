using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

public class HookLookTextTests
{
    private const string Rows =
        "# id\tfield\tanchor id\ttext\n" +
        "202\tF153_009\tFA5C\t{player} swings out over the treasure hall.\n" +
        "203\tF153_009\tFA5F\t{player} swings back across the hall the other way.\r\n" +
        "501\tF156_004\tFA0B\t{player} hooks a hovering drone.\n" +
        "bad line\n" +
        "7\tF151_006\tnot hex\tnever read\n";

    [Fact]
    public void Parse_ReadsRowsAndSkipsTheRest()
    {
        var t = HookLookText.Parse(Rows);
        Assert.Equal(3, t.Count);
        Assert.Equal((ushort)0xFA5F, t[1].Anchor);
        Assert.Equal("{player} swings back across the hall the other way.", t[1].Text);
    }

    [Fact]
    public void Find_TwoHooksOnOneAnchorSpot_TheZonesAnchorIdPicksTheRightOne()
    {
        // 202 and 203 share their anchor's place: the game keeps two anchor rows there, and each zone names its own (FBN block 26 + 0x08)
        var t = HookLookText.Parse(Rows);
        Assert.Equal(202, HookLookText.Find(t, "F153_009", 0xFA5C)?.Id);
        Assert.Equal(203, HookLookText.Find(t, "F153_009", 0xFA5F)?.Id);
    }

    [Fact]
    public void Find_NullForAnotherFieldOrANormalHook()
    {
        var t = HookLookText.Parse(Rows);
        Assert.Null(HookLookText.Find(t, "F153_002", 0xFA0B));     // the same id in another field: Madarame's 201 has no row here
        Assert.Null(HookLookText.Find(t, "F153_009", 0xFA5B));     // a normal hook of the field
    }
}
