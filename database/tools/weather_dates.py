"""THE DAYS OF EACH WEATHER, for the place pictures (plan 2026-12-01-evening-weather.md, RE §148): BASE\\CALENDAR\\CLDWEATHER.BIN, 4 bytes
a day from April 1 - [0] holiday flag, [1] early morning / morning, [2] lunchtime to after school, [3] evening. Codes: 0 sunny, 1 rain,
2 cloudy, 3 snow; 4 rainy season, 5 typhoon warning, 6 / 7 pollen, 8 torrential rain, 9 heat wave, 10 / 11 flu season, 12 not tied.
--free drops the days the story calendar plays a scene on (scene_order.py's read of SCHEDULER_MM.BF: any slot of that day).
Use the F9 tester's `date MONTH DAY SLOT` (slot 3 afternoon, 4 after school, 5 evening) to go there.

Run: python weather_dates.py                 every day, its three weathers
     python weather_dates.py --code 1        days with that code in any part of the day
     python weather_dates.py --code 1 --free  ... and no story scene that day
Runs WITHOUT -I (imports scene_order beside it)."""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
TABLE = r"D:\P5R_Extracted\BASE\CALENDAR\CLDWEATHER.BIN"
NAMES = {0: "sunny", 1: "rain", 2: "cloudy", 3: "snow", 4: "rainy season", 5: "typhoon", 6: "pollen (sunny)", 7: "pollen (cloudy)",
         8: "torrential rain", 9: "heat wave", 10: "flu (sunny)", 11: "flu (cloudy)", 12: "code 12"}
DAYS_IN = [30, 31, 30, 31, 31, 30, 31, 30, 31, 31, 28, 31]
MONTHS = [4, 5, 6, 7, 8, 9, 10, 11, 12, 1, 2, 3]


def date_of(n):
    for i, d in enumerate(DAYS_IN):
        if n < d: return MONTHS[i], n + 1
        n -= d
    return None


def story_days():
    sys.path.insert(0, HERE)
    import scene_order
    return {day for day, _slot, _code, _how in scene_order.story()}


def main():
    args = sys.argv[1:]
    code = int(args[args.index("--code") + 1]) if "--code" in args else None
    busy = story_days() if "--free" in args else set()
    data = open(TABLE, "rb").read()
    for n in range(len(data) // 4):
        hol, morning, day, evening = data[n * 4: n * 4 + 4]
        md = date_of(n)
        if md is None: continue
        key = f"{md[0]:02}_{md[1]:02}"
        if key in busy: continue
        if code is not None and code not in (morning, day, evening): continue
        print(f"{md[0]:2}/{md[1]:<2}  morning {NAMES.get(morning, morning):16} day {NAMES.get(day, day):16} evening {NAMES.get(evening, evening):16}"
              + ("  holiday" if hol else ""))


if __name__ == "__main__":
    main()
