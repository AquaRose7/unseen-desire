#!/usr/bin/env python3
"""Tutorial / synopsis titles by (category, entry) — the game's ttrTitleName_* tables.

  python ttr_title.py 0 22 0 39 3 2        # pairs of category, entry
Categories: 0 BATTLE 1 COMBINE 2 DAILY 3 DUNGEON 4 SYSTEM 5 STORY 6 MYPALACE (RE_FINDINGS §43b).
⚠ The tables hold every entry, unseen ones included — look up only what the screen lists.
"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())


def title(cat, entry):
    tbl_index = struct.unpack("<I", rd(h, 0x14196D350 + cat * 4, 4))[0]
    table = struct.unpack("<Q", rd(h, 0x1429596A0 + (tbl_index + 2) * 8, 8))[0]
    data = table + struct.unpack("<I", rd(h, table + 0x10, 4))[0]
    count = struct.unpack("<I", rd(h, data + 8, 4))[0]
    if entry >= count:
        return None
    return rd(h, data + 0x10 + entry * 0x40, 0x40).split(b"\0")[0].decode("utf-8", "replace")


a = [int(x, 0) for x in sys.argv[1:]]
for c, e in zip(a[0::2], a[1::2]):
    print(f"({c},{e}) -> {title(c, e)!r}")
