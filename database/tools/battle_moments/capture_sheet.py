r"""Overview images of a battle's CAPTURED cutscenes (battle_live.py capture), each row labelled with the lines its script shows with it,
to write a boss from in one pass.

  python -X utf8 capture_sheet.py <moments json> [ROWS_PER_IMAGE]   -> screenshots\battle_live\<script>_cap_<k>.jpg"""
import glob, json, os, sys
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "screenshots", "battle_live"))


def main():
    d = json.load(open(sys.argv[1], encoding="utf-8"))
    per = int(sys.argv[2]) if len(sys.argv) > 2 else 8
    script = d["encounter"]
    rows, seen = [], {}
    for m in d["moments"]:
        if not isinstance(m["n"], int) or not isinstance(m["enc"], int):
            continue
        base = f"{m['enc']:04X}_{m['n']:03d}"
        seen[base] = seen.get(base, 0) + 1
        folder = base if seen[base] == 1 else f"{base}_{seen[base]}"
        files = sorted(glob.glob(os.path.join(OUT, folder, "*.png")))
        if not files:
            continue
        lines = " / ".join((l["speaker"] + ": " if l["speaker"] else "") + l["text"] for l in m["lines"] if l["text"].isascii())
        rows.append((folder, m["proc"], lines or "(no line)", files))
    w, h, cols = 300, 169, 5
    for k in range(0, len(rows), per):
        group = rows[k:k + per]
        img = Image.new("RGB", (cols * w, len(group) * (h + 30)), "black")
        dr = ImageDraw.Draw(img)
        for r, (folder, proc, lines, files) in enumerate(group):
            y = r * (h + 30)
            label = f"{folder} {proc}: {lines}"
            dr.text((4, y + 2), label[:240], fill="yellow")
            dr.text((4, y + 15), label[240:480], fill="yellow")
            pick = [files[round(i * (len(files) - 1) / (cols - 1))] for i in range(cols)] if len(files) >= cols else files
            for c, f in enumerate(pick):
                img.paste(Image.open(f).convert("RGB").resize((w, h)), (c * w, y + 30))
        path = os.path.join(OUT, f"{script}_cap_{k // per + 1}.jpg")
        img.save(path, quality=76)
        print(path)


if __name__ == "__main__":
    main()
