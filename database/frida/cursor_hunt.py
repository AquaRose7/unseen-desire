#!/usr/bin/env python3
"""CE-style automated cursor hunt for P5R Shuffle Time.

  python cursor_hunt.py snap <file>            capture all committed PRIVATE memory

⚠⚠ EACH SNAPSHOT IS ~4.4 GB. DELETE THEM WHEN THE HUNT IS DONE. On 2026-08-13 nine
leftover snapshots filled the C: drive to 13 MB free while the game was running — the last
snapshot silently truncated and the search returned 20,000 junk hits. Budget the space
before snapping, and `rm` the files as soon as `find` has given you the address.
  python cursor_hunt.py find <s0> <s1> <s2..>  addresses whose u8 reads 0,1,2,... across snaps

Snapshot format: repeated [u64 base][u64 size][raw bytes]. Regions that moved or
vanished between snaps are skipped during diff (compared by identical base+size).
"""
import ctypes, struct, sys, os
from ctypes import wintypes

try:
    import numpy as np
except ImportError:
    sys.exit("needs numpy")

PROCESS_QUERY_INFORMATION = 0x0400
PROCESS_VM_READ = 0x0010
MEM_COMMIT = 0x1000
MEM_PRIVATE = 0x20000
PAGE_GUARD = 0x100
PAGE_NOACCESS = 0x01
READ_MASK = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80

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


def private_regions(h):
    regions, addr, mbi = [], 0, MBI()
    while addr < 0x7FFFFFFF0000:
        if not k32.VirtualQueryEx(h, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
            break
        base = mbi.BaseAddress or 0
        size = mbi.RegionSize
        if (mbi.State == MEM_COMMIT and mbi.Type == MEM_PRIVATE
                and (mbi.Protect & READ_MASK)
                and not (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS))):
            regions.append((base, size))
        addr = base + size
    return regions


def cmd_snap(path):
    h = open_P5R()
    regions = private_regions(h)
    tot = 0
    with open(path, "wb") as f:
        for base, size in regions:
            p, end = base, base + size
            while p < end:
                ln = int(min(0x400000, end - p))
                blob = rpm(h, p, ln)
                if blob:
                    f.write(struct.pack("<QQ", p, len(blob)))
                    f.write(blob)
                    tot += len(blob)
                p += ln
    print("snapped %d regions, %.2f GB -> %s" % (len(regions), tot / 1e9, path))


def load_snap(path):
    d = {}
    with open(path, "rb") as f:
        while True:
            hdr = f.read(16)
            if len(hdr) < 16:
                break
            base, size = struct.unpack("<QQ", hdr)
            d[(base, size)] = np.frombuffer(f.read(size), dtype=np.uint8)
    return d


def cmd_find(paths):
    # Each argument is `snapshot` (value = its position) or `snapshot=value` for cursor
    # positions that are not 0,1,2,… — e.g. snapping the top, middle and bottom of a menu
    # gives 0,2,4, and assuming consecutive values silently returns thousands of junk hits.
    want = []
    files = []
    for i, p in enumerate(paths):
        if "=" in p:
            name, val = p.rsplit("=", 1)
            files.append(name)
            want.append(int(val, 0))
        else:
            files.append(p)
            want.append(i)

    snaps = [load_snap(p) for p in files]
    keys = set(snaps[0])
    for s in snaps[1:]:
        keys &= set(s)
    print("common blocks: %d" % len(keys))
    hits = []
    for k in sorted(keys):
        arrs = [s[k] for s in snaps]
        mask = (arrs[0] == want[0])
        for a, w in zip(arrs[1:], want[1:]):
            mask &= (a == w)
        for off in np.nonzero(mask)[0]:
            hits.append(k[0] + int(off))
    # collapse runs (a u32 0 next to the real byte gives consecutive false hits)
    hits.sort()
    print("=== %d raw u8 hits (value %s) ===" % (len(hits), want))
    shown = 0
    prev = None
    for a in hits:
        if prev is not None and a - prev < 4:
            prev = a
            continue
        print("0x%012X" % a)
        prev = a
        shown += 1
        # Print them all: the caller usually pipes this into a filter (e.g. "which hits sit
        # near the menu object?"), and a silent 120-hit truncation makes such a filter lie.
        if shown >= 20000:
            print("... truncated")
            break


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "snap":
        cmd_snap(sys.argv[2])
    elif len(sys.argv) >= 4 and sys.argv[1] == "find":
        cmd_find(sys.argv[2:])
    else:
        print(__doc__)
