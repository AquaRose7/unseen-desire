#!/usr/bin/env python3
"""snap_static.py — snapshots of P5R.exe's OWN writable memory (its globals, the image at 0x140000000..), read-only, ~430 MB
each instead of cursor_hunt.py's 4.4 GB heap: where a SETTING or a toggle the game keeps across screens lives. The dialogue's
Auto flag (0x142855212 bit 0x40, RE_FINDINGS §109) came out of ONE round: four snapshots around three presses → 61 bytes
alternating, one of them right over four more presses (the image's input-state bytes near 0x142955xxx flip on every read:
noise — follow the hits live over a few more presses before trusting one).
  python snap_static.py snap <file>                     the image's writable regions (snapshots: C:\\P5R_re\\shots\\, delete after)
  python snap_static.py toggle <s0> <s1> <s2> [...]     bytes equal on the even snapshots, equal on the odd, different between
  python snap_static.py heap <file>                     ALL committed private RW memory (big)
Format as cursor_hunt.py: repeated [u64 base][u64 size][raw bytes]."""
import ctypes, struct, subprocess, sys
from ctypes import wintypes
import numpy as np

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k32.VirtualQueryEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t]


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p), ("AllocationProtect", wintypes.DWORD),
                ("PartitionId", wintypes.WORD), ("RegionSize", ctypes.c_size_t), ("State", wintypes.DWORD),
                ("Protect", wintypes.DWORD), ("Type", wintypes.DWORD)]


def pid():
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/NH", "/FO", "CSV"], capture_output=True, text=True).stdout
    return int(out.split(",")[1].strip('"'))


def regions(h, lo, hi, private_only):
    a, m = lo, MBI()
    while a < hi:
        if not k32.VirtualQueryEx(h, ctypes.c_void_p(a), ctypes.byref(m), ctypes.sizeof(m)): break
        base, size = m.BaseAddress or 0, m.RegionSize
        writable = m.Protect & 0xFF in (0x04, 0x08, 0x40, 0x80) and not m.Protect & 0x100   # RW / WC / XRW / XWC, no guard
        if m.State == 0x1000 and writable and (not private_only or m.Type == 0x20000):
            yield base, size
        a = base + size


def snap(path, heap=False):
    h = k32.OpenProcess(0x0410, False, pid())
    lo, hi = (0x10000, 0x7FFFFFFF0000) if heap else (0x140000000, 0x160000000)
    total = 0
    with open(path, "wb") as f:
        for base, size in regions(h, lo, hi, heap):
            buf, n = ctypes.create_string_buffer(size), ctypes.c_size_t()
            if k32.ReadProcessMemory(h, ctypes.c_void_p(base), buf, size, ctypes.byref(n)) and n.value == size:
                f.write(struct.pack("<QQ", base, size)); f.write(buf.raw); total += size
    print(path, f"{total / 1e6:.1f} MB")


def load(path):
    out = {}
    with open(path, "rb") as f:
        while (hd := f.read(16)) and len(hd) == 16:
            base, size = struct.unpack("<QQ", hd)
            out[(base, size)] = np.frombuffer(f.read(size), dtype=np.uint8)
    return out


def toggle(paths):
    snaps = [load(p) for p in paths]
    keys = set(snaps[0])
    for s in snaps[1:]: keys &= set(s)   # regions that moved or vanished between snapshots are skipped
    hits = []
    for k in sorted(keys):
        arrs = [s[k] for s in snaps]
        even, odd = arrs[0::2], arrs[1::2]
        mask = arrs[0] != arrs[1]
        for e in even[1:]: mask &= e == even[0]
        for o in odd[1:]: mask &= o == odd[0]
        hits += [(k[0] + int(i), [int(a[i]) for a in arrs]) for i in np.nonzero(mask)[0][:200]]
    for a, v in hits[:300]: print(hex(a), v)
    print(len(hits), "hits")


if __name__ == "__main__":
    if len(sys.argv) < 3: sys.exit(__doc__)
    if sys.argv[1] == "snap": snap(sys.argv[2])
    elif sys.argv[1] == "heap": snap(sys.argv[2], heap=True)
    elif sys.argv[1] == "toggle": toggle(sys.argv[2:])
    else: sys.exit(__doc__)
