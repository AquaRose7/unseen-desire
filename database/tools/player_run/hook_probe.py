"""Steps Joker with the given key and reads the hook panel after each: where does the game offer the hook? Usage: hook_probe.py <dik key hex> <ms> <steps> [ax ay az]"""
import sys
import time
import math

src = open("guide_test.py", encoding="utf-8").read().split('print("said:", press("vkdown:10')[0]
exec(src)


def work_of(wanted):
    for head, nxt in ((0x142530FB0, 0x80), (0x142530FA0, 0x70)):
        n = q(head)
        for _ in range(600):
            if not n:
                break
            name = q(n + 0x18)
            t = rd(name, 32) if name else None
            if t and t.split(b"\0")[0] == wanted:
                return q(n + 0x48)
            n = q(n + nxt)
    return 0


key, ms, steps = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
anchor = tuple(float(v) for v in sys.argv[4:7]) if len(sys.argv) > 6 else None
for i in range(steps + 1):
    if i:
        press(f"dik:{key}:{ms}", 350)
    time.sleep(0.25)
    w = work_of(b"FLD_PANEL_WIRE_TARGET")
    shown = struct.unpack("<I", rd(w + 0x20, 4))[0] if w else -1
    at = struct.unpack("<3f", rd(w + 0x30, 12)) if w else (0, 0, 0)
    x, z, yaw = state()
    fw = q(q(0x142900BF8) + 0x48)
    y = struct.unpack("<f", rd(fw + 0x2A34, 4))[0]
    extra = ""
    if anchor:
        d = math.hypot(anchor[0] - x, anchor[2] - z)
        extra = f" dist {d:.0f} up {math.degrees(math.atan2(anchor[1] - y, d)):.0f} deg"
    print(f"({x:.0f}, {z:.0f}) yaw {yaw:.0f} shown {shown:#x} anchor ({at[0]:.0f}, {at[1]:.0f}, {at[2]:.0f}){extra}", flush=True)
