#!/usr/bin/env python3
"""GRAPPLING HOOK watch (read-only, 2026-10-18 night): tasks FLD_PANEL_WIRE_TARGET (work + 0 state, + 8 a float, + 0x30 the
target point x y z) and FLD_PANEL_WIRE_POINT — one line per change, every 50 ms. Usage: python wire_watch.py [seconds=30]"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work
secs = float(sys.argv[1]) if len(sys.argv) > 1 else 30
h = k32.OpenProcess(0x0410, False, pid_of())
t0, last = time.time(), None
while time.time() - t0 < secs:
    out = []
    for name in ("FLD_PANEL_WIRE_TARGET", "FLD_PANEL_WIRE_POINT"):
        w = find_work(h, name)
        b = rd(h, w, 0x40) if w else None
        if not b: out.append(f"{name[10:]} -"); continue
        st, f8 = struct.unpack_from("<If", b, 0)[0], struct.unpack_from("<f", b, 8)[0]
        x, y, z = struct.unpack_from("<3f", b, 0x30)
        out.append(f"{name[10:]} st {st:#x} f8 {f8:.2f} +20 {struct.unpack_from('<I', b, 0x20)[0]:#x} at ({x:.0f},{y:.0f},{z:.0f})")
    s = " | ".join(out)
    if s != last: print(f"{(time.time() - t0) * 1000:7.0f} ms  {s}", flush=True); last = s
    time.sleep(0.05)
