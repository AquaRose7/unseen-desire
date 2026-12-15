# to_title.py — launch.py (D:/Downloads/game-remote-server/games/p5r/launch.py) cut to stop AT THE TITLE (for a New Game:
# the overnight list, 2026-10-18). Otherwise the same: launch WITHOUT the game keeping the front window.
# Start the host first:   python remote_host.py --exe P5R.exe --auto      (it waits for the game's window)
# Then:                   python games\p5r\launch.py [slot] [pad|keys] [port]
#   pad  = the virtual pad (needs a virtual pad plugged in BEFORE the game starts: PadDriver.exe serve)
#   keys = keyboard scancodes (default; needs no device)
#   port = the host's --port (default 8765). ⚠ Two hosts on ONE port: Windows hands every call to the first one (an
#          Eden host already on 8765 answered a P5R launch, 2026-10-17) — give the P5R host --port 8766 when another runs.
# A P5R that is already running (at its first question) is driven, not started again.
# Every step waits for the mod's own spoken line, so a wrong screen stops the run instead of pressing blindly.
import glob, json, os, re, subprocess, sys, time, urllib.parse, urllib.request

SLOT = int(sys.argv[1]) if len(sys.argv) > 1 else 3
PAD = len(sys.argv) > 2 and sys.argv[2] == "pad"
API = "http://127.0.0.1:%s" % (sys.argv[3] if len(sys.argv) > 3 else "8765")
LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
T0 = time.time()
KEYS = {} if PAD else {"down": "dik:D0", "up": "dik:C8", "left": "dik:CB", "right": "dik:CD", "a": "dik:1C", "b": "dik:01"}


def stamp(msg):
    print("%6.1f s  %s" % (time.time() - T0, msg.encode("ascii", "replace").decode()), flush=True)


before = set(glob.glob(os.path.join(LOGS, "*")))
if "P5R.exe" in subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/NH"], capture_output=True, text=True).stdout:
    before.discard(max(before, key=os.path.getmtime))   # the running game's own log
    stamp("the game is already running: driving it (%s)" % ("pad" if PAD else "keyboard"))
else:
    subprocess.Popen([r"D:\Downloads\Release\Reloaded-II.exe", "--launch",
                      r"C:\Program Files (x86)\Steam\steamapps\common\P5R\P5R.exe"])
    stamp("launcher started (%s)" % ("pad" if PAD else "keyboard"))


def call(path):
    return json.loads(urllib.request.urlopen(API + path, timeout=90).read().decode("utf-8"))


for _ in range(1200):
    try:
        call("/stats")
        break
    except Exception:
        time.sleep(0.1)
else:
    sys.exit("control host never came up")
stamp("control host attached and serving")


def said_count():
    return call("/said")["count"]


def lines_since(n):
    return [l["text"] for l in call("/said?since=%d" % n)["lines"]]


def log_says():
    new = [f for f in glob.glob(os.path.join(LOGS, "*")) if f not in before]
    if not new:
        return []
    with open(max(new, key=os.path.getmtime), encoding="utf-8", errors="replace") as f:
        return [m.group(1) for m in (re.search(r"\[Say\+?\] (.*)", l) for l in f) if m]


def press(tokens, settle=700):
    tokens = " ".join(KEYS.get(t, t) for t in tokens.split())
    return call("/do?t=%s&settle=%d" % (urllib.parse.quote(tokens), settle))["said"]


def wait_say(pattern, seconds, nudge=None, since=0, use_log=False):
    end = time.time() + seconds
    last_nudge = time.time()
    while time.time() < end:
        lines = log_says() if use_log else lines_since(since)
        hit = [l for l in lines if re.search(pattern, l)]
        if hit:
            return hit[-1]
        if nudge and time.time() - last_nudge > 4:
            press(nudge); last_nudge = time.time()
        time.sleep(0.3)
    raise SystemExit("timed out waiting for /%s/; last lines: %s" % (pattern, (log_says() or ["-"])[-3:]))


def last_say():
    l = lines_since(max(0, said_count() - 1))
    return l[-1] if l else ""


def slot_now():
    for l in reversed(lines_since(0)):
        m = re.search(r"Slot (\d+),", l)
        if m:
            return int(m.group(1))
    return None


try:
    wait_say("Thieves Guild", 90, use_log=True)
    stamp("heard: Thieves Guild question")
    press("down", 800)
    for _ in range(2):
        if last_say().endswith("No"):
            break
        press("down", 800)
    if not last_say().endswith("No"):
        raise SystemExit("network cursor not on No: " + last_say())
    n = said_count()
    time.sleep(0.7); press("a")
    wait_say("not to connect", 20, nudge="a", since=n)
    press("a")
    stamp("network answered No")
    n = said_count()
    wait_say("Press any button", 90, nudge="a", since=n)
    stamp("heard: Press any button")
    press("a", 2500)
    stamp('at the title: ' + last_say())
finally:
    try:
        s = call("/stats")
        stamp("front window at the end: '%s' (game in front: %s), sound muted: %s, keyboard reads %d, pad reads %d" % (
            s["realForeground"]["title"][:40], s["realForeground"]["isGame"], s["audioMuted"],
            s["stats"]["dinputCalls"], s["stats"]["padReads0"]))
        for n in s["notes"]:
            stamp("   agent: " + n)
        for e in call("/events")["events"]:
            stamp("   host: " + e)
    except Exception as e:
        stamp("host not answering: %s" % e)
