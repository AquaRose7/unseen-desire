using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

/// <summary>Object descriptions (plan 2026-12-02-object-descriptions.md): a check's look by the area and the check table's name id.</summary>
public class ObjectLooksTests
{
    private static readonly LookTable T = LookTable.Parse(string.Join("\n",
        "001_001#36\tThe statue of a dog.",
        "*#12\tA tall vending machine.",
        "001_003#12\tA red vending machine.",
        "001_001\tThe square."));

    [Fact]
    public void Key_AreaAndId() => Assert.Equal("001_003#12", ObjectLooks.Key(1, 3, 12));

    [Fact]
    public void Object_TheAreasOwnLine() => Assert.Equal(("001_003#12", "A red vending machine."), T.Object(1, 3, 12));

    [Fact]
    public void Object_TheSharedLine_WhenTheAreaHasNone() => Assert.Equal(("*#12", "A tall vending machine."), T.Object(1, 1, 12));

    [Fact]
    public void Object_NoLine_Null() => Assert.Null(T.Object(1, 1, 99));

    [Fact]
    public void Object_SharedLinesAreRealWorldOnly() => Assert.Null(T.Object(151, 1, 12));   // a Palace's check table has its own ids

    [Fact]
    public void Object_NotAPlaceLine() => Assert.Null(T.Object(1, 1, 0));

    // STORY PIECES (piece_looks.txt): a model the story lays out at run time, by the area or anywhere in the real world
    private static readonly LookTable P = LookTable.Parse(string.Join("\n",
        "*+100_001\tA barred cell door glowing blue.",
        "005_001+100_001\tThe arcade's door.",
        "009_002+009_100\tSun shafts."));

    [Fact]
    public void Piece_AreaLineFirst() => Assert.Equal(("005_001+100_001", "The arcade's door."), P.Piece(5, 1, 100, 1));

    [Fact]
    public void Piece_AnywhereLine() => Assert.Equal(("*+100_001", "A barred cell door glowing blue."), P.Piece(1, 3, 100, 1));

    [Fact]
    public void Piece_OtherAreasOwnLine_Null() => Assert.Null(P.Piece(1, 3, 9, 100));

    [Fact]
    public void Piece_NotInAPalace() => Assert.Null(P.Piece(151, 1, 100, 1));

    // live 2026-12-02: the Velvet door standing on Central Street and in Shinjuku read 0x40, 0x41, 0x42, 0x43 at different moments - the
    // low bits are no "this area" mark (the last area's pieces are kept out by keying their lines to the areas that have them); 0x8 hidden
    [Theory]
    [InlineData(0x40UL, true)]
    [InlineData(0x41UL, true)]
    [InlineData(0x42UL, true)]
    [InlineData(0x43UL, true)]
    [InlineData(0x48UL, false)]
    // the city's Halloween / Christmas sets are STATIC layout models the game shows by date (live 2026-12-02: Central Street's M001_043
    // read 0x8 on April 24, 0x0 on October 31) - shown is "not hidden", as the attic's pieces already are
    [InlineData(0x00UL, true)]
    [InlineData(0x08UL, false)]
    public void PieceFlags_ShownIsNotHidden(ulong flags, bool shown) => Assert.Equal(shown, PieceFlags.Shown(flags));
}
