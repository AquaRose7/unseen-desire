#!/usr/bin/env python3
"""THE MEMENTOS REAPER'S TIME (RE_FINDINGS §101g; Haru, 2026-10-24: "it's unfair to treat the blind like the sighted here …
say we make it 360 seconds … we won't turn it off because this is cheeting").

The Reaper comes once Joker has driven the car on a generated floor for its PATH's limit (FUN_14108F4E0: the clock fieldWork
+ 0x127D8 against the limit + 0x127DC). The floor's setup (FUN_1411AC040) takes the limit from BASE.CPK's
FIELD\\FTD\\FLDATDNGCAT.FTD: per path a 0x10-byte row from file + 0x30, its big-endian u32 at + 4 in 30ths of a second (5400 =
180 s for paths 2-4, 4500 = 150 s from path 5 on, 0 = no Reaper in Qimranut). This writes the mod's copy (through the mod
loader, P5REssentials: no game file and no game memory touched) with every limit multiplied.

  python reaper_time.py [factor]      (default 2: 360 s / 300 s; factor 1 writes the game's own values)
"""
import os, struct, sys

SRC = r"D:\P5R_Extracted\BASE\FIELD\FTD\FLDATDNGCAT.FTD"
DST = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "GameFiles", "P5REssentials",
                   "CPK", "BASE.CPK", "FIELD", "FTD", "FLDATDNGCAT.FTD")
ROWS, ROW, LIMIT = 0x30, 0x10, 4

factor = float(sys.argv[1]) if len(sys.argv) > 1 else 2.0
d = bytearray(open(SRC, "rb").read())
assert d[4:8] == b"FTD0", "not an FTD"
count = struct.unpack_from(">I", d, 0x28)[0]
for path in range(count):
    o = ROWS + path * ROW + LIMIT
    if o + 4 > len(d): break
    old = struct.unpack_from(">I", d, o)[0]
    new = int(round(old * factor))
    struct.pack_into(">I", d, o, new)
    if old: print(f"path {path}: {old} -> {new}  ({old / 30:.0f} s -> {new / 30:.0f} s)")
os.makedirs(os.path.dirname(DST), exist_ok=True)
open(DST, "wb").write(d)
print("wrote", os.path.normpath(DST))
