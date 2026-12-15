"""Live, through the background server: walk INTO the Castle Gate's Velvet Room trigger from the east, facing west (the trigger wants north east). Without a route: no prompt.
With P's route running: he is turned when he stops, and the prompt comes."""
import ctypes
import json
import math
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


def state():
    fw = q(q(0x142900BF8) + 0x48)
    x, y, z = struct.unpack("<3f", rd(fw + 0x2A30, 12))
    qx, qy, qz, qw = struct.unpack("<4f", rd(fw + 0x2A40, 16))
    yaw = math.degrees(math.atan2(2 * (qx * qz + qw * qy), 1 - 2 * (qx * qx + qy * qy)))
    return x, z, yaw


def press(tokens, settle=300):
    url = f"{BASE}/do?t={urllib.parse.quote(tokens, safe='+:')}&settle={settle}"
    with urllib.request.urlopen(url, timeout=30) as r:
        return json.load(r).get("said", [])


W, A, S, D = "11", "1E", "1F", "20"


def go(tx, tz, tol=25):
    for _ in range(24):
        x, z, _y = state()
        dx, dz = tx - x, tz - z
        if abs(dx) <= tol and abs(dz) <= tol:
            return True
        if abs(dx) > abs(dz):
            key, dist = (D if dx > 0 else A), abs(dx)
        else:
            key, dist = (S if dz > 0 else W), abs(dz)
        press(f"dik:{key}:{max(60, min(900, int(dist * 2.4)))}", 120)
    return False


print("said:", press("vkdown:10+vk:49+vkup:10", 500))   # camera north
print("start", state())
print("to the east of the zone:", go(600, -692), state())
said = press(f"dik:{A}:520", 900)
print("CONTROL, no route: walked west into it", state(), "said", said)
time.sleep(1.5)
print("  still", state(), "said", press("wait:100", 400))
print("back east:", go(600, -692), state())
# find the Velvet Room row
for _ in range(14):
    s = press("vk:BB", 250)
    if s and ("Velvet Room" in s[0]):
        print("row:", s[0][:80])
        break
    if s and s[0].lower().startswith("interactables"):
        for _ in range(6):
            if "Velvet Room" in s[0]:
                break
            s = press("vk:DD", 250)
        print("row:", s[0][:80])
        break
print("P:", press("vk:50", 500))
said = press(f"dik:{A}:520", 300)
print("WITH THE ROUTE: walked west into it", state(), "said", said)
time.sleep(1.5)
print("  after stopping", state(), "said", press("wait:100", 400))
