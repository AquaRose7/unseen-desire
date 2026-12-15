#!/usr/bin/env python3
"""Snapshot a memory range, press pad tokens, snapshot again; print u16 cells that changed to/from
small values. python step_diff.py <start> <length> "<pad tokens>" [rounds=1]
Several rounds (the same tokens each time) keep only cells that changed in EVERY round."""
import struct, subprocess, sys, time
from slot_info import k32, pid_of, rd

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
start, length = int(sys.argv[1], 0), int(sys.argv[2], 0)
tokens = sys.argv[3].split()
rounds = int(sys.argv[4]) if len(sys.argv) > 4 else 1


def snap():
    return struct.unpack(f"<{length // 2}H", rd(h, start, length))


keep = None
history = []
for r in range(rounds):
    a = snap()
    subprocess.run([PAD, "front", "wait:300", *tokens], capture_output=True)
    time.sleep(0.6)
    b = snap()
    changed = {i for i in range(len(a)) if a[i] != b[i] and a[i] < 64 and b[i] < 64}
    keep = changed if keep is None else keep & changed
    history.append((a, b))
for i in sorted(keep or []):
    print(f"  +{i * 2:#06x}: " + "  ".join(f"{a[i]}->{b[i]}" for a, b in history))
