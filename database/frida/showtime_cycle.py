#!/usr/bin/env python3
"""ONE SHOWTIME PER LOAD (2026-10-21: only the first battle after loading offered one): close the game if it runs, start the
background host, load slot 15, run the F9 setup (battle_test.txt = SETUP lines, ending in a battle), hunt the offer with
showtime_hunt.py, then close the game.
  python showtime_cycle.py LABEL "bit 11827|partyin 5|battle 47" [SECONDS=34]
Driven through the background server only (D:\\Downloads\\game-remote-server)."""
import os, subprocess, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
SERVER = r"D:\Downloads\game-remote-server"
TEST = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\battle_test.txt"
SCRATCH = os.environ.get("TEMP", HERE)
label, setup = sys.argv[1], sys.argv[2].split("|")
seconds = sys.argv[3] if len(sys.argv) > 3 else "34"


def api(path, timeout=60):
    try:
        return urllib.request.urlopen("http://127.0.0.1:8765" + path, timeout=timeout).read().decode()
    except Exception as ex:
        return f"error {ex}"


def running():
    return "P5R.exe" in subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/NH"], capture_output=True, text=True).stdout


def unstick():
    """Reloaded's "Oh Noes!" leaves its launcher on an "Unknown Error" window and the next P5R hangs with no window
    (TOOLS.md): close the launcher, kill the hung game."""
    subprocess.run(["powershell", "-NoProfile", "-Command",
                    "$r = Get-Process Reloaded-II -EA SilentlyContinue; "
                    "if ($r -and $r.MainWindowTitle -eq 'Unknown Error') { [void]$r.CloseMainWindow() }"])
    time.sleep(3)
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/NH", "/FO", "CSV"], capture_output=True, text=True).stdout
    for row in out.splitlines():
        if row.startswith('"P5R.exe"'):
            subprocess.run([sys.executable, os.path.join(HERE, "..", "tools", "kill_guarded.py"), row.split(",")[1].strip('"')])
    time.sleep(2)


if running():
    print("closing:", api("/close")[:40], flush=True)
    time.sleep(3)
open(TEST, "w").write("\n".join(setup) + "\n")
for attempt in range(2):
    host = subprocess.Popen([sys.executable, "-u", os.path.join(SERVER, "remote_host.py"), "--exe", "P5R.exe", "--auto"],
                            stdout=open(os.path.join(SCRATCH, f"host_{label}.log"), "w"), stderr=subprocess.STDOUT)
    try:
        launch = subprocess.run([sys.executable, os.path.join(SERVER, "games", "p5r", "launch.py"), "15", "keys"],
                                capture_output=True, text=True, timeout=420)
        print("launch:", launch.stdout.strip().splitlines()[-1][-80:] if launch.stdout.strip() else launch.stderr[-200:],
              flush=True)
        break
    except subprocess.TimeoutExpired:
        print("launch hung: clearing Reloaded's error and trying again", flush=True)
        unstick()
        if host.poll() is None:          # its game is gone: the host holds nothing now
            host.terminate()
            time.sleep(2)
time.sleep(4)
hunt = subprocess.Popen([sys.executable, "-u", os.path.join(HERE, "showtime_hunt.py"), label, "10", seconds], cwd=HERE,
                        stdout=subprocess.PIPE, text=True)
time.sleep(1)
api("/do?t=vk:78&settle=2000")                                   # F9
out = hunt.communicate(timeout=500)[0]
print("hunt:", out.strip().replace("\n", " | "), flush=True)
print("close:", api("/close")[:40], flush=True)
time.sleep(3)
subprocess.run([sys.executable, os.path.join(HERE, "..", "tools", "front_back.py")], capture_output=True)
print("cycle done", flush=True)
