"""SCENE ENDINGS (2026-11-27): the game's gray transition picture (one teal hue, low saturation; bright = a crowded train car,
dark = people walking) found after a scene's last line. Scenes whose recording ENDS on the game's gray transition picture (crowded train car / people walking) after the last line,
with no gray-picture cue in the scene file. Writes end_trans.tsv (code, kind, frame, path) and a verification sheet."""
import glob, os, re, sys
import numpy as np
from PIL import Image, ImageDraw
D = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database"
S = os.environ.get("TEMP", ".")
os.makedirs(os.path.join(S, "shots"), exist_ok=True)


def feat(p):
    im = Image.open(p).convert("RGB"); W, H = im.size
    c = np.asarray(im.crop((int(W * .12), int(H * .15), int(W * .97), int(H * .88))).convert("HSV").resize((96, 48))).reshape(-1, 3).astype(float)
    h, s, v = c[:, 0], c[:, 1], c[:, 2]
    m = s > 12
    if m.sum() < 200: return None
    hs = h[m] * 2 * np.pi / 255
    R = np.hypot(np.cos(hs).mean(), np.sin(hs).mean())
    hm = np.degrees(np.arctan2(np.sin(hs).mean(), np.cos(hs).mean())) % 360
    return R, hm, s.mean(), v.mean(), s.std()


def is_trans(f):
    return f and f[0] >= 0.78 and 95 <= f[1] <= 135 and f[4] < 33 and f[2] < 60


rows = []
for dd in sorted(glob.glob(os.path.join(D, "screenshots", "scenes", "E*"))):
    code = os.path.basename(dd)
    sf = os.path.join(D, "scenes", code + ".txt")
    lf = os.path.join(dd, "lines.txt")
    if not os.path.exists(sf) or not os.path.exists(lf): continue
    lines = [l.rstrip("\n").split("\t") for l in open(lf, encoding="utf-8") if l.count("\t") >= 2]
    if not lines: continue
    last = max(int(l[0]) for l in lines)
    txt = open(sf, encoding="utf-8").read()
    tail = [p for p in sorted(glob.glob(os.path.join(dd, "f*.jpg"))) if int(re.match(r"f(\d+)", os.path.basename(p)).group(1)) > last]
    hit = None
    for p in tail:
        f = feat(p)
        if is_trans(f): hit = (p, "train" if f[3] > 72 else "walk" if f[3] < 62 else "?", f); break
    if not hit: continue
    has = "gray picture" in txt.lower() or "gray flash" in txt.lower()
    rows.append((code, hit[1], os.path.basename(hit[0]), has, hit[0]))
open(os.path.join(S, "end_trans.tsv"), "w", encoding="utf-8").write(
    "\n".join(f"{c}\t{k}\t{fr}\t{h}\t{p}" for c, k, fr, h, p in rows))
need = [r for r in rows if not r[3]]
print(len(rows), "end on a transition;", len(need), "without a gray-picture cue;", sum(1 for r in need if r[1] == "?"), "unclassified")
cw, ch, cols = 320, 180, 6
for k in range(0, len(need), 36):
    chunk = need[k:k + 36]
    sheet = Image.new("RGB", (cw * cols, (ch + 16) * ((len(chunk) + cols - 1) // cols)), "black")
    dr = ImageDraw.Draw(sheet)
    for i, (c, kind, fr, h, p) in enumerate(chunk):
        x, y = (i % cols) * cw, (i // cols) * (ch + 16)
        sheet.paste(Image.open(p).convert("RGB").resize((cw, ch)), (x, y + 16))
        dr.text((x + 3, y + 2), f"{c} {kind}", fill="yellow")
    sheet.save(os.path.join(S, "shots", f"endtrans_{k // 36:02d}.jpg"), quality=80)
