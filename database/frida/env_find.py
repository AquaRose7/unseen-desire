"""READ-ONLY (ReadProcessMemory over committed memory, no injection): where the running game keeps the name of the field's lighting
file. Finds every "env<major>_<minor>_" text (any case) and prints it with its address, then every qword pointing at the start of one.
Usage: python env_find.py 0003_002     (plan 2026-12-01-evening-weather.md Task 1; deleted with env_probe.py)"""
import ctypes, ctypes.wintypes as w, re, struct, subprocess, sys

PROCESS_VM_READ, PROCESS_QUERY_INFORMATION = 0x10, 0x400
MEM_COMMIT, PAGE_GUARD, PAGE_NOACCESS = 0x1000, 0x100, 0x01


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p), ("AllocationProtect", w.DWORD),
                ("PartitionId", w.WORD), ("RegionSize", ctypes.c_size_t), ("State", w.DWORD), ("Protect", w.DWORD), ("Type", w.DWORD)]


k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.VirtualQueryEx.argtypes = [w.HANDLE, ctypes.c_void_p, ctypes.POINTER(MBI), ctypes.c_size_t]
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)
stem = sys.argv[1].encode()
pat = re.compile(rb"(?i)env" + re.escape(stem) + rb"_[0-9]{3}\.env")


def regions():
    addr, mbi = 0, MBI()
    while addr < 0x7FFFFFFF0000 and k32.VirtualQueryEx(h, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
        base, size = mbi.BaseAddress or 0, mbi.RegionSize
        if mbi.State == MEM_COMMIT and not (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS)) and size < 0x40000000:
            yield base, size
        addr = base + size


def read(base, size):
    buf = ctypes.create_string_buffer(size); got = ctypes.c_size_t()
    k32.ReadProcessMemory(h, ctypes.c_void_p(base), buf, size, ctypes.byref(got))
    return buf.raw[:got.value]


hits = []
for base, size in regions():
    data = read(base, size)
    for m in pat.finditer(data):
        s = m.start()
        while s > 0 and 0x20 <= data[s - 1] < 0x7F: s -= 1
        hits.append((base + s, data[s:m.end()].decode("ascii", "replace")))
for a, t in hits[:40]:
    print(f"{a:#x}  {t}")
print(len(hits), "names")
starts = {a for a, _ in hits}
if starts and len(sys.argv) > 2:
    for base, size in regions():
        data = read(base, size)
        for k in range(0, len(data) - 7, 8):
            v = struct.unpack_from("<Q", data, k)[0]
            if v in starts:
                print(f"  pointer at {base + k:#x} -> {v:#x}")
k32.CloseHandle(h)
