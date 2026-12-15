"""CHECK place_looks.txt's variant lines (plan 2026-12-01-evening-weather.md, Task 5): every `key~suffix` has its base key; suffixes only
from the known words (seasons, times, weathers, a time with a weather); which areas that change by time (their ENV files have a night
lighting) still lack `~evening` / `~night`; and day lines with daytime-only words, which belong in a `~day` line (a night visit must
never hear "under a blue sky").
Run: python place_variants_check.py      (prints the problems; exit 1 when a base is missing or a suffix unknown)"""
import glob, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
LOOKS = os.path.join(HERE, "..", "gamedata", "place_looks.txt")
ENV = r"D:\P5R_Extracted\BASE\ENV"
SEASONS = {"spring", "summer", "autumn", "winter"}
TIMES = {"day", "evening", "night", "allday"}   # allday: the time digit 0, ONE lighting for every hour but night (Seaside Park)
WEATHERS = {"cloudy", "rain", "snow", "rainyseason", "typhoon", "pollen", "downpour", "heatwave", "flu", "coldwave"}
DAYTIME = re.compile(r"\b(sun|sunlit|sunlight|sunny|sunshine|blue sky|daylight|bright sky|midday|noon)\b", re.I)


def main():
    lines = {}
    for raw in open(LOOKS, encoding="utf-8"):
        raw = raw.rstrip("\r\n")
        if not raw or raw[0] == "#" or "\t" not in raw: continue
        key, text = raw.split("\t", 1)
        lines[key.strip()] = text.strip()
    bad = 0
    for key in lines:
        if "~" not in key: continue
        base, suffix = key.split("~", 1)
        if base not in lines:
            print(f"NO BASE: {key}"); bad += 1
        parts = suffix.split("~")
        ok = (len(parts) == 1 and parts[0] in SEASONS | TIMES | WEATHERS) or (len(parts) == 2 and parts[0] in TIMES and parts[1] in WEATHERS)
        if not ok:
            print(f"UNKNOWN SUFFIX: {key}"); bad += 1
    changing = set()
    for f in glob.glob(os.path.join(ENV, "ENV2*.ENV")):
        m = re.match(r"ENV2(\d{3})_(\d{3})_\d(\d)(\d)\.ENV", os.path.basename(f), re.I)
        # a CLEAR night lighting (time 3, weather 0): the ramen shop has nights only in snow and the cold wave
        if m and int(m.group(1)) < 100 and m.group(3) == "3" and m.group(4) == "0": changing.add(f"{m.group(1)}_{m.group(2)}")
    bases = {k for k in lines if "~" not in k and "@" not in k}
    missing = sorted(b for b in bases if b[:7] in changing and not (f"{b}~night" in lines and (f"{b}~evening" in lines or f"{b}~allday" in lines)))   # ~allday: the area's one daytime lighting
    print(f"areas that change by time without both ~evening and ~night: {len(missing)}")
    for b in missing: print("  " + b)
    words = [(k, DAYTIME.search(t).group(0)) for k, t in lines.items() if "~" not in k and k[:7] in changing and DAYTIME.search(t)]
    print(f"day lines with daytime-only words (move into ~day): {len(words)}")
    for k, w in words: print(f"  {k}: {w}")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
