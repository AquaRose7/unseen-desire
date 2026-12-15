# sheet.py <dir> <out.png> [cols=5] [width=360] [first] [last] — contact sheet of a burst folder's frames, labelled by name.
import os, sys
from PIL import Image, ImageDraw

d, out = sys.argv[1], sys.argv[2]
cols = int(sys.argv[3]) if len(sys.argv) > 3 else 5
w = int(sys.argv[4]) if len(sys.argv) > 4 else 360
names = sorted(n for n in os.listdir(d) if n.lower().endswith((".jpg", ".png")) and not n.startswith("tmp"))
if len(sys.argv) > 6: names = names[int(sys.argv[5]):int(sys.argv[6]) + 1]
tiles = []
for n in names:
    im = Image.open(os.path.join(d, n)).convert("RGB")
    h = int(im.size[1] * w / im.size[0])
    im = im.resize((w, h))
    ImageDraw.Draw(im).rectangle((0, 0, w, 14), fill=(0, 0, 0))
    ImageDraw.Draw(im).text((2, 1), n, fill=(255, 255, 0))
    tiles.append(im)
rows = (len(tiles) + cols - 1) // cols
h = tiles[0].size[1]
sheet = Image.new("RGB", (cols * w, rows * h))
for i, t in enumerate(tiles):
    sheet.paste(t, ((i % cols) * w, (i // cols) * h))
sheet.save(out)
print(out, len(tiles))
