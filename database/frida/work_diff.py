#!/usr/bin/env python3
"""A task's work, before and after (read-only): python work_diff.py save <task> <file> [bytes=0x400]  |  diff <a> <b>
Prints the small-integer dwords / words that differ — a cursor found with one key press between two saves."""
import struct, sys
from slot_info import k32, pid_of, rd, find_work

if sys.argv[1] == "save":
    h = k32.OpenProcess(0x0410, False, pid_of())
    n = int(sys.argv[4], 16) if len(sys.argv) > 4 else 0x400
    w = find_work(h, sys.argv[2])
    open(sys.argv[3], "wb").write(rd(h, w, n) or b"")
    print("saved", hex(w))
else:
    a, b = open(sys.argv[2], "rb").read(), open(sys.argv[3], "rb").read()
    for o in range(0, min(len(a), len(b)) - 1, 2):
        x, y = struct.unpack_from("<H", a, o)[0], struct.unpack_from("<H", b, o)[0]
        if x != y: print(f"+{o:#x}: {x} -> {y}")
