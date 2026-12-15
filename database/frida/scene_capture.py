#!/usr/bin/env python3
"""SCENE CAPTURE (read-only memory + the background server's presses; RE_FINDINGS §80): plays in-engine scenes with the mod's
hidden scene player (F8 reads event_test.txt in the mod folder; test_settings.py on) and records each one by ITS OWN
CLOCK — event_proc's work + 0x428, the scene's frame, which stops while a line waits — so a description timed by it never
drifts: a picture every <step> frames, and every line the game shows with its frame (from the mod's log).
Enter only when a line has waited <wait> s (a reader's pace); a scene standing still 10 s with no new line gets an Enter too
(a choice: its first option; a choice the game asks again: one option further each time). A re-recording keeps the old
folder as <code>_prev<time>. A scene that never ends (6 Enters, no frame, no line) stops the run: exit code 3.
--attach records the scene already playing (no F8).
--choice="fragment:N;…" takes option N + 1 at a choice whose first option holds the fragment (a branch's other answer).
FLAGS a scene reads (a girlfriend's bit, the Valentine count): "754_10=count 352 10|bitoff 3792" runs those F9 lines
(battle_test.txt, the hidden F9 tester) before that scene's F8; --f9="bit 3792|confidant 3 10" before every scene. A scene
whose F9 lines are not confirmed in the log ("[BattleTest] done: …") within 20 s is NOT recorded (a wrong variant would be).
Usage: python scene_capture.py 100_2 104_1 "754_0=count 352 0" … [--step 15] [--wait 2.5] [--port 8765] [--attach]
       [--choice=…] [--f9=…] [--name=<suffix>] [--at=<frames>|evt [--from=F --to=F] [--passes=3]] [--max=<seconds, 900>]
Out: database/screenshots/scenes/E100_002/f00420.jpg … + lines.txt ("frame<TAB>speaker<TAB>text") + summary.txt"""
import glob, json, os, re, struct, sys, time, urllib.parse, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import screenshot as shot
from task_dump import find_pid, rpm, k32
from btl_map import find_task

MOD = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility"
LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
OUT = os.path.join(os.path.dirname(HERE), "screenshots", "scenes")
args = [a for a in sys.argv[1:] if not a.startswith("--")]
opt = {a.split("=")[0]: (a.split("=") + [""])[1] for a in sys.argv[1:] if a.startswith("--")}
STEP = int(opt.get("--step") or 15)
WAIT = float(opt.get("--wait") or 2.5)
API = "http://127.0.0.1:%s" % (opt.get("--port") or "8765")
ATTACH = "--attach" in opt
UNTIL = opt.get("--until") or ""
# --max=<seconds>: the wall time one scene may take (900 by default; a long scene with many lines needs more: E511_563 reached
# 50 s of its 96 in 900 s, 2026-12-04)
MAXWALL = float(opt.get("--max") or 900)
# --choice="love you:1;forget it:2": when the line waiting holds the fragment (a choice's FIRST option, spoken as it opens),
# go down N options before the Enter — the other answer of a rank-9 question (plan 2026-10-23-scenes-gap)
PICKS = [(p.rsplit(":", 1)[0].lower(), int(p.rsplit(":", 1)[1])) for p in (opt.get("--choice") or "").split(";") if ":" in p]
# --f9="bit 3792|count 352 0": F9 tester lines run before EVERY scene; a scene's own come after "=" in its argument
F9_ALL = [l.strip() for l in (opt.get("--f9") or "").split("|") if l.strip()]
# --name=<suffix>: record into <code>_<suffix> (a variant of one scene: E760_401_c4_m1), no older folder renamed
NAME = opt.get("--name") or ""
# --at=1406,1412,... (or --at=evt [--from=F --to=F]: the frames tools\evt_timeline.py aims at, from the scene's own script):
# AIMED pictures, full size, at those frames of the scene's clock - no steady pictures, no line pictures; kept in memory and
# saved when the scene ends (a<target>_f<frame shown>.jpg in <code>_aim); a frame missed while a capture was busy is tried
# again in another play of the scene (--passes=N, 3). Plan database\plans\2026-12-02-evt-timeline.md.
AT = opt.get("--at") or ""
PASSES = int(opt.get("--passes") or 3)
LATE = 6   # a picture more than this many frames past its target is a miss (tried again next pass)
if AT and not NAME: NAME = "aim"


