"""TIMED LINES NO RECORDING SAYS: the mod passes a timed cue unsaid when the scene's clock JUMPS over it (CutsceneDescriptions: a
jump of more than 2 s is a first look; SceneScript.Due passes a cue more than 1 s late on a first look). A scene's own frame jumps
(FrJ_) do that too: E762_001's opening "gray picture" sat at 0.5 s, the clock jumps 2 -> 290 on the first shift, and the line was
never said (2026-12-03). This replays each recording's clock through that rule and lists the timed cues it passes, unless another
recording of the scene (<id>_b2 ...) says them.

  evt_passed.py [E762_001 ...]      (no ids: every scene file with a recording)
  evt_passed.py --landing [ids]     (the other way round: cues a jump's landing says although they sit in the part it skipped)
A gap between two pictures counts as a jump only when the scene has a FrJ_ there of more than 2 s (pictures come every 15 frames,
so a 1.6 s jump looks like a 2.5 s gap); a recording that starts late is read from frame 0. A cue listed is either a branch's
(its part is jumped over on this path: check another recording covers it) or misplaced (move it to where the clock lands).
A cue another recording says is not listed - even when it is said there over another picture (E762_001's gray line was said over
the store on a friend's shift): look at the pictures.
"""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evt_timeline as et
from evt_jumps import seen_frames

D = os.path.dirname(HERE)
SCENES = os.path.join(D, "scenes")
REC = os.path.join(D, "screenshots", "scenes")
JUMP = 2.0 * 30      # frames: CutsceneDescriptions.SkipJumpSeconds
LATE = 1.0           # seconds: SceneScript.Due's first-look limit


def timed(code):
    out = []
    for l in open(os.path.join(SCENES, code + ".txt"), encoding="utf-8"):
        m = re.match(r"(\d+):(\d+(?:\.\d+)?) (.*)", l.rstrip("\r\n"))
        if m: out.append((int(m.group(1)) * 60 + float(m.group(2)), m.group(3)))
    return sorted(out, key=lambda c: c[0])


def jumps(code):
    try:
        e = et.Evt(et.find(code))
    except Exception:
        return []
    return [(c["start"], e.ints(c["data"])[0]) for c in e.commands
            if c["tag"] == "FrJ_" and len(c["data"]) >= 4 and not c["off"]]    # flags bit 0: the jump is switched off


def replay(cues, frames, fj):
    """(said, passed) cue indexes along one recording's clock."""
    if frames and frames[0] > 0 and not any(s <= 3 and abs(t - frames[0]) <= 15 for s, t in fj):
        frames = [0] + frames            # a recording that began late: the mod reads the scene from its start
    said, passed, nxt, first, prev = set(), set(), 0, True, None
    for f in frames:
        if prev is not None and f - prev > 15:
            # a real jump: a FrJ_ starting in the gap that lands near f and skips more than 2 s
            if any(prev <= s < f and t - s > JUMP and abs(t - f) <= 15 for s, t in fj): first = True
        while nxt < len(cues) and cues[nxt][0] <= f / 30.0:
            (passed if first and f / 30.0 - cues[nxt][0] > LATE else said).add(nxt)
            nxt += 1
        first = False
        prev = f
    return said, passed


def landing(only):
    """--landing: timed cues inside a skipped part but less than 1 s before the jump's TARGET - the path that jumps there says
    them (E765_001's photo line at 16.3, 0.87 s before the main path lands at 17.17; 2026-12-03). Fine when the cue's picture
    is the target's (an end shot), wrong when it belongs to the skipped part: anchor it on that part's own line, or "?flag"."""
    n = 0
    for fn in sorted(os.listdir(SCENES)):
        code = fn[:-4]
        if not fn.endswith(".txt") or (only and code not in only):
            continue
        cues = timed(code)
        for s, t in jumps(code) if cues else []:
            if t - s <= JUMP:
                continue
            for sec, text in cues:
                if s / 30.0 < sec <= t / 30.0 and t / 30.0 - sec <= LATE and not text.startswith(("?", "!")):
                    n += 1
                    print(f"{code}  jump {s} -> {t} ({s / 30:.2f} -> {t / 30:.2f})  {sec:.1f} {text[:100]}")
    print(n, "timed lines said at a jump's landing")


def main():
    only = [a for a in sys.argv[1:] if not a.startswith("--")]
    if "--landing" in sys.argv:
        return landing(only)
    n = 0
    for fn in sorted(os.listdir(SCENES)):
        code = fn[:-4]
        if not fn.endswith(".txt") or (only and code not in only) or not os.path.isdir(os.path.join(REC, code)):
            continue
        cues = timed(code)
        frames = sorted(seen_frames(code))
        if not cues or not frames:
            continue
        fj = jumps(code)
        said, passed = replay(cues, frames, fj)
        if not passed:
            continue
        others = [d for d in os.listdir(REC) if d.startswith(code + "_") and "_prev" not in d and os.path.isdir(os.path.join(REC, d))]
        for d in others:
            s2, _ = replay(cues, sorted(seen_frames(d)), fj)
            passed -= s2
        if not passed:
            continue
        n += 1
        print(f"{code}  (other recordings: {', '.join(d[len(code) + 1:] for d in others) or '-'})")
        for i in sorted(passed):
            print(f"   PASSED {cues[i][0]:6.1f}  {cues[i][1][:110]}")
    print(n, "scenes with timed lines no recording says")


if __name__ == "__main__":
    main()
