#!/usr/bin/env python3
"""NETWORK FUSION probe (temporary, 2026-10-21): the task fclCmbPublic's state (work + 0x28), its MouseWork lists (node + 0x50:
every slot whose element has the list vtable 0x14199D560 — count + 0x20, cursor + 0x5C) and Igor's bubble id (fclCmbRoot
work + 0x38 flags, + 0x40 id). Read-only.
  python pub_probe.py [save LABEL]     save = also snaps\\work_pub_LABEL.bin (the 0x1AF0 work)"""
import os, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

LIST_VT = 0x14199D560
h = k32.OpenProcess(0x0410, False, find_pid())


def q(a):
    b = rpm(h, a, 8)
    return struct.unpack("<Q", b)[0] if b else 0


def i32(a):
    b = rpm(h, a, 4)
    return struct.unpack("<i", b)[0] if b else None


found = find_task(h, "fclCmbPublic")
if not found or not found[1]:
    print("fclCmbPublic: not open")
else:
    node, work = found
    print(f"fclCmbPublic node 0x{node:X} work 0x{work:X} state {i32(work + 0x28)}  +0x1adc {i32(work + 0x1ADC)}"
          f"  +0x1994 {i32(work + 0x1994)} +0x1998 {i32(work + 0x1998)}")
    mw = q(node + 0x50)
    for slot in range(0, 0x100, 8):
        el = q(mw + slot) if mw > 0x10000 else 0
        if el > 0x10000 and q(el) == LIST_VT:
            print(f"  list slot 0x{slot:X}: count {i32(el + 0x20)} cursor {i32(el + 0x5C)}")
    if len(sys.argv) > 2 and sys.argv[1] == "save":
        d = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
        os.makedirs(d, exist_ok=True)
        open(os.path.join(d, f"work_pub_{sys.argv[2]}.bin"), "wb").write(struct.pack("<Q", work) + (rpm(h, work, 0x1AF0) or b""))
        print("saved", sys.argv[2])
root = find_task(h, "fclCmbRoot")
if root and root[1]:
    fl = rpm(h, root[1] + 0x38, 1)
    print(f"root bubble flags {fl[0] if fl else None} id {i32(root[1] + 0x40)}")
