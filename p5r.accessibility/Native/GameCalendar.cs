using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Today, as the game keeps it (RE_FINDINGS §48c). The flowscript builtins GET_TIME (FUN_141576390)
/// and GET_WEATHER_DETAIL (FUN_14AFD6B30) read the same things this does, for free:
///
///   *(0x14286C188) → calendar: u16 DAY NUMBER (days since April 1; 4/20 = 19) · byte +2 TIME SLOT
///                    (0 Early Morning … 4 After School, 5 Evening; the HUD draws 6 like 5)
///   *(0x14286C1F8) → CALENDAR\CLDWEATHER.BIN as loaded: 4 bytes a day — [0] holiday flag (Sundays,
///                    4/29, Golden Week) · [1] weather early morning / morning · [2] lunchtime to after
///                    school · [3] evening. Weather: 0 sunny, 1 rain, 2 cloudy, 3 snow; 4.. are special
///                    kinds the plain getter FUN_140B6EC10 folds into those four (4 5 8 → rain,
///                    7 11 → cloudy, 12 → snow, the rest → sunny) — spoken that way until their names
///                    are known. Story overrides first: flags 0x40000010..13 force 0..3, and a pushed
///                    weather (PUSH_WEATHER) sits at byte 0x14286C11B[index at 0x14286C013].
/// </summary>
internal static unsafe class GameCalendar
{
    private static readonly nint CalendarPtr = unchecked((nint)0x14286C188L);
    private static readonly nint WeatherPtr = unchecked((nint)0x14286C1F8L);
    private static readonly nint PushIndex = unchecked((nint)0x14286C013L);
    private static readonly nint PushStack = unchecked((nint)0x14286C11BL);

    private static readonly int[] DaysIn = { 30, 31, 30, 31, 31, 30, 31, 30, 31, 31, 28, 31 };   // April … March
    private static readonly string[] Months = { "April", "May", "June", "July", "August", "September",
                                                "October", "November", "December", "January", "February", "March" };
    private static readonly string[] Weekdays = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
    private static readonly string[] Slots = { "Early Morning", "Morning", "Lunchtime", "Afternoon", "After School", "Evening", "Evening" };
    private static readonly string[] Weathers = { "sunny", "rain", "cloudy", "snow" };

    /// <summary>(day number, time slot) now, or null.</summary>
    internal static (int Day, int Slot)? Now()
    {
        nint cal = 0;
        ushort day = 0;
        byte slot = 0;
        if (!TryReadRaw(CalendarPtr, &cal, 8) || cal < 0x10000) return null;
        if (!TryReadRaw(cal, &day, 2) || !TryReadRaw(cal + 2, &slot, 1) || day > 400 || slot > 6) return null;
        return (day, slot);
    }

    /// <summary>"Wednesday, April 20" for a day number (days since April 1; April 1 is a Friday).</summary>
    internal static string? DateText(int dayNumber)
    {
        if (dayNumber < 0) return null;
        int n = dayNumber % 365, m = 0;
        while (m < 12 && n >= DaysIn[m]) { n -= DaysIn[m]; m++; }
        if (m >= 12) return null;
        int weekday = (dayNumber + 5) % 7;
        // in the game's language (ScreenWords.Date; English word for word as before): the calendar's month m counts from April
        return Components.ScreenWords.Date(weekday, n + 1, (m + 3) % 12 + 1, Weekdays[weekday], Months[m]);
    }

    /// <summary>The time slot's name as the HUD draws it; "Daytime" on holidays between lunch and evening.</summary>
    internal static string SlotText(int day, int slot)
    {
        byte* r = stackalloc byte[4];
        // the date panel's own word in the game's language (CALENDAR\P5_FIELD_DAY.SPD; ScreenWords "day.slot.*", RE §153)
        int i = Math.Clamp(slot, 0, 6);
        return slot is >= 2 and <= 4 && Row(day, r) && r[0] != 0 ? Components.ScreenWords.Get("day.slot.daytime", "Daytime")
                                                                 : Components.ScreenWords.Get($"day.slot.{i}", Slots[i]);
    }

    /// <summary>The weather for that day and slot, the way GET_WEATHER_DETAIL decides it, as its ENGLISH id ("rain"): the descriptions
    /// test it (DayWords, PlaceLines). Spoken: <see cref="WeatherSaid"/>.</summary>
    internal static string? WeatherText(int day, int slot) => Basic(day, slot) is int b and >= 0 ? Weathers[b] : null;