def aim_frames(code):
    """--at's frames: "1406,1412", a range every S frames "1530-1600/4" (a camera ANIMATION cuts inside itself with no command
    of its own: E299_002's face-to-face look sat between two commands), or "evt" (the timeline's aims)."""
    if AT != "evt":
        out = set()
        for x in AT.split(","):
            m = re.fullmatch(r"\s*(\d+)-(\d+)/(\d+)\s*", x)
            if m: out.update(range(int(m.group(1)), int(m.group(2)) + 1, max(1, int(m.group(3)))))
            elif x.strip(): out.add(int(x))
        return sorted(out)
    sys.path.insert(0, os.path.join(os.path.dirname(HERE), "tools"))
    import evt_timeline
    path = evt_timeline.find(code)
    if not path: raise ValueError("no EVT file for " + code)
    evt = evt_timeline.Evt(path)
    return evt_timeline.aim(evt, {}, int(opt.get("--from") or 0), int(opt.get("--to") or 10 ** 9))


def press(tokens):
    urllib.request.urlopen(API + "/do?t=%s&settle=100" % urllib.parse.quote(tokens), timeout=60).read()


class Log:
    def __init__(self):
        self.path = max(glob.glob(os.path.join(LOGS, "*")), key=os.path.getmtime)
        self.pos = os.path.getsize(self.path)
        self.text = None

    def new(self):
        """New (kind, value) pairs: ("line", (speaker, text)), ("ended", code)."""
        with open(self.path, "rb") as f:
            f.seek(self.pos)
            data = f.read()
        cut = data.rfind(b"\n") + 1
        self.pos += cut
        out = []
        for raw in data[:cut].decode("utf-8", "replace").splitlines():
            # what the mod SAID (the "[Dialogue] text" debug line stops after 300 a session): "Speaker: text", or a thought
            m = re.search(r"\[Say\+?\] (.*)$", raw)
            if m and not re.fullmatch(r"Scene \d+ \d+\.", m.group(1)):
                s = re.match(r"([^:]{1,40}): (.*)$", m.group(1))
                out.append(("line", [s.group(1), s.group(2)] if s else ["", m.group(1)])); continue
            m = re.search(r"\[SceneTest\] (E\d+_\d+) ended", raw)
            if m: out.append(("ended", m.group(1)))
            m = re.search(r"\[BattleTest\] done: (.*?)\s*$", raw)
            if m: out.append(("f9", m.group(1)))
        return out


def run_f9(lines):
    """The F9 tester runs `lines` (battle_test.txt in the mod folder); True once the log confirms the last one."""
    log = Log()
    with open(os.path.join(MOD, "battle_test.txt"), "w") as f: f.write("\n".join(lines) + "\n")
    press("vk:78")   # F9
    t0 = time.time()
    while time.time() - t0 < 20:
        time.sleep(0.2)
        if any(kind == "f9" and val == lines[-1] for kind, val in log.new()): return True
    return False


def scene_state(h):
    node, work = find_task(h, "event_proc")
    if not work: return None
    d = rpm(h, work, 0x430)
    if not d or len(d) < 0x430: return None
    major, minor = struct.unpack_from("<ii", d, 4)
    return major, minor, struct.unpack_from("<i", d, 0x428)[0]


def capture(hwnd, path):
    from PIL import Image
    tmp = path + ".png"
    ok, _ = shot.capture(hwnd, tmp)
    if os.path.exists(tmp):
        im = Image.open(tmp); im.thumbnail((960, 960)); im.convert("RGB").save(path, quality=72); os.remove(tmp)
    return ok


