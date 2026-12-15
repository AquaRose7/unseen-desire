#!/usr/bin/env python3
"""Byte-level step diff: snapshot a range, press pad tokens, snapshot again, repeat; print the BYTES
that changed in every round (step_diff.py looks at aligned u16 only and misses odd-offset bytes).
python byte_diff.py <start> <length> "<pad tokens>" [rounds=1]"""
import subprocess, sys, time
from slot_info import k32, pid_of, rd

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
start, length = int(sys.argv[1], 0), int(sys.argv[2], 0)
tokens = sys.argv[3].split()
rounds = int(sys.argv[4]) if len(sys.argv) > 4 else 1
keep, history = None, {}
for r in range(rounds):
    a = rd(h, start, length)
    subprocess.run([PAD, "front", "wait:200", *tokens], capture_output=True)
    time.sleep(0.4)
    b = rd(h, start, length)
    changed = {i for i in range(min(len(a), len(b))) if a[i] != b[i]}
    for i in changed:
        history.setdefault(i, []).append(f"{a[i]}->{b[i]}")
    keep = changed if keep is None else keep & changed
for i in sorted(keep or []):
    print(f"  +{i:#06x}: {'  '.join(history[i])}")
