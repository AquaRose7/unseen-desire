r"""BATTLE MOMENTS LIVE: a story battle's cutscenes played one by one in the real battle and captured (plan
database\plans\2026-11-29-battle-moments.md; Haru: "can we find another way to extract or call them").

  python -X utf8 battle_live.py capture ENC_DEC [E N]      with battle_test_script.py ON for the battle: F9 `battle ENC`, then a picture
                                                          every 0.5 s of each cutscene into screenshots\battle_live\<E hex>_<N 3>
                                                          (E N: resume where the battle waits on "Cutscene E N.")
  python -X utf8 battle_live.py sheets ENC_HEX            redraw the sheets
The cutscenes are called by the battle's OWN event script (battle_test_script.py): from p5rpc.lib's script the builtins crashed the
game (RE §146). Needs the background server (games\p5r), the game in a field, test_settings on. ONE battle a launch."""
import glob, json, os, re, struct, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(HERE, "..", "field_moments"))
sys.path.insert(0, os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(REPO, "database", "frida"))
import hook_live      # noqa: E402  (do, MOD)
import encounters     # noqa: E402

LOGS = os.path.join(os.environ["APPDATA"], "Reloaded-Mod-Loader-II", "Logs")
OUT = os.path.join(REPO, "database", "screenshots", "battle_live")
SAY = re.compile(r"^\[(\d\d:\d\d:\d\d)\] \[Unseen Desire\] \[Say\+?\] (.*)$")


def latest_log():
    return sorted((os.path.join(LOGS, f) for f in os.listdir(LOGS)), key=os.path.getmtime)[-1]


class Tail:
    def __init__(self):
        self.path = latest_log()
        self.seen = len(open(self.path, encoding="utf-8", errors="replace").read().splitlines())

    def new(self):
        lines = open(self.path, encoding="utf-8", errors="replace").read().splitlines()
        out, self.seen = lines[self.seen:], len(lines)
        return out


