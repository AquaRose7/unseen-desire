"""Pages of the SILENT animations of several scenes (scene_review.py --silent first writes each scene's silent.json): each tile labelled
with its scene, time and the line before; 12 tiles a page, written as <out>_N.jpg. Usage: python scene_silent_sheet.py <out.jpg> <id> ..."""
import json, os, sys, textwrap
from PIL import Image, ImageDraw, ImageFont
D = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TW, TH, TXT, COLS, PER = 400, 227, 70, 3, 12
FONT = ImageFont.truetype(r"C:\Windows\Fonts\arial.ttf", 14)
out, codes = sys.argv[1], sys.argv[2:]
tiles = []
for c in codes:
    rd = os.path.join(D, "screenshots", "scenes", c)
    for fr, label in json.load(open(os.path.join(rd, "silent.json"), encoding="utf-8")):
        f = next((x for x in (f"f{fr:05d}.jpg", f"f{fr:05d}_line.jpg") if os.path.exists(os.path.join(rd, x))), None)
        if f: tiles.append((os.path.join(rd, f), f"{c} {label}"))
for page in range(0, max(1, len(tiles)), PER):
    chunk = tiles[page:page + PER]
    rows = (len(chunk) + COLS - 1) // COLS
    sheet = Image.new("RGB", (COLS * TW, max(1, rows) * (TH + TXT)), (20, 20, 20))
    d = ImageDraw.Draw(sheet)
    for n, (f, label) in enumerate(chunk):
        x, y = (n % COLS) * TW, (n // COLS) * (TH + TXT)
        sheet.paste(Image.open(f).convert("RGB").resize((TW, TH)), (x, y))
        d.rectangle((x, y + TH, x + TW, y + TH + TXT), fill=(245, 245, 235))
        d.text((x + 4, y + TH + 2), "\n".join(textwrap.wrap(f"[{page + n + 1}] {label}", 54)[:4]), fill=(0, 0, 0), font=FONT)
    sheet.save(out.replace(".jpg", f"_{page // PER}.jpg"), quality=85)
print(len(tiles), "tiles in", (len(tiles) + PER - 1) // PER, "pages")
