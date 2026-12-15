using p5r.accessibility.Components.Battle;
using Xunit;

namespace modtests;

public class AllOutFinishTests
{
    // HP at the choice → at the pose flag: 0 = dead, -1 = a unit that no longer reads

    [Fact]
    public void FatalAllOut_LeavesTheHpUntouched_IsTheFinish()
    {
        // Haru's Palace run, 2026-10-28: two Bicorns at 34 and 35, three Pixies at 158 — the same at the flag, results next
        Assert.True(AllOutFinish.IsFinish(new[] { 34, 35 }, new[] { 34, 35 }));
        Assert.True(AllOutFinish.IsFinish(new[] { 158, 158, 158 }, new[] { 158, 158, 158 }));
    }

    [Fact]
    public void ASurvivorThatTookTheDamage_IsNoFinish()
    {
        // the Guard Captain: 147 damage drawn, back up at 10 percent when the flag rose, the fight went on
        Assert.False(AllOutFinish.IsFinish(new[] { 230 }, new[] { 83 }));
        // one foe killed, the other hurt and standing
        Assert.False(AllOutFinish.IsFinish(new[] { 40, 150 }, new[] { 0, 60 }));
    }

    [Fact]
    public void NoneStanding_IsTheFinish()
    {
        Assert.True(AllOutFinish.IsFinish(new[] { 40, 150 }, new[] { 0, 0 }));
        Assert.True(AllOutFinish.IsFinish(new[] { 40, 150 }, new[] { -1, -1 }));
        Assert.True(AllOutFinish.IsFinish(new[] { 40, 150 }, new[] { 0, 150 }));   // a dead foe is no sign of a survivor
    }
}
