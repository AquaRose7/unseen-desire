r"""Rows of pictures from a recorded fight (battle_live.py record): one row per time span, COLS pictures spread across it, labelled.

  python -X utf8 record_sheet.py <record folder> <out.jpg> "LABEL@START_MS-END_MS" ...   (each span in the record's own milliseconds)"""
import glob, os, sys
from PIL import Image, ImageDraw


def main():
    folder, out, spans = sys.argv[1], sys.argv[2], sys.argv[3:]
    shots = sorted((int(os.path.basename(f)[:-4]), f) for f in glob.glob(os.path.join(folder, "*.jpg")))
    w, h, cols = 300, 169, 6
    img = Image.new("RGB", (cols * w, len(spans) * (h + 16)), "black")
    dr = ImageDraw.Draw(img)
    for r, span in enumerate(spans):
        label, _, rng = span.rpartition("@")
        a, b = (int(x) for x in rng.split("-"))
        inside = [f for ms, f in shots if a <= ms <= b]
        y = r * (h + 16)
        dr.text((4, y + 2), f"{label}  {a / 1000:.1f}-{b / 1000:.1f} s  ({len(inside)} pictures)", fill="yellow")
        if not inside:
            continue
        pick = [inside[round(i * (len(inside) - 1) / (cols - 1))] for i in range(cols)] if len(inside) >= cols else inside
        for c, f in enumerate(pick):
            img.paste(Image.open(f).convert("RGB").resize((w, h)), (c * w, y + 16))
    img.save(out, quality=80)
    print(out)


if __name__ == "__main__":
    main()
