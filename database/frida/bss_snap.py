#!/usr/bin/env python3
"""Snapshot the EXE's writable STATIC range (image .data/.bss â€” MEM_IMAGE,
which cursor_hunt.py's MEM_PRIVATE filter skips). For hunting cursors that
live in globals.

  python bss_snap.py snap <file>
  python bss_snap.py find2 <s0> <s1> <s2> <s3> [s4 s5...]
      two-state dword diff: even snaps = state A, odd = state B;
      value constant within each group, different between groups.
"""
import ctypes, struct, sys
from ctypes import wintypes

try:
    import numpy as np
except ImportError:
    sys.exit("needs numpy")

RANGE_LO = 0x140900000
RANGE_HI = 0x146600000

PROCESS_QUERY_INFORMATION = 0x0400
PROCESS_VM_READ = 0x0010

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k32.VirtualQueryEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t]


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p),
                ("AllocationProtect", wintypes.DWORD), ("PartitionId", wintypes.WORD),
                ("RegionSize", ctypes.c_size_t), ("State", wintypes.DWORD),
                ("Protect", wintypes.DWORD), ("Type", wintypes.DWORD)]


def open_P5R():
    import subprocess
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    pid = None
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            pid = int(parts[1].strip(b'"'))
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, False, pid)
    if not h:
        sys.exit("OpenProcess failed")
    return h


def rpm(h, addr, size):
    buf = ctypes.create_string_buffer(size)
    got = ctypes.c_size_t()
    if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)):
        return buf.raw[:got.value]
    return None


def cmd_snap(path):
    h = open_P5R()
    mbi = MBI()
    tot = 0
    with open(path, "wb") as f:
        addr = RANGE_LO
        while addr < RANGE_HI:
            if not k32.VirtualQueryEx(h, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
                break
            base = mbi.BaseAddress or 0
            size = mbi.RegionSize
            readable = (mbi.State == 0x1000 and not (mbi.Protect & 0x101)
                        and (mbi.Protect & (0x04 | 0x08 | 0x40 | 0x80)))  # writable pages only
            if readable:
                p, end = base, base + size
                while p < end:
                    ln = int(min(0x400000, end - p))
                    blob = rpm(h, p, ln)
                    if blob:
                        f.write(struct.pack("<QQ", p, len(blob)))
                        f.write(blob)
                        tot += len(blob)
                    p += ln
            addr = base + size
    print("snapped %.1f MB -> %s" % (tot / 1e6, path))


def load(path):
    d = {}
    with open(path, "rb") as f:
        while True:
            hdr = f.read(16)
            if len(hdr) < 16:
                break
            base, size = struct.unpack("<QQ", hdr)
            d[(base, size)] = f.read(size)
    return d


def cmd_find2(paths):
    snaps = [load(p) for p in paths]
    keys = set(snaps[0])
    for s in snaps[1:]:
        keys &= set(s)
    hits = []
    for k in sorted(keys):
        ds = []
        for s in snaps:
            x = np.frombuffer(s[k], dtype=np.uint8).astype(np.uint32)
            n = len(x) // 4 * 4
            ds.append(x[0:n:4] | (x[1:n:4] << 8) | (x[2:n:4] << 16) | (x[3:n:4] << 24))
        a = ds[0::2]
        b = ds[1::2]
        mask = (ds[0] != ds[1])
        for arr in a[1:]:
            mask &= (arr == a[0])
        for arr in b[1:]:
            mask &= (arr == b[0])
        for off in np.nonzero(mask)[0]:
            hits.append((k[0] + int(off) * 4, int(a[0][off]), int(b[0][off])))
    print("two-state dword hits: %d" % len(hits))
    for addr, v0, v1 in hits[:80]:
        print("0x%X: A=0x%X B=0x%X" % (addr, v0, v1))


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "snap":
        cmd_snap(sys.argv[2])
    elif len(sys.argv) >= 6 and sys.argv[1] == "find2":
        cmd_find2(sys.argv[2:])
    else:
        print(__doc__)
