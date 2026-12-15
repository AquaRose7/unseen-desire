using p5r.accessibility.Input;
using Xunit;

namespace modtests;

/// <summary>THE GAME'S STICK DEAD ZONE (FUN_1401ECFE0, `C:\p5r_re\scripts\stick_deadzone_1113.out`; the stick walk's night, 2026-11-13): PER AXIS,
/// under 7849 a part is zero and above it shifts down by 7849, then the whole is clamped to a circle. A diagonal push at the walk's 55 % lost its
/// smaller part — 45 degrees walked as 19, 29 as 0, 61 as 92 (live) — so every correction back onto the route failed. The fed stick adds the dead
/// zone back to each part: what the game ends up with points where the push points, and a straight push is what it always was.</summary>
public class StickDeadZoneTests
{
    private const int D = 7849, Max = 32767;

    /// <summary>The game's function, copied (x and y in -1 … 1), then the field's second per-axis dead zone as measured
    /// (<see cref="StickFeed.SecondDeadZone"/>): the stick as the walk uses it.</summary>
    private static (float X, float Y) Game(short lx, short ly)
    {
        int range = Max - D;
        int x = lx > -D && lx < D ? 0 : lx < 1 ? lx + D : lx - D;
        int y = ly > -D && ly < D ? 0 : ly < 1 ? ly + D : ly - D;
        int sq = x * x + y * y;
        if (range * range < sq) { int len = (int)MathF.Sqrt(sq); x = x * range / len; y = y * range / len; }
        static float Second(float v) => MathF.Abs(v) <= StickFeed.SecondDeadZone ? 0f : v - MathF.Sign(v) * StickFeed.SecondDeadZone;
        return (Second(x / (float)range), Second(y / (float)range));
    }

    private static float Deg(float x, float y) => MathF.Atan2(x, y) * 180f / MathF.PI;

    [Theory]
    [InlineData(0.39f, 0.39f)]      // 45 degrees at the walk's strength: walked as 19 before
    [InlineData(0.27f, 0.48f)]      // 29: walked straight ahead
    [InlineData(0.48f, 0.27f)]      // 61: walked straight right
    [InlineData(0.16f, 0.53f)]      // 17: walked straight ahead
    [InlineData(-0.38f, 0.40f)]
    [InlineData(0.30f, -0.95f)]     // the car's full push, 18 degrees off straight back
    public void TheGameWalksTheWayThePushPoints(float right, float ahead)
    {
        var (x, y) = StickFeed.RawFor(right, ahead);
        var (gx, gy) = Game(x, y);
        Assert.InRange(Deg(gx, gy) - Deg(right, ahead), -1.5f, 1.5f);
    }

    [Theory]
    [InlineData(0f, 0.55f)]
    [InlineData(-0.55f, 0f)]
    [InlineData(0f, 1f)]
    public void AStraightPushIsWhatItWas(float right, float ahead)
    {
        var (x, y) = StickFeed.RawFor(right, ahead);
        Assert.Equal((short)Math.Round(right * 32767f), x);
        Assert.Equal((short)Math.Round(ahead * 32767f), y);
    }

    [Fact]
    public void ADiagonalWalksAsFastAsAStraightPush()
    {
        // the game's own speed comes from the length it ends up with: a straight 55 % and a diagonal 55 % must give the same (walk, not run)
        var (sx, sy) = StickFeed.RawFor(0f, 0.55f);
        var (dx, dy) = StickFeed.RawFor(0.39f, 0.39f);
        var s = Game(sx, sy); var d = Game(dx, dy);
        Assert.InRange(MathF.Sqrt(d.X * d.X + d.Y * d.Y) - MathF.Sqrt(s.X * s.X + s.Y * s.Y), -0.02f, 0.02f);
    }

    [Fact]
    public void UnderTheDeadZoneIsNoPush() => Assert.Equal(((short)0, (short)0), StickFeed.RawFor(0.1f, 0.1f));
}
