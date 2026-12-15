#!/usr/bin/env python3
"""The calendar's DAILY LOG as FUN_140D5B290 reads it: two bytes per day at 0x14286942C
(+0 = line 1, the "slot 1" byte; +1 = line 0, the "slot 0" byte), indexed by the game's day number
(thunk_FUN_14af74410(month, day), <= 0x16C); each non-zero byte indexes cmmNetReportTable.ctd
(static 0x1428C43F0, records of 0x34 = u32 kind + 0x30 text).  python daily_log.py"""
import struct
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
arr = rd(h, 0x14286942C, 0x16D * 2)
tbl = struct.unpack("<Q", rd(h, 0x1428C43F0, 8))[0]
data = tbl + struct.unpack("<I", rd(h, tbl + 0x10, 4))[0] + 0x10
text = lambda i: (rd(h, data + i * 0x34 + 4, 0x30) or b"").split(b"\0")[0].decode("utf-8", "replace")
for d in range(0x16D):
    s1, s0 = arr[d * 2], arr[d * 2 + 1]
    if s0 or s1:
        print(f"  day {d:3d}: slot0 {s0:3d} {text(s0)!r:40} slot1 {s1:3d} {text(s1)!r}")
