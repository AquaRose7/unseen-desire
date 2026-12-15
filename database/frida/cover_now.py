#!/usr/bin/env python3
"""Where Joker hides and what he would jump to (2026-10-18; decompiled C:\\p5r_re\\scripts\\cover_state1.out, cover_select.out):
fieldWork + 0x2C50 short 1 = in cover, + 0x2CB0 = the cover (low 16 index, bit 16 side, bits 17..24 table), + 0x2CB8 step
(5 = hidden), + 0x31F0 = the SELECTED TARGET (top nibble: 1 a cover, 2 a Shadow = symbol slot, 6 / 7 objects; 0 none).
A cover id resolves through fieldWork + 0x2A0 -> [0x8D + table] -> [99] -> entry (id & 0xFFFF) * 0xF0 + 0x10 (a = +0x10,
b = +0x20). Optionally presses a server token first. Usage: python cover_now.py [token] [port]"""
import json, struct, sys, urllib.request
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
u = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
w = u(u(0x142900BF8) + 0x48)
if len(sys.argv) > 1:
    r = json.loads(urllib.request.urlopen("http://127.0.0.1:%s/do?t=%s&settle=900" % (sys.argv[2] if len(sys.argv) > 2 else "8766", sys.argv[1])).read())
    print("pressed", sys.argv[1], [s if isinstance(s, str) else s.get("text") for s in r.get("said", [])])


def cover(cid):
    root = u(w + 0x2A0)
    t = (cid >> 17) & 0xFF
    o = u(root + (0x8D + t) * 8)
    arr = u(o + 99 * 8) if o else 0
    if not arr: return None
    e = rd(h, arr + 0x10 + (cid & 0xFFFF) * 0xF0, 0x30)
    a = struct.unpack_from("<3f", e, 0x10); b = struct.unpack_from("<3f", e, 0x20)
    return "table %X idx %d side %d  a (%.0f, %.0f) b (%.0f, %.0f)" % (t, cid & 0xFFFF, cid >> 16 & 1, a[0], a[2], b[0], b[2])


st = struct.unpack("<h", rd(h, w + 0x2C50, 2))[0]
cid, flags = struct.unpack("<II", rd(h, w + 0x2CB0, 8))
step = struct.unpack("<h", rd(h, w + 0x2CB8, 2))[0]
tgt = struct.unpack("<I", rd(h, w + 0x31F0, 4))[0]
print("state %d step %d  cover %08X %s" % (st, step, cid, cover(cid) if st == 1 else ""))
kind = tgt >> 28
desc = cover(tgt) if kind == 1 else ("shadow slot %d" % (tgt & 0xFFFFFFF)) if kind == 2 else ""
print("target %08X kind %d %s" % (tgt, kind, desc))
