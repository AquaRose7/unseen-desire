"""READ-ONLY watcher (ReadProcessMemory only) on Haru's game: Kaneshiro's vault rings 4 and 5 (resId 3203 = model 154_54, 1604 = 154_55)
— node 0's yaw (atan2(z, x) of its X axis, as LayoutModels.TryReadFacing) — and COUNT[163]. Prints a line when anything changes.
Settled the vault switch boxes' words (RE 125, 2026-11-11); another laid-out model: its (resId, model major, minor) in RINGS — the
head's WHOLE resId (room x 1600 + id, 3203), not resId % 1600. Usage: python ring_watch.py [seconds]"""
import ctypes, math, struct, subprocess, sys, time

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(0x410, False, pid)

def rd(addr, n):
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n: return None
    return buf.raw

RINGS = {(3203, 154, 54): "ring4", (1604, 154, 55): "ring5", (1605, 154, 56): "ring6"}

def models():
    found = {}
    b = rd(0x1429048C0 + 13 * 8, 8)
    m = struct.unpack("<Q", b)[0] if b else 0
    n = 0
    while m and n < 400:
        hb, nb = rd(m, 8), rd(m + 0x2C8, 8)
        if not hb or not nb: break
        head = struct.unpack("<Q", hb)[0]
        kind, res, mj, mn = head >> 58, (head >> 36) & 0xFFF, (head >> 20) & 0xFFF, head & 0xFFFF
        if kind == 13 and (res, mj, mn) in RINGS: found[RINGS[(res, mj, mn)]] = m
        m = struct.unpack("<Q", nb)[0]; n += 1
    return found

def yaw(m):
    nb = rd(m + 0x308, 8)
    if not nb: return None
    nodes = struct.unpack("<Q", nb)[0]
    xb = rd(nodes + 0x20, 12)
    if not xb: return None
    x = struct.unpack("<3f", xb)
    return math.degrees(math.atan2(x[2], x[0]))

last = None
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 600)
while time.time() < end:
    ms = models()
    cb = rd(0x142855840 + 163 * 4, 4)
    c = struct.unpack("<i", cb)[0] if cb else None
    state = (c,) + tuple((k, None if yaw(v) is None else round(yaw(v))) for k, v in sorted(ms.items()))
    if state != last:
        print(time.strftime("%H:%M:%S"), "COUNT163", c, " ".join(f"{k} yaw {y}" for k, y in state[1:]), flush=True)
        last = state
    time.sleep(0.25)
