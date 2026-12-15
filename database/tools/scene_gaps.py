"""SCENE GAPS (2026-11-27, the scene refinement): which scenes have the most camera cuts for their description lines - where a
refinement pays most. Order file: scene_order.py's output saved to a file. Rank scenes by camera cuts (pictures that differ above the dialogue box) against their description lines.
python cut_rank.py <order_all.txt> <from MM_DD> [out.tsv]"""
import glob, os, re, sys
from PIL import Image, ImageChops, ImageStat
R = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database"
order, start = sys.argv[1], sys.argv[2]
out = sys.argv[3] if len(sys.argv) > 3 else None
seen, rows, on = set(), [], False
for line in open(order, encoding="utf-8"):
    m = re.match(r"(\d\d_\d\d) (\S+)\s+(E\d+_\d+)\s", line)
    if not m: continue
    d, slot, code = m.groups()
    if d == start: on = True
    if not on or code in seen: continue
    seen.add(code)
    f = os.path.join(R, "scenes", code + ".txt"); dd = os.path.join(R, "screenshots", "scenes", code)
    if not os.path.exists(f) or not os.path.isdir(dd): continue
    t = open(f, encoding="utf-8").read().splitlines()
    desc = sum(1 for l in t if not l.startswith("#") and ("=>" in l or re.match(r"\d+:\d", l)))
    lf = os.path.join(dd, "lines.txt"); n = sum(1 for _ in open(lf, encoding="utf-8")) if os.path.exists(lf) else 0
    shots = sorted(glob.glob(os.path.join(dd, "f*.jpg")))
    kept, last = 0, None
    for p in shots:
        try:
            im0 = Image.open(p).convert("L")
        except Exception:
            continue
        im = im0.crop((0, 0, im0.width, int(im0.height * 0.62))).resize((64, 24))
        if last is None or ImageStat.Stat(ImageChops.difference(im, last)).mean[0] > 16:
            kept += 1; last = im
    rows.append((d, code, desc, n, kept))
rows.sort(key=lambda r: -(r[4] - 2 * r[2]))
lines = [f"{d}\t{c}\tdesc {de}\tlines {n}\tcuts {k}\tgap {k - 2 * de}" for d, c, de, n, k in rows]
if out: open(out, "w", encoding="utf-8").write("\n".join(lines))
print("\n".join(lines[:60]))
