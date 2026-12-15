"""SCENE REVIEW SHEETS (2026-12-02, the scene review: plans\\2026-12-02-scene-review.md). One look at everything a recorded scene's
descriptions need checked:
  - every description at the moment the mod says it ("^" on its line's picture, "@" on the first picture of the animation after its
    line, a timed line on the picture nearest its time) - is it there, and is it TIMED right?
  - every SILENT animation (2 s or more between two lines, nothing said): up to three pictures across it - what happens?
  - every FACE change: a line whose portrait (the bottom-left cut-in) differs strongly from the same speaker's previous line - is it a
    face worth saying (the standard: one that adds to the words)?
Sheets: database\\screenshots\\scenes\\<id>\\review_NN.jpg (12 tiles each, the tile's text under it); the scene as heard is printed with
the tiles' numbers in it.  Usage: python scene_review.py <id> [<recording dir>]"""
import io, os, re, sys, textwrap
from PIL import Image, ImageDraw, ImageFont, ImageChops, ImageStat

D = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TIME = re.compile(r"^(\d+):(\d+(?:\.\d+)?)\s+(.*)$")
SKIP = ("Confidant card.", "If you see this, it's a bug")
TW, TH, TXT, COLS, PER = 400, 227, 96, 3, 12
try:
    FONT = ImageFont.truetype(r"C:\Windows\Fonts\arial.ttf", 14)
except OSError:
    FONT = ImageFont.load_default()

SILENT_ONLY = "--silent" in sys.argv
args = [a for a in sys.argv[1:] if not a.startswith("--")]
code = args[0]
rec = args[1] if len(args) > 1 else code
RD = os.path.join(D, "screenshots", "scenes", rec)


def frames():
    out = {}
    for f in os.listdir(RD):
        m = re.match(r"f(\d+)(_line)?\.jpg$", f)
        if m: out.setdefault(int(m.group(1)), {})["line" if m.group(2) else "pic"] = f
    return out


FR = frames()
FRAMES = sorted(FR)


def pic(frame, prefer_line=False):
    f = FR[frame]
    return f.get("line") if prefer_line and "line" in f else f.get("pic") or f.get("line")


def nearest(fr):
    return min(FRAMES, key=lambda x: abs(x - fr)) if FRAMES else None


cues, timed = [], []
for l in io.open(os.path.join(D, "scenes", code + ".txt"), encoding="utf-8"):
    l = l.rstrip("\r\n")
    if not l or l.startswith("#"): continue
    m = TIME.match(l)
    if m: timed.append((int(m.group(1)) * 60 + float(m.group(2)), m.group(3))); continue
    if "=>" in l and l[0] in "^@":
        cues.append((l[0], l[1:l.index("=>")].strip(), l[l.index("=>") + 2:].strip()))

lines = []
for l in io.open(os.path.join(RD, "lines.txt"), encoding="utf-8"):
    p = l.rstrip("\r\n").split("\t")
    if len(p) >= 3 and p[0].isdigit() and not p[2].startswith(SKIP): lines.append((int(p[0]), p[1], p[2]))

# replay the anchors as the mod does: forward, case-insensitive containment
before, after, nxt = {}, {}, 0
for i, (_, _, text) in enumerate(lines):
    low = text.lower()
    j = nxt
    while j < len(cues) and cues[j][1].lower() not in low: j += 1
    if j == len(cues): continue
    if cues[j][0] == "^":
        before[i] = cues[j][2]; j += 1
        if j < len(cues) and cues[j][0] == "@" and cues[j][1].lower() in low: after[i] = cues[j][2]; j += 1
    else:
        after[i] = cues[j][2]; j += 1
    nxt = j
unsaid = [c for c in cues if c[2] not in before.values() and c[2] not in after.values()]


def portrait(frame):
    f = pic(frame, prefer_line=True)
    im = Image.open(os.path.join(RD, f)).convert("L")
    w, h = im.size
    return im.crop((0, int(h * 0.55), int(w * 0.30), h)).resize((96, 72))


tiles = []   # (frame, label)
heard = []   # the scene as heard, with tile numbers
last_face = {}
for t in timed:   # timed lines before the first line (a scene's opening)
    if lines and t[0] * 30 < lines[0][0]:
        tiles.append((nearest(t[0] * 30), f"T {t[0]:.1f}s DESC: {t[1]}", False)); heard.append(f"  [{len(tiles)}] DESC ({t[0]:.1f}s): {t[1]}")
