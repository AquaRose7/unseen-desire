"""Read-only, from outside: while an enemy ACTS (datUnit + 0x28 acting bits), every qword of its Participate, btl::Unit and the
Package (0x2000 bytes each) that points at an ALLY's Participate / btl::Unit / datUnit — the action's target, for "Missed."
without whom (RE_FINDINGS §87). Prints each (where, offset) the first time it holds an ally pointer, with the ally's id.
Usage: python enemy_target_hunt.py [seconds=60]."""
import struct
import sys
import time

import task_dump as td

PACKAGE_VTABLE = 0x1419872A8
SPAN = 0x2000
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
            out.append(dict(side=side, id=uid, part=part, unit=unit, dat=dat, acting=acting))
            e = q(e)
            n += 1
    return out


secs = float(sys.argv[1]) if len(sys.argv) > 1 else 60
t0 = time.time()
reported = set()
listed = False
while time.time() - t0 < secs:
    pkg = task_work("battle")
    if not pkg or q(pkg) != PACKAGE_VTABLE:
        time.sleep(0.2)
        continue
    us = units(pkg)
    allies = {}
    for u in us:
        if u["side"] == "ally":
            for k in ("part", "unit", "dat"):
                if u[k]:
                    allies[u[k]] = (u["id"], k)
    if not listed and allies:
        listed = True
        for u in us:
            print(f"        {u['side']} id {u['id']} part {u['part']:#x} unit {u['unit']:#x} dat {u['dat']:#x}", flush=True)
    for u in us:
        if u["side"] != "enemy" or not (u["acting"] & 0x01800000):
            continue
        for where, base in (("Participate", u["part"]), ("Unit", u["unit"]), ("Package", pkg)):
            raw = td.rpm(h, base, SPAN) or b""
            for i in range(0, len(raw) - 7, 8):
                v = struct.unpack_from("<Q", raw, i)[0]
                if v in allies:
                    key = (where, i, v)
                    if key not in reported:
                        reported.add(key)
                        aid, kind = allies[v]
                        print(f"{time.time() - t0:6.2f} enemy {u['id']} acting: {where} + {i:#x} -> ally {aid} {kind}", flush=True)
    time.sleep(0.03)
