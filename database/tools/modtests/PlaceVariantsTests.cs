using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

/// <summary>The place's evening / night / weather lines (plan 2026-12-01-evening-weather.md): the loaded lighting's handle head, the words,
/// which lines add to the area's, and what an arrival says.</summary>
public class PlaceVariantsTests
{
    // read live 2026-12-01 (env_probe.py): the attic on Sunday afternoon (ENV2003_002_110), Yongen-Jaya's backstreets with rain forced (012)
    [Theory]
    [InlineData(0x382000007d36e002UL, 3, 2, 1, 1, 0)]
    [InlineData(0x382000007d90c002UL, 9, 2, 0, 1, 2)]
    [InlineData(0x382000007d90d002UL, 9, 2, 0, 1, 3)]
    public void FromHead_LiveSamples(ulong head, int major, int minor, int div, int time, int weather)
        => Assert.Equal(new EnvVariant(major, minor, div, time, weather), PlaceVariants.FromHead(head));

    [Fact]
    public void FromHead_OriginalSet_SameMajor()
        => Assert.Equal(new EnvVariant(1, 1, 0, 2, 1), PlaceVariants.FromHead((14UL << 58) | (1UL << 20) | (21UL << 12) | 1));

    [Theory]
    [InlineData(0UL)]
    [InlineData((13UL << 58) | (2009UL << 20) | (12UL << 12) | 2)]   // a laid-out model's head, not a lighting file
    public void FromHead_NotLighting_Null(ulong head) => Assert.Null(PlaceVariants.FromHead(head));

    [Theory]
    [InlineData(1, "day")]
    [InlineData(2, "evening")]
    [InlineData(3, "night")]
    [InlineData(0, "allday")]   // an area with ONE lighting for every hour but night (Seaside Park's sunset, ENV2020_005_000)
    [InlineData(4, null)]
    public void TimeWord_ByTheFilesTimeDigit(int time, string? word) => Assert.Equal(word, PlaceVariants.TimeWord(time));

    // Y's plain "rain is falling" after the light lines (the night's review, minor 4: a night line hid the rain in a place with no rain line)
    [Fact]
    public void GenericAfter_NoLightLines_TheWholeSentence()
        => Assert.Equal("It is evening, and rain is falling.", PlaceLines.GenericAfter(new List<(string, string)>(), "rain", 5));

    [Fact]
    public void GenericAfter_ATimeLineButNoWeatherLine_OnlyTheFall()
        => Assert.Equal("Rain is falling.", PlaceLines.GenericAfter(new List<(string, string)> { ("place:010_016~night", "Night.") }, "rain", 6));

    [Theory]
    [InlineData("place:001_001~rain")]
    [InlineData("place:001_001~night~rain")]
    [InlineData("place:001_001~day~snow")]
    [InlineData("place:001_001~typhoon")]
    public void GenericAfter_AWeatherLine_Nothing(string id)
        => Assert.Null(PlaceLines.GenericAfter(new List<(string, string)> { ("place:001_001~night", "Night."), (id, "Wet.") }, "rain", 6));

    [Fact]
    public void GenericAfter_DryWithATimeLine_Nothing()
        => Assert.Null(PlaceLines.GenericAfter(new List<(string, string)> { ("place:001_001~evening", "Dusk.") }, "sunny", 5));

    [Fact]
    public void Additions_AllDayLighting_TakesItsOwnLine()
    {
        var table = LookTable.Parse("020_005\tA promenade.\n020_005~allday\tAn orange sunset.\n020_005~night\tLit bridge.");
        Assert.Equal(new[] { "place:020_005~allday" }, PlaceLines.Additions(table, "020_005", null, PlaceVariants.TimeWord(0), Array.Empty<string>()).Select(a => a.Id));
        Assert.Empty(PlaceLines.Additions(City(), "001_001", null, PlaceVariants.TimeWord(0), Array.Empty<string>()));   // no line: nothing
    }

    [Theory]
    [InlineData(2, 1, "rain")]
    [InlineData(2, 8, "downpour,rain")]
    [InlineData(1, 7, "pollen,cloudy")]
    [InlineData(3, 3, "snow")]
    [InlineData(0, 9, "heatwave")]
    [InlineData(0, 0, "")]
    public void WeatherWords_SpecialFirstThenDrawn(int drawn, int code, string words)
        => Assert.Equal(words, string.Join(",", PlaceVariants.WeatherWords(drawn, code)));

    private static LookTable City(params string[] extra) => LookTable.Parse(string.Join("\n",
        new[] { "001_001\tStation.", "001_001~autumn\tGold.", "001_001~night\tNight.", "001_001~rain\tRain." }.Concat(extra)));

    [Fact]
    public void Additions_SeasonTimeWeather_InOrder()
    {
        var adds = PlaceLines.Additions(City(), "001_001", "autumn", "night", new[] { "rain" });
        Assert.Equal(new[] { "place:001_001~autumn", "place:001_001~night", "place:001_001~rain" }, adds.Select(a => a.Id));
        Assert.Equal(new[] { "Gold.", "Night.", "Rain." }, adds.Select(a => a.Text));
    }

