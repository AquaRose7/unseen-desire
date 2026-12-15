# Render a walktest WT_DUMP file: each cell coloured by its room (grey = passage), doors red, stairs spots blue; north up.
# usage: python render_rooms.py dump.txt out.png [ymin ymax]
import sys, random
from PIL import Image, ImageDraw

cells, doors, stairs = [], [], []
for line in open(sys.argv[1]):
    p = line.split()
    if p[0] == "D": doors.append((float(p[1]), float(p[2])))
    elif p[0] == "S": stairs.append((float(p[1]), float(p[2])))
    else: cells.append((float(p[0]), float(p[1]), float(p[2]), int(p[3])))
if len(sys.argv) > 4:
    lo, hi = float(sys.argv[3]), float(sys.argv[4])
    cells = [c for c in cells if lo <= c[2] <= hi]
x0 = min(c[0] for c in cells) - 200; x1 = max(c[0] for c in cells) + 200
z0 = min(c[1] for c in cells) - 200; z1 = max(c[1] for c in cells) + 200
scale = 0.1  # px per cm (20 cm cell = 2 px)
W, H = int((x1 - x0) * scale) + 1, int((z1 - z0) * scale) + 1
img = Image.new("RGB", (W, H), (0, 0, 0))
d = ImageDraw.Draw(img)
random.seed(3)
col = {}
def colour(r):
    if r < 0: return (110, 110, 110)
    if r not in col: col[r] = (random.randint(60, 255), random.randint(60, 255), random.randint(60, 255))
    return col[r]
for x, z, y, r in cells:
    px, pz = (x - x0) * scale, (z - z0) * scale   # north = -Z = up
    d.rectangle([px - 1, pz - 1, px + 1, pz + 1], fill=colour(r))
for x, z in doors:
    if x0 <= x <= x1 and z0 <= z <= z1:
        px, pz = (x - x0) * scale, (z - z0) * scale; d.ellipse([px - 6, pz - 6, px + 6, pz + 6], outline=(255, 0, 0), width=3)
for x, z in stairs:
    if x0 <= x <= x1 and z0 <= z <= z1:
        px, pz = (x - x0) * scale, (z - z0) * scale; d.rectangle([px - 5, pz - 5, px + 5, pz + 5], outline=(0, 120, 255), width=3)
# room ids at their centres
sums = {}
for x, z, y, r in cells:
    if r >= 0: s = sums.setdefault(r, [0, 0, 0]); s[0] += x; s[1] += z; s[2] += 1
for r, (sx, sz, n) in sums.items():
    d.text(((sx / n - x0) * scale, (sz / n - z0) * scale), str(r), fill=(0, 0, 0))
img.save(sys.argv[2])
print(W, H, "x", x0, x1, "z", z0, z1)
