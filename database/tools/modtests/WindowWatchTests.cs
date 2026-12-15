using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// When did a dialogue window OPEN (DialogueReader's draw hook, every game frame)? A held field-moment "@" is released ahead of a line
// whose window opened after it was kept. The end review (2026-11-29): a stutter of the game between two pages of ONE window looked like
// a new window on wall-clock time alone, and said the "@" early - Caroline's second page. Frames with no window decide now.
public class WindowWatchTests
{
    [Fact]
    public void FirstDrawEver_IsAnOpening()
    {
        var w = new WindowWatch();
        Assert.True(w.Drawn(1000));
    }

    [Fact]
    public void AStutterBetweenTwoDrawsOfOneWindow_IsNoOpening()
    {
        var w = new WindowWatch();
        w.Drawn(1000);
        w.Drawn(1016);
        Assert.False(w.Drawn(1200));            // 184 ms with no frame at all: the game stalled, the window never went
    }

    [Fact]
    public void AWindowGoneForFramesAndTime_ThenDrawnAgain_IsAnOpening()
    {
        var w = new WindowWatch();
        w.Drawn(1000);
        for (int i = 0; i < 20; i++) w.NotDrawn();   // the Velvet Room bed: dark, then the voice's window
        Assert.True(w.Drawn(1400));
    }

    [Fact]
    public void AFlickerOfAFrameOrTwo_IsNoOpening()
    {
        var w = new WindowWatch();
        w.Drawn(1000);
        w.NotDrawn();
        w.NotDrawn();
        Assert.False(w.Drawn(1300));            // two empty frames: a page turn, not a closed window
    }

    [Fact]
    public void FramesWithoutWindowButTooShort_IsNoOpening()
    {
        var w = new WindowWatch();
        w.Drawn(1000);
        for (int i = 0; i < 5; i++) w.NotDrawn();
        Assert.False(w.Drawn(1080));            // under WindowWatch.GoneMs
    }
}
