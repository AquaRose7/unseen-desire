"""ANCHORS ON ONE VARIANT ONLY: a scene line can come in variants at the same moment (the lunch's dish, the friend invited, the
Confidant, a calendar state: several Msg_ commands at one frame, the game shows one). A cue anchored ("^" / "@") on a fragment
that only ONE variant holds is never said when the game shows another - E780_101's opening waited for "That grilled fish smells
good" and stayed silent on boiled-fish days (2026-12-03).

  evt_variants.py [E780_101 ...]      (no ids: every scene with a description file; E9xx left out)
Lists each anchor whose line has variants it does not match, with the variants. Fix by a fragment all of them share, or a timed
cue when the picture is the same for all.
"""
import io, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evt_timeline as et

D = os.path.dirname(HERE)


def main():
    ids = [a.upper() for a in sys.argv[1:] if not a.startswith("--")]
    codes = ids or sorted(f[:-4] for f in os.listdir(os.path.join(D, "scenes")) if re.fullmatch(r"E\d{3}_\d{3}\.txt", f) and not f.startswith("E9"))
    n = 0
    for code in codes:
        path = et.find(code)
        if not path: continue
        cues = [l.rstrip("\n") for l in io.open(os.path.join(D, "scenes", code + ".txt"), encoding="utf-8") if l[:1] in "^@"]
        if not cues: continue
        try:
            e = et.Evt(path); lines = et.lines_of(code)
        except Exception:
            continue
        by_frame = {}
        for c in e.commands:
            if c["tag"] != "Msg_": continue
            t = et.line_text(lines, c["data"], e.e)[1].split(" / choice:")[0]
            if t: by_frame.setdefault(c["start"], []).append(t)
        for cue in cues:
            frag = cue[1:].split("=>")[0].strip()
            if not frag: continue
            for fr, texts in by_frame.items():
                hit = [t for t in texts if frag.lower() in t.lower()]
                other = sorted({t for t in texts if frag.lower() not in t.lower()})
                if hit and other:
                    n += 1
                    print("%s\t%.1f s\t%s\tmatches %d of %d variants; e.g. not: %s" % (code, fr / 30.0, cue[:70], len(hit), len(texts), other[0][:80]))
                    break
    print("%d anchors on one variant only" % n)


if __name__ == "__main__":
    main()
