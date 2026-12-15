#!/usr/bin/env python3
"""Confidant details PROFILE (character name + description) - what FUN_140C09D40 draws.

  python coop_profile.py            # the character-id array and each row's cmmHelpMember entries
The draw function takes P = Confidant block + 8 (the handler's piVar1):
  row      = *(short*)(P + 0xCD8 + slot*2)            -> cmmHelpMember row (block + 0xCE0 array)
  message  = cmmHelpMember[row][rank-1]  (u16, 10 per row, 0x14 stride; data = tbl + *(u32*)(tbl+0x10) + 0x10)
  rank     = *(u16*)(P + 0x704 + index*0x18)          (= block + 0x70C + index*0x18, the list row's rank)
The message index is into cmmHelp.bmd (static 0x1428C4328).
"""
import struct
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
BLOCK = 0x1428BE7F8
q = lambda a: struct.unpack("<Q", rd(h, a, 8))[0]
u32 = lambda a: struct.unpack("<I", rd(h, a, 4))[0]

ids = struct.unpack("<16h", rd(h, BLOCK + 0xCE0, 32))
print("block+0xCE0 shorts:", ids)
tbl = q(0x1428C4360)
data = tbl + u32(tbl + 0x10) + 0x10
print(f"cmmHelpMember {tbl:#x} data {data:#x}")
for row in range(0, 40):
    vals = struct.unpack("<10H", rd(h, data + row * 0x14, 0x14))
    print(f"  row {row:2d}: {vals}")
