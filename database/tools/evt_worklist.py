r"""The ranked worklist of undescribed stretches (tools\evt_gaps.py over every described scene; the test range E9xx and marker
files left out) -> database\plans\2026-12-02-evt-gaps-worklist.tsv. Plan 2026-12-02-evt-timeline.md."""
import io, os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import evt_gaps as g, evt_timeline as et

D = g.D
rows = []
_cache = {}


def _bright(folder, frame):
    """The mean brightness (0 - 255) of a recorded picture, its game area only (the window's frame and the date are bright)."""
    from PIL import Image, ImageStat
    key = (folder, frame)
    if key not in _cache:
        name = next((n for n in ("f%05d.jpg" % frame, "f%05d_line.jpg" % frame) if os.path.exists(os.path.join(folder, n))), None)
        if not name: _cache[key] = 255; return 255
        im = Image.open(os.path.join(folder, name)).convert("L")
        w, h = im.size
        _cache[key] = ImageStat.Stat(im.crop((int(w * .3), int(h * .25), int(w * .9), int(h * .8)))).mean[0]
    return _cache[key]
SETTLED = set()
_st = os.path.join(D, "plans", "2026-12-02-evt-gaps-settled.txt")
if os.path.exists(_st):
    SETTLED = {l.split()[0] for l in io.open(_st, encoding="utf-8") if l.strip() and not l.startswith("#")}
_aim = os.path.join(D, "plans", "2026-12-02-evt-gaps-aim.txt")   # waiting for aimed pictures: out of the list until then
if os.path.exists(_aim):
    SETTLED |= {l.split()[0] for l in io.open(_aim, encoding="utf-8") if l.strip() and not l.startswith("#")}
files = sorted(f for f in os.listdir(os.path.join(D, "scenes")) if re.fullmatch(r"E\d{3}_\d{3}\.txt", f))
for f in files:
    code = f[:-4]
    if code.startswith("E9"): continue   # the test range: copies the game never plays (their files are markers)
    if code in SETTLED: continue   # decided (plans/2026-12-02-evt-gaps-settled.txt: the scene and why)
    if not any(l[:1] in "^@0123456789" and ("=>" in l or l[:1].isdigit()) for l in io.open(os.path.join(D, "scenes", f), encoding="utf-8")):
        continue   # no cue at all: a marker file ("nothing to record")
    got = g.layout(code)
    if not got: continue
    evt, said, changes, unplaced = got
    head = open(os.path.join(D, "scenes", f), encoding="utf-8").readline().strip()
    folder = os.path.join(D, "screenshots", "scenes", code)
    # how far the recording's pictures reach (a scene played out of story order can stall early: E726_200 at 1.2 s): a stretch
    # past them is "NOT RECORDED THERE" - it needs a recording first, not words
    shots = [int(m.group(1)) for m in (re.fullmatch(r"f(\d{5})(?:_line)?\.jpg", x) for x in (os.listdir(folder) if os.path.isdir(folder) else [])) if m]
    last = max(shots) if shots else -1
    for a, b, inside in g.stretches(evt, said, changes):
        # BLACK = every recorded picture inside is dark (a lead F8 plays black: E694_001's first 17 s): nothing to describe
        inner = [x for x in shots if a <= x <= b]
        black = bool(inner) and all(_bright(folder, x) < 14 for x in inner)
        k = {}
        for fr, w in inside: k[w.split()[0]] = k.get(w.split()[0], 0) + 1
        score = 2 * k.get("CAMERA", 0) + 2 * k.get("FADE", 0) + k.get("APPEARS", 0) + 0.5 * k.get("PLACED", 0) \
            + 0.25 * (k.get("MOTION", 0) + k.get("TURNS", 0)) + k.get("MOVES", 0)
        before = max((s for s in said if s[0] <= a), default=None, key=lambda s: s[0])
        rec = last >= b - 30   # pictures up to (about) the stretch's end
        rows.append((score, (b - a) / 30.0, code, a, b, k, rec, black, unplaced, before[2] if before else ""))
rows.sort(key=lambda r: (-(r[6] and not r[7] and r[0] >= 2), -(r[0] >= 2), -r[1]))
out = os.path.join(D, "plans", "2026-12-02-evt-gaps-worklist.tsv")
with open(out, "w", encoding="utf-8", newline="\n") as fo:
    fo.write("# Undescribed stretches from the scenes' own scripts (tools\\evt_gaps.py, 2026-12-02; plan 2026-12-02-evt-timeline.md).\n")
    fo.write("# score = 2 x camera + 2 x fade + appears + placed / 2 + (motion + turns) / 4 + moves; score >= 2 first, then by length.\n")
    fo.write("# Columns: scene, from - to (s), length, score, what changes, rec = a recording exists, BLACK = the header says F8 plays it black,\n")
    fo.write("# unplaced = that scene's cues the script does not show (their stretch may be covered), the last thing said before.\n")
    for sc, ln, code, a, b, k, rec, black, up, before in rows:
        fo.write("%s\t%.1f-%.1f\t%.1f s\tscore %.1f\t%s\t%s%s%s\t%s\n" % (
            code, a / 30.0, b / 30.0, ln, sc, ", ".join("%d %s" % (v, x.lower()) for x, v in sorted(k.items())),
            "rec" if rec else "NOT RECORDED THERE", " BLACK" if black else "", (" unplaced %d" % up) if up else "",
            re.sub(r"[\x00-\x1f]", " ", before[:70])))   # a game line can carry a control character
hi = [r for r in rows if r[0] >= 2]
print(len(rows), "stretches;", len(hi), "with score >= 2;", sum(1 for r in hi if r[6]), "of those recorded;",
      sum(1 for r in hi if r[7]), "black under F8;", len({r[2] for r in hi}), "scenes")
