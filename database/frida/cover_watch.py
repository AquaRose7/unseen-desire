#!/usr/bin/env python3
"""COVER (hiding) state and the game's runtime cover table — read-only (2026-10-18 hunt; decompiled: FLD_SYNC_COVER_STATE
FUN_141169840, the cover-run target finder FUN_14112D010, C:\\p5r_re\\scripts\\cover_builtins.out / cover_target.out).
fieldWork + 0x2C50 short (1 = in cover?), + 0x2CB0 int (the cover Joker is at: low 16 = index, bit 16 = side,
bits 17.. = which table), + 0x2CB4 flags, + 0x2CB8 short (sub-state). The table: fieldWork + 0x2A0 -> object (kind 0xB =
qword >> 58) -> [0x8D + t] -> object (kind 0xC) -> [99] = entries of 0xF0 bytes.
Usage: python cover_watch.py --table [n]      the cover entries (raw floats) of table 0
       python cover_watch.py [seconds]         print every change of the cover words, with Joker's position"""
import struct, sys, time
from slot_info import k32, pid_of, rd


def field_work(h):   # (prompt_watch's, which parses sys.argv when imported)
    u = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
    node, ident = u(0x142900BF8), u(0x142900BF0)
    if not node or not ident or u(node + 0xB8) != ident: return 0
    return u(node + 0x48)


h = k32.OpenProcess(0x0410, False, pid_of())
w = field_work(h)
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]


def tables():
    root = q(w + 0x2A0)
    if not root or q(root) >> 58 != 0xB: return []
    out = []
    for t in range(16):
        o = q(root + (0x8D + t) * 8)
        if not o or q(o) >> 58 != 0xC: continue
        arr = q(o + 99 * 8)
        out.append((t, o, arr))
    return out


def pos():
    model = q(w + 0x2A8)
    if not model: return None
    tn = q(model + 0x5C * 8)
    return struct.unpack("<3f", rd(h, tn + 0xA0, 12)) if tn else None


a = sys.argv[1:]
print("field work %X  tables %s" % (w, [(t, hex(o), hex(arr)) for t, o, arr in tables()]))
if a[:1] == ["--table"]:
    n = int(a[1]) if len(a) > 1 else 8
    for t, o, arr in tables():
        if not arr: continue
        for i in range(n):
            e = rd(h, arr + 0x10 + i * 0xF0, 0xF0)
            if not e: break
            words = []
            for k in range(0, 0xF0, 4):
                f = struct.unpack_from("<f", e, k)[0]; u = struct.unpack_from("<I", e, k)[0]
                words.append("%02X:%s" % (k, ("%.1f" % f) if 1e-3 < abs(f) < 1e6 else ("%d" % u if u < 100000 else "%08X" % u)))
            print("t%d [%d] %s" % (t, i, " ".join(words)))
    sys.exit()
secs = float(a[0]) if a else 60
prev = None; t0 = time.time()
while time.time() - t0 < secs:
    b = rd(h, w + 0x2C50, 0x70)
    cur = (struct.unpack_from("<h", b, 0)[0], struct.unpack_from("<I", b, 0x60)[0], struct.unpack_from("<I", b, 0x64)[0],
           struct.unpack_from("<h", b, 0x68)[0]) if b else None
    if cur != prev:
        p = pos()
        print("%6.2fs cover %s  at %X  flags %08X  sub %s  joker %s" % (time.time() - t0, cur[0], cur[1], cur[2], cur[3],
              "(%.0f, %.0f, %.0f)" % p if p else "-"), flush=True)
        prev = cur
    time.sleep(0.03)
