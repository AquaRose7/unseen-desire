"""Live: a player who only uses what the mod offers: U (where next), Backspace (auto walk), Enter at the prompt. Writes every hop. Stops when it goes round in circles, or at the time limit.
Usage: python dungeon_bot.py <out file> <minutes> [--no-backspace]. Never saves. A battle is rushed. Reads the game's prompt from memory, the words from the server."""
import collections
import ctypes
import glob
import json
import os
import re
import struct
import subprocess
import sys
import time
import urllib.parse
import urllib.request

BASE = "http://127.0.0.1:8765"
LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
out = open(sys.argv[1], "a", encoding="utf-8")
minutes = float(sys.argv[2]) if len(sys.argv) > 2 else 30
k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
tl = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"]).decode(errors="replace")
pid = int(tl.splitlines()[1].strip('"').split('","')[1])
h = k32.OpenProcess(0x0410, False, pid)


def rd(a, n):
    b = ctypes.create_string_buffer(n)
    got = ctypes.c_size_t()
    return b.raw if a and k32.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None


def q(a):
    v = rd(a, 8)
    return struct.unpack("<Q", v)[0] if v else 0


def i32(a):
    v = rd(a, 4)
    return struct.unpack("<i", v)[0] if v else 0


def work_of(wanted):
    for head, nxt in ((0x142530FB0, 0x80), (0x142530FA0, 0x70)):
        n = q(head)
        for _ in range(600):
            if not n:
                break
            name = q(n + 0x18)
            s = rd(name, 32) if name else None
            if s and s.split(b"\0")[0] == wanted:
                return q(n + 0x48)
            n = q(n + nxt)
    return 0


def prompt_kind():
    cd = work_of(b"check draw")
    if not cd:
        return 0
    kind, pid = i32(cd + 0xC), i32(cd + 0x10)
    # Hide (kind 4, ids 10, 61) and the Ambush / Attack prompts are not what the walk came for
    if (kind == 4 and pid in (10, 61)) or kind in (10, 12):
        return -kind
    return kind


def can_move():
    fw = q(q(0x142900BF8) + 0x48)
    v = rd(fw + 0x1E0, 8) if fw else None
    return bool(v and struct.unpack("<Q", v)[0] & 1)


def where():
    fw = q(q(0x142900BF8) + 0x48)
    if not fw:
        return ("?", 0, 0, 0)
    ma, mi = struct.unpack("<hh", rd(fw + 0x1F0, 4))
    x, y, z = struct.unpack("<3f", rd(fw + 0x2A30, 12))
    return (f"{ma}_{mi}", round(x), round(y), round(z))


def say(s):
    print(s, flush=True)
    out.write(s + "\n")
    out.flush()


def press(tokens, settle=500):
    url = f"{BASE}/do?t={urllib.parse.quote(tokens, safe='+:')}&settle={settle}"
    try:
        with urllib.request.urlopen(url, timeout=40) as r:
            return json.load(r).get("said", [])
    except Exception as ex:
        say(f"!! press failed: {ex}")
        return []


LOG = max(glob.glob(os.path.join(LOGS, "*P5R*")), key=os.path.getmtime)


def since(pos):
    with open(LOG, "rb") as f:
        f.seek(pos)
        return f.read().decode("utf-8", "replace")


def clear_field():
    """Enter through talk and scenes, Tab + Enter through a battle, until Joker can move."""
    n = 0
    said_all = []
    while not can_move() and n < 200:
        # Rush when it is offered, else Attack (Space) + Enter on the target; Enter alone goes through talk and scenes
        s = press(("dik:0F+wait:300+dik:1C", "dik:39+wait:400+dik:1C", "dik:1C")[n % 3], 700)
        said_all += s
        n += 1
        time.sleep(0.2)
    return said_all


