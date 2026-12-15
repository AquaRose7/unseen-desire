#!/usr/bin/env python3
"""Battle STATE SNAPSHOT + DIFF (read-only) — for telling two battle screens apart that share a menu mode
(the skill list vs its target step, both BattleMouseWork + 0x70 = 5).
  python btl_snap.py save <label>       saves the objects below to snaps\\<label>.bin
  python btl_snap.py diff <a> <b>       prints every u32 that differs, per object
Objects: BattleMouseWork (node + 0x50), each MouseWork list element (slots 0x20..0x60), the Gui, its CommandPanel,
the CommandPanel's AuthenticCommand (+ 0x58), the Gui + 0x30 chain head (gun select)."""
import os, pickle, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
os.makedirs(D, exist_ok=True)


def snapshot():
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    node, pkg = find_task(h, "battle")
    objs = {}

    def take(name, addr, size):
        if addr:
            b = rpm(h, addr, size)
            if b: objs[name] = (addr, b)

    mouse = q(node + 0x50)
    take("mousework", mouse, 0x200)
    for s in range(0x20, 0x68, 8):
        take(f"list{s:#x}", q(mouse + s), 0x100)
    gui = q(pkg + 0x330)
    take("gui", gui, 0x200)
    cp = q(gui + 0x10)
    take("cmdpanel", cp, 0x200)
    take("authentic", q(cp + 0x58), 0x900)
    return objs


def main():
    if sys.argv[1] == "save":
        with open(os.path.join(D, sys.argv[2] + ".bin"), "wb") as f:
            pickle.dump(snapshot(), f)
        print("saved", sys.argv[2])
        return
    a = pickle.load(open(os.path.join(D, sys.argv[2] + ".bin"), "rb"))
    b = pickle.load(open(os.path.join(D, sys.argv[3] + ".bin"), "rb"))
    for name in sorted(set(a) | set(b)):
        if name not in a or name not in b:
            print(f"{name}: only in {'a' if name in a else 'b'} ({(a.get(name) or b.get(name))[0]:#x})")
            continue
        (pa, ba), (pb, bb) = a[name], b[name]
        head = f"{name} {pa:#x}" + ("" if pa == pb else f" -> {pb:#x}")
        rows = []
        for o in range(0, min(len(ba), len(bb)) - 3, 4):
            x, y = struct.unpack_from("<I", ba, o)[0], struct.unpack_from("<I", bb, o)[0]
            if x != y: rows.append(f"  +{o:#05x}: {x:#010x} -> {y:#010x}  ({x} -> {y})")
        if rows or pa != pb:
            print(head)
            print("\n".join(rows[:60]))


main()
