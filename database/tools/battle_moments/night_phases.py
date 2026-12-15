r"""Run PHASE TESTS in a row, one launch each from slot 9 (phase_test.py; the night_capture way): phase_test on, the host, launch, F9
`battle ENC` recorded with the party guarding (battle_live.py record), close, battle_test_script.py off. Kept as
battle_live\<enc hex>_phases (and .txt).

  python -X utf8 night_phases.py SLOT "ENC|SCRIPT|CLOCK[,UNIT...][|--order NAME]" ..."""
import os, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from night_capture import PY, S, close, launch, log  # noqa: E402

ROOT = os.path.join(S, "flow_battle")
OUT = os.path.abspath(os.path.join(HERE, r"..\..\screenshots\battle_live"))


def main():
    slot, jobs = int(sys.argv[1]), sys.argv[2:]
    for job in jobs:
        parts = job.split("|", 3)     # the 4th part may hold a regex with | (--skill-pick)
        enc, script, units = int(parts[0]), parts[1], parts[2].split(",")
        extra = parts[3].split() if len(parts) > 3 else []
        secs = "900"                    # --secs N: a fight whose next form waits for a real knock-down (Sae's first unit)
        if "--secs" in extra:
            secs = extra[extra.index("--secs") + 1]
            del extra[extra.index("--secs"):extra.index("--secs") + 2]
        if "--pre" in extra:            # --pre persona+360+99+713: F9 lines before the battle, "+" for their spaces, ";" between
            i = extra.index("--pre") + 1
            extra[i] = extra[i].replace("+", " ")
        gate = []                       # --gate COND (no spaces): phase_test counts only while COND holds (Sae's hidden second form)
        if "--gate" in extra:
            gate = ["--gate", extra[extra.index("--gate") + 1]]
            del extra[extra.index("--gate"):extra.index("--gate") + 2]
        log(f"== {enc} phases: {job}")
        r = subprocess.run([PY, "-X", "utf8", "phase_test.py", "on", ROOT, script] + units + ["--enc", str(enc)] + gate, cwd=HERE,
                           capture_output=True, text=True)
        log((r.stdout.strip() or r.stderr[-400:]).replace("\n", " | "))
        try:
            if r.returncode == 0 and launch(slot):
                # the party guards; a fight whose first phase needs its parts beaten (Madarame's face, Sae's first form) attacks
                # them first: "--keys dik:39,dik:1C --aim Painter --aim-off <line> --then-keys dik:2E,dik:1C" in the job
                keys = [] if "--keys" in extra else ["--keys", "dik:2E,dik:1C"]
                c = subprocess.run([PY, "-X", "utf8", "battle_live.py", "record", str(enc), secs] + keys + ["--every", "1.2"] + extra,
                                   cwd=HERE, capture_output=True, text=True, timeout=int(secs) + 600)
                log("record:", " | ".join(c.stdout.strip().splitlines()[-1:]))
        except subprocess.TimeoutExpired:
            log("record timed out")
        finally:
            close()
            o = subprocess.run([PY, "-X", "utf8", "battle_test_script.py", "off"], cwd=HERE, capture_output=True, text=True)
            log(o.stdout.strip())
        src, dst = os.path.join(OUT, f"{enc:04X}_record"), os.path.join(OUT, f"{enc:04X}_phases")
        k = 2
        while os.path.exists(dst):
            dst, k = os.path.join(OUT, f"{enc:04X}_phases_{k}"), k + 1
        if os.path.isdir(src):
            shutil.move(src, dst)
            if os.path.exists(src + ".txt"):
                shutil.move(src + ".txt", dst + ".txt")
            log("kept as", os.path.basename(dst))
    log("night_phases done")


if __name__ == "__main__":
    main()
