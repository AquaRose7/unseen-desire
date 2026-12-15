#!/usr/bin/env python3
"""NAME ENTRY probe (read-only): task name_entry's work — + 0x14 outer state, + 0x18 inner state (0 typing, 3 check, 4/5 a
message, 6/7 closing), + 0x10 its message slot, + 0xC1, + 0x24..0x27, + 0xCB8, + 0x2D00..0x2D02 flags, + 0x2CD8 / + 0x2CE4
counts, and the UTF-16 text at + 0x24D8 (fullwidth). Prints only changes. Usage: python name_state.py [seconds=30] [save.bin]"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work
secs = float(sys.argv[1]) if len(sys.argv) > 1 else 30
h = k32.OpenProcess(0x0410, False, pid_of())
t0, last, prev = time.time(), None, None
while time.time() - t0 < secs:
    w = find_work(h, "name_entry")
    b = rd(h, w, 0x2d40) if w else None
    if not b:
        s = "no task"
    else:
        txt = b[0x24d8:0x24d8 + 0x40].decode("utf-16-le", "replace").split("\0")[0]
        txt = "".join(chr(ord(c) - 0xFEE0) if 0xFF01 <= ord(c) <= 0xFF5E else c for c in txt)
        s = (f"st {struct.unpack_from('<I', b, 0x14)[0]}/{struct.unpack_from('<I', b, 0x18)[0]} slot {b[0x10]} c1 {b[0xc1]} "
             f"24..27 {b[0x24:0x28].hex()} cb8 {b[0xcb8]} 2d00 {b[0x2d00:0x2d03].hex()} n {struct.unpack_from('<I', b, 0x2cd8)[0]}/"
             f"{struct.unpack_from('<I', b, 0x2ce4)[0]} text '{txt}'")
        if prev:
            ch = [f"+{o:x}:{struct.unpack_from('<I', prev, o)[0]:x}>{struct.unpack_from('<I', b, o)[0]:x}" for o in range(0, 0x2d40, 4)
                  if prev[o:o + 4] != b[o:o + 4] and struct.unpack_from('<I', b, o)[0] < 0x10000 and struct.unpack_from('<I', prev, o)[0] < 0x10000]
            if ch and s != last: s += "  | " + " ".join(ch[:20])
        prev = b
    if s.split("  |")[0] != (last or "").split("  |")[0]:
        print(ascii(f"{(time.time() - t0) * 1000:7.0f} ms  {s}")[1:-1], flush=True)
    last = s
    time.sleep(0.05)
