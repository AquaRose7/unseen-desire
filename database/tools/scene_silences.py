"""SCENE SILENCES (2026-12-02, Haru: "between a dialog and another a seen that can be 2 to say 7 or 8 seconds of anamation ... we hear
sounds but don't know what's happening"): the stretches of a recorded in-engine scene where the animation PLAYS between two dialogue lines
(the scene's own clock runs there; it stops while a line waits, so the gap between two lines' frames is animation time) and no description
covers it - no "@" on the line before, no "^" on the line after, no timed line inside.

  python scene_silences.py [--min=2] [--list] [E722_062 ...]   (no ids: every scene with a recording and a description file)

Matching as the mod does (SceneScript.OnLine): anchors forward from the last one said, case-insensitive containment. Prints a summary,
--list every silence (scene, from, to, seconds, the line before)."""
import glob, io, os, re, sys

D = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MIN = next((float(a.split("=")[1]) for a in sys.argv if a.startswith("--min=")), 2.0)
LIST = "--list" in sys.argv
ids = [a for a in sys.argv[1:] if not a.startswith("--")]
TIME = re.compile(r"^(\d+):(\d+(?:\.\d+)?)\s")


def load(code):
    cues, timed = [], []
    for l in io.open(os.path.join(D, "scenes", code + ".txt"), encoding="utf-8"):
        l = l.rstrip("\r\n")
        if not l or l.startswith("#"): continue
        m = TIME.match(l)
        if m: timed.append(int(m.group(1)) * 60 + float(m.group(2))); continue
        if "=>" in l and l[0] in "^@":
            cues.append((l[0], l[1:l.index("=>")].strip().lower()))
    return cues, timed


def silences(code):
    rec = os.path.join(D, "screenshots", "scenes", code, "lines.txt")
    if not os.path.exists(rec): return None
    lines = []
    for l in io.open(rec, encoding="utf-8"):
        parts = l.rstrip("\r\n").split("\t")
        if len(parts) >= 3 and parts[0].isdigit(): lines.append((int(parts[0]) / 30.0, parts[2]))
    if len(lines) < 2: return []
    cues, timed = load(code)
    # replay the anchors forward: which line index gets a "^" (before) / "@" (after)
    before, after, nxt = set(), set(), 0
    for i, (_, text) in enumerate(lines):
        t = text.lower()
        j = nxt
        while j < len(cues) and cues[j][1] not in t: j += 1
        if j == len(cues): continue
        if cues[j][0] == "^":
            before.add(i); j += 1
            if j < len(cues) and cues[j][0] == "@" and cues[j][1] in t: after.add(i); j += 1
        else:
            after.add(i); j += 1
        nxt = j
    out = []
    for i in range(len(lines) - 1):
        a, b = lines[i][0], lines[i + 1][0]
        if b - a < MIN: continue
        if i in after or (i + 1) in before or any(a <= x <= b for x in timed): continue
        out.append((a, b, b - a, lines[i][1]))
    return out


codes = ids or sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(D, "scenes", "E*.txt")))
total, scenes, secs = 0, 0, 0.0
per = []
for code in codes:
    s = silences(code)
    if not s: continue
    scenes += 1; total += len(s); secs += sum(x[2] for x in s)
    per.append((len(s), code, s))
per.sort(reverse=True)
print(f"silent animations of {MIN:g} s or more: {total} in {scenes} scenes, {secs / 60:.0f} minutes in all")
for n, code, s in per[:15]:
    print(f"  {code}: {n} (longest {max(x[2] for x in s):.1f} s)")
if LIST:
    for n, code, s in per:
        for a, b, d, line in s:
            print(f"{code}\t{a:.1f}\t{b:.1f}\t{d:.1f}\t{line[:80]}")
