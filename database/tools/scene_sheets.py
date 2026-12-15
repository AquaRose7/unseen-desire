#!/usr/bin/env python3
"""Contact sheets of one recorded in-engine scene (frida\\scene_capture.py → database\\screenshots\\scenes\\E104_001\\):
its pictures in frame order, each labelled with the scene's OWN time (frame / 30 — the clock the description player uses,
RE_FINDINGS §80) and "LINE" where a line of dialogue appeared; 4 x 4 per sheet, written beside the pictures as sheet_NN.jpg.
Prints the scene's lines with their times. Usage: python scene_sheets.py E104_001 [E105_001 …] [--every=N]"""
import glob, os, re, sys
sys.stdout.reconfigure(encoding="utf-8", errors="replace")
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "screenshots", "scenes")
every = next((int(a.split("=")[1]) for a in sys.argv if a.startswith("--every=")), 1)


def stamp(frame):
    s = frame / 30
    return "%d:%04.1f" % (s // 60, s % 60)


for code in [a for a in sys.argv[1:] if not a.startswith("--")]:
    d = os.path.join(ROOT, code)
    shots = []
    for p in glob.glob(os.path.join(d, "f*.jpg")):
        m = re.match(r"f(\d+)(_line)?\.jpg$", os.path.basename(p))
        if m: shots.append((int(m.group(1)), bool(m.group(2)), p))
    shots.sort()
    shots = [s for i, s in enumerate(shots) if s[1] or i % every == 0]
    for old in glob.glob(os.path.join(d, "sheet_*.jpg")): os.remove(old)
    cell_w, per = 480, 16
    for k in range(0, len(shots), per):
        chunk = shots[k:k + per]
        ims = []
        for frame, line, p in chunk:
            im = Image.open(p).convert("RGB")
            im = im.resize((cell_w, cell_w * im.height // im.width))
            dr = ImageDraw.Draw(im)
            label = stamp(frame) + (" LINE" if line else "")
            dr.rectangle([0, 0, 8 + 7 * len(label), 16], fill=(0, 0, 0))
            dr.text((4, 2), label, fill=(255, 255, 0) if not line else (0, 255, 255))
            ims.append(im)
        h = ims[0].height
        sheet = Image.new("RGB", (4 * cell_w, ((len(ims) + 3) // 4) * h))
        for i, im in enumerate(ims): sheet.paste(im, ((i % 4) * cell_w, (i // 4) * h))
        sheet.save(os.path.join(d, "sheet_%02d.jpg" % (k // per)), quality=80)
    print("%s: %d pictures, %d sheets" % (code, len(shots), (len(shots) + per - 1) // per))
    lp = os.path.join(d, "lines.txt")
    if os.path.exists(lp):
        for row in open(lp, encoding="utf-8"):
            fr, sp, tx = row.rstrip("\n").split("\t", 2)
            print("  %s  %s: %s" % (stamp(int(fr)), sp, tx))
