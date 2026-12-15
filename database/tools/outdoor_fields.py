"""The real-world fields the mod calls OUTDOORS - by the place's NAME ID, the same in all nine languages (Components\\Navigation\\PlaceKinds.cs:
the ids whose ENGLISH name holds an outdoor word; the words below are the rule, the C# holds the ids they give).

  outdoor_fields.py            'F001_001<TAB>Shibuya, Station Square' lines, one per outdoor field (div 0) - the file `walktest --openings`
                               takes as WT_OUTDOORS (the night of 2026-11-06)
  outdoor_fields.py --ids      the C# sets for PlaceKinds.cs (Outdoor, Paths, Streets)
  outdoor_fields.py --check    PlaceKinds.cs's sets against the English table: 'ok', else what differs (exit 1)

Until 2026-12-15 the mod tested the WORDS on the place name in the game's language: no place was outdoors in the eight other languages
(no weather lines, corridor words, no opening winds)."""
import os, re, struct, sys

NAMES = r"D:\P5R_Extracted\EN\FIELD\FTD\FLDPLACENAME.FTD"
PLACENO = r"D:\P5R_Extracted\BASE\FIELD\FTD\FLDPLACENO.FTD"
KINDS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "Components", "Navigation", "PlaceKinds.cs")
# outdoors: the street graph, the weather lines, the opening winds (Haru, 2026-11-06: district, town, exit, market, statue, near the)
OUTDOOR = ["street", "square", "backstreets", "gate", "courtyard", "rooftop", "park", "beach", "avenue", "crossing", "alley", "road",
           "station square", "plaza", "pier", "district", "town", "exit", "market", "statue", "near the"]
# open ground: its strips are paths, not streets (Haru, 2026-12-15: "it says main street on the beach which is weird")
PATHS = ["beach", "park", "courtyard", "rooftop"]
# a place named as a STREET gives that name to its biggest street ("Shibuya, Central Street")
STREETS = ["street", "backstreets", "avenue", "road", "alley", "lane", "square", "shopping"]

d = open(NAMES, "rb").read()
n = struct.unpack_from(">H", d, 0x0E)[0]
names = []
for i in range(n):
    off = struct.unpack_from(">i", d, 0x10 + i * 4)[0]
    if off <= 0 or off + 4 > len(d):
        names.append("")
        continue
    ln = min(d[off], len(d) - off - 4)
    raw = d[off + 4: off + 4 + ln].split(b"\0")[0]
    names.append(raw.decode("latin-1").strip())

def name(i):
    if i <= 0 or i >= len(names):
        return ""
    s = names[i]
    return "" if not s or s == "NULL" or all(c.isdigit() or c == "?" for c in s) else s

def ids(words):
    return sorted(i for i in range(len(names)) if name(i) and any(w in name(i).lower() for w in words))

if "--ids" in sys.argv or "--check" in sys.argv:
    want = {"Outdoor": ids(OUTDOOR), "Paths": ids(PATHS), "Streets": ids(STREETS)}
    if "--ids" in sys.argv:
        for k, v in want.items():
            print(f"    // {', '.join(name(i) for i in v)}")
            print(f"    private static readonly HashSet<int> {k}Ids = new() {{ {', '.join(map(str, v))} }};")
        sys.exit(0)
    src = open(KINDS, encoding="utf-8").read()
    bad = 0
    for k, v in want.items():
        m = re.search(rf"HashSet<int> {k}Ids = new\(\) {{([^}}]*)}}", src)
        have = sorted(int(x) for x in m.group(1).replace(" ", "").split(",") if x) if m else None
        if have != v:
            bad += 1
            print(f"{k}Ids differ: PlaceKinds.cs {have}, the table {v}")
    print("ok" if not bad else f"{bad} set(s) differ: run --ids and paste")
    sys.exit(1 if bad else 0)

d = open(PLACENO, "rb").read()
lists = struct.unpack_from(">i", d, 0x0C)[0]
out = []
outdoor = set(ids(OUTDOOR))
for li in range(lists):
    off = struct.unpack_from(">i", d, 0x10 + li * 4)[0]
    if off <= 0 or off + 16 > len(d):
        continue
    size, count = struct.unpack_from(">ii", d, off + 4)
    if count <= 0 or size // count != 8:
        continue
    for minor in range(count):
        if off + 16 + (minor + 1) * 8 > len(d):
            break
        e = struct.unpack_from(">4H", d, off + 16 + minor * 8)
        if not any(e):
            continue
        area, place = name(e[0]), name(e[1])
        full = place if (area == "" or area == place) else (area if place == "" else f"{area}, {place}")
        if (area and e[0] in outdoor) or (place and e[1] in outdoor):
            out.append((li, minor, full))
for li, minor, full in out:
    print(f"F{li:03d}_{minor:03d}\t{full}")
print(len(out), "outdoor fields", file=sys.stderr)
