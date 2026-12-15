r"""A recorded fight CUT AT EVERY LINE, to write a boss's moments in one pass (Haru, 2026-11-29: "we took so long to write one boss, can't
we do something to make it faster"): battle_live.py record leaves <name>\<ms>.jpg pictures and <name>.txt (<ms><TAB>each line said).
Each line that tells something (a speaker's line, a skill's banner, a game message) becomes a row: the line, then COLS pictures from
it to the next such line (at most MAX_MS) - a gap of several seconds with no line is a cutscene or an animation playing on its own,
and gets a row of its own. The turn, damage and guard lines of the mod are left out.

  python -X utf8 record_moments.py <record folder> [ROWS_PER_IMAGE] [--msg <decompiled>/<script>.msg]  -> <folder>_auto_<k>.jpg, <folder>_auto.txt (row -> line)"""
import glob, os, re, sys
from PIL import Image, ImageDraw

NOISE = re.compile(r"('s turn\.|took [\d, and]+ damage|^\w+ attacks\.$|^Guard\??$|percent, \d+ of \d+|^Missed|recovered \d+ HP|"
                   r"^(Joker|Skull|Mona|Panther|Fox|Queen|Oracle|Noir|Crow|Violet), 1 More|Space or Enter|, level \d+, HP)")
MAX_MS, SILENCE_MS, COLS = 9000, 6000, 6


BANNER = re.compile(r"^[A-Z][\w'!\- ]{2,40}\.(\s|$)")      # a skill's banner said without its user ("Libido Boost.")


def rows_of(timeline, script_lines=None):
    """A row for each telling line said the FIRST time (a skill used again is the same animation), spanning to the next telling line;
    and a "(no line)" row wherever NOTHING at all was said for SILENCE_MS (a cutscene or an animation playing on its own). With the
    battle's own lines (its .msg texts), a line is telling only when it is one of them, or a skill's banner."""
    every = []
    for raw in open(timeline, encoding="utf-8").read().splitlines():
        ms, _, text = raw.partition("\t")
        if ms.isdigit() and text:
            noise = bool(NOISE.search(text))
            if script_lines is not None and not noise:
                said = text.split(": ", 1)[-1]
                noise = not (" used " in text or BANNER.match(text) and ":" not in text
                             or any(said[:40] in s or s[:40] in said for s in script_lines))
            every.append((int(ms), text, noise))
    telling = [(ms, t) for ms, t, noise in every if not noise]
    rows, seen = [], set()
    for i, (ms, text) in enumerate(telling):
        end = telling[i + 1][0] if i + 1 < len(telling) else ms + MAX_MS
        key = re.sub(r"\.\s.*$", ".", text) if " used " in text else text        # a banner without its look
        if key not in seen:
            seen.add(key)
            rows.append((ms, min(end, ms + MAX_MS), text))
    for (a, _, _), (b, _, _) in zip(every, every[1:]):
        if b - a > SILENCE_MS:
            rows.append((a + 1500, min(b, a + 1500 + MAX_MS), "(no line)"))
    return sorted(rows)


def main():
    a = sys.argv[1:]
    folder = a[0].rstrip("\\/")
    per = int(a[1]) if len(a) > 1 and a[1].isdigit() else 8
    script_lines = None
    if "--msg" in a:                                   # the battle's own lines: <decompiled>\<script>.msg
        sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "field_moments"))
        from moments import read_msgs
        script_lines = [t for _, t in read_msgs(a[a.index("--msg") + 1]).values() if t]
    shots = sorted((int(os.path.basename(f)[:-4]), f) for f in glob.glob(os.path.join(folder, "*.jpg")))
    rows = rows_of(folder + ".txt", script_lines)
    w, h = 300, 169
    index = []
    for k in range(0, len(rows), per):
        group = rows[k:k + per]
        img = Image.new("RGB", (COLS * w, len(group) * (h + 30)), "black")
        dr = ImageDraw.Draw(img)
        for r, (a, b, text) in enumerate(group):
            y = r * (h + 30)
            label = f"#{k + r} {a / 1000:.1f} s: {text}"
            dr.text((4, y + 2), label[:250], fill="yellow")
            dr.text((4, y + 15), label[250:500], fill="yellow")
            inside = [f for ms, f in shots if a <= ms < b]
            pick = [inside[round(i * (len(inside) - 1) / (COLS - 1))] for i in range(COLS)] if len(inside) >= COLS else inside
            for c, f in enumerate(pick):
                img.paste(Image.open(f).convert("RGB").resize((w, h)), (c * w, y + 30))
            index.append(f"#{k + r}\t{a}\t{text}")
        img.save(f"{folder}_auto_{k // per + 1}.jpg", quality=78)
    open(folder + "_auto.txt", "w", encoding="utf-8").write("\n".join(index) + "\n")
    print(f"{len(rows)} rows in {(len(rows) + per - 1) // per} images: {folder}_auto_*.jpg")


if __name__ == "__main__":
    main()
