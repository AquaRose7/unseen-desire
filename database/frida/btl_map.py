#!/usr/bin/env python3
"""Map the live BATTLE object graph (read-only RPM) — where each btl:: object hangs off the `battle` task.

The battle is a C++ class tree with RTTI (`btl::Gui`, `btl::TargetSelect`, `btl::MessageUI`, …).
This walks pointers breadth-first from the `battle` task's work (node + 0x48, the object the task's
update FUN_1407C8390 hands to FUN_1409124e0) and prints the PATH to every object whose first qword is a
known btl:: vtable (and every embedded vtable inside a block). The vtables come from the disk exe via the
same RTTI walk as tools\\rtti_vtables.py, cached in btl_vtables.json next to this script.

Usage:  python btl_map.py [depth=4] [block=0x400] [--all] [--from=ADDR]
        (--all also lists non-btl RTTI classes; --from walks from another object, e.g. the Gui)
Run it IN a battle (the task exists only while a battle is on).
"""
import json
import os
import re
import struct
import sys
from collections import deque

from task_dump import find_pid, rpm, task_name, HEADS, OFF_NAME, OFF_WORK, k32

HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, "btl_vtables.json")
EXE = r"C:\p5r_re\P5R.exe"
BASE = 0x140000000


def build_vtables():
    """Every RTTI class -> vtable VA, in ONE pass per step (numpy): type descriptors by name, then the
    CompleteObjectLocators {sig 1, off, cd, TD rva, CHD rva, self rva} that name them, then the qwords
    that point at a COL (vtable = that qword + 8)."""
    import numpy as np
    import pefile
    pe = pefile.PE(EXE, fast_load=True)
    data = open(EXE, "rb").read()

    def off_to_va(off):
        for s in pe.sections:
            if s.PointerToRawData <= off < s.PointerToRawData + s.SizeOfRawData:
                return BASE + s.VirtualAddress + (off - s.PointerToRawData)
        return None

    td = {}
    for m in re.finditer(rb"\.\?AV([A-Za-z0-9_@?$]+)@@\x00", data):
        name = m.group(1).decode() + "@@"
        va = off_to_va(m.start())
        if va is not None and not name.startswith("?$"):
            td[va - 0x10 - BASE] = name
    td_keys = np.array(sorted(td), dtype=np.uint32)

    cols = {}   # COL VA -> name
    for s in pe.sections:
        raw = data[s.PointerToRawData:s.PointerToRawData + s.SizeOfRawData]
        a = np.frombuffer(raw[:len(raw) // 4 * 4], dtype="<u4")
        if len(a) < 6:
            continue
        i = np.nonzero(a[:-5] == 1)[0]
        i = i[np.isin(a[i + 3], td_keys)]
        i = i[a[i + 5] == (s.VirtualAddress + i * 4).astype(np.uint32)]
        for k in i:
            cols[BASE + s.VirtualAddress + int(k) * 4] = td[int(a[k + 3])]
    col_keys = np.array(sorted(cols), dtype=np.uint64)

    out = {}
    for s in pe.sections:
        raw = data[s.PointerToRawData:s.PointerToRawData + s.SizeOfRawData]
        q = np.frombuffer(raw[:len(raw) // 8 * 8], dtype="<u8")
        for k in np.nonzero(np.isin(q, col_keys))[0]:
            out["%X" % (BASE + s.VirtualAddress + int(k) * 8 + 8)] = cols[int(q[k])]
    return out


def load_vtables():
    if os.path.exists(CACHE):
        with open(CACHE) as f:
            return {int(k, 16): v for k, v in json.load(f).items()}
    vt = build_vtables()
    with open(CACHE, "w") as f:
        json.dump(vt, f, indent=0, sort_keys=True)
    return {int(k, 16): v for k, v in vt.items()}


def heapish(v):
    return 0x10000 < v < 0x7FFFFFFFFFFF and not (0x140000000 <= v < 0x160000000)


def find_task(h, want):
    for head, off_next in HEADS:
        raw = rpm(h, head, 8)
        node = struct.unpack("<Q", raw)[0] if raw else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            blob = rpm(h, node, 0x90)
            if not blob or len(blob) < 0x90:
                break
            np = struct.unpack_from("<Q", blob, OFF_NAME)[0]
            if heapish(np) or 0x140000000 <= np < 0x160000000:
                nb = rpm(h, np, 0x40)
                if nb and task_name(nb) == want:
                    return node, struct.unpack_from("<Q", blob, OFF_WORK)[0]
            node = struct.unpack_from("<Q", blob, off_next)[0]
    return None, None


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    show_all = "--all" in sys.argv
    depth = int(args[0], 0) if args else 4
    block = int(args[1], 0) if len(args) > 1 else 0x400
    vt = load_vtables()
    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0410, False, pid)
    node, work = find_task(h, "battle")
    if not node:
        sys.exit("no `battle` task — not in a battle")
    print(f"battle task node 0x{node:X}  work 0x{work:X}")
    root = "work"
    for a in sys.argv[1:]:
        if a.startswith("--from="):   # walk from another object (e.g. the Gui at Package+0x330)
            work, root = int(a[7:], 0), "obj"
            print(f"walking from 0x{work:X}")

    seen = {work}
    q = deque([(work, root, 0)])
    hits = []
    while q and len(seen) < 60000:
        addr, path, d = q.popleft()
        blob = rpm(h, addr, block)
        if not blob:
            continue
        for o in range(0, len(blob) - 7, 8):
            v = struct.unpack_from("<Q", blob, o)[0]
            name = vt.get(v)
            if name and (show_all or "@btl@@" in name):
                hits.append((path if o == 0 else f"{path}+{o:#x}", name, addr + o, d))
            if d < depth and heapish(v) and v not in seen:
                seen.add(v)
                q.append((v, f"{path}+{o:#x}>", d + 1))
    # one line per object address, shortest path first
    done = set()
    for path, name, a, d in sorted(hits, key=lambda t: (t[3], len(t[0]))):
        if a in done:
            continue
        done.add(a)
        print(f"{name:44s} @0x{a:X}  {path}")
    print(f"\n{len(done)} objects, {len(seen)} blocks visited (depth {depth}, block {block:#x})")


if __name__ == "__main__":
    main()
