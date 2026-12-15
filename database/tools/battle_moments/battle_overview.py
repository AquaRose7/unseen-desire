r"""One overview image per few cutscenes of a battle: a row each - five pictures across its play, labelled with the cutscene number, its
procedure and the lines its script shows with it (battle_moments.py's JSON) - to write the descriptions from.

  python -X utf8 battle_overview.py <moments json> [ROWS_PER_IMAGE]   -> screenshots\battle_live\<enc>_overview_<k>.jpg"""
import glob, json, os, sys
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(REPO, "database", "screenshots", "battle_live")


def main():
    d = json.load(open(sys.argv[1], encoding="utf-8"))
    per = int(sys.argv[2]) if len(sys.argv) > 2 else 6
    enc = d["encounter"]
    rows, seen = [], set()
    for m in d["moments"]:
        n = m["n"]
        if not isinstance(n, int) or n in seen:
            continue
        folder = os.path.join(OUT, f"{int(str(m['enc']), 0) if isinstance(m['enc'], str) else m['enc']:04X}_{n:03d}")
        files = sorted(glob.glob(os.path.join(folder, "*.png")))
        if not files:
            continue
        seen.add(n)
        lines = [f"{l['speaker']}: {l['text']}" if l["speaker"] else l["text"] for mm in d["moments"] if mm["n"] == n for l in mm["lines"]]
        rows.append((n, m["proc"], lines, files[: min(len(files), 16)]))
    w, h, cols = 300, 169, 5
    for k in range(0, len(rows), per):
        group = rows[k:k + per]
        img = Image.new("RGB", (cols * w, len(group) * (h + 34)), "black")
        dr = ImageDraw.Draw(img)
        for r, (n, proc, lines, files) in enumerate(group):
            y = r * (h + 34)
            label = f"#{n} {proc.replace('BTL_' + enc + '_', '')}: " + (" / ".join(dict.fromkeys(lines)) or "(no line)")
            dr.text((4, y + 2), label[:230], fill="yellow")
            dr.text((4, y + 17), label[230:460], fill="yellow")
            pick = [files[round(i * (len(files) - 1) / (cols - 1))] for i in range(cols)] if len(files) >= cols else files
            for c, f in enumerate(pick):
                img.paste(Image.open(f).convert("RGB").resize((w, h)), (c * w, y + 34))
        path = os.path.join(OUT, f"{enc}_overview_{k // per + 1}.jpg")
        img.save(path, quality=78)
        print(path)


if __name__ == "__main__":
    main()
