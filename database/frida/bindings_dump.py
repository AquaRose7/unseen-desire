"""Read-only, from outside: the player's keyboard bindings as the mod reads them (Native\\KeyBindings.cs) — for every action
0..0x5F the pad mask and the keyboard codes {u32* codes, u64 count} at *(0x142959770) + 0x1A0 + 0x118 + action * 0x40.
Usage: python bindings_dump.py [first] [last]   (actions in hex; default all). Safe on Haru's running game: it only reads."""
import struct
import sys

import task_dump as td

MANAGER = 0x142959770
BINDINGS, PAD, KEYS, STRIDE = 0x1A0, 0x18, 0x118, 0x40

h = td.k32.OpenProcess(td.PROCESS_QUERY_INFORMATION | td.PROCESS_VM_READ, False, td.find_pid())
q = lambda a: struct.unpack("<Q", td.rpm(h, a, 8))[0]
first = int(sys.argv[1], 16) if len(sys.argv) > 1 else 0
last = int(sys.argv[2], 16) if len(sys.argv) > 2 else 0x5F
manager = q(MANAGER)
print(f"manager {manager:#x}")
for action in range(first, last + 1):
    base = manager + BINDINGS
    pad = struct.unpack("<H", td.rpm(h, base + PAD + action * 2, 2))[0]
    lst = base + KEYS + action * STRIDE
    codes, count = struct.unpack("<QQ", td.rpm(h, lst, 16))
    raw = td.rpm(h, lst, STRIDE).hex(" ")
    vals = []
    if 0x10000 < codes < 0x7FFFFFFFFFFF and 0 < count <= 8:
        vals = [f"{c:#010x}" for c in struct.unpack(f"<{count}I", td.rpm(h, codes, count * 4))]
    print(f"{action:#04x}: pad {pad:#06x} count {count} codes {vals}  | {raw[:96]}")
