r"""A FIELD SCENE replayed live and captured (Haru, 2026-11-28: "yes I want you to do that"; RE §145b): the game's own shots of a field
script's procedure - its camera, the guards, the effects - where a drawing showed a stage.

  python -X utf8 scene_live.py <Fmmm_nnn> <FSCRmmmm_nnn_xxx> <procedure> [--flow <decompiled scripts root>] [--goto x y z] [--secs 150]

battle_test.txt gets `field` (the field's first entrance), an optional `goto`, then `scene MAJOR MINOR NUM PROC` (BattleTest: FLD_SCRIPT_READ /
EXEC, the procedure's index from the decompiled .flow's "// Procedure Index: N"); F9 through the background server; then a picture every
0.85 s while Enter goes through the dialogue (1.8 s after each new line the game shows, or after 6 s with nothing new), until the log says
"scene done". Out: database\screenshots\scenes_live\<proc>\NN_<ms>.png, timeline.txt (each picture with the line on screen then and every
line with its time), sheets <proc>_sheetN.jpg (16 pictures each, labelled). Needs the game in a field, test_settings on, the server up."""
import glob, json, os, re, sys, threading, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(REPO, "database", "frida"))
import hook_live   # noqa: E402  (entrance(), MOD, SERVER)

LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
OUT = os.path.join(REPO, "database", "screenshots", "scenes_live")
BATTLE = re.compile(r"^(Danger!|Ambush!|Advantage!|[A-Z][\w ]+'s turn\.)")
SAY = re.compile(r"^\[(\d\d:\d\d:\d\d)\] \[Unseen Desire\] \[Say\+?\] (.*)$")


def proc_index(flow_root, script, proc):
    path = os.path.join(flow_root, "EN", "SCRIPT", "FIELD", script + ".flow")
    idx = None
    for line in open(path, encoding="utf-8", errors="replace"):
        m = re.match(r"\s*// Procedure Index: (\d+)", line)
        if m:
            idx = int(m.group(1))
        elif re.match(rf"\s*void {re.escape(proc)}\(\)", line):
            return idx
    raise SystemExit(f"no procedure {proc} in {path}")


def do_async(tokens):
    threading.Thread(target=lambda: hook_live.do(tokens, 0), daemon=True).start()


def latest_log():
    return sorted((os.path.join(LOGS, f) for f in os.listdir(LOGS)), key=os.path.getmtime)[-1]


