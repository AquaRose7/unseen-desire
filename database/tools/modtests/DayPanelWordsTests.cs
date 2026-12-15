using p5r.accessibility.Native;
using Xunit;

namespace modtests;

public class DayPanelWordsTests
{
    [Theory]
    [InlineData(4, "Rainy Season")]
    [InlineData(5, "Typhoon Warning")]
    [InlineData(6, "Pollen Warning")]
    [InlineData(7, "Pollen Warning")]
    [InlineData(8, "Torrential Rain")]
    [InlineData(9, "Heat Wave")]
    [InlineData(10, "Flu Season")]
    [InlineData(11, "Flu Season")]
    public void Special_Named(int raw, string name) => Assert.Equal(name, DayPanelWords.Special(raw));

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(12)] [InlineData(-1)]
    public void Special_OrdinaryOrUntied_Null(int raw) => Assert.Null(DayPanelWords.Special(raw));

    [Fact]
    public void Look_NamesBothPictures()
    {
        string look = DayPanelWords.Look(10, 3, false);
        Assert.StartsWith(DayPanelWords.Base, look);
        Assert.Contains("Last night: Christmas Eve", look);
        Assert.Contains("Today: a snowy day", look);
    }

    [Fact]
    public void Day_HeatOnlyOnAClearDay()
    {
        Assert.StartsWith("a hot day", DayPanelWords.Day(0, true));
        Assert.StartsWith("a rainy day", DayPanelWords.Day(1, true));
        Assert.StartsWith("a clear day", DayPanelWords.Day(7, false));   // a kind the panel does not draw: its clear picture
    }

    [Fact]
    public void LookId_FoldsUnknownKinds()
    {
        Assert.Equal("day.change.0.clear", DayPanelWords.LookId(5, 9, false));
        Assert.Equal("day.change.8.heat", DayPanelWords.LookId(8, 0, true));
        Assert.Equal("day.change.2.5", DayPanelWords.LookId(2, 5, false));
    }
}
