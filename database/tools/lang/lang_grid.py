"""One image of the same sprites in every language: rows = languages, columns = the sprite ids given, each scaled to a height.
Screen words (RE_FINDINGS §153). Usage: lang_grid.py <sheet dir relative to art/<CODE>/, e.g. diff/CAMP_DIFFICULT_P5_SELECT_LV> <ids> <out.png> [height=90] [langs]"""
import csv, os, sys
from PIL import Image, ImageDraw

# the renders: art/<CODE>/<sheet dir> from spd_extract.py / pak_spd_scan.py, one folder per language (SCREEN_ART, else the temp folder)
import tempfile
ART = os.environ.get("SCREEN_ART") or os.path.join(tempfile.gettempdir(), "p5r_screen_art")
rel, ids, out = sys.argv[1], [int(x) for x in sys.argv[2].split(",")], sys.argv[3]
height = int(sys.argv[4]) if len(sys.argv) > 4 else 90
langs = sys.argv[5].split(",") if len(sys.argv) > 5 else ["EN", "FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC"]
rows = []
for c in langs:
    d = os.path.join(ART, c, rel)
    if not os.path.isdir(d): rows.append((c, [])); continue
    sp = {int(r["id"]): r for r in csv.DictReader(open(os.path.join(d, "sprites.tsv"), encoding="utf-8"), delimiter="\t")}
    tex, crops = {}, []
    for i in ids:
        r = sp.get(i)
        if not r or int(r["w"]) == 0 or int(r["h"]) == 0: crops.append(None); continue
        if r["texture"] not in tex: tex[r["texture"]] = Image.open(os.path.join(d, r["texture"] + ".png")).convert("RGBA")
        x, y, w, h = (int(r[k]) for k in ("x", "y", "w", "h"))
        cr = tex[r["texture"]].crop((x, y, x + w, y + h))
        crops.append(cr.resize((max(1, w * height // h), height)))
    rows.append((c, crops))
width = max([sum((c.width if c else 40) + 12 for c in cs) for _, cs in rows] + [100]) + 50
img = Image.new("RGB", (width, (height + 14) * len(rows)), (70, 70, 70))
d = ImageDraw.Draw(img)
for j, (c, cs) in enumerate(rows):
    y = j * (height + 14) + 7
    d.text((4, y + height // 2), c, fill=(255, 210, 0))
    x = 50
    for cr in cs:
        if cr: img.paste(cr, (x, y), cr)
        x += (cr.width if cr else 40) + 12
if img.width > 2400: img = img.resize((2400, img.height * 2400 // img.width))
img.save(out)
print(out, img.size)