def record(h, hwnd, major, minor, targets=None, keep=False):
    """One play of the scene. targets: the aimed frames still to take (AT); their pictures land in `taken`."""
    code = "E%03d_%03d" % (major, minor)
    out = os.path.join(OUT, code + ("_" + NAME if NAME else ""))
    if not keep and os.path.isdir(out) and os.listdir(out):   # a re-recording keeps the old one (the only copy) beside it
        os.rename(out, out + "_prev%d" % int(time.time()))
    os.makedirs(out, exist_ok=True)
    taken = {}   # target -> (frame before, frame after, picture)
    log = Log()
    if not ATTACH:
        with open(os.path.join(MOD, "event_test.txt"), "w") as f: f.write("%d %d\n" % (major, minor))
        press("vk:77")   # F8: the scene player
    lines, enters, shots = [], 0, 0
    seen = {}   # text -> times shown: a choice the game asks again until the right answer (E142_001's "call the cops")
    t0 = time.time(); started = False; last_frame = -1; last_move = time.time(); last_shot = -10 ** 9
    line_at = 0.0; entered_at = 0.0; ended = False
    dead, stalled = 0, False   # Enters since the frame last moved or a line came: 6 = a scene that never ends (E168_011)
    while time.time() - t0 < MAXWALL:
        time.sleep(0.02 if targets is not None else 0.1)
        for kind, val in log.new():
            if kind == "ended": ended = True
            elif started:
                if UNTIL and UNTIL in val[1]: ended = True   # --until: stop recording at this line (before a name entry)
                st = scene_state(h)
                fr = st[2] if st else last_frame
                lines.append((fr, val)); line_at = time.time()   # val = [speaker, text]: its speaker may land a read later
                seen[val[1]] = seen.get(val[1], 0) + 1; dead = 0
                if targets is None: capture(hwnd, os.path.join(out, "f%05d_line.jpg" % max(fr, 0))); shots += 1
        if ended: break
        st = scene_state(h)
        if st is None or (st[0], st[1]) != (major, minor):
            if started and time.time() - last_move > 3: break      # the scene's task is gone
            if not started and time.time() - t0 > 30: print(code, "did not start"); break
            continue
        started = True
        frame = st[2]
        if frame != last_frame: last_frame = frame; last_move = time.time(); dead = 0
        if targets is not None:
            due = [t for t in targets if t not in taken and t <= frame]
            if due:
                t = due[-1]   # the latest due: an earlier one already late is left for the next pass
                if frame - t <= LATE:
                    img, _ = shot.grab(hwnd)
                    after = scene_state(h)
                    if img is not None: taken[t] = (frame, after[2] if after else frame, img); shots += 1
                for m in due:
                    if m not in taken: taken[m] = None   # missed this pass
        elif frame - last_shot >= STEP:
            capture(hwnd, os.path.join(out, "f%05d.jpg" % frame)); shots += 1; last_shot = frame
        still = time.time() - last_move
        if (line_at > entered_at and still >= WAIT) or still >= 10:
            # a line shown again = the game looped back to a choice: each time one option further down (it opens on the first)
            k = seen.get(lines[-1][1][1], 1) - 1 if lines else 0
            if lines and dead == 0:
                k += next((n for frag, n in PICKS if frag in lines[-1][1][1].lower()), 0)
            # after 3 dead Enters, Space too: a PHONE CHAT at a scene's end advances on Space only (E243_401, 2026-10-20);
            # after 6, Escape: an empty IM app opened for a chat the calendar would feed closes on it (E780_003, 2026-10-22)
            confirm = "dik:1C" if dead < 3 else "dik:39" if dead < 6 else "dik:01"
            press(" ".join(["dik:D0 wait:150"] * k + [confirm])); enters += 1; entered_at = time.time(); last_move = time.time()
            dead += 1
            if dead >= 9: stalled = True; break   # the game stays inside it: the run stops (restart the game, go on)
    for t, got in taken.items():
        if got:
            before, after, img = got
            img.convert("RGB").save(os.path.join(out, "a%05d_f%05d-%05d.jpg" % (t, before, after)), quality=93)
    if targets is not None:
        with open(os.path.join(out, "aimed.txt"), "a", encoding="utf-8") as f:
            for t in sorted(taken):
                f.write("%d\t%s\n" % (t, "%d-%d" % taken[t][:2] if taken[t] else "missed"))
        record.taken = {t for t, got in taken.items() if got}
    with open(os.path.join(out, "lines.txt"), "w", encoding="utf-8") as f:
        for fr, (sp, tx) in lines: f.write("%d\t%s\t%s\n" % (fr, sp, tx))
    summary = "%s: %s, last frame %d (%.1f s), %d lines, %d pictures, %d Enters, %.0f s wall" % (
        code, "ended" if ended else "STALLED" if stalled else "stopped", last_frame, last_frame / 30, len(lines), shots, enters, time.time() - t0)
    open(os.path.join(out, "summary.txt"), "w").write(summary + "\n")
    print(summary, flush=True)
    return "stalled" if stalled else ended


