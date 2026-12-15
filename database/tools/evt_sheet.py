"""ONE STRETCH TO DESCRIBE, on one sheet (plan database\\plans\\2026-12-02-scene-recheck.md): the recording's pictures between two
seconds of the scene's clock (screenshots\\scenes\\<id>\\f<frame>.jpg, the recorder's clock = the script's), each labelled with its
second, plus what the scene's script changes there (tools\\evt_timeline.py) and the lines / cues said around it.

  evt_sheet.py E090_002 5.4 18.8 [out.jpg] [--n=16] [--cols=4] [--rec=E090_002_aim2]
Prints the changes and the said lines; writes the sheet (default: the scratchpad-free TEMP\\evt_sheet_<id>.jpg) and prints its path.
"""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evt_gaps as g, evt_timeline as et

D = os.path.dirname(HERE)


def frames_of(folder):
    out = []
    for f in os.listdir(folder):
        m = re.fullmatch(r"(?:f|a)(\d{5})(?:_line|_f\d{5}-\d{5})?\.jpg", f)
        if m: out.append((int(m.group(1)), f))
    return sorted(out)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    opt = {a.split("=")[0]: (a.split("=") + [""])[1] for a in sys.argv[1:] if a.startswith("--")}
    code, lo, hi = args[0].upper(), float(args[1]), float(args[2])
    out = args[3] if len(args) > 3 else os.path.join(os.environ.get("TEMP", "."), "evt_sheet_%s.jpg" % code)
    n, cols = int(opt.get("--n") or 16), int(opt.get("--cols") or 4)
    folder = os.path.join(D, "screenshots", "scenes", opt.get("--rec") or code)
    got = g.layout(code)
    if got:
        evt, said, changes, unplaced = got
        print("said around it:")
        for s, e, w in said:
            if lo * 30 - 150 <= s <= hi * 30 + 90: print("  %6.1f s  %s" % (s / 30.0, w[:110]))
        print("script changes inside:")
        for f, w in changes:
            if lo * 30 <= f <= hi * 30: print("  %6.1f s  %s" % (f / 30.0, w[:110]))
    pics = [(fr, f) for fr, f in frames_of(folder) if lo * 30 <= fr <= hi * 30]
    if len(pics) > n:   # spread evenly
        step = len(pics) / float(n)
        pics = [pics[int(i * step)] for i in range(n)]
    if not pics:
        print("no pictures in that stretch in", folder); return
    from PIL import Image, ImageDraw
    w, h = 400, 225
    rows = (len(pics) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * w, rows * h), "black")
    d = ImageDraw.Draw(sheet)
    for i, (fr, f) in enumerate(pics):
        im = Image.open(os.path.join(folder, f)).convert("RGB").resize((w, h))
        x, y = (i % cols) * w, (i // cols) * h
        sheet.paste(im, (x, y))
        d.rectangle((x, y, x + 74, y + 16), fill="black")
        d.text((x + 3, y + 2), "%.1f s%s" % (fr / 30.0, " L" if "_line" in f else ""), fill="yellow")
    sheet.save(out, quality=85)
    print("sheet:", out, "(%d pictures)" % len(pics))


if __name__ == "__main__":
    main()
