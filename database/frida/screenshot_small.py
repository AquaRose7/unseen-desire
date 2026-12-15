#!/usr/bin/env python3
"""screenshot.py + a SMALL copy for reading (a full 2562x1453 frame costs far more to look at).
  python screenshot_small.py <label> [x0,y0,x1,y1]   -> prints the path of <NNN_label>_s.png
The optional box crops the full frame first (original pixels). Added 2026-09-27."""
import sys, subprocess, re
from PIL import Image
D = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database"
out = subprocess.run([sys.executable, D + r"\frida\screenshot.py", sys.argv[1]], capture_output=True, text=True).stdout
path = out.strip().splitlines()[-1].split("  (")[0]
im = Image.open(path)
box = tuple(int(v) for v in sys.argv[2].split(",")) if len(sys.argv) > 2 else None
if box: im = im.crop(box)
im.thumbnail((1100, 1100))
small = path.replace(".png", "_s.png"); im.save(small); print(small)
