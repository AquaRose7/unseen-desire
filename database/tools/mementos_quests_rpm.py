"""Read-only: the Mementos dungeon table's request per level and each request's status byte, from P5R.exe outside."""
import ctypes, ctypes.wintypes as wt, struct, subprocess, sys

PROCESS_VM_READ = 0x0010
PROCESS_QUERY_INFORMATION = 0x0400
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenProcess.restype = wt.HANDLE
k32.ReadProcessMemory.argtypes = [wt.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]

out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], text=True)
pid = int(out.strip().splitlines()[0].split(",")[1].strip('"'))
h = k32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)

def rd(addr, n):
    buf = ctypes.create_string_buffer(n)
    got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n:
        return None
    return buf.raw

table = struct.unpack("<Q", rd(0x1429008C0, 8))[0]
print(f"table {table:#x}")
for dng in range(1, 9):
    off = struct.unpack("<I", rd(table + 0x10 + dng * 4, 4))[0]
    if off == 0:
        continue
    levels = struct.unpack("<I", rd(table + off + 8, 4))[0]
    quests = []
    for level in range(levels):
        row = table + off + 0x10 + level * 0x1E
        flags = rd(row + 0x0E, 1)[0]
        quest = rd(row + 0x18, 1)[0]
        if quest:
            quests.append((level, quest, flags))
    print(f"dng {dng}: {levels} levels; quests {quests}")

for q in (3, 72):
    rec = rd(0x142865578 + q * 8, 8)
    print(f"request {q}: record {rec.hex()} status {rec[3]}")
