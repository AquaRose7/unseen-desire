#!/usr/bin/env python3
"""The player's LIVE keyboard bindings, every action (read-only; RE_FINDINGS §50c, Native/KeyBindings.cs): input manager
*(0x142959770) + 0x1A0 + 0x118 + action * 0x40 = {u32* codes, u64 count}, codes 0x0002xxxx = USB HID usage. Prints each
action's keys; with a key letter, only the actions bound to it. Usage: python keys_dump.py [G]"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
u = lambda a, n=8: struct.unpack("<Q" if n == 8 else "<I", rd(h, a, n) or bytes(n))[0]
HID = {**{0x04 + i: chr(ord("A") + i) for i in range(26)}, **{0x1E + i: str((i + 1) % 10) for i in range(10)},
       0x28: "Enter", 0x29: "Escape", 0x2A: "Backspace", 0x2B: "Tab", 0x2C: "Space", 0xE0: "LCtrl", 0xE1: "LShift",
       0xE2: "LAlt", 0xE4: "RCtrl", 0xE5: "RShift", 0xE6: "RAlt", 0x4F: "Right", 0x50: "Left", 0x51: "Down", 0x52: "Up"}
want = sys.argv[1].upper() if len(sys.argv) > 1 else None
m = u(0x142959770)
for action in range(0x60):
    lst = m + 0x1A0 + 0x118 + action * 0x40
    codes, count = u(lst), u(lst + 8)
    if not codes or not 0 < count <= 6:
        continue
    keys = []
    for k in range(count):
        c = u(codes + k * 4, 4)
        if c >> 16 == 2:
            keys.append(HID.get(c & 0xFFFF, f"usage {c & 0xFFFF:#x}"))
    if keys and (want is None or want in keys):
        print(f"action {action:3}: {', '.join(keys)}")
