"""Press pad tokens one step at a time and print how long after each press every [Say] line lands.
python say_latency.py "x" "k:a" "k:a" ...   (each argument = one press, 3 s apart)"""
import glob, os, subprocess, sys, time

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
logs = glob.glob(os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs", "*.txt"))
log = max(logs, key=os.path.getmtime)
f = open(log, encoding="utf-8", errors="replace")
f.seek(0, 2)
subprocess.run([PAD, "front", "wait:300"], capture_output=True)
for step in sys.argv[1:]:
    t0 = time.time()
    subprocess.Popen([PAD, *step.split()], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    print(f"--- press {step}")
    while time.time() - t0 < 3.0:
        line = f.readline()
        if not line:
            time.sleep(0.005)
            continue
        if "[Say" in line or "rror" in line:
            print(f"  +{(time.time() - t0) * 1000:5.0f} ms  {line.strip()[:170]}")
