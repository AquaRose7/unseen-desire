#!/usr/bin/env python3
"""SHOWTIME RUNS (2026-10-21): battle after battle through F9 on a loaded test save — each battle runs showtime_hunt.py
(guard until an offer, record it, press Z), then its results are closed and the next battle starts from F9 with
battle_test.txt = "battle ENCOUNTER". The FIRST battle uses battle_test.txt as it is (the setup lines).
  python showtime_runs.py LABEL RUNS [ENCOUNTER=47]
Stops when the game stops answering (a crash) or after RUNS battles."""
import glob, os, re, subprocess, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
API = "http://127.0.0.1:8765"
TEST = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\battle_test.txt"
LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
label, runs = sys.argv[1], int(sys.argv[2])
encounter = sys.argv[3] if len(sys.argv) > 3 else "47"


def press(tokens, settle=300):
    urllib.request.urlopen(f"{API}/do?t={tokens}&settle={settle}", timeout=60).read()


def log_path():
    return max(glob.glob(os.path.join(LOGS, "*.txt")), key=os.path.getmtime)


for n in range(runs):
    if n > 0:
        open(TEST, "w").write(f"battle {encounter}\n")
    pos = os.path.getsize(log_path())
    hunt = subprocess.Popen([sys.executable, "-u", os.path.join(HERE, "showtime_hunt.py"), f"{label}", "8", "34"],
                            cwd=HERE, stdout=subprocess.PIPE, text=True)
    time.sleep(1)
    try:
        press("vk:78", 2000)                                   # F9
    except Exception as ex:
        print("game not answering:", ex); break
    out = hunt.communicate(timeout=400)[0]
    print(f"run {n + 1}:", out.strip().replace("\n", " | "), flush=True)
    # close the results (and an offer that came after the hunt gave up)
    for _ in range(3):
        try:
            press("dik:1C", 2500)
        except Exception:
            break
    time.sleep(2)
print("done")
