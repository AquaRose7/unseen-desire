#!/usr/bin/env python3
"""Project every living enemy (btl::Unit + 0xB0 x / + 0xB8 z, y = 0) through the battle camera's VIEW matrix —
gfw::Camera (Package + 0x40) + 0x120 -> + 0x20, 4x4 floats row-major, translation row at + 0x50 — and print them left to
right as the target cursor steps (RE_FINDINGS §56b). Usage: python view_order.py [allies]"""
import struct
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
node, pkg = find_task(h, "battle")
m = struct.unpack("<16f", rpm(h, q(q(pkg + 0x40) + 0x120) + 0x20, 64))
names = {5: "Snowman", 104: "Leafy", 98: "Horse", 4: "Pyro"}
import sys
side = 0x110 if len(sys.argv) > 1 and sys.argv[1] == "allies" else 0x130
names.update({1: "Joker", 2: "Skull", 3: "Mona", 4: "Panther"} if side == 0x110 else {})
rows = []
e = q(pkg + side)
while e > 0x10000:
    part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
    uid = struct.unpack("<I", rpm(h, dat + 8, 4))[0]
    x, y, z = struct.unpack("<3f", rpm(h, unit + 0xB0, 12))
    vx = x * m[0] + y * m[4] + z * m[8] + m[12]
    vz = x * m[2] + y * m[6] + z * m[10] + m[14]
    rows.append((vx / -vz if vz < 0 else float("inf"), names.get(uid, uid)))
    e = q(e)
print(" < ".join(f"{n} ({s:.3f})" for s, n in sorted(rows)))
