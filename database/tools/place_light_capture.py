"""THE PLACE PICTURES BY TIME AND WEATHER (plan 2026-12-01-evening-weather.md, Task 4; RE §148). Through the background server
(game-remote-server, a test game: nothing saved), for each area: the F9 tester's `field M m ENTRANCE DIV`, then `camera 0 / 90 / 180 /
270` (every 45 degrees) with a screenshot after each, and the loaded lighting's variant (frida\\env_probe.py) - into
database\\screenshots\\places\\light\\<label>\\<MMM_NNN>_<yaw>.png and <label>\\variants.txt.
Set the time / weather first with the tester (`date M D SLOT`, forward only; `bit 0x40000011` rain ...) and press through its scenes.

Run: python place_light_capture.py <label> [MMM_NNN ...]     (no areas = every real-world area that changes by time and has a place line)
The tester's battle_test.txt is put back as it was."""
import glob, json, os, re, struct, subprocess, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
MOD = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility"
GAME = r"D:\P5R_Extracted"
OUT = os.path.join(ROOT, "database", "screenshots", "places", "light")
SERVER = "http://127.0.0.1:8765"


def do(tokens, settle):
    with urllib.request.urlopen(f"{SERVER}/do?t={tokens}&settle={settle}", timeout=120) as r:
        return json.load(r).get("said", [])


