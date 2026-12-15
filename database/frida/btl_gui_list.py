#!/usr/bin/env python3
"""Every element on the battle Gui's lists (btl::Package + 0x330 -> Gui, lists at + 0x28 .. + 0x40) with its RTTI class.
  python btl_gui_list.py            one line per element: list, address, vtable, class
Read-only. For finding which HUD / menu object owns a screen inside a battle (no task of its own)."""
import json, os, struct
from task_dump import find_pid, rpm, k32
from btl_map import find_task

HERE = os.path.dirname(os.path.abspath(__file__))
VT = {int(k, 16): v for k, v in json.load(open(os.path.join(HERE, "btl_vtables.json"))).items()}


def main():
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    node, pkg = find_task(h, "battle")
    gui = q(pkg + 0x330)
    print(f"package {pkg:#x} gui {gui:#x}")
    for lst in range(0x10, 0x80, 8):
        head = q(gui + lst)
        if head < 0x10000:
            continue
        n, seen = q(head), set()
        for _ in range(128):
            if n < 0x10000 or n == head or n in seen:
                break
            seen.add(n)
            el = q(n + 0x10)
            vt = q(el) if el > 0x10000 else 0
            kind = struct.unpack("<I", rpm(h, el + 8, 4) or b"\x00" * 4)[0] if el > 0x10000 else -1
            print(f"gui+{lst:#x}  el {el:#x}  kind {kind}  vt {vt:#x}  {VT.get(vt, '?')}")
            n = q(n + 0x30)                      # next node (FUN_140a44be0 walks + 0x30; kind at element + 8)


if __name__ == "__main__":
    main()
