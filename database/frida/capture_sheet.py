#!/usr/bin/env python3
"""Contact sheets of a battle_capture.py folder: 16 pictures per sheet (4 x 4), each labelled with its time.
  python capture_sheet.py FOLDER [FROM_S] [TO_S] [EVERY=1]"""
import glob, os, sys
from PIL import Image, ImageDraw

folder = sys.argv[1]
lo = float(sys.argv[2]) if len(sys.argv) > 2 else 0.0
hi = float(sys.argv[3]) if len(sys.argv) > 3 else 1e9
every = int(sys.argv[4]) if len(sys.argv) > 4 else 1
pics = sorted(p for p in glob.glob(os.path.join(folder, "t*.jpg")) if lo <= float(os.path.basename(p)[1:-4]) <= hi)[::every]
for s in range(0, len(pics), 16):
    batch = pics[s:s + 16]
    w, h = 480, 270
    sheet = Image.new("RGB", (w * 4, h * ((len(batch) + 3) // 4)))
    for i, p in enumerate(batch):
        im = Image.open(p).resize((w, h))
        ImageDraw.Draw(im).text((6, 4), os.path.basename(p)[1:-4] + " s", fill=(0, 255, 255))
        sheet.paste(im, ((i % 4) * w, (i // 4) * h))
    out = os.path.join(folder, f"sheet_{s // 16:02d}.jpg")
    sheet.save(out, quality=80)
    print(out)
