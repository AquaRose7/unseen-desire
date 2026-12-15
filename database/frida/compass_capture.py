"""Compass calibration: screenshot the game every time the mod logs a '[Nav] where:' line
(Haru presses Numpad 5 facing different ways). python compass_capture.py [seconds]
Prints each where-line next to its screenshot so facing/camYaw can be set against the minimap arrow."""
import glob, os, subprocess, sys, time
logs = sorted(glob.glob(os.path.expandvars(r"%APPDATA%\Reloaded-Mod-Loader-II\Logs\*.txt")), key=os.path.getmtime)
log = logs[-1]; end = time.time() + (int(sys.argv[1]) if len(sys.argv) > 1 else 180)
pos = os.path.getsize(log); n = 0
print("watching", log)
while time.time() < end:
    time.sleep(0.2)
    size = os.path.getsize(log)
    if size <= pos: continue
    with open(log, "r", encoding="utf-8", errors="replace") as f:
        f.seek(pos); chunk = f.read(); pos = size
    for line in chunk.splitlines():
        if "[Nav] where:" in line:
            n += 1
            out = subprocess.run([sys.executable, "screenshot.py", "compass_%d" % n], capture_output=True, text=True).stdout.strip()
            print(line.strip()); print("   ->", out, flush=True)
print("captures:", n)
