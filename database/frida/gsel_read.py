#!/usr/bin/env python3
"""Prototype of the GENERIC SELECT reader (SEL_GENELIC_PROC): prints every visible option the way
the mod would speak it. RE_FINDINGS §47d. Read-only."""
import sys, struct
sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from slot_info import k32, pid_of, rd, find_work
h = k32.OpenProcess(0x0410, False, pid_of())
w = find_work(h, "SEL_GENELIC_PROC")
sel = rd(h, w, 0x40)
cursor, slot, msg = struct.unpack_from("<i", sel, 0x18)[0], struct.unpack_from("<i", sel, 0x20)[0], struct.unpack_from("<i", sel, 0x24)[0]
count = struct.unpack_from("<i", sel, 0x38)[0]
hide = struct.unpack("<Q", rd(h, 0x14293d040, 8))[0]
dis = struct.unpack("<Q", rd(h, 0x14293d048, 8))[0]
ctx = struct.unpack("<Q", rd(h, 0x142952E78 + slot * 0x40, 8))[0]
bmd = struct.unpack("<Q", rd(h, ctx + 8, 8))[0]
def rec_of(i):
    entry = bmd + (i + 4) * 8
    kind, off = struct.unpack("<II", rd(h, entry, 8))
    return kind, entry + off + 4
def var(n):
    p = struct.unpack("<Q", rd(h, ctx + 0x1D8 + n * 8, 8))[0]
    return rd(h, p, 64).split(b"\0")[0].decode("latin-1") if p else "?"
def arg(b, i): return (b[i] - 1) | ((b[i + 1] - 1) << 8)
def decode(a):
    b = rd(h, a, 400); out = []; help_ = None; grey = False; i = 0
    while i < len(b) and b[i] != 0:
        c = b[i]
        if c >= 0xF0:
            n = 2 * (c & 0x0F); tok = b[i:i + n]
            if tok[1] == 0x44 and n >= 4: out.append(var(arg(tok, 2)))
            elif tok[1] == 0x9A and n >= 6: help_ = arg(tok, 4)
            elif tok[1] == 0x01 and n >= 4 and tok[2] == 0x1F: grey = True
            i += n; continue
        if c >= 0x80: i += 2; continue
        out.append(chr(c)); i += 1
    return "".join(out).strip(), help_, grey
kind, rec = rec_of(msg)
n = struct.unpack_from("<H", rd(h, rec + 0x1A, 2))[0]
print("cursor", cursor, "count", count, "entries", n, "hide %x dis %x" % (hide, dis))
k = 0
for e in range(n):
    if hide >> e & 1: continue
    slotp = rec + 0x20 + e * 4                      # offsets are SELF-relative after load
    text, hl, grey = decode(slotp + struct.unpack("<I", rd(h, slotp, 4))[0])
    hk, hrec = rec_of(hl) if hl is not None else (None, None)
    htxt = ""
    if hrec:
        pg = hrec + 0x1C; htxt = decode(pg + struct.unpack("<I", rd(h, pg, 4))[0])[0]
    print(("> " if k == cursor else "  ") + f"entry {e}: {text!r} grey={grey or bool(dis >> e & 1)} help {hl}: {htxt!r}")
    k += 1