def f9(lines, settle):
    with open(os.path.join(MOD, "battle_test.txt"), "w", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    return do("vk:78", settle)


def blocks(d):
    o = 0
    while o + 16 <= len(d):
        typ, _ver, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16: break
        yield typ, d[o + 16:o + size] if lo else b""
        o += size


def entrance(major, minor):
    """(entrance id, division, its place) of the area's lowest division's first entrance (FBN block 4: 36-byte entries, the place
    at + 8, the id at + 0x20)."""
    for fbn in sorted(glob.glob(os.path.join(GAME, "BASE", "FIELD", "DATA", f"F{major:03d}_{minor:03d}_*.FBN"))):
        div = int(fbn[-6:-4])
        for typ, body in blocks(open(fbn, "rb").read()):
            if typ == 4 and body and struct.unpack_from(">i", body, 0)[0] > 0:
                place = tuple(int(v) for v in struct.unpack_from(">fff", body, 16 + 8))
                return struct.unpack_from(">h", body, 16 + 0x20)[0], div, place
    return None


def default_areas():
    envs = {}
    for f in glob.glob(os.path.join(GAME, "BASE", "ENV", "ENV2*.ENV")):
        m = re.match(r"ENV2(\d{3})_(\d{3})_\d(\d)(\d)\.ENV", os.path.basename(f), re.I)
        if m and int(m.group(1)) < 100 and m.group(4) == "0":   # a clear lighting by time (snow-only nights do not count)
            envs.setdefault((int(m.group(1)), int(m.group(2))), set()).add(int(m.group(3)))
    looks = open(os.path.join(ROOT, "database", "gamedata", "place_looks.txt"), encoding="utf-8").read().splitlines()
    keys = {l.split("\t")[0][:7] for l in looks if l and l[0] != "#" and "\t" in l}
    return [f"{a:03d}_{b:03d}" for (a, b), t in sorted(envs.items())
            if 3 in t and f"{a:03d}_{b:03d}" in keys and f"{a:03d}_{b:03d}" not in MINIGAMES]


# fields that START their minigame or shop on arrival (the field's own menu, TOOLS.md) and never free Joker: the batting cages, the
# fishing pond, the darts bar, the burger shop (its order talk), Jimbocho's bookstore front (shop, then the travel map, then the owner again)
MINIGAMES = {"009_003", "010_013", "005_002", "010_019", "020_003"}
# an entrance whose script walks Joker on into another field (Yongen-Jaya station front 0: the train arrival, landed in the backstreets)
ENTRANCES = {"009_001": 1}


LOGS = os.path.join(os.environ.get("APPDATA", ""), "Reloaded-Mod-Loader-II", "Logs")
LEAVE = re.compile(r"(?i)\b(leave|never mind|nevermind|nothing|cancel|exit|quit|not now|no thanks|i'?m (good|fine|done))\b|^no\b")


def state():
    """What is on screen, as the mod knows it: the tester's `state` line (BattleTest: KeyHelp.Screen() - the field, a dialogue, a
    tutorial, a shop, a minigame -, Joker free, a talk, the prompt) read back from the newest log. None when it did not answer."""
    log = max(glob.glob(os.path.join(LOGS, "*.txt")), key=os.path.getmtime)
    start = os.path.getsize(log)
    f9(["state"], 700)
    with open(log, "rb") as f:
        f.seek(start)
        new = f.read().decode("utf-8", "replace")
    found = re.findall(r"\[BattleTest\] state: (.*)", new)
    return dict(kv.split("=", 1) for kv in found[-1].split()) if found else None


def settle_free(tries=8):
    """Until Joker is free: Enter ONLY on a dialogue or a tutorial page (a party member's popup on arrival, the mod's first-visit pages);
    Escape on any other screen that holds him (a shop's menu on arrival, the burger shop's, 2026-12-01; Haru: "we should make it know
    about menus dialog and other stuf"), at most three; a scene or a load: wait. True when free, False when it never was."""
    escapes = unnamed = 0
    for _ in range(tries):
        s = state()
        if s is None: do("wait:100", 1500); continue
        screen = s.get("screen", "")
        # free by the game's flag, and no page of ours or talk on top (the mod's first-visit tutorial holds Joker with the flag still
        # free: the next jump queued behind it and the tester stayed "Busy", 2026-12-01)
        if s.get("free") == "True" and screen != "tutorial" and s.get("talk") != "True": return True
        if s.get("choice") == "True":
            # a choice list (the burger shop's "Is there anything else?" - Enter took "Order takeout" again and again): down to the
            # option that leaves, else the last one, then Enter
            opts = [o.replace("_", " ") for o in s.get("options", "").split("|") if o]
            if not opts:
                do("dik:01:120", 2000); continue
            leave = next((i for i, o in enumerate(opts) if LEAVE.search(o)), len(opts) - 1)
            # one step at a time, by what the mod SAYS (a counted run of Downs overshot and wrapped to "Order takeout"): Up wraps to the
            # bottom, where the leave option usually is; Enter only right after the mod said it
            key = "dik:C8:60" if leave == len(opts) - 1 else "dik:D0:60"
            for _ in range(len(opts) + 1):
                said = do(key, 900)
                # both sides without their end stop: an option that ends in "." never matched (a group chat's "We have to believe.",
                # 2026-12-02)
                if said and said[-1].strip().rstrip(".") == opts[leave].strip().rstrip("."):
                    do("dik:1C:120", 2500)
                    break
            else:
                do("dik:01:120", 2000)
        elif screen in ("dialogue", "tutorial"): do("dik:1C:120", 2000)
        elif screen.startswith("field") or (screen == "" and unnamed < 2):   # a scene, the chatter, a load
            unnamed += screen == ""
            do("wait:100", 2000)
        elif screen == "" and escapes < 3:   # a screen the mod does not name that stays (the city travel map in Jimbocho): back out
            escapes += 1; do("dik:01:120", 2000)
        elif escapes < 3: escapes += 1; do("dik:01:120", 2000)
        else: return False
    return False


def when_free(line, settle):
    """Run a tester line that needs Joker free (`field`, `goto`) once he is (settle_free); None when he never is."""
    for _ in range(2):
        if not settle_free(): return None
        said = f9([line], settle)
        if not any("only where Joker can move" in s for s in said): return said
    return None


def spots(key):
    """The open spot the area's first street line was written from (place_looks.txt `MMM_NNN@x,y,z`); none = the entrance."""
    out = []
    for l in open(os.path.join(ROOT, "database", "gamedata", "place_looks.txt"), encoding="utf-8"):
        if l.startswith(key + "@"):
            out.append(tuple(int(float(v)) for v in l.split("\t")[0].split("@")[1].split(",")))
    return out[:1]


def main():
    label = sys.argv[1]
    areas = [a for a in (sys.argv[2:] or default_areas()) if a not in MINIGAMES]
    folder = os.path.join(OUT, label)
    os.makedirs(folder, exist_ok=True)
    test_file = os.path.join(MOD, "battle_test.txt")
    kept = open(test_file, "rb").read() if os.path.exists(test_file) else None
    log = open(os.path.join(folder, "variants.txt"), "a", encoding="utf-8")
    try:
        for key in areas:
            major, minor = int(key[:3]), int(key[4:7])
            ent = entrance(major, minor)
            if ent and key in ENTRANCES: ent = (ENTRANCES[key], ent[1], ent[2])
            if ent is None:
                print(f"{key}: no entrance"); continue
            said = when_free(f"field {major} {minor} {ent[0]} {ent[1]}", 14000)
            if said is None or any("Test stopped" in s for s in said):
                # Joker never free (a minigame, a menu): stop the run - pressing on would only press keys into it
                print(f"{key}: refused, run stopped: {said}"); log.write(f"{key}\trefused, run stopped\n"); break
            if not settle_free():   # a facility's own menu on arrival that Escape did not close: skip it
                print(f"{key}: held on arrival ({state()}), skipped"); log.write(f"{key}\theld on arrival\n"); continue
            probe = subprocess.run([sys.executable, os.path.join(ROOT, "database", "frida", "env_probe.py")],
                                   capture_output=True, text=True).stdout
            m = re.search(r"field (\d{3}_\d{3}).*?\n.*?variant (\d{3})", probe, re.S)
            variant = f"{m.group(1)} {m.group(2)}" if m else "unread"
            if not m or m.group(1) != key:
                print(f"{key}: not arrived ({variant})"); log.write(f"{key}\tnot arrived {variant}\n"); continue
            for n, spot in enumerate(spots(key) or [ent[2]]):
                if when_free(f"goto {spot[0]} {spot[1]} {spot[2]}", 2500) is None:
                    print(f"{key}: never free at spot {n}"); break
                for yaw in range(0, 360, 45):   # eight turns: the close camera faces a wall in some
                    f9([f"camera {yaw}"], 2200)
                    name = f"{key}_{n}_{yaw}"
                    subprocess.run([sys.executable, os.path.join(ROOT, "database", "frida", "screenshot.py"), f"light_{label}_{name}"],
                                   capture_output=True, text=True)
                    shots = sorted(glob.glob(os.path.join(ROOT, "database", "screenshots", f"*_light_{label}_{name}.png")))
                    if shots: os.replace(shots[-1], os.path.join(folder, f"{name}.png"))
            print(f"{key}: entrance {ent}, lighting {variant}")
            log.write(f"{key}\t{variant}\t{' | '.join(said)[:200]}\n"); log.flush()
            time.sleep(0.5)
    finally:
        log.close()
        if kept is not None:
            open(test_file, "wb").write(kept)


if __name__ == "__main__":
    main()
