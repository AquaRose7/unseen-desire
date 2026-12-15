r"""One picture sheet per skill from the skill recordings (2026-11-30): in each kept recording (battle_live\<folder>, its lines in
<folder>.txt as "ms<TAB>text"), the FIRST "Joker used <skill>." gives the moment; the sheet holds the pictures from 1.5 s before it
to 9 s after (12 of them, 3 a row), as <out dir>\<skill id>_<name>.jpg.
  python -X utf8 skill_sheets.py <out dir> <folder> [<folder> ...]"""
import os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import encounters as e                       # noqa: E402
from special_skills import names             # noqa: E402
from skill_jobs import SKILLS                # noqa: E402

LIVE = os.path.abspath(os.path.join(HERE, r"..\..\screenshots\battle_live"))


def grid(folder, dst, start, end, label, n=12, w=600):
    """n pictures spread over start - end (ms, the picture file names), 3 a row, each labelled with its time."""
    from PIL import Image, ImageDraw
    import glob
    shots = sorted((int(os.path.basename(f)[:7]), f) for f in glob.glob(os.path.join(folder, "*.jpg"))
                   if os.path.basename(f)[:7].isdigit())
    shots = [(ms, f) for ms, f in shots if start <= ms <= end]
    if not shots:
        return
    pick = [shots[round(i * (len(shots) - 1) / max(1, n - 1))] for i in range(min(n, len(shots)))]
    h = round(w * 9 / 16)
    page = Image.new("RGB", (3 * w, ((len(pick) + 2) // 3) * h + 24), "black")
    d = ImageDraw.Draw(page)
    d.text((6, 4), f"{label}  {start / 1000:.1f} - {end / 1000:.1f} s", fill="yellow")
    for i, (ms, f) in enumerate(pick):
        im = Image.open(f).convert("RGB").resize((w, h))
        page.paste(im, ((i % 3) * w, 24 + (i // 3) * h))
        d.text(((i % 3) * w + 6, 26 + (i // 3) * h), f"{ms / 1000:.1f}", fill="yellow")
    page.save(dst, quality=82)


def main():
    out, folders = sys.argv[1], sys.argv[2:]
    os.makedirs(out, exist_ok=True)
    sk = names(e.sections(open(os.path.join(e.EX, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read()), 1)
    by_name = {sk[s].rstrip("!"): s for s in SKILLS}
    done = set()
    for folder in folders:
        lines = open(os.path.join(LIVE, folder + ".txt"), encoding="utf-8").read().splitlines()
        for l in lines:
            ms, _, text = l.partition("\t")
            m = re.match(r"^Joker used (.+?)[.!](?:\s|$)", text)
            if not m or m.group(1) not in by_name or by_name[m.group(1)] in done:
                continue
            sid, t = by_name[m.group(1)], int(ms)
            name = re.sub(r"[^A-Za-z0-9]+", "_", m.group(1))
            dst = os.path.join(out, f"{sid}_{name}.jpg")
            grid(os.path.join(LIVE, folder), dst, max(0, t - 2000), t + 9000, m.group(1))
            done.add(sid)
            print(sid, m.group(1), "->", os.path.basename(dst), "from", folder)
    missing = [f"{s} {sk[s]}" for s in SKILLS if s not in done]
    print(len(done), "sheets;", len(missing), "not cast:", ", ".join(missing))


if __name__ == "__main__":
    main()
