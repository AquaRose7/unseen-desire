#!/usr/bin/env python3
"""Battle ENEMY DIFF (read-only, temporary — the Disaster Shadow hunt, 2026-10-21): each enemy's Participate, Unit and
datUnit (0x400 bytes each), the u32s that differ BETWEEN the enemies now, and (save / diff) between two moments.
  python btl_unit_diff.py               offsets where the enemies differ from each other
  python btl_unit_diff.py save LABEL    snaps\\enemies_LABEL.bin
  python btl_unit_diff.py diff A B      per enemy (by Participate), what changed between the two saves"""
import os, pickle, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
SIZE = 0x400


def enemies():
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    node, pkg = find_task(h, "battle")
    res = {}
    e, n = q(pkg + 0x130), 0
    while e and n < 16:                       # the same hops as btl_units.py
        part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
        uid = struct.unpack_from("<I", rpm(h, dat, 0x10), 8)[0]
        res[part] = {"id": uid, "part": rpm(h, part, SIZE) or b"", "unit": rpm(h, unit, SIZE) or b"",
                     "dat": rpm(h, dat, SIZE) or b""}
        e = q(e); n += 1
    return res


def diffs(a, b):
    n = min(len(a), len(b)) // 4 * 4
    return [(o, struct.unpack_from("<I", a, o)[0], struct.unpack_from("<I", b, o)[0]) for o in range(0, n, 4)
            if a[o:o + 4] != b[o:o + 4]]


def plausible(v):                             # leave pointers out of the side-by-side view
    return v < 0x10000000 or v >= 0xFFFF0000


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "save":
        os.makedirs(D, exist_ok=True)
        pickle.dump(enemies(), open(os.path.join(D, f"enemies_{sys.argv[2]}.bin"), "wb"))
        print("saved", sys.argv[2])
    elif len(sys.argv) >= 4 and sys.argv[1] == "diff":
        a = pickle.load(open(os.path.join(D, f"enemies_{sys.argv[2]}.bin"), "rb"))
        b = pickle.load(open(os.path.join(D, f"enemies_{sys.argv[3]}.bin"), "rb"))
        for part in a:
            if part not in b:
                print(f"0x{part:X} gone"); continue
            for k in ("part", "unit", "dat"):
                for o, x, y in diffs(a[part][k], b[part][k]):
                    print(f"id {a[part]['id']} {k} +0x{o:X}: {x:#x} -> {y:#x}")
    else:
        es = enemies()
        keys = list(es)
        print("enemies:", ", ".join(f"0x{p:X} id {es[p]['id']}" for p in keys))
        for k in ("part", "unit", "dat"):
            n = min(len(es[p][k]) for p in keys) // 4 * 4
            for o in range(0, n, 4):
                vals = [struct.unpack_from("<I", es[p][k], o)[0] for p in keys]
                if len(set(vals)) > 1 and all(plausible(v) for v in vals):
                    print(f"{k} +0x{o:X}: " + "  ".join(f"{v:#x}" for v in vals))
