#!/usr/bin/env python3
"""Which units have an HP GAUGE on screen (guiHPGauge@btl, vtable 0x14198BBF8, + 8 -> the unit's datUnit) — read-only.
  python btl_gauges.py [seconds=120]   a line whenever the set of gauged units changes
For the question "does the game draw a boss's HP bar" (RE_FINDINGS §86b)."""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task

VT = 0x14198BBF8


def main():
    secs = float(sys.argv[1]) if len(sys.argv) > 1 else 120
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or bytes(8))[0]
    last, t0 = None, time.time()
    while time.time() - t0 < secs:
        node, pkg = find_task(h, "battle")
        if not pkg:
            time.sleep(0.5)
            continue
        names = {}
        for side, off in (("P", 0x110), ("E", 0x130)):
            n = q(pkg + off)
            for _ in range(16):
                if n < 0x10000:
                    break
                part = q(n + 0x28)
                dat = q(q(part + 0x30) + 0x10) if part > 0x10000 else 0
                if dat:
                    uid = struct.unpack("<i", rpm(h, dat + 8, 4) or bytes(4))[0]
                    hp = struct.unpack("<i", rpm(h, dat + 0xC, 4) or bytes(4))[0]
                    names[dat] = f"{side}{uid}(hp {hp})"
                n = q(n)
        gui = q(pkg + 0x330)
        shown = []
        for lst in range(0x28, 0x48, 8):
            head = q(gui + lst)
            n = q(head) if head > 0x10000 else 0
            for _ in range(64):
                if n < 0x10000:
                    break
                el = q(n + 0x10)
                if q(el) == VT:
                    shown.append(names.get(q(el + 8), hex(q(el + 8))))
                n = q(n + 0x30)
        key = tuple(sorted(shown))
        if key != last:
            print(time.strftime("%H:%M:%S"), " ".join(key) or "(none)", flush=True)
            last = key
        time.sleep(0.05)


if __name__ == "__main__":
    main()
