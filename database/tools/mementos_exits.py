#!/usr/bin/env python3
"""MEMENTOS' NAMELESS WAYS ON: a rest area's escalators (191_065, Aiyatsbus: Area 4, 2026-10-23) are walk-in hits with no name
(text id 0, prompt type 2) — the scanner said "Exit" for both. Their hit script names them: GO_TO_NEXT_SECTION (on, down) and
GO_TO_PREV_SECTION (back, up). The scanner then names them with the game's own place names "Head Down" / "Head Up"
(FLDPLACENAME 469 / 468), as Area 2's named exits are.

Writes navmesh/mementos_exits.txt: "F191_065_00 3 next" = field stem, hit index, next | prev.
Usage: python mementos_exits.py [--write]     (run WITHOUT -I: it imports walkin_exits.py beside it)"""
import glob, os, struct, sys
from walkin_exits import EX, hits, procedures

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "mementos_exits.txt")
WAYS = {"GO_TO_NEXT_SECTION": "next", "GO_TO_PREV_SECTION": "prev"}


def main():
    rows = []
    for htb in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", "F19*.HTB"))):
        stem = os.path.basename(htb)[:-4]
        hs = hits(stem)
        if not any(struct.unpack_from("<h", h, 0x1A)[0] == 0 for h in hs): continue
        by_index, _ = procedures(stem)
        for i, h in enumerate(hs):
            if struct.unpack_from("<h", h, 0x1A)[0] != 0 or h[0x1C] not in by_index: continue
            name = by_index[h[0x1C]][0]
            if name in WAYS:
                rows.append(f"{stem} {i} {WAYS[name]}")
                print(f"{stem} hit {i} prompt {h[0x19]} proc {h[0x1C]} {name}")
    print(len(rows), "nameless Mementos ways on")
    if "--write" in sys.argv:
        with open(OUT, "w", newline="\n") as f:
            f.write("# mementos_exits.py --write: field stem, hit index, next (Head Down) | prev (Head Up)\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
