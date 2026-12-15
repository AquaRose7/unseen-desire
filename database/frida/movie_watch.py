#!/usr/bin/env python3
"""MOVIE watch (read-only, 2026-10-18 night): while an anime cutscene plays — task scrMoviePlayProc (work + 0 state, + 8 the path
"movie/mov001.usm") and the player info at static 0x142541670 (+ 0x18 the frame now, + 0x30 the frame rate x 1000 = 29970,
+ 0x38 u32 1001, + 0x3C the frame count, + 0x40 the frame x 1001) — one line per 0.5 s, so the clock can be checked against
the burst frames and the end / skip cases seen. Usage: python movie_watch.py [seconds=120] > out.txt"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 120
h = k32.OpenProcess(0x0410, False, pid_of())
t0, last = time.time(), None
while time.time() - t0 < secs:
    w = find_work(h, "scrMoviePlayProc")
    name = state = None
    if w:
        b = rd(h, w, 0x40) or b""
        state = struct.unpack_from("<i", b, 0)[0] if b else None
        name = b[8:0x40].split(b"\0")[0].decode("latin-1") if b else None
    info = rd(h, 0x142541670, 0x48) or bytes(0x48)
    frame, fps1000, one, total, t1001 = (struct.unpack_from("<I", info, 0x18)[0], struct.unpack_from("<I", info, 0x30)[0],
                                         struct.unpack_from("<I", info, 0x38)[0], struct.unpack_from("<I", info, 0x3C)[0],
                                         struct.unpack_from("<I", info, 0x40)[0])
    line = f"task {'yes' if w else 'no '} state {state} '{name}' frame {frame} fps {fps1000} total {total} t {t1001}"
    secs_now = frame * 1000 / fps1000 if fps1000 else 0
    print(f"{(time.time() - t0) * 1000:7.0f} ms  {line}  = {secs_now:6.2f} s", flush=True)
    time.sleep(0.5)
