#!/usr/bin/env python3
"""Find a known integer (money, HP, a count read off the screen) in a memory range.

  python find_value.py 113960                       # the save-data block 0x142851A90 (+0x18118)
  python find_value.py 113960 0x142800000 0x200000  # any range: start, length
Prints every aligned u32 / u16 hit. Read-only, external. A static hit is a fixed address.
"""
import struct, sys
from slot_info import k32, pid_of, rd

value = int(sys.argv[1], 0)
start = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x142851A90
length = int(sys.argv[3], 0) if len(sys.argv) > 3 else 0x18118
h = k32.OpenProcess(0x0410, False, pid_of())
for off in range(0, length, 0x1000):
    b = rd(h, start + off, min(0x1000, length - off))
    if not b:
        continue
    for i in range(0, len(b) - 3, 2):
        if i % 4 == 0 and struct.unpack_from("<I", b, i)[0] == value:
            print(f"u32 hit at {start + off + i:#x}  (block +{off + i:#x})")
        elif value < 0x10000 and struct.unpack_from("<H", b, i)[0] == value:
            print(f"u16 hit at {start + off + i:#x}  (block +{off + i:#x})")
