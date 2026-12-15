"""Every embedded texture of the given field-003 object models on one labelled sheet: obj_tex_sheet.py <out.png> 071 139 ..."""
import io, re, sys
from PIL import Image, ImageDraw

out, models = sys.argv[1], sys.argv[2:]
tiles = []
for m in models:
    b = open(f"D:/P5R_Extracted/BASE/MODEL/FIELD_TEX/OBJECT/M003_{m}.GMD", "rb").read()
    for nm in re.finditer(rb"[A-Za-z0-9_\-]{3,}\.(?:dds|DDS)", b):
        name = nm.group().decode()
        if re.search(r"_sh\.|shadow|_sp\.", name):
            continue
        at = b.find(b"DDS ", nm.end(), nm.end() + 64)
        if at < 0:
            continue
        try:
            img = Image.open(io.BytesIO(b[at:at + 32 * 1024 * 1024])); img.load()
        except Exception:
            continue
        tiles.append((f"{m} {name.replace('f003_002_', '')}", img.convert("RGB").resize((256, 256))))
cols = 5
rows = (len(tiles) + cols - 1) // cols
sheet = Image.new("RGB", (cols * 260, rows * 276), "white")
d = ImageDraw.Draw(sheet)
for i, (label, img) in enumerate(tiles):
    x, y = (i % cols) * 260, (i // cols) * 276
    sheet.paste(img, (x + 2, y + 18)); d.text((x + 4, y + 3), label[:40], fill="black")
sheet.save(out)
print(out, len(tiles))
