#!/usr/bin/env python3
"""NEGOTIATION REWARD watch (read-only): while a Hold Up talks (task enemytalk), every 100 ms — the talk context (work + 0x20,
0x800 bytes) and the save data block 0x142851000..0x142860000 (units, Personas, money u32 0x1428551FC, the NEW list
0x142855184 …): every dword that changes, so "Obtained 227 yen!" / "Obtained Devil Fruit!" can be read from the game's state
(the banner is not in the battle Gui's list and its text was not found in memory). Noisy floats are dropped by printing only
the first 24 changes per poll. Usage: python talk_reward.py [seconds=60] > out.txt"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 60
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
SAVE_LO, SAVE_HI = 0x142851000, 0x142860000
t0, old_ctx, old_save, ctx_addr, old_pkg = time.time(), None, None, 0, None


def diff(a, b, base, limit=24):
    out = []
    for o in range(0, min(len(a), len(b)), 4):
        if a[o:o + 4] != b[o:o + 4]:
            out.append(f"{base + o:#x}:{struct.unpack_from('<I', a, o)[0]:#x}>{struct.unpack_from('<I', b, o)[0]:#x}")
            if len(out) >= limit: out.append("..."); break
    return out


while time.time() - t0 < secs:
    ms = (time.time() - t0) * 1000
    work = find_work(h, "enemytalk")
    ctx = q(work + 0x20) if work else 0
    if ctx != ctx_addr:
        print(f"{ms:7.0f} ms  talk ctx {ctx:#x}", flush=True); ctx_addr, old_ctx = ctx, None
    if ctx:
        c = rd(h, ctx, 0x800)
        if c and old_ctx:
            d = diff(old_ctx, c, 0, 16)
            if d: print(f"{ms:7.0f} ms  ctx " + " ".join("+" + x for x in d), flush=True)
        old_ctx = c
    s = rd(h, SAVE_LO, SAVE_HI - SAVE_LO)
    if s and old_save:
        d = diff(old_save, s, SAVE_LO)
        if d: print(f"{ms:7.0f} ms  save " + " ".join(d), flush=True)
    old_save = s
    # The battle's own tallies (the results add the negotiation's yen): the Package's first 0x2000 bytes and the battle
    # task's other objects — small integer changes only (counters, ids, amounts), floats and pointers left out.
    pkg = find_work(h, "battle")
    p = rd(h, pkg, 0x2000) if pkg else None
    if p and old_pkg and len(p) == len(old_pkg):
        ints = []
        for o in range(0, len(p), 4):
            a, b = struct.unpack_from("<I", old_pkg, o)[0], struct.unpack_from("<I", p, o)[0]
            if a != b and a < 0x1000000 and b < 0x1000000: ints.append(f"+{o:#x}:{a}>{b}")
        if ints: print(f"{ms:7.0f} ms  pkg " + " ".join(ints[:24]), flush=True)
    old_pkg = p
    time.sleep(0.1)
