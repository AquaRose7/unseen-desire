#!/usr/bin/env python3
"""SHOWTIME HUNT (2026-10-21): in an F9 test battle, guard every turn through the background server until the mod says
"<member>'s turn. Showtime: Z." — then start battle_capture.py (pictures of the animation) and press Z. Stops after one
Showtime, at the battle's results, or after MAX_TURNS turns.
  python showtime_hunt.py LABEL [MAX_TURNS=40] [SECONDS=32]
The recording lands in database/screenshots/showtime/<LABEL>_<member>_<n>/."""
import glob, os, re, subprocess, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
API = "http://127.0.0.1:8765"
label = sys.argv[1]
max_turns = int(sys.argv[2]) if len(sys.argv) > 2 else 40
seconds = sys.argv[3] if len(sys.argv) > 3 else "32"
LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")


def log_path():
    return max(glob.glob(os.path.join(LOGS, "*.txt")), key=os.path.getmtime)


def said_raw(pos):
    """(game's own text?, line) for each [Say] / [Say+] line after pos — [Say+] is the game's text (a speaker's line) — and
    each [Dialogue] text line (a VOICED line is only recorded while the dialogue reader is off: Shadow Kamoshida's opening)."""
    with open(log_path(), "rb") as f:
        f.seek(pos)
        data = f.read().decode("utf-8", "replace")
    return [(m.group(1) == "+" or m.group(3) is not None, m.group(2) or m.group(3) or "")
            for m in re.finditer(r"\[Say(\+?)\] (.*)|\[Dialogue\] text mode=\d+ '(.*)'", data)]


def said_since(pos):
    return [line for _, line in said_raw(pos)]


def answer_dialogue(batch):
    """A battle that opens with an enemy's line (Shadow Naguri: "Oh... It's too late...") waits for Enter."""
    # the battle's own lines are [Say+] too ("Mona's turn.", "Shadow Naguri used Swift Strike.", "Mona took 46 damage.")
    if batch and batch[-1][0] and not re.search(r"'s turn|, 1 More|\btook\b|\bused\b|\battacks\b|Showtime", batch[-1][1]):
        time.sleep(1.5)
        press("dik:1C", 800)


def press(tokens, settle=300):
    urllib.request.urlopen(f"{API}/do?t={tokens}&settle={settle}", timeout=60).read()


def finish():
    """End the battle: Joker's Myriad Truths on his turns, guard on the others, Enter through lines, until the results."""
    p = os.path.getsize(log_path())
    for _ in range(40):
        time.sleep(1.5)
        batch = said_raw(p)
        lines = [line for _, line in batch]
        p = os.path.getsize(log_path())
        answer_dialogue(batch)
        for line in lines:
            if line.startswith("Results."):
                print("finished:", line.strip(), flush=True); return
        last = lines[-1] if lines else ""
        if re.match(r"Joker('s turn|, 1 More)", last):
            press("dik:12", 1500); press("dik:1C", 1200); press("dik:1C", 6000)
        elif re.search(r"'s turn\.|, 1 More\.", last):
            press("dik:2E", 1200); press("dik:1C", 300)


pos = os.path.getsize(log_path())
turns = 0
started = time.time()
while turns < max_turns:
    if time.time() - started > 300:
        print("no battle turns in 300 s (load failed?)", flush=True); sys.exit(1)
    time.sleep(1.0)
    batch = said_raw(pos)
    lines = [line for _, line in batch]
    pos = os.path.getsize(log_path())
    answer_dialogue(batch)
    for line in lines:
        if line.startswith("Results."):
            print("battle over:", line); sys.exit(0)
        m = re.match(r"(\w+)'s turn\. Showtime", line) or re.match(r"Showtime: Z", line)
        if m:
            who = m.group(1) if m.groups() else "x"
            n = len(glob.glob(os.path.join(HERE, "..", "screenshots", "showtime", f"{label}_{who}_*")))
            name = f"{label}_{who}_{n + 1}"
            print("OFFER:", line, "->", name, flush=True)
            # a Z during the SHOWTIME banner (command step 28, ~3 s) is ignored: wait it out
            time.sleep(4.0)
            subprocess.Popen([sys.executable, os.path.join(HERE, "battle_capture.py"), name, seconds, "0.5"], cwd=HERE)
            time.sleep(1.0)
            press("dik:2C", 800)                      # Z
            time.sleep(float(seconds) + 2)
            print("after:", said_since(pos)[-4:], flush=True)
            finish()
            sys.exit(0)
        if re.search(r"'s turn\.|, 1 More\.", line):
            turns += 1
            press("dik:2E", 1200)                     # Guard
            press("dik:1C", 300)                      # yes
print("no offer in", max_turns, "turns", flush=True)
finish()
