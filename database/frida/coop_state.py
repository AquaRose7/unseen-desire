#!/usr/bin/env python3
"""The Confidant state array (*(0x1428C4248), 24 x 0x10: +4 u16 flags, +6 u16 Confidant id, +8 u16
rank) and each one's cmmFormat.ctd row (static 0x1428C4330, 0xBC stride: +0x10 int person,
+0x24 flag, +0x28 byte party id for the name). python coop_state.py"""
import struct
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
arr = q(0x1428C4248)
fmt = q(0x1428C4330)
fdata = fmt + struct.unpack("<I", rd(h, fmt + 0x10, 4))[0] + 0x10
print(f"array {arr:#x}  cmmFormat data {fdata:#x}")
for i in range(24):
    e = rd(h, arr + i * 0x10, 0x10)
    flags, cid, rank = struct.unpack_from("<HHH", e, 4)
    if cid == 0:
        continue
    row = rd(h, fdata + cid * 0xBC, 0xBC)
    person, flag24, party = struct.unpack_from("<i", row, 0x10)[0], struct.unpack_from("<i", row, 0x24)[0], row[0x28]
    print(f"  [{i:2d}] {e.hex(' ')}  id {cid} flags {flags:#x} rank {rank}  fmt person {person} flag {flag24:#x} party {party}")