def main():
    pid = find_pid()
    h = k32.OpenProcess(0x0410, False, pid)
    hwnd = shot.find_game_window(pid)
    test = os.path.join(MOD, "battle_test.txt")
    kept = open(test, "rb").read() if os.path.exists(test) else None   # the F9 file is put back as it was
    try:
        for a in args:
            scene, _, own = a.partition("=")
            major, minor = (int(x) for x in scene.split("_"))
            f9 = F9_ALL + [l.strip() for l in own.split("|") if l.strip()]
            todo = None
            if AT:   # checked BEFORE the F9 lines change the game: an --at that cannot aim records nothing
                try:
                    todo = aim_frames("E%03d_%03d" % (major, minor))
                except (ValueError, TypeError) as ex:
                    print("E%03d_%03d NOT recorded: --at=%s unusable (%s)" % (major, minor, AT, ex), flush=True)
                    continue
                if not todo:
                    print("E%03d_%03d NOT recorded: --at=%s gives no frames" % (major, minor, AT), flush=True)
                    continue
            if f9 and not ATTACH:
                if not run_f9(f9):
                    print("E%03d_%03d NOT recorded: the F9 lines %s were not confirmed" % (major, minor, f9), flush=True)
                    continue
                print("E%03d_%03d F9: %s" % (major, minor, " | ".join(f9)), flush=True)
                time.sleep(1)
            if todo is not None:
                print("E%03d_%03d aiming at %d frames: %s" % (major, minor, len(todo), ",".join(map(str, todo))), flush=True)
                for p in range(PASSES):
                    record.taken = set()
                    if record(h, hwnd, major, minor, targets=todo, keep=p > 0) == "stalled":
                        print("stalled: the game is stuck in that scene; the rest of the run is not recorded", flush=True); sys.exit(3)
                    todo = [t for t in todo if t not in record.taken]
                    print("  pass %d: %d left %s" % (p + 1, len(todo), ",".join(map(str, todo))), flush=True)
                    time.sleep(3)
                    # done; or a pass that took nothing new (the frames left lie in a part this play's path jumps over);
                    # --attach plays once (no F8 for another pass)
                    if not todo or not record.taken or ATTACH: break
                continue
            if record(h, hwnd, major, minor) == "stalled":
                print("stalled: the game is stuck in that scene; the rest of the run is not recorded", flush=True); sys.exit(3)
            time.sleep(2)
    finally:
        if kept is None:
            if os.path.exists(test) and (F9_ALL or any("=" in a for a in args)): os.remove(test)
        else: open(test, "wb").write(kept)


if __name__ == "__main__":
    main()
