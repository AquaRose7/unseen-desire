#!/usr/bin/env python3
"""Print qwords of a live object with class names for vtable-looking values (read-only). Temporary battle recon helper.
Usage: python btl_peek.py <addr> [size=0x100]"""
import struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import load_vtables
vt = load_vtables()
h = k32.OpenProcess(0x0410, False, find_pid())
a = int(sys.argv[1], 0); n = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x100
b = rpm(h, a, n)
for o in range(0, len(b) - 7, 8):
    q = struct.unpack_from("<Q", b, o)[0]
    lo, hi = struct.unpack_from("<ii", b, o)
    note = vt.get(q, "")
    if not note and 0x10000 < q < 0x7FFFFFFFFFFF:
        pb = rpm(h, q, 8)
        if pb:
            note = "-> " + vt.get(struct.unpack("<Q", pb)[0], "")
    f = struct.unpack_from("<ff", b, o)
    print(f"+{o:#05x}  {q:016X}  i32 {lo:>11} {hi:>11}  {note}")
