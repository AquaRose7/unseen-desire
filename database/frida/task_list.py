#!/usr/bin/env python3
"""Every task now (read-only): name, update function, work. Usage: python task_list.py [out.txt]  (two runs + diff = what a
screen added)."""
import struct, sys
from slot_info import k32, pid_of, rd, HEADS

h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
lines = []
for head, nxt in HEADS:
    node, seen = q(head), set()
    while node and node not in seen and len(seen) < 400:
        seen.add(node)
        b = rd(h, node, 0x90)
        if not b: break
        np_ = struct.unpack_from("<Q", b, 0x18)[0]
        nb = rd(h, np_, 0x40) if 0x10000 < np_ < 0x7FFFFFFFFFFF else None
        name = (nb or b"?").split(b"\0")[0].decode("latin-1")
        lines.append("%s\t%#x\t%#x" % (name, struct.unpack_from("<Q", b, 0x30)[0], struct.unpack_from("<Q", b, 0x48)[0]))
        node = struct.unpack_from("<Q", b, nxt)[0]
out = "\n".join(lines) + "\n"
if len(sys.argv) > 1: open(sys.argv[1], "w", encoding="utf-8").write(out)
else: print(out)
