using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// The game's yaw: north = 180, east = 90, south = 0, west = 270 (FLD_CAMERA_GET_YAW and camWork + 0x304).
public class CompassWordsTests
{
    [Theory]
    [InlineData(180f, 0, "north")]
    [InlineData(157.5f, 1, "north north east")]
    [InlineData(135f, 2, "north east")]
    [InlineData(112.5f, 3, "east north east")]
    [InlineData(90f, 4, "east")]
    [InlineData(67.5f, 5, "east south east")]
    [InlineData(45f, 6, "south east")]
    [InlineData(22.5f, 7, "south south east")]
    [InlineData(0f, 8, "south")]
    [InlineData(337.5f, 9, "south south west")]
    [InlineData(315f, 10, "south west")]
    [InlineData(292.5f, 11, "west south west")]
    [InlineData(270f, 12, "west")]
    [InlineData(247.5f, 13, "west north west")]
    [InlineData(225f, 14, "north west")]
    [InlineData(202.5f, 15, "north north west")]
    public void Wind16_Names(float yaw, int wind, string name)
    {
        Assert.Equal(wind, CompassWords.Wind16(yaw));
        Assert.Equal(name, CompassWords.Name16(wind));
    }

    [Theory]
    [InlineData(191.2f, 0)] [InlineData(191.3f, 15)]           // north spans 168.75 .. 191.25
    [InlineData(-180f, 0)] [InlineData(540f, 0)] [InlineData(-90f, 12)]
    public void Wind16_Boundaries_AndWrap(float yaw, int wind) => Assert.Equal(wind, CompassWords.Wind16(yaw));

    [Theory]
    [InlineData(180f, 1, 90f)]       // north, turn right -> east
    [InlineData(150f, 1, 90f)]       // north-north-east-ish (bearing 30), right -> east
    [InlineData(150f, -1, 180f)]     // ... left -> north
    [InlineData(180f, -1, 270f)]     // north, left -> west
    [InlineData(91f, 1, 0f)]         // just short of east (bearing 89): right -> south, not east again
    public void NextQuarter(float yaw, int dir, float expectYaw) => Assert.Equal(expectYaw, CompassWords.NextQuarterYaw(yaw, dir), 3);

    // The map cursor's "ahead": the camera's yaw as the nearest of the 8 compass points, a bearing (Haru, 2026-10-18: "it still
    // doesn't move with the camera facing").
    [Theory]
    [InlineData(180f, 0f)] [InlineData(90f, 90f)] [InlineData(0f, 180f)] [InlineData(-90f, 270f)]   // held north / east / south / west
    [InlineData(12.2f, 180f)]       // the camera left a little off south
    [InlineData(-170f, 0f)]         // bearing 350: north, not 360
    [InlineData(140f, 45f)]         // bearing 40: north east
    public void Bearing8(float yaw, float bearing) => Assert.Equal(bearing, CompassWords.Bearing8(yaw), 3);
}
