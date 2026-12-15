"""Go to one action row by the test teleport, walk to it, and show where he stands and what the game offers; then small steps. Usage: row_probe.py "Climb 1" [taps...]"""
import re
import sys
import time

src = open("guide_test.py", encoding="utf-8").read().split('print("said:", press("vkdown:10')[0]
exec(src)
fw = q(q(0x142900BF8) + 0x48)


def show(label, said=None):
    x, z, yaw = state()
    s = said if said is not None else press("wait:50", 250)
    a = struct.unpack("<i", rd(fw + 0x2E74, 4))[0]
    print(f"{label:22}: ({x:.0f}, {z:.0f}) yaw {yaw:.0f} action {a} said {s}", flush=True)


wanted = sys.argv[1]
for _ in range(16):
    s = press("vk:BB", 280)
    if s and s[0].startswith("Actions"):
        break
s = press("vkdown:10+vk:DB+vkup:10", 200)
found = None
for _ in range(90):
    if s and re.match(re.escape(wanted) + r"[, ]", s[0]):
        found = s[0]
        break
    s = press("vk:DD", 140)
print("row:", found)
if found:
    show("teleport", press("vkdown:10+vk:08+vkup:10", 900))
    time.sleep(0.4)
    show("walk", press("vk:08", 1400))
    time.sleep(0.6)
    show("settled")
    log = max(__import__("glob").glob(__import__("os").environ["APPDATA"] + r"\Reloaded-Mod-Loader-II\Logs\*P5R*"), key=__import__("os").path.getmtime)
    lines = open(log, encoding="utf-8", errors="replace").read().splitlines()
    for l in [l for l in lines if "[AutoWalk]" in l][-2:]:
        print(l[:170])
    for tok in sys.argv[2:]:
        show(tok, press(tok, 500))
