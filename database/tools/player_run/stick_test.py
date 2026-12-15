"""Live: a player's own stick. Walks with PadDriver's left stick toward a trigger from the wrong side, with and without P's route, and reads what the game does. Castle Gate's Velvet Room:
its trigger wants north east. Usage: python stick_test.py"""
import ctypes
import json
import math
import struct
import subprocess
import time
import urllib.parse
import urllib.request

BASE = "http://127.0.0.1:8765"
PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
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


def stick(dx, dz, ms):
    """Push the stick toward world (dx, dz), the camera held north: up = -z, right = +x."""
    ln = math.hypot(dx, dz) or 1
    x = int(32000 * dx / ln)
    y = int(32000 * -dz / ln)
    subprocess.run([PAD, f"chord:lstick={x},{y}:{ms}"], capture_output=True, timeout=20)


def show(label, said=None):
    x, z, yaw = state()
    s = said if said is not None else press("wait:50", 250)
    print(f"{label}: at ({x:.0f}, {z:.0f}) yaw {yaw:.0f}, said {s}", flush=True)


def goto(tx, tz, tol=30):
    for _ in range(18):
        x, z, _y = state()
        d = math.hypot(tx - x, tz - z)
        if d < tol:
            return True
        stick(tx - x, tz - z, max(90, min(700, int(d * 2.2))))
        time.sleep(0.25)
    return False


print(press("vkdown:10+vk:49+vkup:10", 400), press("vkdown:10+vk:49+vkup:10", 400), flush=True)   # camera north, locked
show("start")
ZONE = (370, -692)
# the wrong side: south west of the zone, walking north east is RIGHT, so come from the north east, walking south west
print("to the far side:", goto(470, -830))
show("far side, north east of it")
stick(-1, 1, 350)
time.sleep(1.2)
show("control: walked south west into it, no route")
print("back:", goto(470, -830))
for _ in range(14):
    s = press("vk:BB", 250)
    if s and s[0].lower().startswith("interactables"):
        for _ in range(4):
            if "Velvet Room" in s[0]:
                break
            s = press("vk:DD", 250)
        print("row:", s[0][:70])
        break
show("P", press("vk:50", 400))
stick(-1, 1, 350)
show("guided, the stick let go")
time.sleep(1.0)
show("guided, a second later")
