#!/usr/bin/env python3
"""Is a game flag (BIT) set? The game's own test, done from outside (RE_FINDINGS §43b):

  16 special flags: pairs {u32 flag, u32 mask} at 0x14188E4E0 → (u32 @0x1428DF270 & mask) != 0
  otherwise: section = *(u64*)(0x142511310 + (flag >> 28) * 16)
             word    = *(u32*)(section + ((flag >> 5) & 0x7FFFFF) * 4);  set = word >> (flag & 31) & 1

  python flag_check.py 0x18C 0x180 0x40000103
"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())


def is_set(flag):
    special = rd(h, 0x14188E4E0, 16 * 8)
    for i in range(16):
        f, mask = struct.unpack_from("<II", special, i * 8)
        if f == flag:
            word = struct.unpack("<I", rd(h, 0x1428DF270, 4))[0]
            return (word & mask) != 0, "special"
    section = struct.unpack("<Q", rd(h, 0x142511310 + (flag >> 28) * 16, 8))[0]
    word = struct.unpack("<I", rd(h, section + ((flag >> 5) & 0x7FFFFF) * 4, 4))[0]
    return (word >> (flag & 31)) & 1 == 1, f"section {flag >> 28}"


for a in sys.argv[1:]:
    fl = int(a, 0)
    print(f"{fl:#x}: {is_set(fl)}")
