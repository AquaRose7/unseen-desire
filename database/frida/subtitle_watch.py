#!/usr/bin/env python3
"""SUBTITLE watch (read-only, 2026-11-02; a player: "lines either repeat, or trigger twice with different amounts of content"): while a
movie plays, its player's subtitle copy (+ 0x5EC) and the line it points at (+ 0x778 -> {u32 first, u32 last, u64 text}), polled as fast as
it goes. One line per CHANGE, with the time, so a copy that is read short, or changes while the pointer stands, is seen. RE_FINDINGS §106.
Usage: python subtitle_watch.py [seconds=170] > out.txt"""
import struct
import sys
import time

from slot_info import k32, pid_of, rd, find_work

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 170
h = k32.OpenProcess(0x0410, False, pid_of())
t0 = time.time()
last = None
polls = 0
player = 0
while time.time() - t0 < secs:
    polls += 1
    if polls % 200 == 1:
        w = find_work(h, "scrMoviePlayProc")
        player = 0
        if w:
            player = struct.unpack("<Q", rd(h, w + 0x110, 8))[0]
    if not player:
        time.sleep(0.05)
        continue
    raw = rd(h, player + 0x5EC, 0xFC)
    nul = raw.find(b"\0")
    copy = raw[:nul] if nul >= 0 else raw
    frame = struct.unpack("<i", rd(h, player + 0x18, 4))[0]
    ptr = struct.unpack("<Q", rd(h, player + 0x778, 8))[0]
    first, final, text = 0, 0, b""
    if ptr > 0x10000:
        first, final, tp = struct.unpack("<IIQ", rd(h, ptr, 16))
        if tp > 0x10000:
            t = rd(h, tp, 0xFC)
            n = t.find(b"\0")
            text = t[:n] if n >= 0 else t
    state = (copy, ptr)
    if state != last:
        last = state
        print(f"{time.time() - t0:8.3f}s poll {polls} frame {frame} ptr {ptr:#x} [{first // 1000}-{final // 1000}] copy({len(copy)}) {copy.decode('utf-8', 'replace')!r} | line({len(text)}) {text.decode('utf-8', 'replace')!r} | after the copy's end: {raw[nul:nul + 14].hex() if nul >= 0 else ''}", flush=True)
print("polls", polls)
