#!/usr/bin/env python3
"""Read a screen's header/description TEXT NODE through the game's own pointers.

  python ui_text.py load 0xFC8 0x2C8        # task, work offset -> layout root, root offset -> text node
The string sits at textnode+0x9C (node: +0x00 0x10, +0x0C x, +0x10 y, +0x24/+0x28 scale, +0x2C rgba).
Read-only, external."""
import struct, sys
import slot_info as s

def main():
    task, o1, o2 = sys.argv[1], int(sys.argv[2], 0), int(sys.argv[3], 0)
    h = s.k32.OpenProcess(0x0410, False, s.pid_of())
    w = s.find_work(h, task)
    print(f"{task} work = {w:#x}")
    if not w: return
    r = s.rd(h, w + o1, 8); root = struct.unpack("<Q", r)[0] if r else 0
    print(f"  root = {root:#x}")
    r = s.rd(h, root + o2, 8) if root else None; node = struct.unpack("<Q", r)[0] if r else 0
    print(f"  node = {node:#x}  (root+{node-root:#x})" if node else "  node = 0")
    b = s.rd(h, node, 0x19C) if node else None
    if b:
        x, y = struct.unpack_from("<ff", b, 0x0C)
        print(f"  type={struct.unpack_from('<I', b, 0)[0]:#x} x={x} y={y}")
        print("  text =", repr(b[0x9C:].split(b'\0')[0].decode('utf-8', 'replace')))

if __name__ == "__main__":
    main()
