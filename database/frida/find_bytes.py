#!/usr/bin/env python3
"""Find an ASCII string in a memory range and show its surroundings.

  python find_bytes.py Haru                       # the save-data block 0x142851A90 (+0x18118)
  python find_bytes.py Haru 0x142800000 0x300000
"""
import sys
from slot_info import k32, pid_of, rd

needle = sys.argv[1].encode()
start = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x142851A90
length = int(sys.argv[3], 0) if len(sys.argv) > 3 else 0x18118
h = k32.OpenProcess(0x0410, False, pid_of())
for off in range(0, length, 0x1000):
    b = rd(h, start + off, min(0x1000 + 0x40, length - off))
    if not b:
        continue
    i = b.find(needle)
    while 0 <= i < 0x1000:
        a = start + off + i
        ctx = rd(h, a - 0x20, 0x60) or b""
        txt = "".join(chr(c) if 32 <= c < 127 else "." for c in ctx)
        print(f"{a:#x} (block +{off + i:#x})  {txt}")
        i = b.find(needle, i + 1)
