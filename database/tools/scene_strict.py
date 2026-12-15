"""SCENE STRICT CHECK (2026-11-27): the mod matches a scene's anchors FORWARD from the last one said (SceneScript.OnLine), so an
anchor whose words appear in an earlier line fires there and every cue between is never said - scene_order.py --check does not
warn. This replays each file and lists the anchored cues that are not said (a cue of another choice's branch is expected).
With --all: every scene file that has a recording. Strict replay: every cue line of a scene file must be said once in scene_order.py --check. python strict_check.py <id> ..."""
import os, re, subprocess, sys
D = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database"
T = os.path.join(D, "tools")


def strict(code):
    lines = open(os.path.join(D, "scenes", code + ".txt"), encoding="utf-8").read().splitlines()
    cues = [l for l in lines if not l.startswith("#") and "=>" in l]   # anchored only: --check does not replay timed cues
    r = subprocess.run([sys.executable, "-X", "utf8", os.path.join(T, "scene_order.py"), "--check", code],
                       capture_output=True, text=True, encoding="utf-8", errors="replace", cwd=T)
    said = [l.split(">>", 1)[1].strip() for l in r.stdout.splitlines() if ">>" in l]
    said = [s.replace("(when the window closes) ", "") for s in said]
    missing = []
    for c in cues:
        text = c.split("=>", 1)[1].strip() if "=>" in c else re.sub(r"^\d+:[\d.]+\s+", "", c)
        if not any(text[:60] in s or s[:60] in text for s in said):
            missing.append(c[:110])
    return len(cues), len(said), missing


if __name__ == "__main__":
    bad = 0
    codes = [a for a in sys.argv[1:] if not a.startswith("--")]
    if "--all" in sys.argv:
        import glob
        codes = sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(D, "scenes", "E*.txt"))
                       if os.path.exists(os.path.join(D, "screenshots", "scenes", os.path.basename(p)[:-4], "lines.txt")))
    for code in codes:
        n, s, miss = strict(code)
        if miss:
            bad += 1
            print(code, f"{s} said of {n}; NOT SAID:")
            for m in miss: print("    ", m)
    print("checked", len(codes), "scenes;", bad, "with unsaid cues")
