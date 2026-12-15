#!/usr/bin/env python3
"""Record a stretch of the game as a TIMELINE: every task that appears / disappears (with its
update function and work+0x02 state) and a screenshot whenever the picture changes.

Made for the boot screens (2026-09-26): start it BEFORE launching the game — it waits for
P5R.exe — and read the timeline next to the frames to see which task draws what.

  python boot_capture.py <seconds> [outdir] [shot_ms]
Output: <outdir>/timeline.txt + <outdir>/NNNN_<ms>.png (only frames that differ).
"""
import ctypes, os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from slot_info import k32, pid_of, rd, HEADS
import screenshot as ss

secs = float(sys.argv[1])
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), "..", "screenshots", "boot")
shot_ms = int(sys.argv[3]) if len(sys.argv) > 3 else 300
os.makedirs(out, exist_ok=True)
log = open(os.path.join(out, "timeline.txt"), "w", encoding="utf-8")


def say(t0, msg):
    line = f"{(time.time() - t0) * 1000:8.0f} ms  {msg}"
    print(line, flush=True)
    log.write(line + "\n"); log.flush()


def tasks(h):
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
            name = nb.split(b"\0")[0].decode("latin-1") if nb else "?"
            work = struct.unpack_from("<Q", b, 0x48)[0]
            fn = struct.unpack_from("<Q", b, 0x30)[0]
            st = None
            if 0x10000 < work < 0x7FFFFFFFFFFF:
                wb = rd(h, work, 4)
                if wb:
                    st = struct.unpack_from("<H", wb, 2)[0]
            found[node] = (name, fn, st)
            node = struct.unpack_from("<Q", b, nxt)[0]
    return found


t0 = time.time()
pid = None
while not pid and time.time() - t0 < 120:
    pid = pid_of()
    time.sleep(0.1)
if not pid:
    sys.exit("P5R.exe never started")
t0 = time.time()
say(t0, f"pid {pid}")
h = k32.OpenProcess(0x0410, False, pid)
prev = {}
last_img = None
next_shot = 0
n = 0
from PIL import Image, ImageChops
while time.time() - t0 < secs:
    cur = tasks(h)
    for node, (name, fn, st) in cur.items():
        if node not in prev or prev[node][0] != name:
            say(t0, f"+ {name:28s} fn={fn:#x} state={st}")
        elif prev[node][2] != st and name in ("TITLE_DRAW", "LOGO_DRAW", "LOGO_RES_PROC", "GAME_SEQUENCE_NEWTORK"):
            say(t0, f"  {name:28s} state {prev[node][2]} -> {st}")
    for node, (name, fn, st) in prev.items():
        if node not in cur:
            say(t0, f"- {name}")
    prev = cur
    now = (time.time() - t0) * 1000
    if now >= next_shot:
        next_shot = now + shot_ms
        hwnd = ss.find_game_window(pid)
        if hwnd:
            tmp = os.path.join(out, "_tmp.png")
            try:
                good, _ = ss.capture(hwnd, tmp)
                img = Image.open(tmp).convert("L").resize((160, 90))
                if last_img is None or max(ImageChops.difference(img, last_img).getdata()) > 24:
                    n += 1
                    name = os.path.join(out, f"{n:04d}_{int(now)}.jpg")
                    full = Image.open(tmp)
                    full.convert("RGB").resize((full.width // 2, full.height // 2)).save(name, quality=85)
                    say(t0, f"  shot {os.path.basename(name)}")
                    last_img = img
            except Exception as e:
                pass
    time.sleep(0.05)
say(t0, "done")