end = time.time() + minutes * 60
hops = collections.Counter()
last_field = None
stalls = 0
hop = 0
while time.time() < end:
    hop += 1
    said = clear_field()
    goals = [l for l in said if "Goal" in l]
    for g in goals:
        say(f"   GOAL {g[:120]}")
    f = where()
    if f[0] != last_field:
        say(f"## field {f[0]} at {f[1:]} ({time.strftime('%H:%M:%S')})")
        last_field = f[0]
    u = press("vk:55", 700)
    text = " | ".join(u)
    if not u:
        time.sleep(1)
        continue
    target = re.sub(r"[, ]+\d+(\.\d+)? meters?.*", "", u[0])[:60]
    key = (f[0], target, round(f[1] / 300), round(f[3] / 300))   # the same words from another place are progress: Mementos' "Unexplored area, west"
    hops[key] += 1
    say(f"{hop:4} {time.strftime('%H:%M:%S')} {f} U: {text[:150]}")
    if "Nothing new" in text and "Next area" not in text:
        stalls += 1
        if stalls >= 2:
            say("STOP: U says nothing new, twice")
            break
        continue
    if hops[key] >= 5:
        say(f"STOP: the same target five times: {key}")
        break
    start = os.path.getsize(LOG)
    jumped = False
    w = press("vk:08", 400)
    words = " | ".join(w)
    if words:
        say(f"      walk: {words[:140]}")
    if "Auto walk goes up to" in words:   # a player follows P there; the test player jumps, or it would stop here (the hidden teleport, test_settings.py on)
        w = press("vkdown:10+vk:08+vkup:10", 1500)
        say(f"      teleport: {' | '.join(w)[:140]}")
        jumped = True
    t_end = 0 if jumped else time.time() + 45
    state = "arrived" if jumped else "timeout"
    while time.time() < t_end:
        time.sleep(0.4)
        t = since(start)
        if re.search(r"\[AutoWalk\] arrived at|\[AutoWalk\] prompt '[^']*' is up", t):
            state = "arrived"
            break
        if re.search(r"\[AutoWalk\] (stuck|the game took)", t):
            state = "stopped"
            break
        if ", here." in words or "No route" in words or "too tight" in words:
            state = "here"
            break
        if not can_move():
            state = "held"
            break
    time.sleep(0.9)
    t = since(start)
    a = re.search(r"\[AutoWalk\] arrived at '([^']*)', ([^;]*); prompt now: '([^']*)'(.*)", t)
    k = prompt_kind()
    say(f"      {state}; prompt kind {k}; {('arrived ' + a.group(3) + ' ' + a.group(4)[:60]) if a else ''} at {where()[1:]}")
    if state == "held":
        continue
    if "Hidden in cover" in words:
        press("dik:2E", 900)
        say("      left the cover")
        continue
    if k == -12:   # a Shadow paused in the way: a player would ambush it
        s = press("dik:39", 2500)
        say(f"      Ambush: {' | '.join(s)[:120]}")
        continue
    if k > 0:
        s = press("dik:1C", 1500)
        if s:
            say(f"      Enter: {' | '.join(s)[:170]}")
    else:
        if "Grappling" in target or "Grappling" in words:
            said = re.search(r"Grappling Hook, (north|south|east|west)", since(start))
            if said:     # as the mod says: the camera to it (Shift + I north, then Shift + L quarters), the game's "Grapple: V" follows
                press("vkdown:10+vk:49+vkup:10", 300)
                for _ in range(("north", "east", "south", "west").index(said.group(1))):
                    press("vkdown:10+vk:4C+vkup:10", 300)
            if "Look up with" in since(start):
                press("dik:17:1100", 900)
                time.sleep(0.4)
            s = press("dik:2F", 1500)
            time.sleep(2.5)
            say(f"      grapple key: {' | '.join(s)[:120]} at {where()[1:]}")
    time.sleep(0.8)
say(f"done at {time.strftime('%H:%M:%S')}; hops {hop}; {where()}")
out.close()
