#!/usr/bin/env python3
"""Find battle objects by VTABLE (read-only, temporary — the Showtime prompt hunt, 2026-10-21): walks pointers from the
Package and its Gui two levels deep and prints every object whose first qword is the given vtable (default guiCooperate).
  python btl_find_vt.py [0x14198BA88]"""
import struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

want = int(sys.argv[1], 16) if len(sys.argv) > 1 else 0x14198BA88
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
node, pkg = find_task(h, "battle")
gui = q(pkg + 0x330)
heap = lambda p: 0x10000000 <= p < 0x7FF000000000 and not (0x140000000 <= p < 0x160000000)
seen, found = set(), []


def visit(addr, path, depth):
    if addr in seen or not heap(addr):
        return
    seen.add(addr)
    blob = rpm(h, addr, 0x400)
    if not blob:
        return
    if struct.unpack_from("<Q", blob, 0)[0] == want:
        found.append((addr, path))
    if depth == 0:
        return
    for o in range(0, len(blob) - 7, 8):
        p = struct.unpack_from("<Q", blob, o)[0]
        if heap(p):
            visit(p, f"{path}+0x{o:X}", depth - 1)


visit(gui, "gui", 3)
visit(pkg, "pkg", 2)
print(f"package 0x{pkg:X} gui 0x{gui:X}; objects with vtable 0x{want:X}:")
for a, p in found:
    print(f"  0x{a:X}  via {p}")
