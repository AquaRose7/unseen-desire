#!/usr/bin/env python3
"""GUN AIM probe (read-only): every guiGunSelect element (vtable 0x14198BBC8) reachable from the battle Gui — the + 0x30 root's
first links (what BattleState.GunTargets reads) and the four element lists (+ 0x28 / + 0x30 / + 0x38 / + 0x40 → nodes: + 0x10
the element, + 0x30 the next) — with its aiming byte + 0x48, count + 0x68 and head + 0x58, plus the CommandPanel (Gui + 0x10).
Why: after a gun shot's 1 More the aim stays up but the mod heard nothing (no "1 More", no target on A / D).
Usage: python gun_probe.py [seconds=20] — prints only changes."""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work

GUN = 0x14198BBC8
secs = float(sys.argv[1]) if len(sys.argv) > 1 else 20
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
t0, last = time.time(), None
while time.time() - t0 < secs:
    pkg = find_work(h, "battle")
    gui = q(pkg + 0x330) if pkg else 0
    found = []
    if gui:
        root = q(gui + 0x30)
        for link in range(0, 0x40, 8):
            node = q(root + link) if root else 0
            el = q(node + 0x10) if node > 0x10000 else 0
            if el and q(el) == GUN:
                found.append(f"root+{link:#x}: el {el:#x} aim {rd(h, el + 0x48, 1)[0]} n {struct.unpack('<i', rd(h, el + 0x68, 4))[0]}")
        for lst in (0x28, 0x30, 0x38, 0x40):
            node, n = q(gui + lst), 0
            while node > 0x10000 and n < 64:
                el = q(node + 0x10)
                if el > 0x10000 and q(el) == GUN:
                    found.append(f"list+{lst:#x}#{n}: el {el:#x} aim {rd(h, el + 0x48, 1)[0]} n {struct.unpack('<i', rd(h, el + 0x68, 4))[0]}")
                node = q(node + 0x30); n += 1
        found.append(f"panel {q(gui + 0x10):#x}")
    cur = " | ".join(found)
    if cur != last:
        print(f"{(time.time() - t0) * 1000:7.0f} ms  {cur}", flush=True)
        last = cur
    time.sleep(0.05)
