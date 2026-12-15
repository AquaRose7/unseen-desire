namespace p5r.accessibility.Native;

/// <summary>
/// The day's special weather and the day-change panel's picture, in words (pure; modtests). Haru, 2026-11-27: "now we say cloudy
/// but the game have other weathers and time so it might have other looks and we only say one". RE_FINDINGS §141.
///
/// SPECIAL WEATHER: CLDWEATHER.BIN codes 4 - 11 are labels the date panel draws beside the weather icon (calendar\p5_field_day.spd,
/// texture 2, sprites 101 - 108 in code order: code n = sprite 97 + n). The two labels the sprite list holds TWICE fall on the code
/// pairs that fold into different weathers - Pollen Warning 103 / 104 = codes 6 (sunny) / 7 (cloudy), Flu Season 107 / 108 =
/// codes 10 (sunny) / 11 (cloudy) - and the dates agree (Rainy Season mid-June to early July, Heat Wave and Torrential Rain in
/// summer, Flu Season from mid-November). Code 12 and the labels Hot Night (117) and Cold Wave (300) are not tied yet: unnamed.
///
/// THE PANEL'S PICTURES (FUN_140B9B970, `daychange_parts_1025.out`): last night's by work + 0x9962 - 1 rain, 2 cloudy, 3 snow,
/// 8 meteor shower, 9 Tanabata, 10 Christmas, else clear - and today's by work + 0x9963 - 0 clear (the heat-island picture when
/// work + 0x45B0 has bit 2), 1 rain, 2 cloudy, 3 snow, 4 New Year, 5 the calling card's day (the New Year picture too), else clear.
/// Written from the pictures themselves (calendar\NIGHT_*.SPD, AFTERNOON_*.SPD).
/// </summary>
internal static class DayPanelWords
{
    /// <summary>The label the date panel shows for a raw weather code, or null (an ordinary weather, or a label not tied yet).</summary>
    internal static string? Special(int raw) => raw switch
    {
        4 => "Rainy Season",
        5 => "Typhoon Warning",
        6 or 7 => "Pollen Warning",
        8 => "Torrential Rain",
        9 => "Heat Wave",
        10 or 11 => "Flu Season",
        _ => null,
    };

    internal static string Base => Components.Describe.DescWords.Say(BaseEn);

    private static readonly string BaseEn = Components.Describe.DescWords.En("The calendar: the city seen from above in a wide, curving sweep, a lattice tower among the high-rises, the week's "
                               + "dates floating across it in big hand-cut numbers, Sunday in red and Saturday in blue; the view slides from last "
                               + "night to today.");

    /// <summary>Last night's picture, by work + 0x9962.</summary>
    internal static string Night(int kind) => kind switch
    {
        1 => Components.Describe.DescWords.Say("a rainy night, the city almost black under a dark sky"),
        2 => Components.Describe.DescWords.Say("a cloudy night, the skyline dim under low cloud"),
        3 => Components.Describe.DescWords.Say("a snowy night, the whole city washed in pale blue"),
        8 => Components.Describe.DescWords.Say("a night of shooting stars, streaks of light across a starry sky"),
        9 => Components.Describe.DescWords.Say("the night of Tanabata, the Milky Way spread in purple and stars above the city"),
        10 => Components.Describe.DescWords.Say("Christmas Eve, the city deep blue, its windows glowing gold"),
        _ => Components.Describe.DescWords.Say("a clear night, lit windows and red lights on the rooftops"),
    };

    /// <summary>Today's picture, by work + 0x9963 (and the heat-island bit for a clear day).</summary>
    internal static string Day(int kind, bool heat) => kind switch
    {
        0 when heat => Components.Describe.DescWords.Say("a hot day, the city in hard shadow under a deep, bright blue sky"),
        1 => Components.Describe.DescWords.Say("a rainy day, the city gray and dark under a heavy sky"),
        2 => Components.Describe.DescWords.Say("a cloudy day, white clouds over the gray city"),
        3 => Components.Describe.DescWords.Say("a snowy day, the city pale under a white sky"),
        4 => Components.Describe.DescWords.Say("New Year's Day, the city in black and white under a white sky, a big red sun behind the skyline and a New Year's sign"),
        5 => Components.Describe.DescWords.Say("the city in black and white under a white sky, a big red sun behind the skyline"),
        _ => Components.Describe.DescWords.Say("a clear day, a pale blue sky over the gray and white city"),
    };

    /// <summary>The panel's whole look.</summary>
    internal static string Look(int night, int day, bool heat)
        => Components.Describe.DescWords.Fill("{base} Last night: {night}. Today: {day}.", ("base", Base), ("night", Night(night)), ("day", Day(day, heat)));

    /// <summary>The look's id for "once" (Looks.Take): one per pair of pictures, so a new sky is described the first time it shows.</summary>
    internal static string LookId(int night, int day, bool heat)
    {
        int n = night is 1 or 2 or 3 or 8 or 9 or 10 ? night : 0;
        string d = day switch { 0 => heat ? "heat" : "clear", 1 or 2 or 3 or 4 or 5 => day.ToString(), _ => "clear" };
        return $"day.change.{n}.{d}";
    }
}
