"""Live, through the background server: for each field given, auto walk to every row of the prompt-bearing lists and record how it ended. Never presses confirm.
Usage: python palace_sweep.py <out file> <field> [<field> ...]   (a field = 151_3). Needs test settings on (F9), the walk limit off, shadows_off.py running."""
import glob
import json
import os
import re
import sys
import time
import urllib.parse
import urllib.request

BASE = "http://127.0.0.1:8765"
LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
TEST = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\battle_test.txt"
# --city (the night of 2026-11-15): the real world's lists; a field may name its division, 3_2_1 = Leblanc's attic
CITY = "--city" in sys.argv
WANT = ("places", "interactables", "exits", "n p cs", "people") if CITY else ("interactables", "treasures", "doors", "exits", "n p cs", "people") if "--only-actions" not in sys.argv else ("actions",) if "--teleport" in sys.argv else ("actions", "hiding spots")
ALSO_ACTIONS = "--actions" in sys.argv or "--only-actions" in sys.argv
TELEPORT = "--teleport" in sys.argv
# --fresh: every row from the field's entrance (an F9 jump before each), so two walkers start each row from the same place. Without it the
# rows follow on from wherever the last walk ended, and a walker left at a shut door answers "Door, here." for every row behind it (the
# rail's 154_2, the night of 2026-11-13: 11 rows never walked). About 10 s more a row.
FRESH = "--fresh" in sys.argv
args =[a for a in sys.argv[1:] if not a.startswith("--")]
out = open(args[0], "a", encoding="utf-8")
fields = args[1:]
ROW = re.compile(r"^(?:([A-Za-z ]+), (\d+)\. )?(.*?),?\s*(\d+) of (\d+)$")


def say(s):
    print(s, flush=True)
    out.write(s + "\n")
    out.flush()


def press(tokens, settle=350, timeout=40):
    url = f"{BASE}/do?t={urllib.parse.quote(tokens, safe='+:')}&settle={settle}"
    with urllib.request.urlopen(url, timeout=timeout) as r:
        return json.load(r).get("said", [])


def log_path():
    return max(glob.glob(os.path.join(LOGS, "*P5R*")), key=os.path.getmtime)


LOG = log_path()


def since(pos):
    with open(LOG, "rb") as f:
        f.seek(pos)
        return f.read().decode("utf-8", "replace")


def size():
    return os.path.getsize(LOG)


def free():
    """Whatever holds Joker (a battle, a scene's text): rush and confirm until he can move."""
    for _ in range(60):
        t = since(max(0, size() - 3000))
        last_free = t.rfind("Joker can move")
        last_held = t.rfind("Joker held")
        if last_held < 0 or last_free > last_held:
            return True
        press("dik:0F+wait:400+dik:1C", 1000)
    return False


def jump(field):
    a, b, div = (field.split("_") + ["0"])[:3]
    with open(TEST, "w") as f:
        f.write(f"field {a} {b} 0 {div}\n")
    start = size()
    said = press("vk:78", 8000)
    text = " ".join(said)
    if "Test stopped" in text or "Busy" in text:
        free()
        said = press("vk:78", 8000)
    time.sleep(1.0)
    return said


def stats_word(r):
    return r


def rows_of(cat_first, n):
    """All rows of the current category, from its first row on: ']' steps; stops where it no longer moves."""
    names = []
    row = cat_first
    for i in range(n):
        m = ROW.match(row)
        names.append((m.group(3) if m else row).strip())
        if i + 1 < n:
            s = press("vk:DD", 200)
            if not s:
                break
            row = s[0]
    return names


def base_name(row):
    return re.split(r", (?:north|south|east|west|here|above|below)", row)[0]


def select(wanted, n):
    """Walk the current category to the row named wanted; the order changes with Joker's position. '[' first entry = Shift + [."""
    s = press("vkdown:10+vk:DB+vkup:10", 200)
    for i in range(n + 1):
        if s:
            m = ROW.match(s[0])
            name = (m.group(3) if m else s[0]).strip()
            if base_name(name) == wanted:
                return name
        s = press("vk:DD", 160)
    return None


# the rail's lines ([AutoWalk]) and the stick walk's ([StickWalk], plan 2026-11-12-stick-walk.md): one sweep reads both
# names may hold an apostrophe ("Sojiro Sakura's House": the sweep waited 150 s on a walk that had arrived, the night of 2026-11-15)
ARRIVED = re.compile(r"\[(?:AutoWalk|StickWalk)\] arrived at '.*?'(?:, ([^;]*))?; prompt now: '(.*?)'(;[^\r\n]*|\r?$)", re.M)
ONWAY = re.compile(r"\[AutoWalk\] prompt '(.*?)' is up|\[StickWalk\] to '(.*?)' ended: its prompt is up")
STOPPED = re.compile(r"\[AutoWalk\] (stuck[^\n]*|the game took[^\n]*)"
                     r"|\[StickWalk\] to '.*?' ended: ((?:stuck|the game took|into a laser|an action|no position|the player moved|the field changed)[^\n]*)")


