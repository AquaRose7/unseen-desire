#!/usr/bin/env python3
"""Snapshot the rail map's work (task fld_lmap), press pad tokens, snapshot again; print every u16
that changed (any value), with the selected station before/after.
python lmap_diff.py "<pad tokens>" [span=0x5200]"""
import struct, subprocess, sys, time
from slot_info import k32, pid_of, rd, HEADS

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
span = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x5200


def work(name):
    for head, nxt in HEADS:
        node, n = q(head), 0
        while node and n < 400:
            n += 1
            if (rd(h, q(node + 0x18), 40) or b"").split(b"\0")[0] == name.encode():
                return q(node + 0x48)
            node = q(node + nxt)
    return 0


w = work("fld_lmap")
a = rd(h, w, span)
subprocess.run([PAD, "front", "wait:200", *sys.argv[1].split()], capture_output=True)
time.sleep(0.5)
b = rd(h, w, span)
print(f"lmap {w:#x} sel {struct.unpack_from('<i', a, 0x4ffc)[0]} -> {struct.unpack_from('<i', b, 0x4ffc)[0]}")
for o in range(0, min(len(a), len(b)) - 1, 2):
    u, v = struct.unpack_from("<H", a, o)[0], struct.unpack_from("<H", b, o)[0]
    if u != v and (u < 0x400 or v < 0x400):
        print(f"  +{o:#06x}: {u} -> {v}")
