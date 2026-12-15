#!/usr/bin/env python3
"""Battle PARTY snapshot + diff (read-only) — for finding a member's state that has no known field yet (GUARDING, 2026-10-20).
  python btl_party_snap.py save <label>     every ally's Participate (0x400), btl::Unit (0x300) and datUnit (0x2A0), and the
                                            party panel records (btlPartyPanel, 4 x 0x310) -> snaps\\party_<label>.bin
  python btl_party_snap.py diff <a> <b>     every u32 that differs, per member and object (codename by datUnit id)
Use: save before a member guards, save after the guard is chosen (next member's turn), diff; save again when the guarding
member's next turn begins (the guard ends) and diff that too — the field that rose and fell is the guard."""
import os, pickle, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
os.makedirs(D, exist_ok=True)
NAMES = {1: "Joker", 2: "Skull", 3: "Mona", 4: "Panther", 5: "Fox", 6: "Queen", 7: "Noir", 8: "Oracle", 9: "Crow", 10: "Violet"}


def snapshot():
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    node, pkg = find_task(h, "battle")
    objs = {}
    entry = q(pkg + 0x110)
    for _ in range(8):
        if entry < 0x10000:
            break
        part = q(entry + 0x28)
        unit = q(part + 0x30) if part > 0x10000 else 0
        dat = q(unit + 0x10) if unit > 0x10000 else 0
        mid = struct.unpack("<I", rpm(h, dat + 8, 4) or b"\0" * 4)[0] if dat else 0
        who = NAMES.get(mid, f"id{mid}")
        for name, addr, size in (("participate", part, 0x400), ("unit", unit, 0x300), ("dat", dat, 0x2A0)):
            if addr > 0x10000 and (b := rpm(h, addr, size)):
                objs[f"{who}.{name}"] = (addr, b)
        entry = q(entry)
    found = find_task(h, "btlPartyPanel")
    panel = found[1] if found else 0
    if panel:
        for r in range(4):
            if b := rpm(h, panel + r * 0x310, 0x310):
                objs[f"panel{r}"] = (panel + r * 0x310, b)
    return objs


def main():
    if sys.argv[1] == "save":
        with open(os.path.join(D, f"party_{sys.argv[2]}.bin"), "wb") as f:
            pickle.dump(snapshot(), f)
        print("saved", sys.argv[2])
        return
    a = pickle.load(open(os.path.join(D, f"party_{sys.argv[2]}.bin"), "rb"))
    b = pickle.load(open(os.path.join(D, f"party_{sys.argv[3]}.bin"), "rb"))
    for name in sorted(set(a) & set(b)):
        (aa, ab), (ba, bb) = a[name], b[name]
        if aa != ba:
            print(f"{name}: moved {aa:#x} -> {ba:#x}")
            continue
        for off in range(0, min(len(ab), len(bb)) - 3, 4):
            x, y = struct.unpack_from("<I", ab, off)[0], struct.unpack_from("<I", bb, off)[0]
            if x != y:
                print(f"{name} +{off:#05x}: {x:#010x} -> {y:#010x}")


if __name__ == "__main__":
    main()
