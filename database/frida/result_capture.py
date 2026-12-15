#!/usr/bin/env python3
"""RESULT-screen capture (read-only): waits for a battle's Victory phase, then until the btlResult task ends records
  * a small screenshot every ~0.5 s (NNN_<ms>.jpg, ms from Victory), and
  * every change of a small value (u32 < 0x1000, not the pulsing + 0x310) in the scenery work (btlResult + 0x60 → node + 0x48,
    0x1000 bytes), the btlResult work (0x200) and the STATUS_LEVELUP work (0x200) → changes.txt.
Usage: python result_capture.py <label> [max seconds=900]   (output: database/screenshots/result_<label>/)"""
import os, struct, sys, time
from PIL import Image
import screenshot as shot
from task_dump import find_pid, rpm, k32
from btl_map import find_task, load_vtables
label = sys.argv[1]; limit = time.time() + float(sys.argv[2] if len(sys.argv) > 2 else 900)
out = os.path.join(shot.OUT_DIR, f"result_{label}"); os.makedirs(out, exist_ok=True)
pid = find_pid(); h = k32.OpenProcess(0x0410, False, pid); hwnd = shot.find_game_window(pid)
vt = load_vtables(); q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
log = open(os.path.join(out, "changes.txt"), "w")
while time.time() < limit:                                   # wait for Victory
    node, pkg = find_task(h, "battle")
    if pkg and "Victory" in vt.get(q(q(pkg + 0x60)), ""): break
    time.sleep(0.05)
t0 = time.time(); last = {}; n = 0; lastshot = 0; seen_result = False
def grab(base, size):
    return b"".join((rpm(h, base + c, 0x100) or b"\xee" * 0x100) for c in range(0, size, 0x100)) if base else b""
while time.time() < limit:
    ms = int((time.time() - t0) * 1000)
    rn, rw = find_task(h, "btlResult task")
    if rw: seen_result = True
    elif seen_result: break
    blocks = {}
    if rw:
        blocks["res"] = grab(rw, 0x200)
        blocks["sc"] = grab(q(q(rw + 0x60) + 0x48), 0x1000)
    ln, lw = find_task(h, "STATUS_LEVELUP")
    if lw: blocks["card"] = grab(lw, 0x200)
    for k, b in blocks.items():
        a = last.get(k)
        if a and len(a) == len(b):
            for o in range(0, len(b) - 3, 4):
                x, y = struct.unpack_from("<I", a, o)[0], struct.unpack_from("<I", b, o)[0]
                if x != y and max(x, y) < 0x1000 and not (k == "sc" and o == 0x310):
                    log.write(f"{ms:6d} {k}+{o:#05x} {x} -> {y}\n")
        elif not a:
            log.write(f"{ms:6d} {k} appears\n")
        last[k] = b
    for k in [k for k in last if k not in blocks]:
        log.write(f"{ms:6d} {k} gone\n"); del last[k]
    log.flush()
    if time.time() - lastshot > 0.5:
        lastshot = time.time(); tmp = os.path.join(out, "tmp.png")
        shot.capture(hwnd, tmp); im = Image.open(tmp); im.thumbnail((640, 640)); im.convert("RGB").save(os.path.join(out, f"{n:03d}_{ms:06d}.jpg"), quality=65); n += 1
    time.sleep(0.1)
print(out, n, "frames")
