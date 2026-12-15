#!/usr/bin/env python3
"""The battle Gui's ELEMENTS right now (read-only): every node of the four element lists (Gui + 0x28 / + 0x30 / + 0x38 / + 0x40 →
nodes: + 0x10 the element, + 0x30 the next) and the + 0x30 root's first links, each element's vtable with the RTTI-ish name the
mod's notes use when known. Run it in two states and diff the output (what is up only while the gun's aim stands after a 1 More).
Usage: python gui_elements.py [label]"""
import struct, sys
from slot_info import k32, pid_of, rd, find_work

KNOWN = {0x14198BBC8: "guiGunSelect", 0x14198BCF8: "guiRush"}
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
pkg = find_work(h, "battle")
gui = q(pkg + 0x330) if pkg else 0
print(f"{sys.argv[1] if len(sys.argv) > 1 else ''}: package {pkg:#x} gui {gui:#x} panel {q(gui + 0x10):#x}")
seen = set()
for lst in (0x28, 0x30, 0x38, 0x40):
    node, n = q(gui + lst), 0
    while node > 0x10000 and n < 128 and node not in seen:
        seen.add(node)
        el = q(node + 0x10)
        vt = q(el) if el > 0x10000 else 0
        print(f"  list+{lst:#x} #{n:2}: el {el:#x} vt {vt:#x} {KNOWN.get(vt, '')}")
        node = q(node + 0x30); n += 1
root = q(gui + 0x30)
for link in range(0, 0x40, 8):
    node = q(root + link) if root else 0
    el = q(node + 0x10) if node > 0x10000 else 0
    if el > 0x10000:
        print(f"  root+{link:#x}: el {el:#x} vt {q(el):#x} {KNOWN.get(q(el), '')}")
