#!/usr/bin/env python3
"""Prototype: the field MISSION BANNER as the game decides it (RE_FINDINGS §49). Prints the deadline
title index, COUNT[6] (days left), the shown goal slots, and every goal-table line whose condition
(FUN_141295780) holds, by group."""
import sys, struct
sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from slot_info import k32, pid_of, rd, find_work
from flag_check import is_set
h = k32.OpenProcess(0x0410, False, pid_of())
w = find_work(h, "draw mission list(FLD)")
b = rd(h, w, 0x900)
counts = struct.unpack("<256i", rd(h, 0x142855840, 0x400))
ftd = struct.unpack_from("<Q", b, 0x50)[0]
n = struct.unpack_from("<H", rd(h, ftd, 0x20), 0x0E)[0]
offs = struct.unpack("<%dI" % n, rd(h, ftd + 0x10, 4 * n))
def text(i): return rd(h, ftd + offs[i] + 0x10, 0x40).split(b"\0")[0].decode("latin-1")
def cond(e):
    ty, grp, show, hide, cid, lo, hi = struct.unpack_from("<hhiiiii", e, 0)
    b7 = b8 = False; any_ = False
    if cid != -1:
        v = counts[cid] if 0 <= cid < 256 else None
        if v is not None and lo <= v <= hi: b7 = b8 = True
        any_ = True
    if show != -1:
        b8 = b7 or is_set(show & 0xFFFFFFFF)[0]; any_ = True
    if hide != -1:
        return False if is_set(hide & 0xFFFFFFFF)[0] else b8
    return b8 if any_ else True
print("title index", struct.unpack_from("<i", b, 0x1C0)[0], "days left COUNT[6]", counts[6])
for k in range(6):
    o = 0x1C8 + k * 0x118
    fl, gi = struct.unpack_from("<Ii", b, o)
    if fl & 1: print("slot", k, "goal", gi, text(gi))
t2 = struct.unpack_from("<Q", b, 0x48)[0]
for i in range(n):
    e = rd(h, t2 + i * 0x24, 0x24)
    ty, grp = struct.unpack_from("<hh", e, 0)
    if ty == -1: break
    if cond(e): print("true:", i, "type", ty, "group", grp, text(i))
