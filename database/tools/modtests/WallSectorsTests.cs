using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// Voice order as WallTones: 0 ahead, 1 behind, 2 left, 3 right — the quarters the doors and stairs are sorted into.
public class WallSectorsTests
{
    [Theory]
    [InlineData(0f, 0)] [InlineData(44.9f, 0)] [InlineData(45f, 3)] [InlineData(134.9f, 3)] [InlineData(135f, 1)]
    [InlineData(224.9f, 1)] [InlineData(225f, 2)] [InlineData(314.9f, 2)] [InlineData(315f, 0)] [InlineData(-10f, 0)] [InlineData(370f, 0)]
    public void Quarter_Boundaries(float az, int voice) => Assert.Equal(voice, WallSectors.QuarterOf(az));
}
