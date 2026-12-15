"""Read-only watcher while the game plays: the hiding spots within reach of Joker, the game's own score or reject code for each side (cover + 0xD8 / 0xDC), and what it offers (+ 0x31F0)."""
import ctypes
import math
import struct
import subprocess
import sys
import time

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"]).decode(errors="replace")
pid = int(out.splitlines()[1].strip('"').split('","')[1])
h = k32.OpenProcess(0x0410, False, pid)


def rd(a, n):
    b = ctypes.create_string_buffer(n)
    got = ctypes.c_size_t()
    return b.raw if a and k32.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None


def q(a):
    v = rd(a, 8)
    return struct.unpack("<Q", v)[0] if v else 0


def u32(a):
    v = rd(a, 4)
    return struct.unpack("<I", v)[0] if v else 0


REJECT = {
    0x1419A1FD4: "side off", 0x1419A1FF4: "same cover", 0x1419A1FC0: "bit 6", 0x1419A1FE8: "height", 0x1419A1F2C: "enemy near?",
    0x1419A1F64: "efa0", 0x1419A1F68: "same group", 0x1419A1E34: "angle", 0x1419A1F20: "beyond range", 0x1419A1F44: "eda1 angle",
    0x1419A2000: "sight 1", 0x1419A2004: "sight 2",
}
codes = {}
for a, n in REJECT.items():
    v = rd(a, 4)
    if v:
        codes[round(struct.unpack("<f", v)[0], 2)] = n
codes.update({-21.0: "range (fb40)", -28.0: "off screen", -29.0: "behind", -35.0: "door near", -99.0: "not tested"})


def code(v):
    return f"{v:.2f}" if v >= 0 else codes.get(round(v, 2), f"{v:.1f}?")


def covers(fw):
    root = q(fw + 0x2A0)
    if not root or q(root) >> 58 != 0xB:
        return
    slots = rd(root + 0x8D * 8, 256 * 8)
    if not slots:
        return
    for t in range(0, 256):
        table = struct.unpack_from("<Q", slots, t * 8)[0]
        if not table or q(table) >> 58 != 0xC:
            continue
        arr = q(table + 99 * 8)
        if not arr:
            continue
        n = u32(arr)
        if not 0 < n < 4000:
            continue
        data = rd(arr + 0x10, n * 0xF0)
        if not data:
            continue
        for i in range(n):
            e = data[i * 0xF0:(i + 1) * 0xF0]
            yield t, i, e


def main(path, seconds):
    end = time.time() + seconds
    last = None
    with open(path, "a", encoding="utf-8") as f:
        while time.time() < end:
            time.sleep(0.25)
            fw = q(q(0x142900BF8) + 0x48)
            if not fw:
                continue
            raw = rd(fw + 0x2A30, 12)
            if not raw:
                continue
            x, y, z = struct.unpack("<3f", raw)
            state = struct.unpack("<h", rd(fw + 0x2C50, 2))[0]
            bits = u32(fw + 0x2C54)
            target = u32(fw + 0x31F0)
            action = u32(fw + 0x2E74)
            speed = 0
            near = []
            for t, i, e in covers(fw):
                ax, ay, az = struct.unpack("<3f", e[0x10:0x1C])
                bx, by, bz = struct.unpack("<3f", e[0x20:0x2C])
                d = min(math.hypot(ax - x, az - z), math.hypot(bx - x, bz - z) if (bx or bz) else 1e9)
                if d < 500 and abs(ay - y) < 300:
                    s0, s1 = struct.unpack("<2f", e[0xD8:0xE0])
                    flags = struct.unpack("<I", e[:4])[0]
                    near.append((round(d), t, i, round(ax), round(ay), round(az), code(s0), code(s1), hex(flags)))
            near.sort()
            key = (target, tuple(n[1:3] + n[6:8] for n in near[:4]))
            if key != last and (near or target):
                last = key
                f.write(f"{time.strftime('%H:%M:%S')} joker ({x:.0f},{y:.0f},{z:.0f}) state {state} bits {bits:#x} action {action} target {target:#x} near {near[:4]}\n")
                f.flush()


main(sys.argv[1], float(sys.argv[2]))
