#!/usr/bin/env python3
"""READ-ONLY probe for the THIRD EYE'S COLOURS (RE_FINDINGS §58a "THE THIRD EYE'S COLOURS"): watches fieldWork + 0x2C54
bit 0x4000 (the Third Eye, §41) and at every change snapshots each active Shadow symbol's slot (fieldWork + 0x69C0 + i *
0x700), its model (slot + 0) and the model's + 0x48 object, 0.6 s after the change; then prints what differs between the
last OFF and the last ON snapshot of each slot, beside its record's highest enemy level (record + 0x10) and Joker's level.
Snapshots go to snaps\\te_<state>_<slot>_<part>.bin. Nothing is written to the game.
Usage: python thirdeye_colour_probe.py [secs=90]"""
import os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
u16 = lambda a: struct.unpack("<H", rpm(h, a, 2) or b"\0\0")[0]
u32 = lambda a: struct.unpack("<I", rpm(h, a, 4) or b"\0" * 4)[0]
SNAPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
PARTS = (("slot", 0x700), ("model", 0x1000), ("m48", 0x800))


def work():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return 0
    return q(node + 0x48)


def joker_level():
    # FUN_1410163B0's own read of the protagonist's level
    d34, d38 = struct.unpack("<h", rpm(h, 0x142851D34, 2))[0], u16(0x142851D38)
    direct = d38 == 1 if d34 == 1 else d34 == 2
    if direct: return u16(0x142851D48)
    row = d38 * 0x2A0
    return (rpm(h, 0x142851AD8 + u16(0x142851AD0 + row) * 0x30 + row, 1) or b"\0")[0]


def snapshot(w):
    out = {}
    for i in range(20):
        e = w + 0x69C0 + i * 0x700
        raw = rpm(h, e, 0x700)
        if not raw: continue
        model = struct.unpack_from("<Q", raw, 0)[0]
        flags = struct.unpack_from("<Q", raw, 0x298)[0]
        rec = struct.unpack_from("<Q", raw, 0x698)[0]
        if not model or not (flags >> 58) & 1 or not rec: continue
        m48 = q(model + 0x48)
        parts = {"slot": raw, "model": rpm(h, model, 0x1000) or b"", "m48": (rpm(h, m48, 0x800) or b"") if m48 else b""}
        r = rpm(h, rec, 0x14) or b"\0" * 0x14
        out[i] = (parts, struct.unpack_from("<H", r, 0)[0], r[0x0E], r[0x10], struct.unpack_from("<H", raw, 0x638)[0])
    return out


def diff(a, b, name):
    lines = []
    for o in range(0, min(len(a), len(b)) - 3, 4):
        x, y = a[o:o + 4], b[o:o + 4]
        if x != y:
            ux, uy = struct.unpack("<I", x)[0], struct.unpack("<I", y)[0]
            fx, fy = struct.unpack("<f", x)[0], struct.unpack("<f", y)[0]
            lines.append("    %s+%03X  %08X -> %08X   (%.4g -> %.4g)" % (name, o, ux, uy, fx, fy))
    return lines


secs = float(sys.argv[1]) if len(sys.argv) > 1 else 90
w = work()
if not w: sys.exit("no field")
os.makedirs(SNAPS, exist_ok=True)
print("fieldWork %X  Joker level %d  watching %.0f s — hold the Third Eye, let go, again" % (w, joker_level(), secs), flush=True)
last = {}           # True / False → the last snapshot in that state
eye = None
end = time.time() + secs
while time.time() < end:
    now = (u32(w + 0x2C54) & 0x4000) != 0
    if now != eye:
        eye = now
        print(time.strftime("%H:%M:%S"), "flag 0x4000", "SET" if now else "clear", flush=True)
        time.sleep(0.6)
        if ((u32(w + 0x2C54) & 0x4000) != 0) != now: continue      # changed again meanwhile
        snap = snapshot(w)
        last[now] = snap
        tag = "set" if now else "clear"
        for i, (parts, enc, count, maxlv, state) in snap.items():
            for name, data in parts.items():
                open(os.path.join(SNAPS, "te_%s_%02d_%s.bin" % (tag, i, name)), "wb").write(data)
        print("  slots: " + ", ".join("%d (encounter %d, %d enemies, max level %d, state %d)" % (i, s[1], s[2], s[3], s[4])
                                       for i, s in sorted(snap.items())), flush=True)
        if True in last and False in last:
            for i in sorted(set(last[True]) & set(last[False])):
                on, off = last[True][i], last[False][i]
                ch = []
                for name, _ in PARTS:
                    ch += diff(off[0][name], on[0][name], name)
                print("  slot %d (max level %d vs Joker %d): %d words differ off -> on" % (i, on[3], joker_level(), len(ch)), flush=True)
                for l in ch[:60]: print(l, flush=True)
    time.sleep(0.1)
print("done", flush=True)
