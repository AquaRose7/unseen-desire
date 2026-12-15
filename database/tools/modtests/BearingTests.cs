using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// The game's yaw: 0 = looking along +Z, 90 = along +X; the map's north is -Z, so a camera looking north has yaw 180.
public class BearingTests
{
    private const float North = 180f;

    [Fact] public void Bearing_North_IsAhead() => Assert.Equal(0f, Bearing.Of(North, 0, 0, -500).azimuthDeg, 2);
    [Fact] public void Bearing_East_IsRight() => Assert.Equal(90f, Bearing.Of(North, 500, 0, 0).azimuthDeg, 2);
    [Fact] public void Bearing_South_IsBehind() => Assert.Equal(180f, Bearing.Of(North, 0, 0, 500).azimuthDeg, 2);
    [Fact] public void Bearing_West_IsLeft() => Assert.Equal(270f, Bearing.Of(North, -500, 0, 0).azimuthDeg, 2);

    [Fact]
    public void Bearing_TurnsWithTheCamera()                       // camera looking east (yaw 90): a target to the north is on the left
        => Assert.Equal(270f, Bearing.Of(90f, 0, 0, -500).azimuthDeg, 2);

    [Fact]
    public void Bearing_Above()                                    // 4 m up, 4 m away: the first metre of height is "level" (soft)
        => Assert.Equal(MathF.Atan2(300, 400) * 180f / MathF.PI, Bearing.Of(North, 0, 400, -400).elevationDeg, 2);

    [Fact] public void Bearing_SmallRise_IsLevel() => Assert.Equal(0f, Bearing.Of(North, 0, 80, -300).elevationDeg, 3);
    [Fact] public void Bearing_Below() => Assert.True(Bearing.Of(North, 0, -400, -400).elevationDeg < -30f);
    [Fact] public void Bearing_StraightDown_IsClamped() => Assert.Equal(-60f, Bearing.Of(North, 0, -900, -10).elevationDeg, 2);

    // Bearing.Shape: darkvision's two cues (2026-11-26). Off = the angle as it is; each keeps the half (ahead / behind).
    [Theory]
    [InlineData(0f)] [InlineData(30f)] [InlineData(90f)] [InlineData(150f)] [InlineData(200f)] [InlineData(300f)]
    public void Shape_BothOff_IsTheAngle(float az) => Assert.Equal(az, Bearing.Shape(az, 50f, false, false), 3);

    [Fact]
    public void Shape_NearGlide_FarSourceUnchanged() => Assert.Equal(60f, Bearing.Shape(60f, 500f, true, false), 3);

    [Fact]
    public void Shape_NearGlide_ASpotBesideYou_StaysNearTheMiddle()
    {
        // 30 cm away, 70 degrees right: the angle would be 70; inside 150 cm it is 30 / 150 of the sideways part
        float az = Bearing.Shape(70f, 30f, true, false);
        Assert.InRange(az, 9f, 13f);
        float back = Bearing.Shape(110f, 30f, true, false);   // just behind: the same sideways part, still behind
        Assert.InRange(back, 167f, 171f);
    }

    [Fact]
    public void Shape_SharpCentre_PullsASmallOffsetOut_KeepsTheEnds()
    {
        Assert.True(Bearing.Shape(5f, 500f, false, true) > 7f);
        Assert.True(Bearing.Shape(355f, 500f, false, true) < 353f);   // left is mirrored
        Assert.Equal(0f, Bearing.Shape(0f, 500f, false, true), 3);
        Assert.Equal(90f, Bearing.Shape(90f, 500f, false, true), 2);
        Assert.Equal(180f, Bearing.Shape(180f, 500f, false, true), 2);
        Assert.InRange(Bearing.Shape(175f, 500f, false, true), 150f, 173f);   // behind: pulled out the same way, still behind
    }

    // the cues are always on (Haru, 2026-11-27): a spot 30 cm to the east and a little ahead glides near the middle, a far one keeps
    // its angle. (Exactly abeam and close, front or back is a rounding: the spot is passing from one to the other.)
    [Fact]
    public void Source_AlwaysShapes()
    {
        Assert.InRange(Bearing.Source(North, 30, 0, -10).azimuthDeg, 10f, 30f);
        Assert.Equal(90f, Bearing.Source(North, 900, 0, 0).azimuthDeg, 2);
    }

    [Fact]
    public void Shape_NaN_StaysNaN() => Assert.True(float.IsNaN(Bearing.Shape(float.NaN, 10f, true, true)));
}
