#!/usr/bin/env python3
"""Find a small integer inside a work block. python block_find.py <base> <size> <value> [width=2]
Prints every aligned offset holding it (u8 / u16 / u32 per width), with 8 neighbouring bytes."""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
base, size, value = (int(x, 0) for x in sys.argv[1:4])
width = int(sys.argv[4]) if len(sys.argv) > 4 else 2
fmt = {1: "<B", 2: "<H", 4: "<I"}[width]
blob = b""
for off in range(0, size, 0x1000):
    blob += rd(h, base + off, min(0x1000, size - off)) or b"\0" * min(0x1000, size - off)
for off in range(0, len(blob) - width + 1, width):
    if struct.unpack(fmt, blob[off:off + width])[0] == value:
        print(f"  +{off:#06x}  {blob[max(0, off - 4):off + 8].hex(' ')}")
