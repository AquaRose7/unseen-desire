"""SCENE SHOTS (2026-11-27, the scene refinement): sheets of a recorded scene that keep only the pictures that DIFFER above the
dialogue box (camera cuts, people moving) - one look per shot instead of every line. Shot sheets of a recorded scene: only the pictures that DIFFER from the last one kept (camera cuts, people moving), each
labelled with its time and the dialogue line it sits at. 3 x 3 per sheet, 640 px cells.
python shot_sheets.py <scene> [--diff=14] [--out=<dir>]"""
import glob, os, re, sys
sys.stdout.reconfigure(encoding="utf-8", errors="replace")
from PIL import Image, ImageDraw, ImageChops, ImageStat

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\screenshots\scenes"
code = sys.argv[1]
thr = float(next((a.split("=")[1] for a in sys.argv if a.startswith("--diff=")), 14))
out = next((a.split("=", 1)[1] for a in sys.argv if a.startswith("--out=")), os.path.join(os.environ.get("TEMP", "."), "scene_shots", code))
os.makedirs(out, exist_ok=True)
for old in glob.glob(os.path.join(out, "*.jpg")): os.remove(old)
d = os.path.join(ROOT, code)
lines = {}
for ln in open(os.path.join(d, "lines.txt"), encoding="utf-8"):
    p = ln.rstrip("\n").split("\t")
    if len(p) >= 3: lines.setdefault(int(p[0]), []).append((p[1], p[2]))
shots = []
for p in glob.glob(os.path.join(d, "f*.jpg")):
    m = re.match(r"f(\d+)(_line)?\.jpg$", os.path.basename(p))
    if m: shots.append((int(m.group(1)), 1 if m.group(2) else 0, p))
shots.sort()
kept, last = [], None
for fr, isline, p in shots:
    im0 = Image.open(p).convert("L"); im = im0.crop((0, 0, im0.width, int(im0.height * 0.62))).resize((64, 24))   # above the dialogue box
    if last is None or ImageStat.Stat(ImageChops.difference(im, last)).mean[0] > thr:
        kept.append((fr, p)); last = im
def label(fr):
    ks = [k for k in lines if k <= fr]
    if not ks: return "(before the first line)"
    k = max(ks); sp, tx = lines[k][-1]
    return f"{sp}: {tx}"[:(52 if small else 70)]
small = "--small" in sys.argv   # 12 smaller pictures a sheet (4 x 3, 480 px): a whole-year pass
cw, ch, per, cols = (480, 270, 12, 4) if small else (640, 360, 9, 3)
for k in range(0, len(kept), per):
    chunk = kept[k:k + per]
    sheet = Image.new("RGB", (cw * cols, (ch + 40) * ((len(chunk) + cols - 1) // cols)), "black")
    dr = ImageDraw.Draw(sheet)
    for i, (fr, p) in enumerate(chunk):
        x, y = (i % cols) * cw, (i // cols) * (ch + 40)
        sheet.paste(Image.open(p).convert("RGB").resize((cw, ch)), (x, y + 40))
        dr.text((x + 4, y + 2), f"{fr/30:5.1f}s f{fr}", fill="yellow")
        dr.text((x + 4, y + 20), label(fr), fill="white")
    sheet.save(os.path.join(out, f"s{k // per:02d}.jpg"), quality=85)
print(code, len(shots), "pictures ->", len(kept), "kept,", (len(kept) + per - 1) // per, "sheets in", out)
