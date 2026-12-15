# movie_frames.py <out_dir> <burst_dir> <watch_txt> [<burst_dir> <watch_txt> ...]
# Labels burst frames (NNN_<wall ms>_<phase>.jpg) with the MOVIE time read from movie_watch.py's trace (same start moment),
# copies them to <out_dir>/m<mmm.s>.jpg (one per 1.5 s of movie time at most) and makes 4 x 4 sheets labelled m:ss.s.
import os, re, shutil, sys
from PIL import Image, ImageDraw

out = sys.argv[1]
os.makedirs(out, exist_ok=True)
pairs = list(zip(sys.argv[2::2], sys.argv[3::2]))
frames = []
for bdir, watch in pairs:
    pts = []
    for line in open(watch, encoding="utf-8"):
        m = re.match(r"\s*(\d+) ms\s+task yes .*= +([\d.]+) s", line)
        if m and float(m.group(2)) < 100000: pts.append((int(m.group(1)), float(m.group(2))))
    if not pts: continue
    for n in sorted(os.listdir(bdir)):
        m = re.match(r"\d+_(\d+)_", n)
        if not m: continue
        ms = int(m.group(1)) + int(os.environ.get("BURST_OFFSET_MS", "0"))
        if ms < pts[0][0] or ms > pts[-1][0]: continue
        for (a, ta), (b, tb) in zip(pts, pts[1:]):
            if a <= ms <= b:
                t = ta + (tb - ta) * (ms - a) / (b - a) if b > a else ta
                frames.append((t, os.path.join(bdir, n)))
                break
frames.sort()
kept, last = [], -9
for t, p in frames:
    if t - last >= 1.5:
        kept.append((t, p)); last = t
tiles = []
for t, p in kept:
    im = Image.open(p).convert("RGB").resize((480, 270))
    label = f"{int(t // 60)}:{t % 60:04.1f}"
    d = ImageDraw.Draw(im); d.rectangle((0, 0, 70, 16), fill=(0, 0, 0)); d.text((3, 2), label, fill=(255, 255, 0))
    tiles.append(im)
for s in range(0, len(tiles), 16):
    sheet = Image.new("RGB", (4 * 480, 4 * 270))
    for i, im in enumerate(tiles[s:s + 16]):
        sheet.paste(im, ((i % 4) * 480, (i // 4) * 270))
    sheet.save(os.path.join(out, f"sheet_{s // 16 + 1:02d}.png"))
print(len(frames), "frames,", len(kept), "kept,", (len(tiles) + 15) // 16, "sheets; movie time", f"{kept[0][0]:.1f}-{kept[-1][0]:.1f} s" if kept else "-")
