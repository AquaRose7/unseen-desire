#!/usr/bin/env python3
"""Diff every object a memory block POINTS to (two levels) around pad presses; print u16 cells
matching an expected sequence. python ptr_step_diff.py <block> <len> "<tokens>" <seq like 4,3,2> [span]"""
import struct, subprocess, sys, time
from slot_info import k32, pid_of, rd

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
block, length = int(sys.argv[1], 0), int(sys.argv[2], 0)
tokens = sys.argv[3].split()
seq = [int(x) for x in sys.argv[4].split(",")]
span = int(sys.argv[5], 0) if len(sys.argv) > 5 else 0x3000


def ptrs(base, n):
    blob = rd(h, base, n) or b""
    return {struct.unpack_from("<Q", blob, o)[0] for o in range(0, len(blob) - 7, 8)
            if 0x10000 < struct.unpack_from("<Q", blob, o)[0] < 0x7FFFFFFFFFFF}


targets = {block}
lvl1 = ptrs(block, length)
targets |= lvl1
for p in list(lvl1):
    targets |= ptrs(p, 0x200)
targets = sorted(targets)
print(f"{len(targets)} objects")
snaps = []
for i, _ in enumerate(seq):
    snaps.append({t: rd(h, t, span) or b"" for t in targets})
    if i < len(seq) - 1:
        subprocess.run([PAD, "front", "wait:200", *tokens], capture_output=True)
        time.sleep(0.5)
for t in targets:
    n = min(len(s[t]) for s in snaps)
    for w, fmt in ((1, "<B"), (2, "<H"), (4, "<I")):
        for o in range(0, n - w + 1, w):
            vals = [struct.unpack_from(fmt, s[t], o)[0] for s in snaps]
            # seq given = exact values; seq starting with -1 = "any start, +1 per press"
            ok = all(v - vals[0] == d - seq[0] for v, d in zip(vals, seq)) and vals[0] < 64 if seq[0] < 0 \
                else vals == seq
            if ok:
                print(f"  {t:#x} +{o:#06x} ({w}-byte) = {t + o:#x}  {vals}")
