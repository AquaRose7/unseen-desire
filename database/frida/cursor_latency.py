#!/usr/bin/env python3
"""Where does a delay come from — the game or the mod? Press one pad token per step, then time
(a) when the game's own cursor field changes and (b) when the mod logs its [Say] line.
(b) − (a) is the mod's share. python cursor_latency.py <task> <offset> <size 1|2|4> "tok" "tok" …"""
import glob, os, struct, subprocess, sys, time
from slot_info import k32, pid_of, rd, HEADS

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]


def work(name):
    for head, nxt in HEADS:
        node, n = q(head), 0
        while node and n < 400:
            n += 1
            if (rd(h, q(node + 0x18), 40) or b"").split(b"\0")[0] == name.encode():
                return q(node + 0x48)
            node = q(node + nxt)
    return 0


task, off, size = sys.argv[1], int(sys.argv[2], 0), int(sys.argv[3])
fmt = {1: "<B", 2: "<h", 4: "<i"}[size]
w = work(task)
read = lambda: struct.unpack(fmt, rd(h, w + off, size) or b"\0" * size)[0]
log = max(glob.glob(os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs", "*.txt")), key=os.path.getmtime)
f = open(log, encoding="utf-8", errors="replace")
f.seek(0, 2)
subprocess.run([PAD, "front", "wait:300"], capture_output=True)
import ctypes
_f = ctypes.c_int64(); ctypes.windll.kernel32.QueryPerformanceFrequency(ctypes.byref(_f)); QPF = _f.value
_c = ctypes.c_int64()
def qpc():
    ctypes.windll.kernel32.QueryPerformanceCounter(ctypes.byref(_c)); return _c.value / QPF
PROBE = "--probe" in sys.argv
if PROBE: sys.argv.remove("--probe")
time.perf_counter = qpc
for step in sys.argv[4:]:
    before = read()
    t0 = time.perf_counter()
    subprocess.Popen([PAD, *step.split()], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    t_game = t_say = t_seen = t_queued = None
    while time.perf_counter() - t0 < 2.5 and (t_game is None or t_say is None):
        if t_game is None and read() != before:
            t_game = time.perf_counter()
        line = f.readline()
        # a [SayT] line (when the build has the probe) carries the QPC tick the mod spoke at —
        # the same clock as perf_counter on Windows — so the log's own write delay drops out
        if line and "[ShopT]" in line and t_seen is None:
            parts = line.split()
            t_seen, t_queued = int(parts[parts.index("seen") + 1]) / QPF, int(parts[parts.index("queued") + 1]) / QPF
        if line and "[SayT]" in line and t_say is None:
            t_say = int(line.rsplit(" ", 1)[1]) / QPF
        elif line and "[Say" in line and "[SayT]" not in line and t_say is None and not PROBE:
            t_say = time.perf_counter()
        if not line:
            time.sleep(0.001)
    g = f"{(t_game - t0) * 1000:5.0f}" if t_game else "  ---"
    s = f"{(t_say - t0) * 1000:5.0f}" if t_say else "  ---"
    d = f"{(t_say - t_game) * 1000:5.0f}" if t_game and t_say else "  ---"
    extra = ""
    if t_seen and t_game and t_say:
        extra = f"   (poll wait {(t_seen - t_game) * 1000:4.0f}, build {(t_queued - t_seen) * 1000:4.0f}, speech queue {(t_say - t_queued) * 1000:4.0f})"
    print(f"{step:8} game {g} ms   say {s} ms   mod share {d} ms{extra}")
    time.sleep(1.5)
