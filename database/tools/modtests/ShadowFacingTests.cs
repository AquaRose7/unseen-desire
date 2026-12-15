using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class ShadowFacingTests
{
    // a Shadow at the origin; Joker 5 m to the north (-Z)
    [Theory]
    [InlineData(0f, -1f, "facing you")]          // looking north, at Joker
    [InlineData(0.6f, -0.8f, "facing you")]      // 37 degrees off
    [InlineData(0f, 1f, "facing away")]          // looking south
    [InlineData(1f, 0f, "facing sideways")]      // looking east
    [InlineData(-0.7f, 0.7f, "facing away")]     // 135 degrees off
    public void Words(float fx, float fz, string expect) => Assert.Equal(expect, ShadowFacing.Words(0, 0, fx, fz, 0, -500));

    [Fact] public void UnknownFacing_IsNull() => Assert.Null(ShadowFacing.Words(0, 0, 0, 0, 0, -500));
    [Fact] public void OnTopOfJoker_IsNull() => Assert.Null(ShadowFacing.Words(0, 0, 0, -1, 0, -10));

    [Fact] public void FacingYou_True() => Assert.True(ShadowFacing.IsFacingYou(0, 0, 0, -1, 0, -500));
    [Fact] public void FacingSideways_NotFacingYou() => Assert.False(ShadowFacing.IsFacingYou(0, 0, 1, 0, 0, -500));

    // P4G's shipped radar: the Shadow's own sound, pitched up x1.35 while it sees / chases you
    [Fact]
    public void PitchUp_RaisesTheFrequency_AndShortensTheSound()
    {
        var tone = new float[44100];
        for (int i = 0; i < tone.Length; i++) tone[i] = MathF.Sin(2f * MathF.PI * 200f * i / 44100f);
        var up = ShadowFacing.PitchUp(tone, 1.35f);
        Assert.InRange(up.Length, 32660, 32680);                       // 44100 / 1.35
        int crossings = 0;
        for (int i = 1; i < up.Length; i++) if (up[i - 1] < 0 && up[i] >= 0) crossings++;
        Assert.InRange(crossings * 44100f / up.Length, 265f, 275f);  // 200 Hz x 1.35 = 270 Hz
        Assert.True(up.Max(MathF.Abs) <= 1.0001f);
    }

    [Fact] public void PitchUp_EmptyStaysEmpty() => Assert.Empty(ShadowFacing.PitchUp(Array.Empty<float>(), 1.35f));

    private static bool Run(ShadowFacing.Chase c, Func<long, (float d, bool facing)> at, long untilMs)
    {
        bool last = false;
        for (long t = 0; t <= untilMs; t += 100) { var (d, f) = at(t); last = c.Update(3, t, d, f); }
        return last;
    }

    [Fact] public void Chase_FacingAndClosingIn() => Assert.True(Run(new(), t => (2000 - t * 0.2f, true), 1200));      // 2 m a second
    [Fact] public void Chase_FacingButStanding() => Assert.False(Run(new(), t => (1500, true), 2000));
    [Fact] public void Chase_ClosingButFacingAway() => Assert.False(Run(new(), t => (2000 - t * 0.2f, false), 1200));
    [Fact] public void Chase_SlowWalkTowardYou_IsNot() => Assert.False(Run(new(), t => (2000 - t * 0.05f, true), 2000)); // 0.5 m a second

    [Fact]
    public void Chase_EndsAMomentAfterItStops()
    {
        var c = new ShadowFacing.Chase();
        Assert.True(Run(c, t => (2000 - t * 0.2f, true), 1200));      // then it stands at 1760
        bool still = true; long t = 1300;
        for (; t <= 4000 && still; t += 100) still = c.Update(3, t, 1760, true);
        Assert.InRange(t, 2600, 3400);                     // held ~1.5 s after the closing stops, then off
    }
}
