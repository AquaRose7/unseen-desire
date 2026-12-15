"""Live survey (test game only, test settings on): every Climb of Madarame's Palace — the tester's goto to its spot, the mod's walk into it
(Backspace on the nearest Climb in Actions), and the game's prompt as the walk's arrival logs it. Ground truth for the Climb clearance
replay (RE_FINDINGS 117e). Writes climb_survey.txt: field x y z prompt.  python climb_survey.py [field filter]"""
import glob, json, os, re, sys, time, urllib.request

MOD = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility"
NAV = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\p5r.accessibility\navmesh"
LOGS = os.path.expandvars(r"%APPDATA%\Reloaded-Mod-Loader-II\Logs")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "climb_survey.txt")

def do(tok, settle=1500):
    try: return json.load(urllib.request.urlopen(f"http://127.0.0.1:8765/do?t={tok}&settle={settle}", timeout=120)).get("said") or []
    except Exception as e: return [f"ERROR {e}"]

def tester(line, settle):
    open(os.path.join(MOD, "battle_test.txt"), "w").write(line + "\n")
    return do("vk:78", settle)

def log_tail(n=4000):
    f = max(glob.glob(os.path.join(LOGS, "*.txt")), key=os.path.getmtime)
    with open(f, "rb") as h:
        h.seek(0, 2); size = h.tell(); h.seek(max(0, size - 200000))
        return h.read().decode("utf-8", "replace").splitlines()[-n:]

flt = sys.argv[1] if len(sys.argv) > 1 else "F153_0"
rows = [l.split() for l in open(os.path.join(NAV, "palace_actions.txt")) if l.startswith(flt) and l.split()[1] == "2"]
fields = sorted({r[0] for r in rows})
out = open(OUT, "a", encoding="utf-8")
for f in fields:
    major, minor = int(f[1:4]), int(f[5:8])
    print(f, tester(f"field {major} {minor} 0 0", 13000)[:2], flush=True)
    for r in [r for r in rows if r[0] == f]:
        x, y, z = float(r[2]), float(r[3]), float(r[4])
        said = tester(f"goto {x:.0f} {y + 2:.0f} {z:.0f}", 4500)
        if any("jump from here" in s or s.startswith("Jump:") for s in said): do("dik:2E", 1500)   # landed in cover: leave it
        got = ""
        for _ in range(14):
            s = " ".join(do("vk:BB", 800))
            if s.startswith("Actions,"): got = s; break
        # the nearest Climb in the list
        for _ in range(6):
            if re.search(r"\bClimb\b", got.split(",", 2)[-1] if got.startswith("Actions,") else got): break
            got = " ".join(do("vk:DD", 700))
        before = sum("[AutoWalk] arrived at" in l for l in log_tail(3000))
        walk = do("vk:08", 5000)
        tail = log_tail(3000)
        arrived = [l for l in tail if "[AutoWalk] arrived at" in l]
        prompt = "?"
        if len(arrived) > before and "'Climb'" in arrived[-1]:
            prompt = re.search(r"prompt now: '([^']*)'", arrived[-1]).group(1)
        elif any(w.strip().rstrip(".") == "Climb" for w in walk):   # already there: the game's prompt was spoken
            prompt = "Climb (spoken)"
        line = f"{f} {x:.0f} {y:.0f} {z:.0f} prompt '{prompt}' | {got[:60]} | {' / '.join(walk)[:80]}"
        print(line, flush=True); out.write(line + "\n"); out.flush()
out.close()
