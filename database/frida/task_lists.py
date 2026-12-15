#!/usr/bin/env python3
"""A task's MouseWork LISTS (read-only, temporary — the Velvet pickers, 2026-10-21): every MouseWork slot holding the game's
standard list (vtable 0x14199D560) with its count (+ 0x20) and cursor (+ 0x5C), and the work's first ints.
  python task_lists.py TASK [WORDS]"""
import struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
node, work = find_task(h, sys.argv[1])
mw = q(node + 0x50)
print(f"{sys.argv[1]}: node 0x{node:X} work 0x{work:X} mousework 0x{mw:X}")
for slot in range(0, 0x100, 8):
    el = q(mw + slot) if mw > 0x10000 else 0
    if el > 0x10000 and q(el) == 0x14199D560:
        cnt, cur = struct.unpack("<i", rpm(h, el + 0x20, 4))[0], struct.unpack("<i", rpm(h, el + 0x5C, 4))[0]
        print(f"  list slot 0x{slot:X}: count {cnt} cursor {cur}")
words = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x20
b = rpm(h, work, words * 4) or b""
print("  work:", " ".join(f"{o * 4:X}:{struct.unpack_from('<i', b, o * 4)[0]}" for o in range(len(b) // 4)
                         if abs(struct.unpack_from('<i', b, o * 4)[0]) < 0x10000))
