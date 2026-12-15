"""Read-only: each weak-wall model M091_100 with the fields that marked the real one (2026-10-24): + 0x10, + 0x260, + 0x2E8,
the animation (+ 0xA8). Usage: python walls_marks.py"""
import struct, sys
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
i32 = lambda a: struct.unpack("<i", rd(h, a, 4) or bytes(4))[0]
m = q(0x1429048C0 + 13 * 8)
n = 0
while m and n < 400:
    head = q(m)
    if ((head >> 20) & 0xFFF, head & 0xFFFF) == (91, 100):
        node = q(m + 0x60 * 8)
        x, y, z = struct.unpack("<3f", rd(h, node + 0xA0, 12) or bytes(12))
        print(f"({x:.0f}, {z:.0f})  +0x10 {q(m + 0x10):#x}  +0x260 {q(m + 0x260):#x}  +0x2E8 {q(m + 0x2E8) & 0xFFFFFFFF:#010x}  anim {i32(m + 0xA8)}")
    m = q(m + 0x2C8)
    n += 1
