#!/usr/bin/env python3
"""The field's LIVE DOOR LIST, read-only, the mod's own path (Native/DoorModels.cs): map = field work + 0x2A0, list = map + 0x7788 (+ 4 stride,
+ 8 count, + 0x10 rows), each a laid-out model (head >> 58 = 13; id = head >> 36 & 0x3FFF): + 0x300 its transform (position at + 0xA0),
+ 0x371 which of the handles at + 0x2F0 / + 0x2F8 is its model, model + 0x70 the animation (u16 + 100 >> (byte + 0x66 & 0x1F) & 1 = one plays,
i32 + 0x20 which: 0 / 10 shut, 2 open, -1 none). Rooms load near Joker: a door far away may not be listed yet.
Usage: python door_list.py [x z radius]   (only the doors within radius cm of (x, z))  - the doors audit's live check, 2026-11-28 night."""
import struct, sys
from task_dump import find_pid, rpm

from task_dump import k32
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
i32 = lambda a: struct.unpack("<i", rpm(h, a, 4) or b"\0" * 4)[0]

node, fid = q(0x142900BF8), q(0x142900BF0)
if not node or q(node + 0xB8) != fid: sys.exit("no field")
work = q(node + 0x48)
major, minor = struct.unpack("<HH", rpm(h, work + 0x1F0, 4))
near = [float(a) for a in sys.argv[1:4]] if len(sys.argv) >= 4 else None
lst = q(q(work + 0x2A0) + 0x7788)
stride, count, rows = i32(lst + 4), i32(lst + 8), q(lst + 0x10)
print("field %d_%d: %d entries" % (major, minor, count))
for i in range(max(0, min(count, 256))):
    door = q(rows + i * stride)
    if not door: continue
    head = q(door)
    if head >> 58 != 13: continue
    tr = q(door + 0x300)
    if not tr: continue
    x, y, z = struct.unpack("<3f", rpm(h, tr + 0xA0, 12))
    if near and ((x - near[0]) ** 2 + (z - near[1]) ** 2) ** 0.5 > near[2]: continue
    which = rpm(h, door + 0x371, 1)[0]
    model = q(door + 0x2F0 + (0 if which == 0 else 8))
    anim = q(model + 0x70) if model else 0
    state = -1
    if anim:
        bits = struct.unpack("<H", rpm(h, anim + 100, 2))[0]
        shift = rpm(h, anim + 0x66, 1)[0] & 0x1F
        if bits >> shift & 1: state = i32(anim + 0x20)
    print("  id %5d at (%.0f, %.0f, %.0f) state %d" % ((head >> 36) & 0x3FFF, x, y, z, state))