    /// <summary>The weather as a word in the game's language (ScreenWords "day.weather.*"; English the id).</summary>
    internal static string? WeatherSaid(int day, int slot)
        => Basic(day, slot) is int b and >= 0 ? Components.ScreenWords.Get($"day.weather.{b}", Weathers[b]) : null;

    private static int Basic(int day, int slot)
    {
        int w = RawWeather(day, slot);
        if (w < 0) return -1;
        return w switch { <= 3 => w, 4 or 5 or 8 => 1, 7 or 11 => 2, 12 => 3, _ => 0 };
    }

    /// <summary>The label the date panel draws beside the weather (Heat Wave, Rainy Season ...), or null (DayPanelWords.Special).</summary>
    internal static string? SpecialText(int day, int slot)
        => RawWeather(day, slot) is var raw && DayPanelWords.Special(raw) is { } english ? Components.ScreenWords.Get($"day.special.{raw}", english) : null;

    /// <summary>The raw weather code now (its special kinds included: 4 rainy season … 12), null when the date cannot be read.</summary>
    internal static int? WeatherCode() => Now() is { Day: > 0 } now && RawWeather(now.Day, now.Slot) is var w and >= 0 ? w : null;

    /// <summary>The raw weather code for that day and slot (-1: unreadable): a pushed weather, a story flag, else the day's table.</summary>
    private static int RawWeather(int day, int slot)
    {
        int w = -1;
        byte idx = 0;
        sbyte pushed = -1;
        if (TryReadRaw(PushIndex, &idx, 1) && idx != 0 && TryReadRaw(PushStack + idx, &pushed, 1) && pushed != -1) w = pushed;
        if (w < 0)
            for (int i = 0; i < 4; i++)
                if (GameFlags.IsSet((uint)(0x40000010 + i)) == true) { w = i; break; }
        byte* r = stackalloc byte[4];
        if (w < 0 && Row(day, r))
            w = r[1 + (slot switch { 2 or 3 or 4 => 1, 5 or 6 => 2, _ => 0 })];
        return w;
    }

    /// <summary>The day's 4-byte weather row into <paramref name="row"/>.</summary>
    private static bool Row(int day, byte* row)
    {
        nint table = 0;
        if (day < 0 || day >= 365 || !TryReadRaw(WeatherPtr, &table, 8) || table < 0x10000) return false;
        return TryReadRaw(table + (nint)day * 4, row, 4);
    }

    /// <summary>The story's FIRST day, April 9: a New Game's calendar stands on April 5 (day 4) through the whole prologue — the
    /// casino and the interrogation — where the game shows no date at all (Haru, 2026-10-26: "it tells you April 5th, it's
    /// wrong"; read live on a New Game in the casino: day 4, slot 5).</summary>
    private const int FirstDay = 8;

    private static (int, int) _untiedLogged = (-1, -1);

    /// <summary>"Wednesday, April 20. After School. Rain." — "Date ???." in the prologue — or null when the calendar is not
    /// readable.</summary>
    internal static string? Line()
    {
        if (Now() is not { } now || now.Day == 0) return null;   // day 0 = the calendar zeroed during a load (review minor)
        if (now.Day < FirstDay) return "Date ???.";
        if (DateText(now.Day) is not { } date) return null;
        string line = $"{date}. {SlotText(now.Day, now.Slot)}.";
        if (WeatherSaid(now.Day, now.Slot) is { } w) line += $" {char.ToUpperInvariant(w[0])}{w[1..]}.";
        // the label the panel draws beside it (Haru, 2026-11-27: "the game have other weathers"); a code not tied to a label yet is
        // logged once a day, to tie it the first time one is seen
        if (SpecialText(now.Day, now.Slot) is { } special) line += $" {special}.";
        else if (RawWeather(now.Day, now.Slot) is var raw and >= 4 && _untiedLogged != (now.Day, now.Slot))
        {
            _untiedLogged = (now.Day, now.Slot);
            LogDebug($"[Day] weather code {raw} on day {now.Day} slot {now.Slot}: no label tied (said as '{WeatherText(now.Day, now.Slot)}')");
        }
        return line;
    }
}
