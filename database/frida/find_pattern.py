#!/usr/bin/env python3
"""Find a settings block by searching memory for the VALUES you can already see on screen.

Hunting a setting by watching it change failed repeatedly for P5R's System Settings: the value
is not in the menu work struct, not in the EXE's static data, and not in the heap arena the
menu objects live in. But the values themselves are readable off a screenshot, and a row of
ON/OFF flags is a distinctive fingerprint - so search for the fingerprint instead of waiting
for a change. No timing, no focus requirement, one pass.

  python find_pattern.py 1,1,1,0,1,0,1
  python find_pattern.py 1,?,1,0,1,0,1        # ? = unknown / mid-animation row

Tries each element width (1, 2 and 4 bytes) since a flag array may be bytes, shorts or ints,
and reports every hit with its surrounding bytes so the block's real stride is visible.

Read-only RPM from outside the process; the game may be running or paused, it does not matter.
"""
import ctypes, re, struct, sys, subprocess
from ctypes import wintypes

MEM_COMMIT = 0x1000
PAGE_GUARD = 0x100
PAGE_NOACCESS = 0x01
READ_MASK = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80
MAX_HITS = 400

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


def find_pid():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            return int(parts[1].strip(b'"'))
    return None


def regions(h):
    out, addr, mbi = [], 0, MBI()
    while addr < 0x7FFFFFFF0000:
        if not k32.VirtualQueryEx(h, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
            break
        base = mbi.BaseAddress or 0
        size = mbi.RegionSize
        if (mbi.State == MEM_COMMIT and (mbi.Protect & READ_MASK)
                and not (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS))):
            out.append((base, size))
        addr = base + size
        if size == 0:
            break
    return out


def rpm(h, addr, size):
    buf = ctypes.create_string_buffer(size)
    got = ctypes.c_size_t()
    if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)):
        return buf.raw[:got.value]
    return None


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    spec = [None if t.strip() == "?" else int(t) for t in sys.argv[1].split(",")]
    # ⚠ Skip low addresses. A weak pattern (a row of 0/1 flags) matches thousands of times in
    # the process's low regions and fills the hit cap before the scan ever reaches the game
    # heap. Pass a floor to jump straight to it.
    min_addr = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0

    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    regs = regions(h)
    total = sum(s for _, s in regs)
    print("scanning %d regions, %.2f GB, for %s\n" % (len(regs), total / 1e9, spec))

    for width in (1, 2, 4):
        # Build a byte regex: a known element becomes its little-endian bytes (escaped),
        # an unknown one becomes N wildcards. re is C-speed, which matters - a Python loop
        # over 4.4 GB is hopeless.
        parts = []
        for want in spec:
            if want is None:
                parts.append(b"." * width)
            else:
                parts.append(re.escape(want.to_bytes(width, "little")))
        rx = re.compile(b"".join(parts), re.DOTALL)
        span = len(spec) * width

        hits = []
        for base, size in regs:
            if base + size < min_addr:
                continue
            pos = 0
            while pos < size and len(hits) < MAX_HITS:
                n = min(0x400000, size - pos)
                blob = rpm(h, base + pos, n)
                if blob:
                    for m in rx.finditer(blob):
                        hits.append(base + pos + m.start())
                        if len(hits) >= MAX_HITS:
                            break
                pos += n
            if len(hits) >= MAX_HITS:
                break

        print("=== %d-byte elements: %d hit(s)%s ===" %
              (width, len(hits), " (capped)" if len(hits) >= MAX_HITS else ""))
        for a in hits[:20]:
            ctx = rpm(h, a - 8, 8 + span + 16) or b""
            print("  0x%X   %s" % (a, " ".join("%02x" % c for c in ctx)))
        print()


if __name__ == "__main__":
    main()