def test(lines):
    with open(os.path.join(hook_live.MOD, "battle_test.txt"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(lines) + "\n")
    threading.Thread(target=lambda: hook_live.do("vk:78", 0), daemon=True).start()


def units(enc):
    """The encounter's enemy units (ENCOUNT.TBL: u16 ids at + 8)."""
    tbl = encounters.sections(open(os.path.join(encounters.EX, "BASE", "BATTLE", "TABLE", "ENCOUNT.TBL"), "rb").read())[0]
    rec = tbl[enc * 0x2C:(enc + 1) * 0x2C]
    return [x for x in struct.unpack_from(">5H", rec, 8) if x]


def sheet(out, name, cols=4, w=480):
    from PIL import Image, ImageDraw
    files = sorted(glob.glob(os.path.join(out, "*.png")))
    if not files:
        return
    first = Image.open(files[0])
    h = round(first.height * w / first.width)
    files = files[::max(1, len(files) // 16)][:16]
    page = Image.new("RGB", (cols * w, ((len(files) + cols - 1) // cols) * h), "black")
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGB").resize((w, h))
        ms = int(os.path.basename(f).split("_")[1].split(".")[0])
        ImageDraw.Draw(im).text((4, 2), f"{ms / 1000:.1f} s", fill="yellow")
        page.paste(im, ((i % cols) * w, (i // cols) * h))
    page.save(os.path.join(OUT, f"{name}_sheet.jpg"), quality=80)


CUT = re.compile(r"^(?:Test: )?Cutscene (\d+) (\d+)\.")     # the mod leaves out a speaker said just before ("Test:")


def capture(enc, secs=3600, resume=None):
    """With battle_test_script.py ON for this battle: F9 `battle ENC`; its start plays every cutscene, each after a line "Test: Cutscene
    E N." - Enter on that line, then a picture every 0.5 s until the next one. Out: battle_live\<E hex>_<N 3>\ + a sheet each, and
    timeline.txt (every line said, with the cutscene it came in)."""
    import screenshot as shot
    tail = Tail()
    hwnd, t0, last_new = None, time.time(), time.time()
    cur, out, k, timeline, enter_at, done = None, None, 0, [], None, False
    times = {}
    if resume:                                      # the battle waits on "Cutscene E N." already: go on from it
        e, n = resume
        cur = f"{e:04X}_{n:03d}"
        out = os.path.join(OUT, cur)
        os.makedirs(out, exist_ok=True)
        enter_at = time.time()
    else:
        test([f"battle {enc}"])
    os.makedirs(OUT, exist_ok=True)
    while time.time() - t0 < secs:
        for l in tail.new():
            m = SAY.match(l)
            if not m:
                continue
            said = m.group(2)
            last_new = time.time()
            timeline.append(f"{cur or '-'}\t{said}")
            c = CUT.match(said)
            if c:
                if out:
                    sheet(out, os.path.basename(out))
                cur = f"{int(c.group(1)):04X}_{int(c.group(2)):03d}"
                times[cur] = times.get(cur, 0) + 1
                if times[cur] > 1:                      # the same cutscene again, with other units (Kamoshida's theft by each)
                    cur += f"_{times[cur]}"
                out, k = os.path.join(OUT, cur), 0
                os.makedirs(out, exist_ok=True)
                for old in glob.glob(os.path.join(out, "*.png")):
                    os.remove(old)
                enter_at = time.time() + 0.8
                print(cur, flush=True)
            elif re.match(r"^(?:Test: )?Cutscenes done", said):
                done, enter_at = True, time.time() + 0.8
            elif ": " in said[:40] and not said.startswith("Test:"):
                enter_at = time.time() + 1.5            # the battle's own lines after the test (its opening): move on
        if enter_at and time.time() >= enter_at:
            threading.Thread(target=lambda: hook_live.do("dik:1C", 0), daemon=True).start()
            enter_at = None
            if done:
                break
        if out:
            hwnd = hwnd or shot.find_game_window(shot.find_pid())
            shot.capture(hwnd, os.path.join(out, f"{k:03d}_{int((time.time() - t0) * 1000):07d}.png"))
            k += 1
        if time.time() - last_new > 120:
            print("NOTHING NEW FOR 2 MINUTES - stop")
            break
        time.sleep(0.5)
    if out:
        sheet(out, os.path.basename(out))
    open(os.path.join(OUT, f"{enc:04X}_timeline.txt"), "w", encoding="utf-8").write("\n".join(timeline) + "\n")
    print("ALL DONE" if done else "NOT DONE", len(timeline), "lines")
    return done


def record(enc, secs=480, keys=("dik:2E", "dik:1C"), every=1.2, running=False, aim=None, aim_off=None, drive=False,
           then_keys=None, attack_from=None, order=None, guard_who=(), pre=(), drive_seq=None, skill_pick=None, down=None, guard_on=None, drive_on=None, attack_on=None):
    """GUARD_ON / DRIVE_ON: regexes of lines that switch a DRIVE run to guarding (Guard and Enter) and back - Okumura with
    Izanagi-no-Okami: Myriad Truths clears the waves, the party guards once the Executive Director comes so its own skills play.
    ATTACK_ON: from a line that matches, a DRIVE run stops picking skills and Attacks plainly (a boss worn down slowly).
    DOWN: a regex of a choice's WRONG answers - the mod says the answer pointed at; one that matches gets Down (the key cycle
    waits), so the cycle's Enter takes the first one that does not (Sae's cheat: "I most certainly have.", "There's a glass lid.").
    ORDER: the member a Special Order sends (the battle name the mod says: "Mona") - each member has a moment of their own."""
    order_tries = 0
    last_turn, guarded_at = None, 0.0            # DRIVE_SEQ: the keys a turn line sends (the gun: W, Enter)
    picking = False                              # SKILL_PICK: a regex of skill names a member casts (Okumura's robots: fire, wind)
    cast, pickable = set(), set()                # the skills cast so far this battle; the matching skills seen in the list
    """DRIVE: on each "<member>'s turn." line Attack (Space), with Enter only through the talk (KEYS = Enter alone); AIM: while
    it is set, the member's target is moved (Right) to the unit whose name starts with AIM first (Kamoshida's trophy: he heals
    from it), until a line matches AIM_OFF - then THEN_KEYS (Guard and Enter: the boss plays his routine out, the party lives);
    from a line matching ATTACK_FROM, Attack and Enter (the fight ends)."""
    """A whole fight recorded: F9 `battle ENC` (not with RUNNING: the battle is on already), then KEYS in turn, one every EVERY s - the
    keyboard's Guard (C, dik:2E: the party lives through the boss's turns) and Enter (the battle's lines go on, a choice takes its first
    answer; Enter is NOT Attack at the command screen: Space is) - and a picture every 0.5 s (JPEG) into
    battle_live\<enc hex>_record\<ms>.jpg; the lines said with their ms go to <enc hex>_record.txt - a skill's banner ("Shadow
    Kamoshida: Lustful Slurp.") tells which pictures are its animation. Ends after SECS, or when nothing is said for 2 minutes."""
    import screenshot as shot
    tail = Tail()
    out = os.path.join(OUT, f"{enc:04X}_record")
    os.makedirs(out, exist_ok=True)
    for old in glob.glob(os.path.join(out, "*.jpg")):
        os.remove(old)
    if not running:
        test(list(pre) + [f"battle {enc}"])         # PRE: the story's own flags before it (Futaba's second fight: bit 11830, 11277)
    t0 = last_new = next_enter = time.time()
    saved_keys = keys
    hwnd, timeline, end, press = None, [], None, 0
    while time.time() - t0 < secs:
        now = time.time()
        for l in tail.new():
            m = SAY.match(l)
            if m:
                last_new = now
                timeline.append(f"{int((now - t0) * 1000):07d}\t{m.group(2)}")
                if end is None and re.match(r"^(Results|Victory|You won|Battle won)", m.group(2)):
                    end = now + 4
                if attack_from and re.search(attack_from, m.group(2)):
                    keys, attack_from = ("dik:39", "dik:1C"), None
                # GUARD_WHO guard on their turns once the party attacks (a strong party killed Kamoshida mid-heist: fewer blows)
                g = re.match(r"^(\w+)'s turn\.", m.group(2))
                if g and guard_who and g.group(1) in guard_who and not aim and attack_from is None:
                    threading.Thread(target=lambda: [time.sleep(0.9), hook_live.do("dik:2E", 700), hook_live.do("dik:1C", 0)],
                                     daemon=True).start()
                    next_enter = now + 3.5
                    continue
                # a Special Order's member list: the mod says the one pointed at ("Panther, level 11, HP 55 of 154, SP 94 of 94, 3 of
                # 3.") - Down until it is ORDER, then Enter; the key cycle waits meanwhile (its Enter would send the wrong one)
                o = re.match(r"^(\w+), level \d+, HP \d+ of \d+, SP \d+ of \d+, (\d+) of (\d+)\.", m.group(2))
                if attack_on and skill_pick and re.search(attack_on, m.group(2)):
                    skill_pick, picking = None, False
                if guard_on and drive and re.search(guard_on, m.group(2)):
                    drive, picking, keys = False, False, ("dik:2E", "dik:1C")
                elif drive_on and not drive and re.search(drive_on, m.group(2)):
                    drive, keys = True, saved_keys
                if down and re.fullmatch(down, m.group(2).strip()):
                    threading.Thread(target=lambda: [time.sleep(0.8), hook_live.do("dik:D0", 0)], daemon=True).start()
                    next_enter = now + 3.0
                    continue
                if order and o:
                    pick = o.group(1) == order or order_tries >= int(o.group(3))
                    order_tries = 0 if pick else order_tries + 1
                    key = "dik:1C" if pick else "dik:D0"
                    threading.Thread(target=lambda k=key: [time.sleep(0.8), hook_live.do(k, 0)], daemon=True).start()
                    next_enter = now + 3.0
                    continue
                if aim:                     # the mod's turn line names the target: aim, then Attack (Space)
                    t = re.match(r"^\w+'s turn\. (.+?), \d+ percent", m.group(2))
                    if aim_off and re.search(aim_off, m.group(2)):
                        aim, keys = None, then_keys or keys
                    elif t:
                        # the turn line comes as the command screen draws, before it takes input: a Right sent at once was lost
                        seq = (["dik:CD"] if not t.group(1).startswith(aim) else []) + ["dik:39"]
                        threading.Thread(target=lambda s=seq: [time.sleep(0.9)] + [hook_live.do(k, 700) for k in s],
                                         daemon=True).start()
                        next_enter = now + 3.0
                        continue
                # a flying boss (the Sphinx, high after Rapid Ascent): nothing reaches it - "too far away" - so that member GUARDS
                # (out of the gun or skill list, Escape twice, then Guard and its confirm); it dives next turn
                if re.search(r"too far away|out of ammo|no ammo", m.group(2), re.I) and drive and now - guarded_at > 3:
                    guarded_at = now
                    threading.Thread(target=lambda: [time.sleep(0.6)] + [hook_live.do(k, 600) for k in
                                                                         ("dik:01", "dik:01", "dik:2E", "dik:1C")],
                                     daemon=True).start()
                    next_enter = now + 4.0
                    continue
                # SKILL_PICK: in the Persona list (E) the mod says each row ("Hecate. Maragion, 9 SP, 2 of 7. ..."): Down until a
                # row's skill matches, then Enter twice (the skill, then its target); none matches - Escape and the plain Attack
                u = re.match(r"^Joker used (.+?)[.!](?:\s|$)", m.group(2))         # Joker's own casts only (a Shadow's same skill does
                # not count; review 2026-12-01); "Joker used Die For Me!" keeps no "!": compared bare
                if u and skill_pick and re.search(skill_pick, u.group(1)):
                    cast.add(u.group(1).rstrip("!"))
                if picking:
                    r = re.search(r"(?:^|\. )([A-Z][A-Za-z'\- !]+?), \d+%? (?:SP|HP), (\d+) of (\d+)\.", m.group(2))
                    if r:
                        # ROTATE: a skill cast once in this battle is passed by, so each matching skill is cast in turn (the skill
                        # recordings, 2026-11-30); once all were cast the first matching one again
                        # all cast = as many as the regex names (alternatives), not only the rows seen so far
                        fresh = r.group(1).rstrip("!") not in cast or len(cast) >= skill_pick.count("|") + 1
                        if re.search(skill_pick, r.group(1).rstrip("!")):
                            pickable.add(r.group(1))
                        if re.search(skill_pick, r.group(1).rstrip("!")) and fresh:
                            seq, picking = ["dik:1C", "dik:1C"], False
                        elif int(r.group(2)) < int(r.group(3)):
                            seq = ["dik:D0"]
                        else:
                            seq, picking = ["dik:01", "dik:39"], False
                        threading.Thread(target=lambda s=seq: [time.sleep(0.4)] + [hook_live.do(k, 600) for k in s],
                                         daemon=True).start()
                        next_enter = now + 3.0
                        continue
                if aim is None and drive:
                    t = re.match(r"^(\w+)(?:'s turn\.|, 1 More\.)", m.group(2))   # a 1 More is a turn too
                    if t and skill_pick:
                        last_turn, picking = t.group(1), True
                        threading.Thread(target=lambda: [time.sleep(0.9), hook_live.do("dik:12", 0)], daemon=True).start()
                        next_enter = now + 4.0
                        continue
                    if t:
                        last_turn = t.group(1)
                        seq = drive_seq or ["dik:39"]
                        threading.Thread(target=lambda s=seq: [time.sleep(0.9)] + [hook_live.do(k, 700) for k in s],
                                         daemon=True).start()
                        next_enter = now + 3.0
                        continue
        if now >= next_enter:
            key = keys[press % len(keys)]
            threading.Thread(target=lambda: hook_live.do(key, 0), daemon=True).start()
            press, next_enter = press + 1, now + every
        hwnd = hwnd or shot.find_game_window(shot.find_pid())
        shot.capture(hwnd, os.path.join(out, f"{int((now - t0) * 1000):07d}.jpg"))
        if end and now > end or now - last_new > 120:
            break
        time.sleep(max(0.0, 0.5 - (time.time() - now)))
    open(os.path.join(OUT, f"{enc:04X}_record.txt"), "w", encoding="utf-8").write("\n".join(timeline) + "\n")
    print(len(glob.glob(os.path.join(out, "*.jpg"))), "pictures,", len(timeline), "lines")


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[:1] == ["record"]:          # record ENC [SECS] [--running] [--keys dik:39,dik:1C]  (Space = Attack: a real fight goes on)
        keys = a[a.index("--keys") + 1].split(",") if "--keys" in a else ("dik:2E", "dik:1C")
        opt = lambda k: a[a.index(k) + 1] if k in a else None
        record(int(a[1]), int(a[2]) if len(a) > 2 and a[2].isdigit() else 480, keys=keys, running="--running" in a,
               aim=opt("--aim"), aim_off=opt("--aim-off"), drive="--drive" in a, every=float(opt("--every") or 1.2),
               then_keys=opt("--then-keys").split(",") if opt("--then-keys") else None, attack_from=opt("--attack-from"),
               order=opt("--order"), guard_who=tuple((opt("--guard-who") or "").split(",")) if opt("--guard-who") else (),
               pre=tuple(opt("--pre").split(";")) if opt("--pre") else (),
               drive_seq=opt("--drive-seq").split(",") if opt("--drive-seq") else None, skill_pick=opt("--skill-pick"), down=opt("--down"), guard_on=opt("--guard-on"), drive_on=opt("--drive-on"), attack_on=opt("--attack-on"))
    elif a[:1] == ["capture"]:
        sys.exit(0 if capture(int(a[1]), resume=(int(a[2]), int(a[3])) if len(a) > 3 else None) else 1)
    elif a[:1] == ["sheets"]:
        for d in sorted(glob.glob(os.path.join(OUT, a[1] + "_*"))):
            if os.path.isdir(d):
                sheet(d, os.path.basename(d))
    else:
        raise SystemExit(__doc__)
