#!/usr/bin/env python3
"""slot_diff, driven: snapshot EVERY live task's work struct (and the objects its first-level
pointers lead to), press pad tokens, snapshot again; print small-valued u16/u32 changes that
happened in EVERY round. python task_step_diff.py "<pad tokens>" [rounds=2] [span=0x2000]"""
import struct, subprocess, sys, time
from slot_info import k32, pid_of, rd, HEADS

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
tokens = sys.argv[1].split()
rounds = int(sys.argv[2]) if len(sys.argv) > 2 else 2
span = int(sys.argv[3], 0) if len(sys.argv) > 3 else 0x2000
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]


def regions():
    out = {}
    for head, nxt in HEADS:
        node, n = q(head), 0
        while node and n < 400:
            n += 1
            name = (rd(h, q(node + 0x18), 40) or b"").split(b"\0")[0].decode("ascii", "replace")
            work = q(node + 0x48)
            if work > 0x10000:
                out[f"{name}"] = work
                blob = rd(h, work, 0x400) or b""
                for o in range(0, len(blob) - 7, 8):
                    p = struct.unpack_from("<Q", blob, o)[0]
                    if 0x10000 < p < 0x7FFFFFFFFFFF and p != work:
                        out[f"{name}>+{o:#x}"] = p
            node = q(node + nxt)
    return out


def snap(regs):
    return {k: rd(h, a, span) or b"" for k, a in regs.items()}


regs = regions()
keep = None
hist = []
for r in range(rounds):
    a = snap(regs)
    subprocess.run([PAD, "front", "wait:300", *tokens], capture_output=True)
    time.sleep(0.6)
    b = snap(regs)
    ch = set()
    for k in regs:
        x, y = a.get(k, b""), b.get(k, b"")
        for o in range(0, min(len(x), len(y)) - 1, 2):
            u, v = struct.unpack_from("<H", x, o)[0], struct.unpack_from("<H", y, o)[0]
            if u != v and u < 64 and v < 64:
                ch.add((k, o))
    keep = ch if keep is None else keep & ch
    hist.append((a, b))
for k, o in sorted(keep or []):
    vals = "  ".join(f"{struct.unpack_from('<H', a[k], o)[0]}->{struct.unpack_from('<H', b[k], o)[0]}" for a, b in hist)
    print(f"  {k:40s} +{o:#06x}: {vals}   ({regs[k] + o:#x})")
