#!/usr/bin/env python3
"""A task's WORK struct: save it, then diff two saves (read-only, temporary — the Lockdown picker hunt, 2026-10-21).
  python task_work_diff.py save TASK LABEL [SIZE]   snaps\\work_LABEL.bin (SIZE default 0x800)
  python task_work_diff.py diff A B                 every u32 that differs"""
import os, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
if sys.argv[1] == "save":
    h = k32.OpenProcess(0x0410, False, find_pid())
    node, work = find_task(h, sys.argv[2])
    size = int(sys.argv[4], 0) if len(sys.argv) > 4 else 0x800
    blob = rpm(h, work, size) or b""
    os.makedirs(D, exist_ok=True)
    open(os.path.join(D, f"work_{sys.argv[3]}.bin"), "wb").write(struct.pack("<Q", work) + blob)
    print(f"saved {sys.argv[3]}: work 0x{work:X}, {len(blob)} bytes")
else:
    a = open(os.path.join(D, f"work_{sys.argv[2]}.bin"), "rb").read()
    b = open(os.path.join(D, f"work_{sys.argv[3]}.bin"), "rb").read()
    print(f"work 0x{struct.unpack_from('<Q', a)[0]:X} -> 0x{struct.unpack_from('<Q', b)[0]:X}")
    a, b = a[8:], b[8:]
    for o in range(0, min(len(a), len(b)) // 4 * 4, 4):
        x, y = struct.unpack_from("<I", a, o)[0], struct.unpack_from("<I", b, o)[0]
        if x != y:
            print(f"  +0x{o:03X}: {x:#010x} -> {y:#010x}  ({x} -> {y})")
