using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// A street in words for Shift + slash outdoors (Haru's list, 2026-10-18: streets described, full on Shift + slash).
public class StreetWordsTests
{
    [Fact]
    public void Street_LengthAxisPlacesAndWays()
        => Assert.Equal("Leblanc street, 40 meters, north to south. On it: Café Leblanc, east; Yongen-Jaya Station, north. Ways on: north and south.",
                        StreetWords.Line("Leblanc street", 40f, 0f,
                                         new StreetWords.Spot[] { new("Café Leblanc", 300, 0), new("Yongen-Jaya Station", 0, -1500) },
                                         new (float, float)[] { (0, 2000), (0, -2000) }));

    [Fact]
    public void DeadEnd_OneWayOn()
        => Assert.Equal("Bathhouse alley, dead end, 15 meters, east to west. Ways on: west.",
                        StreetWords.Line("Bathhouse alley, dead end", 15f, 90f, System.Array.Empty<StreetWords.Spot>(), new (float, float)[] { (-900, 0) }));

    [Fact]
    public void Short_IsTheNameAlone() => Assert.Equal("Crossing: north, east, south.", StreetWords.Line("crossing: north, east, south", 3f, 0f,
        System.Array.Empty<StreetWords.Spot>(), System.Array.Empty<(float, float)>()));

    [Fact]
    public void SamePlaceTwice_IsSaidOnce()
        => Assert.Equal("Station street, 60 meters, east to west. On it: Yongen-Jaya Station, west.",
                        StreetWords.Line("Station street", 60f, 90f,
                                         new StreetWords.Spot[] { new("Yongen-Jaya Station", -900, 0), new("Yongen-Jaya Station", -950, 50) },
                                         System.Array.Empty<(float, float)>()));
}
