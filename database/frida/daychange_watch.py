"""READ-ONLY (ReadProcessMemory + window captures, nothing pressed) on Haru's running game: waits for the day change (task cldDayChange)
and records, every 0.4 s for 12 s, a picture + the day change's work fields + the "draw ALERT" task's work + every task name that is
new against the list before. Out: database\\screenshots\\daychange_cap\\ (git-ignored). Caught the calling card's day (RE 48c, 2026-11-11)."""
import os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screenshot as shot
import task_dump as td
from task_dump import find_pid, rpm, k32
from btl_map import find_task
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "daychange_cap")
os.makedirs(OUT, exist_ok=True)
pid = find_pid(); h = k32.OpenProcess(0x0410, False, pid); hwnd = shot.find_game_window(pid)
log = open(os.path.join(OUT, "log.txt"), "a", encoding="utf-8")
def say(*a):
    s = time.strftime("%H:%M:%S ") + " ".join(str(x) for x in a)
    print(s, flush=True); log.write(s + "\n"); log.flush()

import btl_map
def names():
    out = set()
    for head, off_next in btl_map.HEADS:
        raw = rpm(h, head, 8)
        node = struct.unpack("<Q", raw)[0] if raw else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            blob = rpm(h, node, 0x90)
            if not blob or len(blob) < 0x90: break
            np = struct.unpack_from("<Q", blob, btl_map.OFF_NAME)[0]
            if btl_map.heapish(np) or 0x140000000 <= np < 0x160000000:
                nb = rpm(h, np, 0x40)
                if nb: out.add(td.task_name(nb))
            node = struct.unpack_from("<Q", blob, off_next)[0]
    return out

def u(addr, fmt, n):
    b = rpm(h, addr, n)
    return struct.unpack(fmt, b)[0] if b else None

def count(n): return u(0x142855840 + n * 4, "<i", 4)

say("waiting for cldDayChange; COUNT 6", count(6))
before = names()
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 7200)
while time.time() < end:
    node, work = find_task(h, "cldDayChange")
    if not work:
        before = names() if int(time.time()) % 5 == 0 else before
        time.sleep(0.1)
        continue
    say("cldDayChange up, work", hex(work))
    t0 = time.time(); i = 0
    while time.time() - t0 < 12:
        f = {o: u(work + o, "<B", 1) for o in (0x9962, 0x9963, 0x9985, 0x9998, 0x9999)}
        st = u(work, "<i", 4); d80 = u(work + 0x9980, "<i", 4); day = u(work + 0x58, "<i", 4)
        _, aw = find_task(h, "draw ALERT")
        alert = rpm(h, aw, 0x40).hex(" ") if aw else None
        _, dw = find_task(h, "date draw")
        date = rpm(h, dw, 0x10).hex(" ") if dw else None
        now = names(); new = sorted(now - before)
        say(f"t{time.time() - t0:4.1f} state {st} day {day} 9962 {f[0x9962]} 9963 {f[0x9963]} 9980 {d80} 9985 {f[0x9985]} 9998 {f[0x9998]} 9999 {f[0x9999]}")
        say("   ALERT", hex(aw) if aw else None, alert)
        say("   date draw", date, " new tasks:", new)
        try:
            tmp = os.path.join(OUT, "tmp.png"); shot.capture(hwnd, tmp)
            im = Image.open(tmp); im.thumbnail((900, 520)); im.convert("RGB").save(os.path.join(OUT, f"{int(t0)}_{i:02d}.jpg"), quality=80)
        except Exception as e:
            say("   capture failed", e)
        i += 1
        time.sleep(0.4)
    while find_task(h, "cldDayChange")[1]: time.sleep(0.2)
    say("cldDayChange gone")
    before = names()
