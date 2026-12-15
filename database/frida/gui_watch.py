#!/usr/bin/env python3
"""Battle Gui ELEMENT watch (read-only): every 40 ms, the elements of the Gui's draw list (Gui + 0x28 → list → nodes: + 0x10 the
element, + 0x30 the next — the walk BattleFeed.Scan does) — prints each element that appears or goes, with its vtable, and for
one not known yet its first 0x80 bytes as dwords plus any UTF-16 / ASCII text its pointers lead to. Made to find the
"Obtained 227 yen!" banner a negotiation draws (no MessageUi, so the feed never spoke it).
Usage: python gui_watch.py [seconds=30]"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work

KNOWN = {0x14198BD28: "SkillName", 0x14198BD88: "MessageUi", 0x14198BB58: "Damage", 0x14198BBC8: "guiGunSelect",
         0x14198BCF8: "guiRush", 0x14198BBF8: "guiHPGauge"}
secs = float(sys.argv[1]) if len(sys.argv) > 1 else 30
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
t0, prev = time.time(), {}


def text_at(p):
    b = rd(h, p, 0x80) if 0x10000 < p < 0x7FFFFFFFFFFF else None
    if not b: return None
    s = b.split(b"\0")[0]
    if len(s) >= 4 and all(32 <= c < 127 for c in s): return s.decode()
    return None


while time.time() - t0 < secs:
    pkg = find_work(h, "battle")
    gui = q(pkg + 0x330) if pkg else 0
    lst = q(gui + 0x28) if gui else 0
    node = q(lst) if lst > 0x10000 else 0
    now = {}
    for n in range(96):
        if node < 0x10000: break
        el, nxt = q(node + 0x10), q(node + 0x30)
        node = nxt
        if el > 0x10000: now[el] = q(el)
    ms = (time.time() - t0) * 1000
    for el, vt in now.items():
        if prev.get(el) != vt:
            name = KNOWN.get(vt, "")
            extra = ""
            if not name:
                b = rd(h, el, 0x80) or b""
                dw = [struct.unpack_from("<Q", b, o)[0] for o in range(0, len(b), 8)]
                texts = [f"+{o * 8:#x}:'{t}'" for o, v in enumerate(dw) if (t := text_at(v))]
                extra = " " + " ".join(f"{v:#x}" for v in dw[1:12]) + (" texts " + " ".join(texts) if texts else "")
            print(f"{ms:7.0f} ms  + {el:#x} vt {vt:#x} {name}{extra}", flush=True)
    for el, vt in prev.items():
        if el not in now:
            print(f"{ms:7.0f} ms  - {el:#x} vt {vt:#x} {KNOWN.get(vt, '')}", flush=True)
    prev = now
    time.sleep(0.04)
