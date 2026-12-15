"""READ-ONLY (ReadProcessMemory): WHICH lighting variant the field shows, by matching the loaded ENV's values against the field's ENV
files. Each file (BASE\ENV\ENV0mmm_nnn_XYZ.ENV, ~825 bytes, a GFS of big-endian floats) differs from its siblings; this takes runs of 3
floats from each file, byte-swapped, and looks for them in the field work's ENV handle (+ 0x290 / + 0x298) and up to two pointer hops
from it. Prints which variants match where. Usage: python env_match.py    (plan 2026-12-01-evening-weather.md Task 1)"""
import ctypes, glob, os, struct, subprocess, sys

PROCESS_VM_READ, PROCESS_QUERY_INFORMATION = 0x10, 0x400
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)


def rd(addr, n):
    if not (0x10000 < addr < 0x7FFFFFFFFFFF): return None
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n: return None
    return buf.raw


def q(a):
    b = rd(a, 8)
    return struct.unpack("<Q", b)[0] if b else 0


node = q(0x142900BF8); work = q(node + 0x48)
major, minor = struct.unpack("<HH", rd(work + 0x1F0, 4))
files = sorted(glob.glob(rf"D:\P5R_Extracted\BASE\ENV\ENV?{major:03d}_{minor:03d}_*.ENV"))
print(f"field {major:03d}_{minor:03d}: {len(files)} ENV files")

# fingerprints: every 12-byte window of the body (from 0x10, 4-aligned) as little-endian floats, unique to that file
sigs = {}
bodies = {}
for f in files:
    d = open(f, "rb").read()
    le = b"".join(struct.pack("<I", struct.unpack_from(">I", d, k)[0]) for k in range(0x10, len(d) - 3, 4))
    bodies[os.path.basename(f)] = le
allwins = {}
for name, le in bodies.items():
    for k in range(0, len(le) - 11, 4):
        allwins.setdefault(le[k:k + 12], set()).add(name)
for name, le in bodies.items():
    sigs[name] = [w for k in range(0, len(le) - 11, 4) if len(allwins[(w := le[k:k + 12])]) == 1 and w.count(0) < 6]

# the memory to search: the handle, + every block one and two hops from it (0x1000 each)
blocks = []
for off in (0x290, 0x298):
    hnd = q(work + off)
    b0 = rd(hnd, 0x1000)
    if not b0: continue
    blocks.append((f"+{off:#x}", hnd, b0))
    for k in range(0, 0x1000, 8):
        p = struct.unpack_from("<Q", b0, k)[0]
        b1 = rd(p, 0x1000)
        if not b1: continue
        blocks.append((f"+{off:#x}>{k:#x}", p, b1))
        for k2 in range(0, 0x400, 8):
            p2 = struct.unpack_from("<Q", b1, k2)[0]
            b2 = rd(p2, 0x1000)
            if b2: blocks.append((f"+{off:#x}>{k:#x}>{k2:#x}", p2, b2))
print(len(blocks), "blocks read")
for name, ws in sigs.items():
    found = {}
    for label, addr, b in blocks:
        n = sum(1 for w in ws if w in b)
        if n: found[label] = n
    if found:
        best = max(found.items(), key=lambda kv: kv[1])
        print(f"  {name}: {len(ws)} unique windows; best {best[0]} matches {best[1]}")
k32.CloseHandle(h)
