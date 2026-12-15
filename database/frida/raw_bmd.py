#!/usr/bin/env python3
"""List / read messages of a BMD the game keeps behind a static (not in a message window).

  python raw_bmd.py 0x1428C4328                 # names of the first 40 messages
  python raw_bmd.py 0x1428C4328 names 100 140   # names in a range
  python raw_bmd.py 0x1428C4328 text 12 13      # full text of chosen messages
MSG1 as loaded: entries {u32 kind, u32 offset} at +0x20. The game RELOCATES on load, so offsets
are self-relative - record = &offset + offset, page = &pageOffset + pageOffset - exactly what
MessagePanel.ReadMessage does for message-window files.
"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
bmd = struct.unpack("<Q", rd(h, int(sys.argv[1], 0), 8))[0]
count = struct.unpack("<I", rd(h, bmd + 0x18, 4))[0]


def text(a, n=800):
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


def record(i):
    entry = bmd + 0x20 + i * 8
    kind, off = struct.unpack("<II", rd(h, entry, 8))
    rec = entry + 4 + off
    name = (rd(h, rec, 24) or b"").split(b"\0")[0].decode("ascii", "replace")
    return kind, rec, name


mode = sys.argv[2] if len(sys.argv) > 2 else "names"
args = [int(x, 0) for x in sys.argv[3:]]
print(f"bmd {bmd:#x} count {count}")
if mode == "names":
    lo, hi = (args + [0, 40])[:2] if args else (0, 40)
    for i in range(lo, min(hi, count)):
        kind, rec, name = record(i)
        print(f"  {i:3d} kind {kind} {name}")
else:
    for i in args:
        kind, rec, name = record(i)
        pages = struct.unpack("<h", rd(h, rec + 0x18, 2))[0] if kind == 0 else 0
        out = []
        for p in range(max(0, min(pages, 8))):
            slot = rec + 0x1C + p * 4
            out.append(text(slot + struct.unpack("<I", rd(h, slot, 4))[0]))
        print(f"  {i:3d} {name}: {' | '.join(out)}")
