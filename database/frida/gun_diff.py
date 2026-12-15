#!/usr/bin/env python3
"""GUN AIM diff (read-only): the guiGunSelect element (root + 0x8 of Gui + 0x30) — its first 0x200 bytes every 50 ms, and
every dword that changes. For the aim that stays up after a gun shot's 1 More (aim byte + 0x48 is 0 there, no panel).
Usage: python gun_diff.py [seconds=20]"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work

GUN = 0x14198BBC8
secs = float(sys.argv[1]) if len(sys.argv) > 1 else 20
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
t0, old = time.time(), None
while time.time() - t0 < secs:
    pkg = find_work(h, "battle")
    gui = q(pkg + 0x330) if pkg else 0
    root = q(gui + 0x30) if gui else 0
    el = 0
    for link in range(0, 0x40, 8):
        node = q(root + link) if root else 0
        e = q(node + 0x10) if node > 0x10000 else 0
        if e and q(e) == GUN: el = e; break
    b = rd(h, el, 0x200) if el else None
    if b and old and b != old:
        ch = [f"+{o:#x}:{struct.unpack_from('<I', old, o)[0]:#x}>{struct.unpack_from('<I', b, o)[0]:#x}"
              for o in range(0, 0x200, 4) if old[o:o + 4] != b[o:o + 4]]
        print(f"{(time.time() - t0) * 1000:7.0f} ms  el {el:#x} " + " ".join(ch[:16]), flush=True)
    old = b
    time.sleep(0.05)
