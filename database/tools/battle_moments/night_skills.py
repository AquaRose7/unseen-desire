r"""Record several bosses' OWN skills in a row, one launch each, unattended (the night of 2026-11-29/30, Haru asleep): for each job,
battle_test_script.py ai for each unit (its turns do the listed skills in order, then pass), start the host, launch slot SLOT,
battle_live.py record ENC (the party guards: C and Enter), close the game, battle_test_script.py off. The recording is kept as
battle_live\<enc hex>_skills\ and <enc hex>_skills.txt (the banners with their ms).

  python -X utf8 night_skills.py SLOT "ENC|UNIT=ACT,ACT,...|UNIT=ACT,..." ...
      ACT as battle_test_script.py ai takes it: 675 (a random target), 675:x (anyone but Joker), 675:mine, 675:240, wait"""
import os, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from night_capture import PY, S, close, launch, log  # noqa: E402

ENEMY = os.path.join(S, r"flow_battle\BASE\BATTLE\SCRIPT\ENEMY")
OUT = os.path.abspath(os.path.join(HERE, r"..\..\screenshots\battle_live"))


def main():
    slot, jobs = int(sys.argv[1]), sys.argv[2:]
    for job in jobs:
        enc, *units = job.split("|")
        enc = int(enc)
        log(f"== {enc} skills: {job}")
        ok, n = True, 0
        for u in units:
            unit, acts = u.split("=")
            if acts.startswith("PATCH:"):
                # the boss's OWN AI with these lines first (a file, one line each): its state machine runs as the game has it
                # (the god of control's arms come by its own HP phases - a replaced AI that called them ended the game)
                lines = open(acts[6:], encoding="utf-8").read().splitlines()
                n = max(n, 8)
                r = subprocess.run([PY, "-X", "utf8", "battle_test_script.py", "patch", ENEMY, unit, ";;".join(lines)], cwd=HERE,
                                   capture_output=True, text=True)
                log(r.stdout.strip() or r.stderr[-300:])
                ok = ok and r.returncode == 0
                continue
            acts = acts.split(",")
            n = max(n, len(acts))
            r = subprocess.run([PY, "-X", "utf8", "battle_test_script.py", "ai", ENEMY, unit] + acts, cwd=HERE,
                               capture_output=True, text=True)
            log(r.stdout.strip() or r.stderr[-300:])
            ok = ok and r.returncode == 0
        try:
            if ok and launch(slot):
                secs = 120 + 35 * n
                c = subprocess.run([PY, "-X", "utf8", "battle_live.py", "record", str(enc), str(secs), "--keys", "dik:2E,dik:1C",
                                    "--every", "1.2"], cwd=HERE, capture_output=True, text=True, timeout=secs + 600)
                log("record:", " | ".join(c.stdout.strip().splitlines()[-1:]))
        except subprocess.TimeoutExpired:
            log("record timed out")
        finally:
            close()
            o = subprocess.run([PY, "-X", "utf8", "battle_test_script.py", "off"], cwd=HERE, capture_output=True, text=True)
            log(o.stdout.strip())
        src, dst = os.path.join(OUT, f"{enc:04X}_record"), os.path.join(OUT, f"{enc:04X}_skills")
        k = 2
        while os.path.exists(dst):
            dst, k = os.path.join(OUT, f"{enc:04X}_skills_{k}"), k + 1
        if os.path.isdir(src):
            shutil.move(src, dst)
            if os.path.exists(src + ".txt"):
                shutil.move(src + ".txt", dst + ".txt")
            log("kept as", os.path.basename(dst))
    log("night_skills done")


if __name__ == "__main__":
    main()
