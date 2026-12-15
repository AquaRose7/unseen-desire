#!/usr/bin/env python3
"""Every change in fieldWork + 0x2900 .. + 0x3000 (the cover / sneak words the decompiled cover code touches), dwords, with
Joker's position — run it, then hide / leave cover / cover-run. Read-only. Usage: python cover_diff.py [seconds]"""
import struct, sys, time
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
u = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
node, ident = u(0x142900BF8), u(0x142900BF0)
w = u(node + 0x48)
SLOT = {2: 0x5D, 1: 0x5D, 6: 0x5D, 3: 0x5C, 4: 0x5C}
LO, HI = 0x2900, 0x3000


def pos():
    m = u(w + 0x2A8)
    s = SLOT.get(u(m) >> 58) if m else None
    tn = u(m + s * 8) if s else 0
    return struct.unpack("<3f", rd(h, tn + 0xA0, 12)) if tn else (0, 0, 0)


prev = rd(h, w + LO, HI - LO); t0 = time.time()
secs = float(sys.argv[1]) if len(sys.argv) > 1 else 60
print("field work %X, watching +%X..+%X; joker (%.0f, %.0f, %.0f)" % (w, LO, HI, *pos()), flush=True)
noisy = {}
while time.time() - t0 < secs:
    time.sleep(0.03)
    cur = rd(h, w + LO, HI - LO)
    if not cur or cur == prev: continue
    lines = []
    for o in range(0, HI - LO, 4):
        if cur[o:o + 4] != prev[o:o + 4]:
            noisy[o] = noisy.get(o, 0) + 1
            if noisy[o] > 40: continue          # a counter / timer: stop printing it
            a, b = struct.unpack_from("<I", prev, o)[0], struct.unpack_from("<I", cur, o)[0]
            fa, fb = struct.unpack_from("<f", prev, o)[0], struct.unpack_from("<f", cur, o)[0]
            f = (" (%.1f -> %.1f)" % (fa, fb)) if 1e-3 < abs(fb) < 1e6 else ""
            lines.append("+%04X %08X -> %08X%s" % (LO + o, a, b, f))
    if lines:
        print("%6.2fs joker (%.0f, %.0f, %.0f)  %s" % (time.time() - t0, *pos(), "  ".join(lines[:12])), flush=True)
    prev = cur
