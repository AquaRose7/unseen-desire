"""READ-ONLY (ReadProcessMemory, no injection) - safe on any running game: WHICH LIGHTING FILE the field has loaded.
FLD_SET_ANOTHER_ENV (FUN_14115EDF0) keeps two ENV handles in the field work: + 0x290 (normal) and + 0x298 (the "another" one), + 0x1E0
bit 37 picking the second. This prints the field (work + 0x1F0 / + 0x1F2), both handles, and every "env" file name found in each
handle's first 0x800 bytes or one pointer hop from any of its qwords - the chain the mod's FieldLight will read.
Usage: python env_probe.py            (plan 2026-12-01-evening-weather.md, Task 1; deleted once RE_FINDINGS holds the answer)"""
import ctypes, re, struct, subprocess, sys

PROCESS_VM_READ, PROCESS_QUERY_INFORMATION = 0x10, 0x400
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
if "," not in out: sys.exit("P5R is not running")
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)
if not h: sys.exit("no handle")


def rd(addr, n):
    if addr < 0x10000: return None
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n: return None
    return buf.raw


def q(addr):
    b = rd(addr, 8)
    return struct.unpack("<Q", b)[0] if b else 0


NAME = re.compile(rb"[ -~]*env[0-9a-z_/]*\.(?:ENV|env|bin|BIN)")


def names_in(block):
    return [m.group(0).decode("ascii", "replace") for m in NAME.finditer(block)] if block else []


node = q(0x142900BF8)
work = q(node + 0x48) if node else 0
if not work: sys.exit("no field work")
major, minor = struct.unpack("<HH", rd(work + 0x1F0, 4))
flags = q(work + 0x1E0)
print(f"field {major:03d}_{minor:03d}  work {work:#x}  +0x1E0 bit37 (another env) = {(flags >> 37) & 1}")
for off in (0x290, 0x298):
    hnd = q(work + off)
    head = q(hnd) if hnd else 0
    print(f"  work + {off:#x} = {hnd:#x}  head {head:#018x}: kind {head >> 58}, set {(head >> 20) & 0xFFF}, variant "
          f"{(head >> 12) & 0xFF:03d}, minor {head & 0xFFF}")
    if len(sys.argv) < 2: continue
    block = rd(hnd, 0x800)
    for n in names_in(block):
        print(f"      in the handle itself: {n}")
    if not block: continue
    for k in range(0, 0x800, 8):
        p = struct.unpack_from("<Q", block, k)[0]
        if not (0x10000 < p < 0x7FFFFFFFFFFF): continue
        for n in names_in(rd(p, 0x200)):
            print(f"      + {k:#x} -> {p:#x}: {n}")
k32.CloseHandle(h)
