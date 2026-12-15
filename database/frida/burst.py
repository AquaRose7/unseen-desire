#!/usr/bin/env python3
"""FRAME BURSTS of a menu or an animation (2026-12-06 night, the looks recheck): the game window captured as fast as PrintWindow allows
(~6 - 10 a second) for N seconds, kept in memory, then laid out on timed contact sheets - so a look is checked against what MOVES, not
one screenshot. Optionally a key goes to the game through the background control server at t = 0 (the burst starts with the press).

  python burst.py <label> <seconds> [--key "<server tokens>"] [--settle MS] [--full T1,T2,...] [--cols 4] [--rows 4] [--width 640]

  --key       tokens for http://127.0.0.1:8765/do?t=... sent once the first frame is taken (e.g. "dik:0F:150")
  --full      also save these moments (seconds) at full size, for reading words and details
Output: database/screenshots/bursts/<label>_s1.png ... (each frame stamped with its time), <label>_t<sec>.png full frames.
"""
import os, sys, time, threading, urllib.request, urllib.parse
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screenshot as ss
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "bursts")


def arg(name, default=None):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else default


def main():
    label, seconds = sys.argv[1], float(sys.argv[2])
    key, cols, rows, width = arg("--key"), int(arg("--cols", 4)), int(arg("--rows", 4)), int(arg("--width", 640))
    full = [float(x) for x in arg("--full", "").split(",") if x]
    pid = ss.find_pid()
    hwnd = ss.find_game_window(pid) if pid else None
    if not hwnd:
        sys.exit("no P5R window")
    frames, fulls = [], {}
    sent = threading.Event()

    def send():
        try:
            urllib.request.urlopen(f"http://127.0.0.1:8765/do?t={urllib.parse.quote(key, safe=':+,=')}&settle={arg('--settle', 100)}", timeout=30).read()
        except Exception as e:
            print("key failed:", e)
        sent.set()

    t0 = time.perf_counter()
    while (t := time.perf_counter() - t0) < seconds:
        img, why = ss.grab(hwnd)
        if img is None:
            print("grab failed:", why); break
        if key and not sent.is_set() and not frames:
            threading.Thread(target=send, daemon=True).start()
        for f in full:
            if f not in fulls and t >= f:
                fulls[f] = img
        frames.append((t, img.resize((width, int(img.height * width / img.width)))))
    os.makedirs(OUT, exist_ok=True)
    per = cols * rows
    for s in range(0, len(frames), per):
        chunk = frames[s:s + per]
        fw, fh = chunk[0][1].size
        sheet = Image.new("RGB", (fw * cols, fh * rows), "black")
        for i, (t, im) in enumerate(chunk):
            x, y = (i % cols) * fw, (i // cols) * fh
            sheet.paste(im, (x, y))
            d = ImageDraw.Draw(sheet)
            d.rectangle([x, y, x + 70, y + 18], fill="black")
            d.text((x + 4, y + 3), f"{t:5.2f}s", fill="yellow")
        path = os.path.abspath(os.path.join(OUT, f"{label}_s{s // per + 1}.png"))
        sheet.save(path)
        print(path)
    for f, im in fulls.items():
        path = os.path.abspath(os.path.join(OUT, f"{label}_t{f:g}.png"))
        im.save(path)
        print(path)
    print(f"{len(frames)} frames in {seconds:g} s ({len(frames) / seconds:.1f} a second)")


if __name__ == "__main__":
    main()
