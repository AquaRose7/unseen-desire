import sys
from PIL import Image, ImageDraw
W = sys.argv[1]; kind = sys.argv[2]; words = sys.argv[3].split(","); out = sys.argv[4]
langs = ["EN","FR","IT","DE","ES","JP","KR","SC","TC"]
H = 70; CW = 260
img = Image.new("RGB", (40 + CW * len(words), 20 + H * len(langs)), (60, 60, 60)); d = ImageDraw.Draw(img)
for j, w in enumerate(words): d.text((40 + j * CW, 2), w, fill=(255, 210, 0))
for i, c in enumerate(langs):
    d.text((2, 20 + i * H + 25), c, fill=(255, 210, 0))
    for j, w in enumerate(words):
        try: im = Image.open(f"{W}/{c}_{kind}_{w}_front.png").convert("RGB")
        except Exception: continue
        b = im.getbbox()
        if b: im = im.crop(b)
        im.thumbnail((CW - 10, H - 6))
        img.paste(im, (40 + j * CW, 20 + i * H))
img.save(out); print(img.size)
