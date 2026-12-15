r"""The SPECIAL grappling hooks LIVE (Haru, 2026-11-28: "the grappling hook descriptions don't sound as a description at all, so I want you
to check them live, all 21, even the Palaces I didn't go to yet, with the event caller and teleport"): the real picture of each swing.

  python -X utf8 hook_live.py setup <id>             battle_test.txt = the jump to the hook's field, Joker on its zone, the camera at it
  python -X utf8 hook_live.py fire <id> [secs]       V (the game's Grapple key) through the background server, a picture every 0.4 s for secs (16)
                                                     -> database\screenshots\hooks_live\<id>\NN_<ms>.png, and the [Say] lines
Needs the background control server (games\p5r) with the game in a field, test_settings on (F9) and, for Claude's own runs,
"shadows_ignore": true. The hooks and their zones: special_hooks.py (scratchpad hooks.json or computed here)."""
import glob, json, math, os, struct, sys, threading, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(REPO, "database", "frida"))
import special_hooks as sh   # noqa: E402

MOD = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility"
SERVER = "http://127.0.0.1:8765"
OUT = os.path.join(REPO, "database", "screenshots", "hooks_live")


def hook(hid):
    for special, _, at, zone, field in all_hooks():
        if special == hid:
            return field, at, zone
    raise SystemExit(f"no special hook {hid}")


def all_hooks():
    seen = set()
    for fbn in sorted(glob.glob(os.path.join(sh.EXTRACT, "FIELD", "DATA", "F1[5-9]*_*.FBN"))):
        field = os.path.basename(fbn)[:8]
        if field in seen:
            continue
        seen.add(field)
        for special, aid, at, zone in sh.hooks_of(field):
            yield special, aid, at, zone, field


def entrance(field):
    """The field's first entrance ID (FBN block 4: 36-byte rows from + 16, the ID a u16 at + 0x20; RE §89)."""
    fbn = sorted(glob.glob(os.path.join(sh.EXTRACT, "FIELD", "DATA", field + "_*.FBN")))[0]
    for t, body in sh.blocks(fbn):
        if t == 4 and struct.unpack_from(">i", body, 0)[0] > 0:
            return struct.unpack_from(">H", body, 16 + 0x20)[0]
    return 0


def setup(hid):
    field, at, zone = hook(hid)
    if zone is None:
        raise SystemExit(f"hook {hid} has no zone: a script fires it")
    dx, dz = at[0] - zone[0], at[2] - zone[2]
    yaw = round(math.degrees(math.atan2(dx, dz))) % 360        # the game's yaw: 0 = looking along +Z, 90 = along +X
    lines = [f"field {int(field[1:4])} {int(field[5:8])} {entrance(field)} 0",
             f"goto {zone[0]:.0f} {zone[1]:.0f} {zone[2]:.0f}",
             f"camera {yaw}"]
    with open(os.path.join(MOD, "battle_test.txt"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(lines) + "\n")
    print(field, "anchor", at, "zone", zone, "|", " / ".join(lines))


def do(tokens, settle=300):
    url = f"{SERVER}/do?t={tokens.replace(' ', '+')}&settle={settle}"
    with urllib.request.urlopen(url, timeout=60) as r:
        return json.loads(r.read().decode("utf-8")).get("said", [])


def fire(hid, secs=16.0):
    import screenshot as shot            # database\frida\screenshot.py: PrintWindow, works behind other windows
    pid = shot.find_pid()
    hwnd = shot.find_game_window(pid) if pid else None
    if not hwnd:
        raise SystemExit("no game window")
    out = os.path.join(OUT, str(hid))
    os.makedirs(out, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.png")):
        os.remove(old)
    said = []
    t = threading.Thread(target=lambda: said.extend(do("dik:2F", int(secs * 1000))))
    t0 = time.time()
    t.start()
    n = 0
    while time.time() - t0 < secs:
        ms = int((time.time() - t0) * 1000)
        shot.capture(hwnd, os.path.join(out, f"{n:02d}_{ms:05d}.png"))
        n += 1
        time.sleep(max(0.0, 0.4 - (time.time() - t0 - ms / 1000)))
    t.join()
    print(n, "pictures in", out)
    for s in said:
        print("said:", s)
    sheet(hid)


def sheet(hid, cols=4, w=640):
    """The pictures of one swing on one sheet (hooks_live\\<id>_sheet.jpg), each labelled with its time."""
    from PIL import Image, ImageDraw
    files = sorted(glob.glob(os.path.join(OUT, str(hid), "*.png")))
    if not files:
        return
    first = Image.open(files[0])
    h = round(first.height * w / first.width)
    rows = (len(files) + cols - 1) // cols
    page = Image.new("RGB", (cols * w, rows * h), "black")
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGB").resize((w, h))
        ImageDraw.Draw(im).text((8, 8), os.path.basename(f)[3:8].lstrip("0") + " ms", fill="yellow")
        page.paste(im, ((i % cols) * w, (i // cols) * h))
    path = os.path.join(OUT, f"{hid}_sheet.jpg")
    page.save(path, quality=85)
    print("sheet", path)


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "setup":
        setup(int(sys.argv[2]))
    elif len(sys.argv) >= 3 and sys.argv[1] == "fire":
        fire(int(sys.argv[2]), float(sys.argv[3]) if len(sys.argv) > 3 else 16.0)
    elif len(sys.argv) >= 3 and sys.argv[1] == "sheet":
        sheet(int(sys.argv[2]))
    else:
        raise SystemExit(__doc__)
