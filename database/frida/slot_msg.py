#!/usr/bin/env python3
"""Read message N of the file behind message-window slot S (the dialogue reader's arithmetic).

  python slot_msg.py 2 0xE1 7 0xE1 9 0xE1     # (slot, message) pairs
"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())


def text(a, n=600):
    b = rd(h, a, n) or b""
    out, i = [], 0
    while i < len(b):
        c = b[i]
        if c == 0:
            break
        if c >= 0xF0:
            i += max(2, 2 * (c & 0x0F)); continue
        if c >= 0x80:
            out.append("~"); i += 2; continue
        out.append(chr(c) if c != 0x0A else " "); i += 1
    return "".join(out)


def message(slot, idx):
    ctx = struct.unpack("<Q", rd(h, 0x142952E78 + slot * 0x40, 8))[0]
    bmd = struct.unpack("<Q", rd(h, ctx + 8, 8))[0]
    count = struct.unpack("<I", rd(h, bmd + 0x18, 4))[0]
    if idx >= count:
        return None
    entry = bmd + (idx + 4) * 8
    kind, off = struct.unpack("<II", rd(h, entry, 8))
    rec = entry + off + 4
    name = rd(h, rec, 24).split(b"\0")[0].decode("ascii", "replace")
    pages = struct.unpack("<h", rd(h, rec + 0x18, 2))[0]
    out = []
    for p in range(max(0, min(pages, 8))):
        ps = rec + 0x1C + p * 4
        out.append(text(ps + struct.unpack("<I", rd(h, ps, 4))[0]))
    return f"{name}: {' | '.join(out)}"


a = [int(x, 0) for x in sys.argv[1:]]
for s, i in zip(a[0::2], a[1::2]):
    print(f"slot {s} msg {i:#x} -> {message(s, i)}")
