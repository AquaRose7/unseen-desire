#!/usr/bin/env python3
"""NAME.TBL as the game holds it: 19 sections, each {u16 offsets[], u16 count, char strings[]}
at fixed statics (parser FUN_140D77D00, RE_FINDINGS §43d).

  python name_tbl.py                 # first entries of every section
  python name_tbl.py 8 2 8 6 14 1    # (section, index) pairs
"""
import struct, sys
from slot_info import k32, pid_of, rd

# (offsets ptr, count u16, strings ptr) per section, in the parser's order
SECTIONS = [
    (0x1428e7a28, 0x1428e7a38, 0x1428e7a30), (0x1428e7a40, 0x1428e7a3c, 0x1428e7a48),
    (0x1428e7a50, 0x1428e7a60, 0x1428e7a58), (0x1428e7a68, 0x1428e7a64, 0x1428e7a70),
    (0x1428e7a78, 0x1428e7a88, 0x1428e7a80), (0x1428e7aa0, 0x1428e7ab0, 0x1428e7aa8),
    (0x1428e7ab8, 0x1428e7ab4, 0x1428e7ac0), (0x1428e7ac8, 0x1428e7ad8, 0x1428e7ad0),
    (0x1428e7ae0, 0x1428e7adc, 0x1428e7ae8), (0x1428e7af0, 0x1428e7b00, 0x1428e7af8),
    (0x1428e7b08, 0x1428e7b04, 0x1428e7b10), (0x1428e7b18, 0x1428e7b28, 0x1428e7b20),
    (0x1428e7a98, 0x1428e7a8c, 0x1428e7a90), (0x1428e7b30, 0x1428e7b2c, 0x1428e7b38),
    (0x1428e7b40, 0x1428e7b50, 0x1428e7b48), (0x1428e7b58, 0x1428e7b54, 0x1428e7b60),
    (0x1428e7b68, 0x1428e7b78, 0x1428e7b70), (0x1428e7b80, 0x1428e7b7c, 0x1428e7b88),
    (0x1428e7b90, 0x1428e7ba0, 0x1428e7b98),
]
h = k32.OpenProcess(0x0410, False, pid_of())


def q(a): return struct.unpack("<Q", rd(h, a, 8))[0]


def name(sec, idx):
    offs, cnt, strs = SECTIONS[sec]
    count = struct.unpack("<H", rd(h, cnt, 2))[0]
    if idx >= count:
        return None
    off = struct.unpack("<H", rd(h, q(offs) + idx * 2, 2))[0]
    return rd(h, q(strs) + off, 0x40).split(b"\0")[0].decode("utf-8", "replace")


if len(sys.argv) == 1:
    for s in range(len(SECTIONS)):
        count = struct.unpack("<H", rd(h, SECTIONS[s][1], 2))[0]
        print(s, count, [name(s, i) for i in range(1, 4)])
else:
    a = [int(x, 0) for x in sys.argv[1:]]
    for s, i in zip(a[0::2], a[1::2]):
        print(f"({s},{i}) -> {name(s, i)!r}")
