#!/usr/bin/env python3
"""Snapshot every object the battle Package reaches (depth 3, 0x400 bytes each), press one pad token, snapshot again and
print the small-integer / unit-pointer fields that changed — for a battle screen whose cursor is not in the known
objects (Battle Intel, RE_FINDINGS §56c). Usage: python reach_diff.py [token=right] [depth=3]"""
import json, struct, subprocess, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task
PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
node, pkg = find_task(h, "battle")
vt = {int(k, 16): v.split("@")[0] for k, v in json.load(open("btl_vtables.json")).items()}
names = {}
for off in (0x110, 0x130):
    e = q(pkg + off)
    while e > 0x10000:
        part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
        uid = struct.unpack("<I", rpm(h, dat + 8, 4))[0]
        tag = ("e" if off == 0x130 else "a") + str(uid)
        names[part] = "part:" + tag; names[unit] = "unit:" + tag; names[dat] = "dat:" + tag
        e = q(e)
depth = int(sys.argv[2]) if len(sys.argv) > 2 else 3
def collect():
    objs, paths = {}, {}
    todo = [(pkg, "pkg", 0), (q(node + 0x50), "mw", 0)]
    while todo:
        p, path, d = todo.pop()
        if p in objs: continue
        b = rpm(h, p, 0x400)
        if not b: continue
        objs[p] = b; paths[p] = path + (f"<{vt[q(p)]}>" if q(p) in vt else "")
        if d < depth:
            for o in range(0, 0x400, 8):
                v = struct.unpack_from("<Q", b, o)[0]
                if 0x10000 < v < 0x7FFFFFFFFFFF and v not in objs and v not in names: todo.append((v, f"{path}+{o:X}>", d + 1))
    return objs, paths
A, P = collect()
subprocess.run([PAD, "front", "wait:300", sys.argv[1] if len(sys.argv) > 1 else "right", "wait:1000"], capture_output=True)
for p, a in A.items():
    b = rpm(h, p, 0x400)
    if not b: continue
    for o in range(0, 0x400, 8):
        x, y = struct.unpack_from("<Q", a, o)[0], struct.unpack_from("<Q", b, o)[0]
        if x == y: continue
        heap = lambda v: 0x1000000 < v < 0x7FFFFFFFFFFF
        if x in names or y in names or (heap(x) and heap(y)):
            print(P[p], f"+{o:X}", names.get(x, hex(x)), "->", names.get(y, hex(y)), vt.get(q(y), ""))
    for o in range(0, 0x400, 4):
        x, y = struct.unpack_from("<i", a, o)[0], struct.unpack_from("<i", b, o)[0]
        if x != y and -2 <= x <= 16 and -2 <= y <= 16: print(P[p], f"+{o:X}", x, "->", y)
print(len(A), "objects")
