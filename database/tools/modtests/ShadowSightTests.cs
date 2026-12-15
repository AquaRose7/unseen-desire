using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class ShadowSightTests
{
    /// <summary>Joker <paramref name="distCm"/> from a Shadow facing +z, <paramref name="angleDeg"/> off its forward (to its right), dy up.</summary>
    private static (float dx, float dy, float dz) At(float distCm, float angleDeg, float dy = 0f)
    {
        float a = angleDeg * MathF.PI / 180f;
        return (distCm * MathF.Sin(a), dy, distCm * MathF.Cos(a));
    }

    [Fact]
    public void Range_DashAndWeak()
    {
        Assert.Equal(1.5f, ShadowSight.Range(true, false, 150, 15, 15, 10));
        Assert.Equal(1f, ShadowSight.Range(true, true, 150, 15, 15, 10));      // Stealth Dash
        Assert.Equal(0.5f, ShadowSight.Range(false, false, 150, 25, 15, 10));  // 10 levels below
        Assert.Equal(0.75f, ShadowSight.Range(true, false, 150, 25, 15, 10));
    }

    [Fact]
    public void Scaled_ClampsTheAngle()
    {
        var z = ShadowSight.Scaled(new SightZone(1000, 320, 200), 1.5f, 1f, 1.5f);
        Assert.Equal(360f, z.AngleDeg);
        Assert.Equal(1500f, z.DistCm);
        Assert.Equal(300f, z.HeightCm);
    }

    [Fact] // live: struck from 174 - 176° at 49 % -> "Ambush!"
    public void StrikeFromBehind_Ambushes()
    {
        var (dx, _, dz) = At(300, 176);
        Assert.True(ShadowSight.StrikeAmbushes(0f, 1f, dx, dz, 270f, anySide: false));
        (dx, _, dz) = At(300, 120);
        Assert.False(ShadowSight.StrikeAmbushes(0f, 1f, dx, dz, 270f, anySide: false));
        Assert.True(ShadowSight.StrikeAmbushes(0f, 1f, dx, dz, 270f, anySide: true));   // 0 % or Legendary Scoop
    }

    [Fact]
    public void ChainesHook_AheadInTheBand_NotFacingHim()
    {
        // Joker faces +z; the Shadow 8 m ahead
        Assert.True(ShadowSight.HookReach(0f, 1f, 0f, 0f, 800f, 0f, 1f, 400, 1500, 200, 270));   // it faces away
        Assert.True(ShadowSight.HookReach(0f, 1f, 0f, 0f, 800f, 1f, 0f, 400, 1500, 200, 270));   // sideways
        Assert.False(ShadowSight.HookReach(0f, 1f, 0f, 0f, 800f, 0f, -1f, 400, 1500, 200, 270)); // it faces him
        Assert.False(ShadowSight.HookReach(0f, 1f, 0f, 0f, 300f, 0f, 1f, 400, 1500, 200, 270));  // too near
        Assert.False(ShadowSight.HookReach(0f, 1f, 250f, 0f, 800f, 0f, 1f, 400, 1500, 200, 270)); // off the line
        Assert.False(ShadowSight.HookReach(0f, 1f, 0f, 250f, 800f, 0f, 1f, 400, 1500, 200, 270)); // 2.5 m up
    }

    [Fact]
    public void AngleOff_FrontAndBack()
    {
        Assert.Equal(0f, ShadowSight.AngleOff(0f, 1f, 0f, 5f), 3);
        Assert.Equal(180f, ShadowSight.AngleOff(0f, 1f, 0f, -5f), 3);
        Assert.Equal(90f, ShadowSight.AngleOff(0f, 1f, 5f, 0f), 3);
    }
}
