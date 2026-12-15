"""TEST TOOL, outside the mod, never for players: keeps the Palace's Shadows off Joker while a sweep runs (Haru, 2026-11-02: "if you can find a way so joker can be invesable
for enemy while you do the dungeon"). It writes what the game's own FLD_SET_ENEMY_IGNORE and FLD_PAUSE_ENEMY_MOVE write (FUN_141175FE0, FUN_1411757C0), for every symbol slot,
twice a second: symbol + 0x668 -> + 0x50 the ignore timer (seconds), + 0x58 bit 0 the pause. Symbol slots: fieldWork + 0x69C0, 0x700 apart, 20 of them (RE §58).
Usage: python shadows_off.py <seconds>. Closing it leaves the timers to run out in the game. While it runs, a Shadow standing in a corridor stays there."""
import ctypes
import struct
import subprocess
import sys
import time

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k32.WriteProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def pid_of():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"]).decode(errors="replace")
    for line in out.splitlines()[1:]:
        p = line.strip('"').split('","')
        if len(p) > 1:
            return int(p[1])
    return None


pid = pid_of()
if not pid:
    raise SystemExit("no game")
h = k32.OpenProcess(0x0438, False, pid)   # VM_READ | VM_WRITE | VM_OPERATION | QUERY_INFORMATION


def rd(a, n):
    b = ctypes.create_string_buffer(n)
    got = ctypes.c_size_t()
    return b.raw if a and k32.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None


def wr(a, data):
    got = ctypes.c_size_t()
    return bool(k32.WriteProcessMemory(h, a, data, len(data), ctypes.byref(got)))


def q(a):
    v = rd(a, 8)
    return struct.unpack("<Q", v)[0] if v else 0


secs = float(sys.argv[1]) if len(sys.argv) > 1 else 3600
end = time.time() + secs
touched = set()
while time.time() < end:
    if not pid_of():
        print("game gone")
        break
    fw = q(q(0x142900BF8) + 0x48)
    if fw:
        for slot in range(20):
            sym = fw + 0x69C0 + slot * 0x700
            if not q(sym):
                continue
            work = q(sym + 0x668)
            if not work:
                continue
            wr(work + 0x50, struct.pack("<f", 9999.0))
            flags = rd(work + 0x58, 4)
            if flags:
                wr(work + 0x58, struct.pack("<I", struct.unpack("<I", flags)[0] | 1))
            if sym not in touched:
                touched.add(sym)
                print("slot", slot, "at", hex(sym), flush=True)
    time.sleep(0.5)
print("done")
