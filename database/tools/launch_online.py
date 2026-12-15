#!/usr/bin/env python3
"""Launch P5R ONLINE through the background server (Haru, 2026-10-21: "put online connection to yes" — Network Fusion needs
it). The server's games\\p5r\\launch.py always answers the "Thieves Guild … Do you want to connect?" question No; this runs that
same launcher with only that answer changed to Yes (patched in memory, so it never drifts from the server's copy).
  python database\\tools\\launch_online.py [slot] [keys|pad] [port]      (start remote_host.py --exe P5R.exe --auto first)
  python database\\tools\\launch_online.py --check                       (patch and compile only)"""
import sys

SRC = r"D:\Downloads\game-remote-server\games\p5r\launch.py"
YES = '''    wait_say("Thieves Guild", 90, use_log=True)
    stamp("heard: Thieves Guild question: " + last_say())
    for _ in range(3):
        if last_say().endswith("Yes"):
            break
        press("up", 800)
    if not last_say().endswith("Yes"):
        raise SystemExit("network cursor not on Yes: " + last_say())
    n = said_count()
    time.sleep(0.7); press("a", 2500)
    stamp("network answered Yes; then: " + last_say())
'''

text = open(SRC, encoding="utf-8").read()
start = text.find('    wait_say("Thieves Guild", 90, use_log=True)')
end = text.find('    wait_say("Press any button"')
if start < 0 or end < start:
    raise SystemExit("launch.py changed: its network question block was not found")
code = compile(text[:start] + YES + text[end:], SRC, "exec")
if "--check" in sys.argv:
    print("patched launch.py compiles")
    sys.exit(0)
sys.argv[0] = SRC
exec(code, {"__name__": "__main__", "__file__": SRC})
