"""Screen words (RE_FINDINGS §153): the Confidant poem's line pictures of one language, stacked with their file names: poem_sheet.py <CODE> <RANKUP|MAX|GAMEOVER> <out.png> [width]"""
import glob, os, sys
from PIL import Image, ImageDraw

code, kind, out = sys.argv[1], sys.argv[2], sys.argv[3]
width = int(sys.argv[4]) if len(sys.argv) > 4 else 1400
files = sorted(glob.glob(fr"D:\P5R_Extracted\{code}\COMMUNITY\EVENT\POEM\{kind}\*_MINCHOU.DDS"))
ims = []
for f in files:
    im = Image.open(f).convert("RGBA")
    bg = Image.new("RGBA", im.size, (40, 40, 40, 255)); bg.alpha_composite(im)
    box = im.getchannel("A").point(lambda v: 255 if v > 40 else 0).getbbox()
    im = bg.crop(box) if box else bg
    scale = min(1.0, (width - 160) / im.width)
    im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))))
    ims.append((os.path.basename(f).replace("_MINCHOU.DDS", "").replace("COOPE_", ""), im))
H = sum(i.height + 10 for _, i in ims)
sheet = Image.new("RGB", (width, H), (40, 40, 40))
d = ImageDraw.Draw(sheet)
y = 0
for name, im in ims:
    d.text((2, y + im.height // 2), name, fill=(255, 210, 0))
    sheet.paste(im, (150, y), im)
    y += im.height + 10
sheet.save(out)
print(out, sheet.size, len(ims))
