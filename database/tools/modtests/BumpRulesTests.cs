using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class BumpRulesTests
{
    [Theory]
    [InlineData(1f, 0f, 0f)] [InlineData(0f, 1f, 90f)] [InlineData(-1f, 0f, 180f)] [InlineData(0f, -1f, 270f)] [InlineData(1f, 1f, 45f)]
    public void AzimuthOf(float forward, float right, float az) => Assert.Equal(az, BumpRules.AzimuthOf(forward, right), 2);

    // a wall within reach in the push direction unless said otherwise; the push direction (degrees) constant unless said
    private static int Bumps(Func<long, (bool push, Vector2 pos)> at, long untilMs, Func<long, float>? dir = null, bool wallNear = true)
    {
        var d = new BumpRules.Stuck();
        int n = 0;
        for (long t = 0; t <= untilMs; t += 40) { var (push, pos) = at(t); if (d.Update(t, push, pos, dir?.Invoke(t) ?? 0f, wallNear)) n++; }
        return n;
    }

    [Fact]
    public void PushingIntoAWall_BumpsAfterAMoment_ThenEvery700Ms()
        => Assert.Equal(3, Bumps(t => (true, Vector2.Zero), 1600));          // at ~160, ~860, ~1560 ms

    [Fact]
    public void Reversing_InTheOpen_DoesNotBump()
        // Haru: walking one way, then turning back — Joker turns on the spot for a moment before he moves again
        => Assert.Equal(0, Bumps(t => (true, new Vector2(t < 600 ? t * 0.3f : t < 950 ? 180f : 180f - (t - 950) * 0.3f, 0)), 1600,
                                 dir: t => t < 600 ? 90f : 270f, wallNear: false));

    [Fact]
    public void TurningKeys_RestartTheWait()
        // right, then left 120 ms later, then right again: no single direction is pushed 160 ms against a wall
        => Assert.Equal(0, Bumps(t => (true, Vector2.Zero), 360, dir: t => t < 120 ? 90f : t < 240 ? 270f : 90f));

    [Fact]
    public void Blocked_AwayFromAnyWall_BumpsLater()
        // furniture or a person the walk map does not know: a bump once the push has stalled FreePushMs, not at 160
    {
        Assert.Equal(0, Bumps(t => (true, Vector2.Zero), BumpRules.FreePushMs - 40, wallNear: false));
        Assert.Equal(1, Bumps(t => (true, Vector2.Zero), BumpRules.FreePushMs + 40, wallNear: false));
    }

    [Fact]
    public void Walking_NeverBumps()
        => Assert.Equal(0, Bumps(t => (true, new Vector2(t * 0.3f, 0)), 2000)); // 300 cm a second

    [Fact]
    public void StandingStill_NeverBumps() => Assert.Equal(0, Bumps(t => (false, Vector2.Zero), 2000));

    [Fact]
    public void StartingToWalk_DoesNotBump()
        => Assert.Equal(0, Bumps(t => (true, new Vector2(t < 80 ? 0 : (t - 80) * 0.3f, 0)), 1000));   // 80 ms to get going

    [Fact]
    public void WalkingThenStopped_BumpsWhenTheWallComes()
        => Assert.Equal(1, Bumps(t => (true, new Vector2(MathF.Min(t, 500) * 0.3f, 0)), 1000));   // blocked from 500 ms on
}
