#!/usr/bin/env python3
"""Look for a TABLE of fixed-size rows of u16 in a static range: rows of <stride> bytes where most
of the u16 cells hold one common value (e.g. affinity 'normal'), repeated for many rows.
  python find_rows.py <start> <length> <stride> [minrows=50]"""
import struct, sys
from collections import Counter
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
start, length, stride = (int(x, 0) for x in sys.argv[1:4])
minrows = int(sys.argv[4]) if len(sys.argv) > 4 else 50
blob = b""
for off in range(0, length, 0x10000):
    blob += rd(h, start + off, min(0x10000, length - off)) or b"\0" * min(0x10000, length - off)
cells = stride // 2


def row_ok(o):
    v = struct.unpack_from(f"<{cells}H", blob, o)
    c = Counter(v).most_common(1)[0]
    return c[1] >= cells * 0.6 and c[0] not in (0, 0xFFFF), c[0]


o, reported = 0, 0
while o + stride * minrows <= len(blob) and reported < 20:
    ok, val = row_ok(o)
    if ok:
        n = 0
        while o + (n + 1) * stride <= len(blob) and row_ok(o + n * stride)[0] and row_ok(o + n * stride)[1] == val:
            n += 1
        if n >= minrows:
            print(f"  {start + o:#x}: {n} rows of {stride:#x}, common u16 {val:#06x}")
            reported += 1
            o += n * stride
            continue
    o += 2
