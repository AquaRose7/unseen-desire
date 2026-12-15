#!/usr/bin/env python3
"""Watch chosen STATE fields of several tasks and take a screenshot at every change — which state
draws what, in one run (made for the boot screens, 2026-09-26).

  python state_capture.py <seconds> <outdir> "LOGO_DRAW:4:i" "TITLE_DRAW:2:h" ...
  (h = u16, i = s32, b = u8). Waits for P5R.exe to start.
Output: <outdir>/states.txt + one half-size JPEG per change (taken ~250 ms after it, so the
new state has drawn at least one frame) + one every 2 s while nothing changes.
"""
import os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from slot_info import k32, pid_of, rd, HEADS
import screenshot as ss
from PIL import Image

secs, out = float(sys.argv[1]), sys.argv[2]
watch = []
for a in sys.argv[3:]:
    t, o, ty = a.split(":")
    watch.append((t, int(o, 0), ty))
fmt = {"h": ("<H", 2), "i": ("<i", 4), "b": ("<B", 1)}
os.makedirs(out, exist_ok=True)
log = open(os.path.join(out, "states.txt"), "w", encoding="utf-8")


def works(h):
    found = {}
    for head, nxt in HEADS:
        r = rd(h, head, 8)
        node = struct.unpack("<Q", r)[0] if r else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(h, node, 0x90)
            if not b:
                break
            np_ = struct.unpack_from("<Q", b, 0x18)[0]
            nb = rd(h, np_, 0x40) if 0x10000 < np_ < 0x7FFFFFFFFFFF else None
            if nb:
                found.setdefault(nb.split(b"\0")[0].decode("latin-1"), struct.unpack_from("<Q", b, 0x48)[0])
            node = struct.unpack_from("<Q", b, nxt)[0]
    return found


t0 = time.time()
pid = None
while not pid and time.time() - t0 < 120:
    pid = pid_of(); time.sleep(0.1)
if not pid:
    sys.exit("P5R.exe never started")
h = k32.OpenProcess(0x0410, False, pid)
t0 = time.time()
last, n, shot_at, idle_at = None, 0, None, 0


def shoot(tag):
    global n
    hwnd = ss.find_game_window(pid)
    if not hwnd:
        return
    tmp = os.path.join(out, "_tmp.png")
    try:
        ss.capture(hwnd, tmp)
        n += 1
        im = Image.open(tmp)
        name = f"{n:04d}_{int((time.time() - t0) * 1000)}_{tag}.jpg"
        im.convert("RGB").resize((im.width // 2, im.height // 2)).save(os.path.join(out, name), quality=85)
        log.write(f"{(time.time() - t0) * 1000:8.0f} ms    shot {name}\n"); log.flush()
    except Exception:
        pass


while time.time() - t0 < secs:
    w = works(h)
    cur = []
    for t, o, ty in watch:
        a = w.get(t)
        b = rd(h, a + o, fmt[ty][1]) if a else None
        cur.append(None if b is None else struct.unpack(fmt[ty][0], b)[0])
    cur = tuple(cur)
    now = time.time()
    if cur != last:
        desc = "  ".join(f"{t}={v}" for (t, _, _), v in zip(watch, cur) if v is not None)
        line = f"{(now - t0) * 1000:8.0f} ms  {desc}"
        print(line, flush=True); log.write(line + "\n"); log.flush()
        last = cur
        shot_at = now + 0.25
    if shot_at and now >= shot_at:
        shot_at = None
        idle_at = now + 2
        shoot("s")
    elif now >= idle_at:
        idle_at = now + 2
        shoot("i")
    time.sleep(0.02)
