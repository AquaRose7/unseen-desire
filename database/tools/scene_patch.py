"""The scene review's patch list (plan 2026-12-02-scene-review.md): the dated scenes of scene_order.py's output between two dates, each
with its lines, descriptions and silent animations (2 s+), in story order. A scene with no recording or no file is listed as such.
Usage: python scene_patch.py <order.txt> <MM_DD from> <MM_DD to>"""
import io, os, re, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
D = os.path.dirname(HERE)
sys.path.insert(0, HERE)
order, lo, hi = sys.argv[1], sys.argv[2], sys.argv[3]
import importlib.util
spec = importlib.util.spec_from_file_location("sil", os.path.join(HERE, "scene_silences.py"))
seen = set()
rows = []
for l in io.open(order, encoding="utf-8"):
    m = re.match(r"^(\d\d_\d\d)\s+(\S+)\s+(\S+)\s+(.*)$", l.rstrip())
    if not m or not (lo <= m.group(1) <= hi): continue
    code = m.group(3)
    if code in seen: continue
    seen.add(code)
    rows.append((m.group(1), code, m.group(4).strip()))
sys.argv = ["x"]
sil = importlib.util.module_from_spec(spec)
src = io.open(os.path.join(HERE, "scene_silences.py"), encoding="utf-8").read().split("codes = ids or")[0]
exec(compile(src, "scene_silences", "exec"), sil.__dict__)
for date, code, state in rows:
    rec = os.path.join(D, "screenshots", "scenes", code, "lines.txt")
    f = os.path.join(D, "scenes", code + ".txt")
    if not os.path.exists(f) or not os.path.exists(rec):
        print(f"{date}\t{code}\t-\t-\t-\t{'no file' if not os.path.exists(f) else 'no recording'}"); continue
    n = sum(1 for l in io.open(rec, encoding="utf-8") if l.strip())
    d = sum(1 for l in io.open(f, encoding="utf-8") if l.strip() and not l.startswith("#"))
    s = sil.silences(code) or []
    print(f"{date}\t{code}\t{n}\t{d}\t{len(s)}\t{sum(x[2] for x in s):.0f}s")
