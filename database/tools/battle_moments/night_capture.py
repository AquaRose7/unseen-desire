r"""Capture several bosses' cutscenes in a row, one launch each, unattended (the night of 2026-11-29/30, Haru asleep):
for each ENC:SCRIPT - battle_test_script.py on <SCRIPT>_all.json, start the background host, launch slot SLOT, battle_live.py capture ENC,
close the game, battle_test_script.py off. A launch that hangs (P5R under 500 MB, no window) is killed and tried again once.

  python -X utf8 night_capture.py SLOT ENC:SCRIPT [ENC:SCRIPT ...]"""
import os, shutil, subprocess, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
S = os.environ["LOCALAPPDATA"] + r"\Temp\claude\824f111a6690c36f\13a1101a-1935-43a3-9e17-d0c625ebd7c8\scratchpad"
SRC = os.path.join(S, r"flow_battle\EN\BATTLE\EVENT\SCRIPT")
JSON = os.path.join(S, "battle_json")
SERVER = r"D:\Downloads\game-remote-server"
PY = sys.executable


def log(*a):
    print(time.strftime("%H:%M:%S"), *a, flush=True)


def p5r_mb():
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
    for line in out.splitlines():
        if line.startswith('"P5R.exe"'):
            parts = line.split('","')
            return int(parts[1]), int(parts[4].replace(" K", "").replace(",", "").replace('"', "").replace("\xa0", "")) // 1024
    return None, 0


def close():
    try:
        urllib.request.urlopen("http://127.0.0.1:8765/close", timeout=60).read()
    except Exception as e:
        log("close:", e)
    for _ in range(30):
        if p5r_mb()[0] is None:
            return
        time.sleep(2)
    pid, _ = p5r_mb()
    if pid:
        subprocess.run([PY, os.path.join(REPO, r"database\tools\kill_guarded.py"), str(pid)])


def launch(slot):
    for attempt in (1, 2):
        host = subprocess.Popen([PY, "-u", os.path.join(SERVER, "remote_host.py"), "--exe", "P5R.exe", "--auto"],
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        time.sleep(3)
        try:
            subprocess.run([PY, "launch.py", str(slot), "keys"], cwd=os.path.join(SERVER, r"games\p5r"), capture_output=True,
                           timeout=480)
        except subprocess.TimeoutExpired:
            log("launch.py timed out")                # a hung start: the check below kills it and tries again
        subprocess.run([PY, "-c", "import ctypes; u=ctypes.windll.user32; h=u.FindWindowW(None,'Steam Big Picture Mode');"
                                  " h and u.ShowWindow(h, 7)"])
        pid, mb = p5r_mb()
        if pid and mb > 1000:
            return True
        log(f"launch {attempt} hung ({mb} MB): kill and retry")
        if pid:
            subprocess.run([PY, os.path.join(REPO, r"database\tools\kill_guarded.py"), str(pid)])
        host.kill()
        time.sleep(5)
    return False


def main():
    slot, jobs = int(sys.argv[1]), sys.argv[2:]
    for job in jobs:
        # the night of 2026-11-30 filled C: to 0 MB (the captures' pictures): stop while 5 GB are still free
        free = shutil.disk_usage("C:\\").free / 2 ** 30
        if free < 5:
            log(f"STOP: only {free:.1f} GB free on C:")
            break
        enc, script = job.split(":")
        log(f"== {enc} ({script})")
        r = subprocess.run([PY, "-X", "utf8", "battle_test_script.py", "on", SRC, os.path.join(JSON, script + "_all.json"), "420"],
                           cwd=HERE, capture_output=True, text=True)
        log(r.stdout.strip().splitlines()[-1] if r.stdout.strip() else r.stderr[-300:])
        if r.returncode != 0:
            continue
        try:
            if launch(slot):
                c = subprocess.run([PY, "-X", "utf8", "battle_live.py", "capture", enc], cwd=HERE, capture_output=True, text=True,
                                   timeout=1500)
                log("capture:", " | ".join(c.stdout.strip().splitlines()[-2:]))
        except subprocess.TimeoutExpired:
            log("capture timed out")
        finally:
            close()
            o = subprocess.run([PY, "-X", "utf8", "battle_test_script.py", "off"], cwd=HERE, capture_output=True, text=True)
            log(o.stdout.strip())
    log("night_capture done")


if __name__ == "__main__":
    main()
