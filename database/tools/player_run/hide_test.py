"""Every hiding spot of the list, as a player: Backspace walks there, is a cover the game's target when he stops, does Space hide him, C out again. Through the background server. Usage: hide_test.py <out> [max rows]"""
import ctypes
import json
import re
import struct
import subprocess
import sys
import time
import urllib.parse
import urllib.request

BASE = "http://127.0.0.1:8765"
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


def press(tokens, settle=500):
    url = f"{BASE}/do?t={urllib.parse.quote(tokens, safe='+:')}&settle={settle}"
    with urllib.request.urlopen(url, timeout=40) as r:
        return json.load(r).get("said", [])


def state():
    fw = q(q(0x142900BF8) + 0x48)
    x, y, z = struct.unpack("<3f", rd(fw + 0x2A30, 12))
    st = struct.unpack("<h", rd(fw + 0x2C50, 2))[0]
    step = struct.unpack("<h", rd(fw + 0x2CB8, 2))[0]
    target = struct.unpack("<I", rd(fw + 0x31F0, 4))[0]
    bits = struct.unpack("<I", rd(fw + 0x2C54, 4))[0]
    free = struct.unpack("<Q", rd(fw + 0x1E0, 8))[0] & 1
    return dict(x=round(x), z=round(z), st=st, step=step, target=target, bits=bits, free=free)


outf = open(sys.argv[1], "a", encoding="utf-8")
maxrows = int(sys.argv[2]) if len(sys.argv) > 2 else 30


def say(s):
    print(s, flush=True)
    outf.write(s + "\n")
    outf.flush()


def to_category():
    for _ in range(16):
        s = press("vk:BB", 300)
        if s and s[0].lower().startswith("hiding"):
            return s[0]
    return None


first = to_category()
say(f"-- {first}")
done = set()
rows = 0
ok = no_target = no_hide = 0
while first and rows < maxrows:
    # the row under the cursor, then step on
    s = press("vk:DD", 300) if rows else [first.split(". ", 1)[-1]]
    if not s:
        break
    name = s[0]
    key = re.sub(r",.*", "", name)
    m = re.search(r"(\d+) of (\d+)", name)
    if key in done:
        if m and m.group(1) == m.group(2):
            break
        rows += 1
        continue
    done.add(key)
    rows += 1
    before = state()
    w = press("vk:08", 400)
    t = time.time()
    last = (before["x"], before["z"])
    still = 0
    while time.time() - t < 25:
        time.sleep(0.4)
        now = state()
        still = still + 1 if (now["x"], now["z"]) == last else 0
        last = (now["x"], now["z"])
        if still >= 3 or not now["free"]:
            break
    time.sleep(0.5)
    a = state()
    said = press("dik:39", 1400)
    b = state()
    hid = b["st"] == 1
    say(f"{name[:46]:46} walk {' '.join(w)[:34]:34} stop ({a['x']},{a['z']}) target {a['target']:#x} bits {a['bits']:#x} -> Space: state {b['st']} step {b['step']} said {said[:1]}")
    if a["target"] >> 28 != 1:
        no_target += 1
    if hid:
        ok += 1
        time.sleep(0.8)
        press("dik:2E", 1400)
        time.sleep(0.6)
    else:
        no_hide += 1
    if m and m.group(1) == m.group(2):
        break
say(f"totals: {len(done)} spots, hid {ok}, no target at the stop {no_target}, Space did not hide {no_hide}")
