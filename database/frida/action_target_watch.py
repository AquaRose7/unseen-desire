"""Read-only, from outside: the battle Package's + 0x900 .. + 0x9A0 qwords as they change, beside every unit's Participate /
btl::Unit / datUnit pointers and its acting flag (datUnit + 0x28) — to lay out "Package + 0x940 = the action's target"
(RE_FINDINGS §84, §87: a MISS popup carries no target; an enemy's single attack that misses was a bare "Missed.").
Usage: python action_target_watch.py [seconds=60]   (prints only changes)."""
import struct
import sys
import time

import task_dump as td

PACKAGE_VTABLE = 0x1419872A8
h = td.k32.OpenProcess(td.PROCESS_QUERY_INFORMATION | td.PROCESS_VM_READ, False, td.find_pid())


def q(a):
    b = td.rpm(h, a, 8)
    return struct.unpack("<Q", b)[0] if b else 0


def task_work(name):
    for head, off in td.HEADS:
        node = q(head)
        seen = set()
        while node and node not in seen and len(seen) < 800:
            seen.add(node)
            blob = td.rpm(h, node, td.NODE_READ)
            if not blob:
                break
            np = struct.unpack_from("<Q", blob, td.OFF_NAME)[0]
            if 0x10000 < np < 0x7FFFFFFFFFFF and (td.rpm(h, np, len(name) + 1) or b"") == name.encode() + b"\0":
                return struct.unpack_from("<Q", blob, td.OFF_WORK)[0]
            node = struct.unpack_from("<Q", blob, off)[0]
    return 0


def units(pkg):
    out = []
    for side, off in (("ally", 0x110), ("enemy", 0x130)):
        e = q(pkg + off)
        n = 0
        while e and n < 12:
            part = q(e + 0x28)
            unit = q(part + 0x30) if part else 0
            dat = q(unit + 0x10) if unit else 0
            uid = struct.unpack("<H", td.rpm(h, dat + 8, 2))[0] if dat else -1
            acting = struct.unpack("<I", td.rpm(h, dat + 0x28, 4))[0] if dat else 0
            out.append((side, uid, part, unit, dat, acting))
            e = q(e)
            n += 1
    return out


secs = float(sys.argv[1]) if len(sys.argv) > 1 else 60
t0 = time.time()
last_pkg = last_vals = last_act = None
while time.time() - t0 < secs:
    pkg = task_work("battle")
    if not pkg or q(pkg) != PACKAGE_VTABLE:
        if last_pkg:
            print(f"{time.time() - t0:6.2f} battle gone", flush=True)
        last_pkg = None
        time.sleep(0.2)
        continue
    if pkg != last_pkg:
        last_pkg = pkg
        print(f"{time.time() - t0:6.2f} package {pkg:#x}", flush=True)
        for u in units(pkg):
            print(f"        {u[0]} id {u[1]} participate {u[2]:#x} unit {u[3]:#x} dat {u[4]:#x}", flush=True)
    raw = td.rpm(h, pkg + 0x900, 0xA0) or b""
    vals = struct.unpack_from("<20Q", raw) if len(raw) == 0xA0 else ()
    act = tuple((u[1], u[0][0], u[5]) for u in units(pkg) if u[5] & 0x01800000)
    if vals != last_vals or act != last_act:
        changed = [f"+{0x900 + i * 8:X}={v:#x}" for i, v in enumerate(vals) if not last_vals or last_vals[i] != v]
        print(f"{time.time() - t0:6.2f} {' '.join(changed)} | acting {act}", flush=True)
        last_vals, last_act = vals, act
    time.sleep(0.03)
