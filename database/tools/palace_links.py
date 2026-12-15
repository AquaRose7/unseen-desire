#!/usr/bin/env python3
"""A PALACE's WAYS BETWEEN FIELDS that are not room-model doors: a named hit ("Entrance", the Castle Gate's way in) whose script goes to one
other field, or a nameless walk-in whose procedure the developers named a way on (GOTO / GO_TO: walkin_exits.is_way_on). The door rows of palace_actions.txt do not hold them; the scanner's Palace list needs both (PalaceGraph, 2026-11-01). A hit's
procedure is HTB + 0x1C, its position the FBN trigger of the same index; a hit counts when it has a prompt, a name from the place or
check tables (text id != 0), and its procedure, or one it calls, holds exactly one CALL_FIELD to another field. Two destinations (a
story branch) are left out: silence beats a wrong way.

Writes navmesh/palace_links.txt: "F151_001 x y z 151 14".
Usage: python palace_links.py [--write] [filter]"""
import glob
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import EX, destinations, hits, is_way_on, procedures  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "palace_links.txt")


def triggers(stem):
    path = os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN")
    if not os.path.exists(path):
        return []
    d = open(path, "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d):
            break
        if t == 1 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            return [struct.unpack_from(">3f", d, o + 32 + i * 0x64 + 8) for i in range(n) if o + 32 + (i + 1) * 0x64 <= o + size]
        o += size
    return []


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    rows = {}
    for htb in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", flt + "*_00.HTB"))):
        stem = os.path.basename(htb)[:-4]
        major, minor = int(stem[1:4]), int(stem[5:8])
        if not 150 <= major < 190 or minor >= 51:
            continue
        hs, pos = hits(stem), triggers(stem)
        by_index, by_name = procedures(stem)
        for i, h in enumerate(hs):
            if i >= len(pos) or h[0x1C] not in by_index:
                continue
            name, body = by_index[h[0x1C]]
            text = struct.unpack_from("<h", h, 0x1A)[0]
            # a named prompt, or a NAMELESS walk-in the developers named a way on (GOTO_153_03_00: Madarame's upper floor to 153_3,
            # 2026-11-04 — U said "Nothing new here" with it left out; walkin_exits.is_way_on)
            if not ((h[0x19] == 2 and text != 0) or (text == 0 and is_way_on(major, name))):
                continue
            # leaving the Palace (the Return Point, the Velvet Room) is no way between its fields
            dest = {(a, b) for a, b, _ in destinations(name, body, by_name) if (a, b) != (major, minor)}
            if any(not 150 <= a < 190 for a, _ in dest):
                continue
            if len(dest) != 1:
                continue
            to = dest.pop()
            x, y, z = pos[i]
            # a walk-in carries its hit: walktest --door-reach moves its point to a place to stand in its trigger (the centre can lie past a wall)
            tail = f" walkin {i}" if text == 0 else ""
            rows[(stem[:8], to, round(x), round(z))] = f"{stem[:8]} {x:.1f} {y:.1f} {z:.1f} {to[0]} {to[1]}{tail}"
            print(f"{stem} hit {i} {name} at ({x:.0f}, {y:.0f}, {z:.0f}) -> {to[0]}_{to[1]}")
    print(len(rows), "named ways between Palace fields")
    if write:
        with open(OUT, "w", newline="\n") as f:
            f.write("# palace_links.py --write: field, position, the field it leads to (major minor); a walk-in: walkin <hit>, its position a place to stand in its trigger (walktest --door-reach)\n")
            f.write("\n".join(rows.values()) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
