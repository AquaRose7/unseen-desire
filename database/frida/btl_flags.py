#!/usr/bin/env python3
"""Every battle unit's datUnit + 0 flags, Participate + 8, id, HP — read-only. For the combatant bit (0x8000) and the sent bit
(Participate + 8, 0x08000000): RE_FINDINGS §86.
  python btl_flags.py            once
  python btl_flags.py watch [s]  a line whenever any unit's flags change"""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task


def units(h):
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or bytes(8))[0]
    node, pkg = find_task(h, "battle")
    if not pkg:
        return []
    out = []
    for side, off in (("P", 0x110), ("E", 0x130)):
        n = q(pkg + off)
        for _ in range(16):
            if n < 0x10000:
                break
            part = q(n + 0x28)
            unit = q(part + 0x30) if part > 0x10000 else 0
            dat = q(unit + 0x10) if unit > 0x10000 else 0
            d = rpm(h, dat, 0x10) if dat else None
            pf = rpm(h, part + 8, 4) if part else None
            if d and pf:
                out.append((side, struct.unpack_from("<i", d, 8)[0], struct.unpack_from("<I", d, 0)[0],
                            struct.unpack("<I", pf)[0], struct.unpack_from("<i", d, 0xC)[0]))
            n = q(n)
    return out


def line(us):
    return "  ".join(f"{s}{i} {f:#x} p{p:#x} hp{hp}" for s, i, f, p, hp in us)


def main():
    h = k32.OpenProcess(0x0410, False, find_pid())
    if len(sys.argv) > 1 and sys.argv[1] == "watch":
        secs = float(sys.argv[2]) if len(sys.argv) > 2 else 60
        last, t0 = None, time.time()
        while time.time() - t0 < secs:
            us = units(h)
            key = [(s, i, f, p) for s, i, f, p, _ in us]
            if key != last:
                print(f"{time.strftime('%H:%M:%S')} {line(us)}", flush=True)
                last = key
            time.sleep(0.05)
    else:
        print(line(units(h)))


if __name__ == "__main__":
    main()
