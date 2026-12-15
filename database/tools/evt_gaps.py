"""UNDESCRIBED STRETCHES from the scene's OWN SCRIPT (plan database\\plans\\2026-12-02-evt-timeline.md; Haru: "we can run this
skript at all the descriped seens afterword as well").

For every described in-engine scene (database\\scenes\\E*.txt with an EVT), the scene clock is laid out from its EVT (tools\\
evt_timeline.py): the game's lines (Msg_: start + its own length), the descriptions (anchored cues placed on their lines the way the
mod matches them - forward, case-insensitive containment; timed cues at their second), and the picture's changes (camera, fades,
body motions, show / hide, placing, turns). A STRETCH is scene time where nothing is said for --min seconds (2.5) while the picture
changes - the old silence sweep measured it from the recorder's line frames, which run late behind a description's hold (E309_101's
lines came 2 - 4 s late); the script's frames are exact.

  evt_gaps.py [--min=2.5] [--list] [--timing] [E309_101 ...]   (no ids: every scene with a description file and an EVT)
    --list     every stretch: scene, from - to (seconds), what changes inside, the line before
    --timing   timed cues more than 1.5 s from any change in the picture (a hint: a cue may describe a continuous action)
A cue whose anchor matches no line the SCRIPT shows (a line the scene's BF script prints, a choice's text) is counted as unplaced -
it is not used, and the stretch it may cover is listed: check it by the recording.
"""
import glob, io, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evt_timeline as et

D = os.path.dirname(HERE)
MIN = next((float(a.split("=")[1]) for a in sys.argv if a.startswith("--min=")), 2.5)
LIST = "--list" in sys.argv
TIMING = "--timing" in sys.argv
ids = [a.upper() for a in sys.argv[1:] if not a.startswith("--")]
TIME = re.compile(r"^(\d+):(\d+(?:\.\d+)?)\s+(.*)$")
CHANGES = ("CAMERA", "FADE", "MOTION", "PLACED", "APPEARS", "TURNS", "MOVES", "ALPHA")
SPEAK_CPS = 15.0   # a description is spoken at about 15 characters a second


def norm(s):
    s = s.lower().replace("’", "'").replace("‘", "'").replace("“", '"').replace("”", '"')
    return re.sub(r"\s+", " ", s).strip()


def load(code):
    cues = []   # (kind, fragment or seconds, text)
    for l in io.open(os.path.join(D, "scenes", code + ".txt"), encoding="utf-8"):
        l = l.rstrip("\r\n")
        if not l or l.startswith("#"): continue
        m = TIME.match(l)
        if m: cues.append(("t", int(m.group(1)) * 60 + float(m.group(2)), m.group(3))); continue
        if "=>" in l and l[0] in "^@":
            cues.append((l[0], norm(l[1:l.index("=>")]), l[l.index("=>") + 2:].strip()))
    return cues


def layout(code):
    """(evt, said intervals [(from, to, what)], changes [(frame, what)], unplaced cue count) or None without an EVT."""
    path = et.find(code)
    if not path: return None
    evt = et.Evt(path)
    lines = et.lines_of(code)
    shown = []   # (start, end, index, text) in frame order
    for c in sorted(evt.commands, key=lambda c: (c["start"], c["i"])):
        if c["tag"] != "Msg_" or len(c["data"]) < 6: continue
        n, text = et.line_text(lines, c["data"], evt.e)
        if not text: continue   # a number with no message (E101_001's 22, 23: nothing shows; the recorder heard nothing)
        shown.append((c["start"], c["start"] + max(c["len"], 1), n, text))
    # the lines the scene's own script prints, at the frame its Scr_ command runs them (each waits there for the player)
    script = et.script_lines(code)
    for c in evt.commands:
        if c["tag"] != "Scr_" or len(c["data"]) < 8: continue
        for t in script.get(et.struct.unpack_from(evt.e + "I", c["data"], 4)[0], []):
            shown.append((c["start"], c["start"] + 1, -1, t))
    # the lines the RECORDING heard that the script does not place (a variant its script picks: E694_001's walk to school) - at
    # the recorder's frame, which runs a little late (a description's hold): near enough to find a gap, not to time a cue
    rec = os.path.join(D, "screenshots", "scenes", code, "lines.txt")
    if os.path.exists(rec):
        known = [norm(t) for _, _, _, t in shown]
        for l in io.open(rec, encoding="utf-8"):
            p = l.rstrip("\r\n").split("\t")
            if len(p) < 3 or not p[0].lstrip("-").isdigit(): continue
            t = norm(p[2])
            if t and not any(t in k or k in t for k in known if k):
                shown.append((max(int(p[0]) - 10, 0), int(p[0]), -2, p[2])); known.append(t)
    shown.sort(key=lambda x: x[0])
    said = [(s, e, "line: " + t[:60]) for s, e, n, t in shown]
    unplaced = 0
    pos = 0
    for kind, key, text in load(code):
        dur = int(len(text) / SPEAK_CPS * evt.fps)
        if kind == "t":
            f = int(key * evt.fps); said.append((f, f + dur, "timed: " + text[:60])); continue
        hit = next((i for i in range(pos, len(shown)) if key and key in norm(shown[i][3])), None)
        if hit is None:
            unplaced += 1; continue
        pos = hit
        f = shown[hit][0] if kind == "^" else shown[hit][1]
        said.append((f, f + dur, kind + " " + text[:60]))
    changes = [(f, s) for f, s in et.moments(evt, lines, 0, 10 ** 9) if s.startswith(CHANGES)]
    return evt, sorted(said), changes, unplaced


def stretches(evt, said, changes):
    out = []
    covered_to = 0
    marks = sorted(said) + [(evt.frames, evt.frames, "end")]
    for s, e, what in marks:
        if s - covered_to >= MIN * evt.fps:
            inside = [(f, w) for f, w in changes if covered_to <= f < s]
            if inside: out.append((covered_to, s, inside))
        covered_to = max(covered_to, e)
    return out


def main():
    files = sorted(glob.glob(os.path.join(D, "scenes", "E*.txt")))
    codes = ids or [os.path.basename(f)[:-4] for f in files if re.fullmatch(r"E\d{3}_\d{3}", os.path.basename(f)[:-4])]
    total = scenes = unplaced_all = 0
    rows = []
    for code in codes:
        got = layout(code)
        if not got: continue
        evt, said, changes, unplaced = got
        scenes += 1; unplaced_all += unplaced
        for a, b, inside in stretches(evt, said, changes):
            total += 1
            rows.append((b - a, code, a, b, inside))
        if TIMING:
            for s, e, what in said:
                if not what.startswith("timed"): continue
                near = min((abs(f - s) for f, _ in changes), default=10 ** 9)
                if near > 1.5 * evt.fps:
                    print("TIMING %s %.1f s: nearest change %.1f s away - %s" % (code, s / evt.fps, near / evt.fps, what))
    rows.sort(key=lambda r: -r[0])
    if LIST or ids:
        for n, code, a, b, inside in rows:
            kinds = {}
            for f, w in inside: kinds[w.split()[0]] = kinds.get(w.split()[0], 0) + 1
            print("%s  %5.1f - %5.1f s (%.1f s)  %s" % (code, a / 30, b / 30, n / 30,
                                                       ", ".join("%d %s" % (v, k.lower()) for k, v in sorted(kinds.items()))))
    print("%d scenes with a script; %d undescribed stretches of %.1f s or more; %d cues not placed (anchored on a line the "
          "script does not show)" % (scenes, total, MIN, unplaced_all))


if __name__ == "__main__":
    main()
