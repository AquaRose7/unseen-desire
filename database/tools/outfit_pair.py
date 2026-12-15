# -*- coding: utf-8 -*-
"""AN OUTFIT'S PICTURES side by side (2026-12-13): a portrait (BASE\BUSTUP\Bccc_g00_oo.BIN) and a model's body textures (BASE\MODEL\
CHARACTER\00mm\C00mm_nnn_00.GMD) -> <out>/<name>.png. The texture is the outfit's own color; a recorded frame shows it under the scene's
light (the beach grayed Makoto's white swimsuit). python outfit_pair.py <name> <portrait.BIN> <model.GMD> [<out dir>]"""
import io, os, re, sys
from PIL import Image

OUT = sys.argv[4] if len(sys.argv) > 4 else os.path.join(os.environ.get("TEMP", "."), "outfit_pairs")
os.makedirs(OUT, exist_ok=True)


def images(path):
    d = open(path, "rb").read()
    found = []
    for m in re.finditer(rb"DDS \x7c\x00\x00\x00", d):
        pre = d[max(0, m.start() - 80):m.start()]
        names = re.findall(rb"[\w\-]{4,}\.(?:dds|DDS)", pre)
        try:
            im = Image.open(io.BytesIO(d[m.start():])); im.load()
            found.append((names[-1].decode() if names else "?", im.convert("RGBA")))
        except Exception:
            pass
    return found


def fit(im, h):
    return im.resize((max(1, int(im.width * h / im.height)), h), Image.LANCZOS)


name, portrait, model = sys.argv[1], sys.argv[2], sys.argv[3]
ps = images(portrait)
ms = [(n, im) for n, im in images(model) if "body" in n and "shadow" not in n] or images(model)[-1:]
tiles = [fit(ps[0][1], 520)] if ps else []
tiles += [fit(im, 520) for _, im in ms[:2]]
sheet = Image.new("RGBA", (sum(t.width for t in tiles) + 10 * len(tiles), 520), (40, 40, 40, 255))
x = 0
for t in tiles:
    sheet.paste(t, (x, 0), t); x += t.width + 10
sheet.convert("RGB").save(os.path.join(OUT, name + ".png"))
print(name, [n for n, _ in ps[:1]], [n for n, _ in ms[:2]])
