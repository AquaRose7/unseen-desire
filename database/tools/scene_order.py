"""THE STORY'S SCENES IN ORDER, and which have a description (2026-10-20; Haru found prologue scenes played with none — they
had been worked through by NUMBER, E100 ... E229, but the story borrows scenes from other ranges and plays movies between).

The order comes from the game's own scripts (decompiled with BfDecompiler, cached in %TEMP%\\p5r_scene_order):
  BASE\\SCHEDULER\\SCHEDULER_MM.BF  the calendar — one procedure per day and slot (sdl04_10_PM_B = April 10, after school;
                                   slots AM_A AM_B PM_A … PM_E), calling CALL_EVENT(major, minor), MOVIE_PLAY(n) and
                                   CALL_KF_EVENT(major, minor, …) — a FIELD EVENT, whose own scripts
                                   (EN\\FIELD\\KF_EVENT\\HIT\\EHIT_mmm_nnn_dd.BF, NPC\\ENPCmmm_nnn_dd.BF) call more scenes as the
                                   player acts there (listed under the day, marked "field event");
  every other field / battle script — scenes reached outside the calendar, listed by script at the end.
A scene's state: WRITTEN (cues), checked (its file holds only comments: nothing to show), MISSING (no file).

Run: python scene_order.py                      every scene of the year, in order
     python scene_order.py --until 05_05        … up to a date (MM_DD)
     python scene_order.py --missing            only the MISSING ones
     python scene_order.py --logs               scenes the mod's logs show played with no description
     python scene_order.py --check E107_001     replay a scene file's "^" / "@" lines against its recorded lines
"""
import concurrent.futures, glob, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
DECOMPILER = os.path.join(HERE, "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
SCENES = os.path.join(HERE, "..", "scenes")
GAME = r"D:\P5R_Extracted"
CACHE = os.path.join(os.environ.get("TEMP", "."), "p5r_scene_order")
LOGS = os.path.join(os.environ.get("APPDATA", "."), "Reloaded-Mod-Loader-II", "Logs")
MONTHS = [4, 5, 6, 7, 8, 9, 10, 11, 12, 1, 2, 3]
SLOTS = ["AM_A", "AM_B", "PM_A", "PM_B", "PM_C", "PM_D", "PM_E"]
OTHER = ["EN/SCRIPT/FIELD", "BASE/SCRIPT/FIELD", "EN/FIELD/HIT", "EN/FIELD/OBJECT_HIT", "EN/FIELD/INIT", "EN/FIELD/NPC",
         "EN/FIELD/DOOR", "EN/FIELD/ETC", "EN/FIELD/SAFETY_ROOM", "EN/FIELD/PARTY", "EN/FIELD/MY_PALACE/HIT",
         "EN/FIELD/MY_PALACE/NPC", "EN/FACILITY", "EN/BATTLE/EVENT/SCRIPT", "BASE/FIELD/VOICE_HIT"]
CALL = re.compile(r"\b(CALL_EVENT|MOVIE_PLAY|CALL_KF_EVENT)\((0x[0-9A-Fa-f]+|\d+)(?:, (0x[0-9A-Fa-f]+|\d+))?|\b([A-Za-z_]\w*)\(\);")   # the decompiler prints some numbers in hex (CALL_EVENT(0x80, 1) = E128_001)


def flow(bf):
    """The decompiled text of one script (decompiled once, then cached)."""
    rel = os.path.relpath(bf, GAME).replace(os.sep, "_").replace("/", "_")
    out = os.path.join(CACHE, rel[:-3] + ".flow")
    if not os.path.exists(out):
        os.makedirs(CACHE, exist_ok=True)
        subprocess.run([DECOMPILER, bf, out], capture_output=True)
    return open(out, encoding="utf-8", errors="replace").read() if os.path.exists(out) else ""


def flows(paths):
    with concurrent.futures.ThreadPoolExecutor(8) as pool:
        return dict(zip(paths, pool.map(flow, paths)))


def procedures(text):
    """name -> body, in file order."""
    procs, name, body = {}, None, []
    for line in text.splitlines():
        m = re.match(r"\s*void (\w+)\(\)", line)
        if m:
            if name: procs[name] = "\n".join(body)
            name, body = m.group(1), []
        elif name:
            body.append(line)
    if name: procs[name] = "\n".join(body)
    return procs


def calls(body, procs, seen, cond=False):
    """The scene calls of a procedure in order — (kind, code, conditional) — the helper procedures it calls expanded (each
    once). CONDITIONAL = inside an if / switch / loop of the procedure (the decompiler indents a procedure's own statements by
    4 spaces, anything deeper is in a block) or in a helper called from one: it may never play."""
    for line in body.splitlines():
        deeper = cond or len(line) - len(line.lstrip(" ")) > 4
        for m in CALL.finditer(line):
            if m.group(4):
                if m.group(4) in procs and m.group(4) not in seen:
                    seen.add(m.group(4))
                    yield from calls(procs[m.group(4)], procs, seen, deeper)
            elif m.group(1) == "MOVIE_PLAY":
                yield ("movie", f"MOV{int(m.group(2), 0):03}", deeper)
            elif m.group(3) is not None:
                yield ("event" if m.group(1) == "CALL_EVENT" else "kf", f"{int(m.group(2), 0):03}_{int(m.group(3), 0):03}", deeper)


def state(code):
    path = os.path.join(SCENES, code + ".txt")
    if code.startswith("MOV") and not any(os.path.exists(os.path.join(GAME, d, "MOVIE", code + ".USM")) for d in ("MOVIE_JE", "EN")):
        return "no such movie (never plays)"   # MOV002, MOV014: called by scripts, not in the game's files
    if not os.path.exists(path): return "MISSING"
    cues = [l for l in open(path, encoding="utf-8") if re.match(r"\s*(\d+:\d|[@^])", l)]
    return f"written ({len(cues)})" if cues else "checked, nothing to show"


def kf_scenes(major_minor, cache={}):
    if major_minor not in cache:
        mj, mn = major_minor.split("_")
        paths = sorted(glob.glob(os.path.join(GAME, "EN", "FIELD", "KF_EVENT", "HIT", f"EHIT_{mj}_{mn}_*.BF"))
                       + glob.glob(os.path.join(GAME, "EN", "FIELD", "KF_EVENT", "NPC", f"ENPC{mj}_{mn}_*.BF")))
        found = []
        for text in flows(paths).values():
            procs = procedures(text)
            for body in procs.values():
                for kind, code, cond in calls(body, procs, set()):
                    code = ("E" + code) if kind == "event" else code
                    if kind in ("event", "movie") and code not in [f[0] for f in found]: found.append((code, cond))
        cache[major_minor] = found
    return cache[major_minor]


def story(until=None):
    """(day, slot, code, how) in the calendar's order."""
    done = set()
    for month in MONTHS:
        text = flow(os.path.join(GAME, "BASE", "SCHEDULER", f"SCHEDULER_{month:02}.BF"))
        procs = procedures(text)
        days = sorted({m.group(1) for n in procs for m in [re.match(rf"sdl{month:02}_(\d\d)_", n)] if m})
        for day in days:
            if until and (MONTHS.index(month), day) > (MONTHS.index(int(until[:2])), until[3:5]): return
            for slot in SLOTS:
                name = f"sdl{month:02}_{day}_{slot}"
                if name not in procs: continue
                for kind, code, cond in calls(procs[name], procs, set()):
                    if kind == "kf":
                        for sub, subcond in kf_scenes(code):
                            if sub not in done:
                                done.add(sub)
                                yield (f"{month:02}_{day}", slot, sub, "if " * (cond or subcond) + f"field event {code}")
                        continue
                    code = ("E" + code) if kind == "event" else code
                    if code not in done: done.add(code); yield (f"{month:02}_{day}", slot, code, "if" * cond)


def elsewhere(known):
    """Scenes the calendar never reaches, by the script that calls them (a field event it starts expanded)."""
    paths = [p for d in OTHER for p in sorted(glob.glob(os.path.join(GAME, *d.split("/"), "*.BF")))]
    out = {}
    for path, text in flows(paths).items():
        procs = procedures(text)
        for body in procs.values():
            for kind, code, cond in calls(body, procs, set()):
                where = os.path.relpath(path, GAME)
                if kind == "kf":
                    for sub, _ in kf_scenes(code):
                        if sub not in known: out.setdefault(sub, f"{where} -> field event {code}")
                    continue
                code = ("E" + code) if kind == "event" else code
                if code not in known: out.setdefault(code, where)
    return out


def from_logs():
    played = {}
    for path in glob.glob(os.path.join(LOGS, "*.txt")):
        for line in open(path, encoding="utf-8", errors="replace"):
            m = re.search(r"\[Cutscene\] (\w+): no description", line)
            if m: played[m.group(1)] = os.path.basename(path)
    return played


def check(code):
    """Replay a scene file against its recording's lines (database\\screenshots\\scenes\\<code>\\lines.txt) by the mod's own rule
    (SceneScript.OnLine): what is said ahead of each line, and the anchors never reached (a fragment on the wrong line)."""
    anchors, timed = [], []
    for raw in open(os.path.join(SCENES, code + ".txt"), encoding="utf-8"):
        m = re.match(r"\s*([@^])(.+?)=>(.+)", raw)
        if m: anchors.append((m.group(2).strip(), m.group(3).strip(), m.group(1) == "^"))
        t = re.match(r"\s*(\d+):(\d+(?:\.\d+)?)\s+(.+)", raw)
        if t: timed.append((int(t.group(1)) * 60 + float(t.group(2)), t.group(3).strip()))
    timed.sort()
    lines = [l.rstrip("\n").split("\t") for l in open(os.path.join(HERE, "..", "screenshots", "scenes", code, "lines.txt"),
                                                         encoding="utf-8") if l.strip()]
    nxt, after = 0, None
    for frame, speaker, text in lines:
        ahead = [after] if after else []
        after = None
        i = nxt
        while i < len(anchors) and anchors[i][0].lower() not in text.lower(): i += 1
        if i < len(anchors):
            if anchors[i][2]:
                ahead.append(anchors[i][1]); i += 1
                if i < len(anchors) and not anchors[i][2] and anchors[i][0].lower() in text.lower():
                    after = anchors[i][1]; i += 1
            else:
                after = anchors[i][1]; i += 1
            nxt = i
        while timed and timed[0][0] <= int(frame) / 30:
            print(f"   [{timed[0][0]:5.1f}] {timed.pop(0)[1]}")
        for a in ahead: print(f"          >> {a}")
        print(f"{int(frame) / 30:6.1f}  {speaker}: {text}")
    if after: print(f"          >> (when the window closes) {after}")
    for t, text in timed: print(f"   [{t:5.1f}] {text}")
    if nxt < len(anchors): print(f"NEVER REACHED: {[a[0] for a in anchors[nxt:]]}")


def main():
    args = sys.argv[1:]
    if "--check" in args:
        check(args[args.index("--check") + 1])
        return
    if "--logs" in args:
        for code, log in sorted(from_logs().items()):
            print(f"{code:10} {state(code):28} last in {log}")
        return
    until = args[args.index("--until") + 1] if "--until" in args else None
    only_missing = "--missing" in args
    known = set()
    for day, slot, code, how in story(until):
        known.add(code)
        s = state(code)
        if not only_missing or s == "MISSING":
            print(f"{day} {slot:5} {code:10} {s:28} {how}")
    if until: return
    print("\n-- reached outside the calendar --")
    for code, script in sorted(elsewhere(known).items()):
        s = state(code)
        if not only_missing or s == "MISSING":
            print(f"{code:10} {s:28} {script}")


if __name__ == "__main__":
    main()
