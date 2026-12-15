#!/usr/bin/env python3
"""BATTLE ANIMATION recorder (2026-10-21; Showtimes have no scene clock): pictures of the game window every INTERVAL seconds
for SECONDS, numbered with their time, into database/screenshots/showtime/<NAME>/ — and, at each picture, every u16 in the
battle Package's first 0x2000 bytes that is a Showtime skill id (780–799), to find where the game keeps the attack playing.
  python battle_capture.py NAME [SECONDS=25] [INTERVAL=0.5]
Read-only. Start it right before the Showtime is confirmed."""
import os, struct, sys, time
from PIL import Image
import screenshot as shot
from task_dump import find_pid, rpm, k32
from btl_map import find_task

HERE = os.path.dirname(os.path.abspath(__file__))
name = sys.argv[1]
seconds = float(sys.argv[2]) if len(sys.argv) > 2 else 25.0
interval = float(sys.argv[3]) if len(sys.argv) > 3 else 0.5
out = os.path.join(HERE, "..", "screenshots", "showtime", name)
os.makedirs(out, exist_ok=True)
pid = find_pid()
h = k32.OpenProcess(0x0410, False, pid)
hwnd = shot.find_game_window(pid)
log = open(os.path.join(out, "ids.txt"), "a", encoding="utf-8")
t0 = time.time()
n = 0
while time.time() - t0 < seconds:
    t = time.time() - t0
    tmp = os.path.join(out, "tmp.png")
    ok, _ = shot.capture(hwnd, tmp)
    if os.path.exists(tmp):
        im = Image.open(tmp); im.thumbnail((960, 960)); im.convert("RGB").save(os.path.join(out, f"t{t:05.1f}.jpg"), quality=72)
        os.remove(tmp)
    try:
        node, pkg = find_task(h, "battle")
        q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
        places = [("pkg", pkg, 0x8000)]
        e, k = q(pkg + 0x150), 0                              # every unit: Participate, btl::Unit (btl_units.py's walk)
        while e and k < 12:
            part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
            places += [(f"part{k}", part, 0x800), (f"unit{k}", unit, 0x800), (f"dat{k}", dat, 0x2A0)]
            e = q(e); k += 1
        found = []
        for label, base, size in places:
            blob = rpm(h, base, size) or b"" if base else b""
            found += [f"{label}+{o:X}={struct.unpack_from('<H', blob, o)[0]}" for o in range(0, len(blob) - 1, 2)
                      if 780 <= struct.unpack_from("<H", blob, o)[0] <= 799]
        log.write(f"{t:5.1f} " + " ".join(found) + "\n")
    except Exception as ex:
        log.write(f"{t:5.1f} error {ex}\n")
    n += 1
    time.sleep(max(0.0, interval - (time.time() - t0 - t)))
log.close()
print(f"{n} pictures in {out}")