for i, (fr, who, text) in enumerate(lines):
    if i in before:
        tiles.append((fr, f"^ {fr / 30:.1f}s DESC: {before[i]}", True)); heard.append(f"  [{len(tiles)}] DESC: {before[i]}")
    # a face change: the same speaker's portrait differs strongly from their last line's
    if who and fr in FR and "line" in FR[fr]:
        try:
            face = portrait(fr)
            if who in last_face:
                diff = ImageStat.Stat(ImageChops.difference(face, last_face[who])).mean[0]
                if diff > 24:
                    tiles.append((fr, f"FACE? {who} {fr / 30:.1f}s: {text}", True)); heard.append(f"  [{len(tiles)}] face change?")
            last_face[who] = face
        except Exception:
            pass
    heard.append(f"{fr / 30:5.1f}  {who + ': ' if who else ''}{text}")
    if i + 1 < len(lines):
        a, b = fr, lines[i + 1][0]
        inside = [x for x in FRAMES if a < x < b]
        tim = [t for t in timed if a / 30 <= t[0] <= b / 30]
        if i in after:
            f0 = inside[0] if inside else b
            tiles.append((f0, f"@ {f0 / 30:.1f}s DESC (animation {(b - a) / 30:.1f}s): {after[i]}", False)); heard.append(f"  [{len(tiles)}] DESC (after): {after[i]}")
        for t in tim:
            tiles.append((nearest(t[0] * 30), f"T {t[0]:.1f}s DESC: {t[1]}", False)); heard.append(f"  [{len(tiles)}] DESC ({t[0]:.1f}s): {t[1]}")
        if (b - a) / 30 >= 2.0 and i not in after and (i + 1) not in before and not tim:
            pick = inside if len(inside) <= 3 else [inside[0], inside[len(inside) // 2], inside[-1]]
            if not pick: pick = [b]
            heard.append(f"  [{len(tiles) + 1}-{len(tiles) + len(pick)}] SILENT {(b - a) / 30:.1f}s")
            for k, x in enumerate(pick):
                tiles.append((x, f"SILENT {(b - a) / 30:.1f}s ({k + 1}/{len(pick)}) at {x / 30:.1f}s, after: {text}", False))
for t in timed:
    if lines and t[0] * 30 > lines[-1][0]:
        tiles.append((nearest(t[0] * 30), f"T {t[0]:.1f}s DESC: {t[1]}", False)); heard.append(f"  [{len(tiles)}] DESC ({t[0]:.1f}s): {t[1]}")

if "--cuts" in sys.argv:   # the silent animations AND every camera cut no description is near (a thin scene's new shots)
    said_at = sorted(fr for fr, label, _ in tiles if "DESC" in label)
    prev = None
    for fr in FRAMES:
        try:
            im = Image.open(os.path.join(RD, pic(fr))).convert("L")
            w, h = im.size
            view = im.crop((int(w * 0.32), int(h * 0.08), w, int(h * 0.62))).resize((64, 36))
        except Exception:
            continue
        if prev is not None and ImageStat.Stat(ImageChops.difference(view, prev)).mean[0] > 28 \
                and not any(abs(fr - s) <= 45 for s in said_at):
            line = next((t for f2, _, t in reversed(lines) if f2 <= fr), "")
            tiles.append((fr, f"CUT at {fr / 30:.1f}s, after: {line}", False))
        prev = view
    tiles.sort(key=lambda t: t[0])
    SILENT_ONLY = True
if SILENT_ONLY:   # only the silent animations, each with the line before it as context
    tiles = [t for t in tiles if t[1].startswith(("SILENT", "CUT"))]
    import json
    json.dump([(fr, label) for fr, label, _ in tiles], open(os.path.join(RD, "silent.json"), "w", encoding="utf-8"))
    print(f"{code}: {len(tiles)} silent tiles"); sys.exit(0)
for k in range(0, len(tiles), PER):
    chunk = tiles[k:k + PER]
    rows = (len(chunk) + COLS - 1) // COLS
    sheet = Image.new("RGB", (COLS * TW, rows * (TH + TXT)), (20, 20, 20))
    d = ImageDraw.Draw(sheet)
    for n, (fr, label, line) in enumerate(chunk):
        x, y = (n % COLS) * TW, (n // COLS) * (TH + TXT)
        f = pic(fr, prefer_line=line)
        if f: sheet.paste(Image.open(os.path.join(RD, f)).convert("RGB").resize((TW, TH)), (x, y))
        d.rectangle((x, y + TH, x + TW, y + TH + TXT), fill=(245, 245, 235))
        d.text((x + 4, y + TH + 2), "\n".join(textwrap.wrap(f"[{k + n + 1}] {label}", 54)[:6]), fill=(0, 0, 0), font=FONT)
    sheet.save(os.path.join(RD, f"review_{k // PER:02d}.jpg"), quality=85)
for old in os.listdir(RD):
    m = re.match(r"review_(\d+)\.jpg$", old)
    if m and int(m.group(1)) * PER >= len(tiles): os.remove(os.path.join(RD, old))
print(f"{code}: {len(lines)} lines, {len(cues) + len(timed)} descriptions, {len(tiles)} tiles in {(len(tiles) + PER - 1) // PER} sheet(s)"
      f"{'; UNSAID: ' + str(len(unsaid)) if unsaid else ''}")
print("\n".join(heard))
