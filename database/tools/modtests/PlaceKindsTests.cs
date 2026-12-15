using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>A place's kind by its NAME ID in FLDPLACENAME (the same row in all nine languages): outdoors, open ground (paths), a street
/// name. Until 2026-12-15 the English words were tested on the name in the game's language - nothing was outdoors in the other eight.</summary>
public class PlaceKindsTests
{
    // ids from the English table (database\tools\outdoor_fields.py): 4 Shibuya, 48 Inside, 56 Underground Walkway, 57 Central Street,
    // 59 Miyashita Park, 151 Waikiki Beach (F012_026), 129 Planetarium
    [Fact]
    public void TheBeachIsOutdoorsAndOpenGround()
    {
        Assert.True(PlaceKinds.Outdoor(0, 151));
        Assert.True(PlaceKinds.Paths(0, 151));
    }

    [Fact]
    public void AStreetIsOutdoorsAndNoOpenGround()
    {
        Assert.True(PlaceKinds.Outdoor(4, 57));
        Assert.False(PlaceKinds.Paths(4, 57));
        Assert.True(PlaceKinds.NamesStreet(57));
    }

    [Fact]
    public void AParkIsOpenGroundAndNamesNoStreet()
    {
        Assert.True(PlaceKinds.Paths(4, 59));
        Assert.False(PlaceKinds.NamesStreet(59));
    }

    [Fact]
    public void IndoorsIsNeither()
    {
        Assert.False(PlaceKinds.Outdoor(4, 56));
        Assert.False(PlaceKinds.Outdoor(0, 48));
        Assert.False(PlaceKinds.Paths(0, 48));
    }

    [Fact]
    public void NoNameIsNeither()
    {
        Assert.False(PlaceKinds.Outdoor(0, 0));
        Assert.False(PlaceKinds.Paths(0, 0));
        Assert.False(PlaceKinds.NamesStreet(0));
    }
}
