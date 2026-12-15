#!/usr/bin/env python3
"""Watch every message-context slot (0x142952E78 + slot*0x40) and print each change of
(record name, page) with a timestamp. python ctx_watch.py [seconds=10] [interval_ms=2]
Used to see how the phone's chat moves through its message file (live and history replay)."""
import struct, sys, time
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 10)
dt = float(sys.argv[2] if len(sys.argv) > 2 else 2) / 1000
last = {}
t0 = time.time()
reg = 0x142952E78
while time.time() < end:
    blob = rd(h, reg, 64 * 0x40) or b""
    for s in range(64):
        p = struct.unpack_from("<Q", blob, s * 0x40)[0] if len(blob) >= (s + 1) * 0x40 else 0
        if not p:
            continue
        hdr = rd(h, p + 0x30, 0x20)
        if not hdr:
            continue
        rec = struct.unpack_from("<Q", hdr, 0)[0]
        page = struct.unpack_from("<h", hdr, 0x1A)[0]
        key = (rec, page)
        if last.get(s) != key:
            last[s] = key
            name = (rd(h, rec, 24) or b"").split(b"\0")[0].decode("ascii", "replace") if rec > 0x10000 else ""
            print(f"{(time.time() - t0) * 1000:8.1f} ms  slot {s:2d}  {name:24s} page {page}")
    time.sleep(dt)