def walk(rowtext, doors=0):
    r, secs = walk_once(rowtext, doors)
    return r + (secs,)


def walk_once(rowtext, doors=0):
    t0 = time.time()
    start = size()
    said = press("vk:08", 250)
    words = " ".join(said)
    if re.search(r", here\.", words):
        return ("here", "", "", said[0][:60] if said else ""), 0.0
    if re.search(r"too tight|No route|to walk\. Auto walk|Hidden|hiding|The way ahead is not known yet", words):
        return ("refused", "", "", words[:70]), 0.0
    end = time.time() + 150   # the stick walk walks: 154 m took 42 s (a 40 s wait left a walk running under the next row, 2026-11-13)
    while time.time() < end:
        time.sleep(0.3)
        t = since(start)
        a = ARRIVED.search(t)
        if a:
            time.sleep(0.9)
            t2 = since(start)
            if "a shut door on the way" in t2 and doors < 5:
                press("dik:1C", 2500)
                free()
                time.sleep(0.8)
                return walk_once(rowtext, doors + 1)
            chk = re.findall(r"\[Check\] kind \d+ id \d+ = '([^']*)'", t2)
            return ("arrived", a.group(2), a.group(1) or "", a.group(3).strip()[:70] + (" | later: " + ",".join(chk[-2:]) if chk else "")), time.time() - t0
        a = ONWAY.search(t)
        if a:
            return ("onway", a.group(1) or a.group(2), "", ""), time.time() - t0
        a = STOPPED.search(t)
        if a:
            return ("stopped", "", "", (a.group(1) or a.group(2))[:80]), time.time() - t0
        if re.search(r"\[Say\+?\] (Danger!|Ambush!|Advantage)", t):
            return ("battle", "", "", ""), time.time() - t0
    return ("timeout", "", "", ""), time.time() - t0


for field in fields:
    said = jump(field)
    say(f"=== {field}: {' / '.join(said)[:150]}")
    totals = {}
    seen = {}
    for _ in range(18):
        s = press("vk:BB", 300)
        if not s:
            free()
            continue
        m = re.match(r"([A-Za-z ]+), (\d+)\. (.*)", s[0])
        if not m:
            continue
        cat = m.group(1).lower()
        if cat in seen:
            break
        seen[cat] = int(m.group(2))
        if cat not in WANT and not (ALSO_ACTIONS and cat == "actions"):
            continue
        n = int(m.group(2))
        names = rows_of(m.group(3) + f" 1 of {n}" if False else m.group(3), n)
        say(f"-- {cat}: {n} rows")
        done = set()
        for full in names:
            b = base_name(full)
            if b in done:
                continue
            done.add(b)
            if ("no walking route" in full or ", via " in full) and not TELEPORT:
                say(f"  skip     {full[:70]}")
                totals["skip"] = totals.get("skip", 0) + 1
                continue
            if FRESH:
                # out of whatever holds him first: a jump posted while a scene holds Joker never loads (151_11's Vase 1 scene, 2026-11-13:
                # the rest of the field's rows were lost)
                free()
                jump(field)                            # the scanner keeps its category across the jump (as "left for ...: back" does)
                free()
            got = select(b, n + 2)
            if not got:
                say(f"  gone     {b}")
                continue
            if TELEPORT:
                press("vkdown:10+vk:08+vkup:10", 700)
                free()
                time.sleep(0.5)
                got = select(b, n + 2) or got
            r = walk(got)
            if r[0] == "battle":
                free()
                r = ("battle", "", "", "", r[4])
            good = r[0] in ("onway", "here") or (r[0] == "arrived" and (r[1] or "later:" in r[3]))
            key = "PROMPT" if good else r[0].upper() if r[0] != "arrived" else "NO PROMPT"
            totals[key] = totals.get(key, 0) + 1
            say(f"  {key:10} {got[:52]:52} prompt '{r[1]}' {r[2][:20]} {r[3]} [{r[4]:.1f} s]")
            # a walk-in exit or a door took him out of the field: back to it, and this list goes on from where it is
            t = since(max(0, size() - 2500))
            f = re.findall(r"\[Nav\] field (\d+_\d+)", t)
            if f and f[-1] != "_".join(field.split("_")[:2]):
                free()
                say(f"  (left for {f[-1]}: back)")
                jump(field)
    say(f"=== {field} totals {totals}  categories {seen}")
out.close()
