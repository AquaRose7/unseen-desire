"""LINES SAID LATE (plan database\\plans\\2026-12-02-scene-recheck.md, step 3; Haru: "check that they play in the good part").

An anchored cue ("^fragment => text") is said at its game line. When the PICTURE it describes came up seconds earlier - a camera
cut or a fade-in in the scene's own script - the listener hears it late: the recheck moved ~80 of these (an opening said at the first
line 3 s in, "A white flash; back in ..." 4 - 5 s after the flash). This lists the candidates left: a "^" cue whose game line comes
--min seconds (2.0) or more after the last cut / fade-in before it, with nothing else said in between (no other cue, no game line).

  evt_timing.py [--min=2.0] [--early] [E297_002 ...]   (--early: also timed lines said 0.3 - 1.5 s before a cut)     (no ids: every played scene with a description file; E9xx left out)
Prints: scene, the cue, the change's second, the line's second, the gap. A candidate is not a bug by itself: a cue about something
that happens AT the line (a reaction, a gesture) belongs there - the pictures decide (tools\\evt_sheet.py).
"""
import io, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evt_gaps as g, evt_timeline as et

MIN = next((float(a.split("=")[1]) for a in sys.argv if a.startswith("--min=")), 2.0)
ids = [a.upper() for a in sys.argv[1:] if not a.startswith("--")]
D = g.D


def main():
    files = sorted(f[:-4] for f in os.listdir(os.path.join(D, "scenes")) if re.fullmatch(r"E\d{3}_\d{3}\.txt", f))
    codes = ids or [c for c in files if not c.startswith("E9")]
    n = 0
    for code in codes:
        got = g.layout(code)
        if not got: continue
        evt, said, changes, unplaced = got
        cuts = sorted(f for f, w in changes if w.startswith(("CAMERA", "FADE")))
        said = sorted(said)
        for i, (s, e, w) in enumerate(said):
            if not w.startswith("^ "): continue
            prev_end = max((x[1] for x in said[:i] if x[0] < s), default=-1)   # the END of what was said before
            before = [c for c in cuts if prev_end < c < s]
            if not before: continue
            c = before[-1]
            if (s - c) / 30.0 >= MIN:
                n += 1
                print("%s\t%.1f -> %.1f\t%.1f s late?\t%s" % (code, c / 30.0, s / 30.0, (s - c) / 30.0, w[2:90]))
    print("%d candidates (a ^ cue %.1f s+ after the last cut / fade with nothing said between)" % (n, MIN))
    if "--early" not in sys.argv: return
    # the other side: a TIMED line said 0.3 - 1.5 s before a cut / fade-in (it may describe the shot that comes next)
    m = 0
    for code in codes:
        got = g.layout(code)
        if not got: continue
        evt, said, changes, unplaced = got
        cuts = sorted(f for f, w in changes if w.startswith(("CAMERA", "FADE")))
        for s0, e, w in said:
            if not w.startswith("timed: "): continue
            nxt = [c for c in cuts if 9 <= c - s0 <= 45]
            if nxt and not [c for c in cuts if 0 <= s0 - c <= 15]:
                m += 1
                print("EARLY? %s	%.1f -> cut %.1f	%s" % (code, s0 / 30.0, nxt[0] / 30.0, w[7:90]))
    print("%d timed lines 0.3 - 1.5 s before a cut with no cut just before them" % m)


if __name__ == "__main__":
    main()
