#!/usr/bin/env python3
"""Snapshot the guiGunSelect element (Gui + 0x30 → root + 0x8 → + 0x10), 0x400 bytes, plus the Gui's first 0x400 bytes, to
<file>; with a second file, diff the two (dwords that differ, list pointers that change every frame left out).
Usage: python gun_snap.py save <file> | python gun_snap.py diff <a> <b>"""
import struct, sys
from slot_info import k32, pid_of, rd, find_work

if sys.argv[1] == "save":
    h = k32.OpenProcess(0x0410, False, pid_of())
    q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
    pkg = find_work(h, "battle"); gui = q(pkg + 0x330); root = q(gui + 0x30)
    el = q(q(root + 8) + 0x10)
    open(sys.argv[2], "wb").write((rd(h, el, 0x400) or b"\0" * 0x400) + (rd(h, gui, 0x400) or b"\0" * 0x400))
    print("saved", hex(el), hex(gui))
else:
    a, b = open(sys.argv[2], "rb").read(), open(sys.argv[3], "rb").read()
    for base, name in ((0, "gun"), (0x400, "gui")):
        for o in range(0, 0x400, 4):
            x, y = a[base + o:base + o + 4], b[base + o:base + o + 4]
            if x != y and o not in (0x58, 0x5C, 0x60, 0x64):
                print(f"{name} +{o:#x}: {struct.unpack('<I', x)[0]:#x} -> {struct.unpack('<I', y)[0]:#x}")