    [Fact]
    public void Additions_TimeAndWeatherTogether_BeatsTheWeatherAlone()
    {
        var adds = PlaceLines.Additions(City("001_001~night~rain\tNight rain."), "001_001", null, "night", new[] { "rain" });
        Assert.Equal(("place:001_001~night~rain", "Night rain."), adds[^1]);
        Assert.Equal(2, adds.Count);
    }

    [Fact]
    public void Additions_SpecialWithoutItsOwnLine_TakesTheDrawnWeathers()
        => Assert.Equal("Rain.", PlaceLines.Additions(City(), "001_001", null, "day", new[] { "downpour", "rain" }).Single().Text);

    [Fact]
    public void Additions_NightLineNeverByEvening()
        => Assert.Empty(PlaceLines.Additions(City(), "001_001", null, "evening", System.Array.Empty<string>()));

    // the snowy After School of 12/15 (ENV 023): gray light, no amber - the dusk line holds only under a clear sky
    [Theory]
    [InlineData("snow")]
    [InlineData("rain")]
    [InlineData("cloudy")]
    public void Additions_DuskLineOnlyUnderAClearSky(string drawn)
    {
        var t = City("001_001~evening\tAmber.");
        Assert.DoesNotContain(PlaceLines.Additions(t, "001_001", null, "evening", new[] { drawn }), a => a.Text == "Amber.");
    }

    [Fact]
    public void Additions_DuskLineWithAClearSpecial()   // pollen on a clear day draws clear: the dusk is there
        => Assert.Contains(PlaceLines.Additions(City("001_001~evening\tAmber."), "001_001", null, "evening", new[] { "pollen" }), a => a.Text == "Amber.");

    [Fact]
    public void Additions_DuskInTheWeather_ItsOwnLineWhenWritten()
        => Assert.Equal("Gray dusk.", PlaceLines.Additions(City("001_001~evening\tAmber.", "001_001~evening~snow\tGray dusk."),
                                                           "001_001", null, "evening", new[] { "snow" }).Single().Text);

    [Fact]
    public void Additions_DayLineOnlyWhenWritten()
    {
        Assert.Empty(PlaceLines.Additions(City(), "001_001", null, "day", System.Array.Empty<string>()));
        Assert.Equal("Sunlit.", PlaceLines.Additions(City("001_001~day\tSunlit."), "001_001", null, "day", System.Array.Empty<string>()).Single().Text);
    }

    [Fact]
    public void LookTable_VariantLine()
    {
        Assert.Equal("Night.", City().VariantLine("001_001", "night"));
        Assert.Null(City().VariantLine("001_001", "evening"));
    }

    private static readonly List<(string, string)> NightRain = new() { ("place:001_001~night", "Night."), ("place:001_001~rain", "Rain.") };

    [Fact]
    public void OnArrival_NothingHeard_TheWholeLine()
        => Assert.Equal("Station. Night. Rain.", PlaceLines.OnArrival("Station.", "place:001_001", NightRain, _ => true));

    [Fact]
    public void OnArrival_PlaceHeard_TheNewVariantAlone()
        => Assert.Equal("Night.", PlaceLines.OnArrival("Station.", "place:001_001", NightRain,
                                                      id => id == "place:001_001~night"));

    [Fact]
    public void OnArrival_AllHeard_Nothing()
        => Assert.Null(PlaceLines.OnArrival("Station.", "place:001_001", NightRain, _ => false));

    // a story piece laid a moment AFTER the arrival line (the review's Important, 2026-12-02): said once, while the watch lasts
    [Fact]
    public void LatePieces_ALatePieceIsSaidOnce()
    {
        var said = new HashSet<string>();
        var door = new List<(string, string)> { ("*+100_001", "A door.") };
        Assert.Empty(PlaceLines.LatePieces(new List<(string, string)>(), said, _ => true));   // not laid yet
        Assert.Equal(new[] { "A door." }, PlaceLines.LatePieces(door, said, _ => true));       // laid: said
        Assert.Empty(PlaceLines.LatePieces(door, said, _ => true));                             // the next tick: not again
    }

    [Fact]
    public void LatePieces_SaidWithTheArrivalOrHeardBefore_NotAgain()
    {
        var door = new List<(string, string)> { ("*+100_001", "A door.") };
        Assert.Empty(PlaceLines.LatePieces(door, new HashSet<string> { "*+100_001" }, _ => true));
        Assert.Empty(PlaceLines.LatePieces(door, new HashSet<string>(), _ => false));
    }

    [Fact]
    public void OnArrival_WholeLine_MarksEveryVariantHeard()
    {
        var asked = new List<string>();
        PlaceLines.OnArrival("Station.", "place:001_001", NightRain, id => { asked.Add(id); return true; });
        Assert.Equal(new[] { "place:001_001", "place:001_001~night", "place:001_001~rain" }, asked);
    }
}
