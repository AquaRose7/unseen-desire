#!/usr/bin/env python3
"""Dump a loaded FTD table the game reaches through a static pointer.

  python ftd_dump.py 0x1428C4410            # guess the stride from the data, print the first entries
  python ftd_dump.py 0x1428C4410 0x30 1 2 7  # given stride, print chosen indexes
FTD: data = table + *(u32*)(table+0x10); count = *(u32*)(data+8) (ROWS for some tables); entries at data+0x10.
"""
import re, struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
static = int(sys.argv[1], 0)
table = struct.unpack("<Q", rd(h, static, 8))[0]
data = table + struct.unpack("<I", rd(h, table + 0x10, 4))[0]
count = struct.unpack("<I", rd(h, data + 8, 4))[0]
blob = rd(h, data + 0x10, 0x2000) or b""
if len(sys.argv) > 2:
    stride = int(sys.argv[2], 0)
else:   # distance between the first two string starts
    starts = [m.start() for m in re.finditer(rb"(?<=\x00)[ -~]{2,}", blob[:0x400])]
    stride = (starts[1] - starts[0]) if len(starts) > 1 else 0x20
print(f"table {table:#x} data {data + 0x10:#x} count {count} stride {stride:#x}")
idx = [int(x, 0) for x in sys.argv[3:]] or range(min(16, max(count, 16)))
for i in idx:
    e = rd(h, data + 0x10 + i * stride, stride) or b""
    text = e.split(b"\0")[0].decode("utf-8", "replace")
    print(f"  {i:3d}: {text!r}")
