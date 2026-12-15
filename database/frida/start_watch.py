#!/usr/bin/env python3
"""Battle START / RESULT timeline (read-only), printed on change with the time:
  * the phase (Package + 0x60 class) and every RTTI class held by the Gui (+ 0x00..0x400 pointers, and the elements of its
    lists + 0x28 / + 0x30 / + 0x38 / + 0x40: node + 0x10 element, node + 0x30 next) — to find what draws "AMBUSH!" / "DANGER!";
  * btlResult task + 0xA8 / + 0xAC, its scenery (+ 0x60 → node + 0x48) + 0x2F4 / + 0x310 / + 0x5B0..2, STATUS_LEVELUP present;
  * the party's levels (Joker unit + 0x18, the others' Persona level, as Party.cs reads them).
Usage: python start_watch.py [seconds=600]  (output to stdout)"""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task, load_vtables
vt = load_vtables()
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
i32 = lambda a: struct.unpack("<i", rpm(h, a, 4) or b"\0" * 4)[0]
FIRST_UNIT, STRIDE = 0x142851D30, 0x2A0


def levels():
    out = []
    for pid in range(1, 5):
        b = rpm(h, FIRST_UNIT + (pid - 1) * STRIDE, 0x50) or b"\0" * 0x50
        out.append(struct.unpack_from("<I", b, 0x18)[0] if pid == 1 else struct.unpack_from("<H", b, 0x48)[0])
    return out


def gui_classes(gui):
    names = set()
    for o in range(0, 0x400, 8):
        p = q(gui + o)
        if 0x10000 < p < 0x7FFFFFFFFFFF:
            c = vt.get(q(p))
            if c: names.add(c.split("@")[0])
    for lst in (0x28, 0x30, 0x38, 0x40):
        node = q(q(gui + lst)); n = 0
        while node and n < 64:
            c = vt.get(q(q(node + 0x10)))
            if c: names.add("el:" + c.split("@")[0])
            node = q(node + 0x30); n += 1
    return sorted(names)


end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 600)
last = {}
while time.time() < end:
    rows = {}
    node, pkg = find_task(h, "battle")
    if pkg:
        rows["phase"] = vt.get(q(q(pkg + 0x60)), "?").split("@")[0] + f" adv={i32(pkg + 0x28C)}"
        rows["gui"] = " ".join(gui_classes(q(pkg + 0x330)))
    rn, rw = find_task(h, "btlResult task")
    if rw:
        sc = q(q(rw + 0x60) + 0x48)
        rows["result"] = f"a8={i32(rw + 0xA8)} ac={i32(rw + 0xAC)} sc2f4={i32(sc + 0x2F4)} sc310={i32(sc + 0x310)} sc5b0={(rpm(h, sc + 0x5B0, 3) or b'').hex()}"
    rows["levelup_card"] = "yes" if find_task(h, "STATUS_LEVELUP")[1] else "no"
    rows["levels"] = str(levels())
    for k, v in rows.items():
        if last.get(k) != v:
            print(f"{time.strftime('%H:%M:%S')}{time.time() % 1:.2f}"[:-1], k, v, flush=True)
            last[k] = v
    for k in list(last):
        if k not in rows: print(time.strftime('%H:%M:%S'), k, "gone", flush=True); del last[k]
    time.sleep(0.05)
