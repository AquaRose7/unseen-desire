#!/usr/bin/env python3
"""READ-ONLY watcher of the game's PIN pad ("field script passcode", FLD_GMC_TENKEY_START; RE_FINDINGS §125): while the task is up, every
50 ms, its work's state (+ 0), cursor (+ 0x530, 0 - 11 on a 3-column pad) and the four digits entered (+ 0x52C - 0x52F, -1 empty, 10 = 0);
a line and a screenshot at every change. The answer (+ 0x528) is never read. Usage: python passcode_watch.py [minutes=30]"""
import os, struct, sys, time
from PIL import Image
import screenshot as shot
from task_dump import find_pid, rpm, k32
from btl_map import find_task

mins = float(sys.argv[1]) if len(sys.argv) > 1 else 30
out = os.path.join(shot.OUT_DIR, "passcode_" + time.strftime("%m%d_%H%M"))
os.makedirs(out, exist_ok=True)
pid = find_pid()
h = k32.OpenProcess(0x0410, False, pid)
hwnd = shot.find_game_window(pid)
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
log = open(os.path.join(out, "watch.txt"), "a", encoding="utf-8")
def say(s):
    line = time.strftime("%H:%M:%S ") + s
    print(line, flush=True); log.write(line + "\n"); log.flush()
say("watching (%s)" % out)
last, n, t_end = None, 0, time.time() + mins * 60
while time.time() < t_end:
    node, work = find_task(h, "field script passcode")
    if not node or not work:
        if last is not None: say("closed"); last = None
        time.sleep(0.2); continue
    b = rpm(h, work, 0x550)
    if not b: time.sleep(0.05); continue
    state = struct.unpack_from("<I", b, 0)[0]
    cursor = struct.unpack_from("<i", b, 0x530)[0]
    digits = [x if x < 128 else x - 256 for x in b[0x52C:0x530]]
    now = (state, cursor, tuple(digits))
    if now != last:
        n += 1
        say("state %d cursor %d digits %s" % (state, cursor, digits))
        tmp = os.path.join(out, "tmp.png")
        ok, _ = shot.capture(hwnd, tmp)
        if ok:
            im = Image.open(tmp); im.thumbnail((1280, 1280)); im.convert("RGB").save(os.path.join(out, "%03d_s%d_c%d.jpg" % (n, state, cursor)), quality=80)
        last = now
    time.sleep(0.05)
say("done")