def main():
    a = sys.argv[1:]
    if len(a) < 3:
        raise SystemExit(__doc__)
    field, script, proc = a[0], a[1], a[2]
    flow = a[a.index("--flow") + 1] if "--flow" in a else os.path.join(os.environ["TEMP"], "claude", "flow")
    secs = float(a[a.index("--secs") + 1]) if "--secs" in a else 150.0
    goto = a[a.index("--goto") + 1: a.index("--goto") + 4] if "--goto" in a else None
    idx = proc_index(flow, script, proc)
    major, minor, num = int(script[4:8]), int(script[9:12]), int(script[13:16])
    lines = [f"field {int(field[1:4])} {int(field[5:8])} {hook_live.entrance(field)} 0"]
    if goto:
        lines.append("goto " + " ".join(goto))
    lines.append(f"scene {major} {minor} {num} {idx}")
    with open(os.path.join(hook_live.MOD, "battle_test.txt"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(lines) + "\n")
    print(" / ".join(lines))

    import screenshot as shot
    hwnd = shot.find_game_window(shot.find_pid())
    out = os.path.join(OUT, proc)
    os.makedirs(out, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*")):
        os.remove(old)
    log = latest_log()
    seen = len(open(log, encoding="utf-8", errors="replace").read().splitlines())
    said, pics = [], []          # (ms, text), (ms, file, line on screen)
    t0 = time.time()
    do_async("vk:78")
    enter_at, last_new, done_at, n, battle, stuck = None, 0.0, None, 0, False, False
    while time.time() - t0 < secs:
        ms = int((time.time() - t0) * 1000)
        name = f"{n:03d}_{ms:06d}.png"
        shot.capture(hwnd, os.path.join(out, name))
        pics.append((ms, name, said[-1][1] if said else ""))
        n += 1
        new = open(log, encoding="utf-8", errors="replace").read().splitlines()[seen:]
        seen += len(new)
        for l in new:
            m = SAY.match(l)
            if m and not m.group(2).startswith("Test:"):
                said.append((ms, m.group(2)))
                last_new = time.time()
                if ": " in m.group(2)[:40]:                       # a line someone SAYS: Enter once it has been heard a moment
                    enter_at = time.time() + 1.8
            if "[BattleTest] scene done" in l or "Test stopped" in l:
                done_at = time.time()
            if m and BATTLE.search(m.group(2)):
                battle = True
        now = time.time()
        if battle or done_at and now - done_at > 2.0:
            break
        if not said and not done_at and now - t0 > 45:
            stuck = True                                           # no line in 45 s: a scene that waits for its own story state
            break
        if enter_at and now >= enter_at:
            do_async("dik:1C")
            enter_at = None
        elif not done_at and last_new and now - last_new > 6.0 and not enter_at:
            do_async("dik:1C")                                     # a window with no speaker, a choice (its first option)
            last_new = now
        time.sleep(max(0.0, 0.85 - (time.time() - now)))
    with open(os.path.join(out, "timeline.txt"), "w", encoding="utf-8") as f:
        f.write(" / ".join(lines) + "\n\n")
        for ms, text in said:
            f.write(f"{ms:7d} ms  SAID  {text}\n")
        f.write("\n")
        for ms, name, line in pics:
            f.write(f"{name}  {line[:90]}\n")
    print(n, "pictures,", len(said), "lines,", "BATTLE - /close the game" if battle else "STUCK - /close the game" if stuck else "done" if done_at else "NOT DONE (timeout)", "->", out)
    sheets(proc, pics)
    key_sheet(proc, pics, said)


def key_sheet(proc, pics, said, cols=5, w=384, most=20):
    """ONE sheet to read a scene by: the first picture after each new line (its window up) and every other picture of a stretch with
    no new line for 2.5 s (the action plays there), at most `most`, labelled with the time and the line on screen."""
    from PIL import Image, ImageDraw
    out = os.path.join(OUT, proc)
    starts = [ms for ms, _ in said]
    keep, quiet = [], 0
    for i, (ms, name, line) in enumerate(pics):
        new_line = any(s <= ms < s + 1700 for s in starts) and (not keep or keep[-1][2] != line)
        quiet = quiet + 1 if not any(s <= ms < s + 2500 for s in starts) else 0
        if i == 0 or new_line or (quiet >= 2 and quiet % 2 == 0):
            keep.append((ms, name, line))
    if len(keep) > most:
        keep = [keep[round(k * (len(keep) - 1) / (most - 1))] for k in range(most)]
    first = Image.open(os.path.join(out, keep[0][1]))
    h = round(first.height * w / first.width)
    rows = (len(keep) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * w, rows * h), "black")
    for i, (ms, name, line) in enumerate(keep):
        im = Image.open(os.path.join(out, name)).convert("RGB").resize((w, h))
        d = ImageDraw.Draw(im)
        d.rectangle((0, 0, w, 14), fill="black")
        d.text((3, 1), f"{ms / 1000:.1f}s {line[:56]}", fill="yellow")
        sheet.paste(im, ((i % cols) * w, (i // cols) * h))
    path = os.path.join(OUT, f"{proc}_key.jpg")
    sheet.save(path, quality=80)
    print("key", path, len(keep), "pictures")


def sheets(proc, pics, cols=4, per=16, w=640):
    from PIL import Image, ImageDraw
    out = os.path.join(OUT, proc)
    for page in range(0, len(pics), per):
        group = pics[page: page + per]
        first = Image.open(os.path.join(out, group[0][1]))
        h = round(first.height * w / first.width)
        rows = (len(group) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * w, rows * h), "black")
        for i, (ms, name, line) in enumerate(group):
            im = Image.open(os.path.join(out, name)).convert("RGB").resize((w, h))
            d = ImageDraw.Draw(im)
            d.rectangle((0, 0, w, 16), fill="black")
            d.text((4, 2), f"{ms / 1000:.1f}s  {line[:80]}", fill="yellow")
            sheet.paste(im, ((i % cols) * w, (i // cols) * h))
        path = os.path.join(OUT, f"{proc}_sheet{page // per + 1}.jpg")
        sheet.save(path, quality=80)
        print("sheet", path)


if __name__ == "__main__":
    main()
