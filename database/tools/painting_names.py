#!/usr/bin/env python3
"""PAINTING WORLDS (a player's report, an Arabic player via Haru, 2026-11-28: "Painting 1, 2 ..." told him nothing; Haru: name a painting in the
pathfinder only after the player has entered it). Madarame's gallery (153_7) is a wall of paintings the party jumps into: each painting a floor
of its own in the walk map, its walk-in triggers moving the party into the next. The game's procedure names say which painting a trigger stands
IN: D2_07_DESERT_PCT_00, D2_07_CLOUD_PCT_01 ... (FHIT_153_007_00). The words, as Haru approved them (2026-11-28; plans\\2026-11-28-madarame-
paintings.md): DESERT Desert, CLOUD Clouds, ROCK_MOUNT Rock, SHIP Ship, GOAL Autumn (the "goal" painting shows a tatami room open on red maples).

Writes p5r.accessibility/navmesh/painting_names.txt: "F153_007_00 0 Desert 591 1440 -874" = field stem, hit, painting, the trigger's place
(the FBN's): the mod finds a painting's floor by the walk-map island of that place. Only walk-in triggers (no prompt).
Usage: python painting_names.py [--write]"""
import glob, os, re, struct, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import EX, hits, procedures  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "painting_names.txt")
WORDS = {"DESERT": "Desert", "CLOUD": "Clouds", "ROCK_MOUNT": "Rock", "SHIP": "Ship", "GOAL": "Autumn"}


def triggers(stem):
    d = open(os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN"), "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">iiii", d, o)
        if size < 16 or o + size > len(d): break
        if t == 1 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            return [struct.unpack_from(">fff", d, o + 32 + i * 0x64 + 8) for i in range(n) if o + 32 + (i + 1) * 0x64 <= o + size]
        o += size
    return []


def main():
    rows = []
    for path in sorted(glob.glob(os.path.join(EX, "EN", "FIELD", "HIT", "FHIT_1[5-6]?_*.BF"))):
        stem = "F" + os.path.basename(path)[5:-3]
        if b"_PCT_" not in open(path, "rb").read(): continue
        by_index, _ = procedures(stem)
        hs, ts = hits(stem), triggers(stem)
        for i, h in enumerate(hs[:len(ts)]):
            name = by_index.get(h[0x1C], ("", ""))[0]
            m = re.match(r"D\d+_\d+_([A-Z_]+?)_PCT_\d+$", name or "")
            if not m or h[0x19] != 0: continue          # a walk-in only (no prompt): the painting's own way on
            word = WORDS.get(m.group(1))
            if word is None: sys.exit(f"{stem} hit {i}: {name} - a painting word with no name yet")
            x, y, z = ts[i]
            rows.append(f"{stem} {i} {word} {x:.0f} {y:.0f} {z:.0f}")
    print(len(rows), "painting triggers:", ", ".join(r.split()[2] for r in rows))
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# tools\\painting_names.py: a painting's walk-in triggers by the painting they stand in (the game's procedure names): stem hit painting x y z\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
