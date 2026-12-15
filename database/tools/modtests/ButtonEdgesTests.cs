using p5r.accessibility.Input;
using Xunit;

namespace modtests;

// A menu's new presses, keyboard and pad apart (Haru, 2026-12-05: Windows kept Escape "down", and B - read as one button with it - never went
// back in the mod menu).
public class ButtonEdgesTests
{
    private static readonly bool[] Up = { false }, Down = { true };

    private static bool Press(ButtonEdges e, bool key, bool pad)
    {
        var pressed = new bool[1];
        e.Pressed(new[] { key }, new[] { pad }, pressed);
        return pressed[0];
    }

    [Fact] public void StuckKey_DoesNotHideThePad()
    {
        var e = new ButtonEdges(1);
        Assert.True(Press(e, key: true, pad: false));    // the key's own first press
        Assert.False(Press(e, key: true, pad: false));   // held: nothing new
        Assert.True(Press(e, key: true, pad: true));     // the pad's press, the key still "down"
        Assert.False(Press(e, key: true, pad: true));
        Assert.False(Press(e, key: true, pad: false));   // let go of the pad
        Assert.True(Press(e, key: true, pad: true));     // pressed again
    }

    [Fact] public void HeldPad_DoesNotHideTheKey()
    {
        var e = new ButtonEdges(1);
        Press(e, key: false, pad: true);
        Assert.True(Press(e, key: true, pad: true));
    }

    [Fact] public void HoldAll_NeedsALetGo()
    {
        var e = new ButtonEdges(1);
        e.HoldAll();
        Assert.False(Press(e, key: true, pad: true));
        Assert.False(Press(e, key: false, pad: false));
        Assert.True(Press(e, key: false, pad: true));
    }

    [Fact] public void Reset_TakesWhatIsDownAsHeld()
    {
        var e = new ButtonEdges(1);
        e.Reset(Down, Up);
        Assert.False(Press(e, key: true, pad: false));
        Assert.True(Press(e, key: true, pad: true));
    }
}
