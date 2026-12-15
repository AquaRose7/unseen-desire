#!/usr/bin/env python3
"""Resolve a block of static pointers and name the loaded table each one points at.

  python static_tables.py 0x142959680 0x100
For every qword in [start, start+len) that points into readable memory, prints the nearest
preceding "*.ttd / *.ctd / *.ftd / *.bmd" file name (searching back up to 0x200 bytes) and the
first strings after the pointer. The fastest way to map a manager's table block.
"""
import re, struct, sys
from slot_info import k32, pid_of, rd

start, length = int(sys.argv[1], 0), int(sys.argv[2], 0)
h = k32.OpenProcess(0x0410, False, pid_of())
blk = rd(h, start, length) or b""
name_re = re.compile(rb"[A-Za-z0-9_]+\.(?:ttd|ctd|ftd|bmd|bf|tbl)")
for off in range(0, len(blk) - 7, 8):
    p = struct.unpack_from("<Q", blk, off)[0]
    if not (0x10000 < p < 0x7FFFFFFFFFFF):
        continue
    back = rd(h, p - 0x200, 0x200) or b""
    names = name_re.findall(back)
    fwd = rd(h, p, 0x100) or b""
    strs = [s.decode("ascii", "replace") for s in re.findall(rb"[ -~]{4,}", fwd)][:3]
    print(f"{start + off:#x} -> {p:#x}  {names[-1].decode() if names else '-':32s} {strs}")
