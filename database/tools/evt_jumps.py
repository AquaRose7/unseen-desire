"""THE PARTS A RECORDING NEVER SAW: a scene's own frame jumps (EVT command FrJ_, its first int = the frame it jumps to) skip a part
of the scene - a short version (E090_100 skips the guillotine's middle), a branch by a choice (E389_010), or a block per Confidant
at rank 10 (E450_101: only Sae's played on a May save; 2026-12-03). The game decides each jump as it plays (the same command at the
same frame is taken in E090_100 and not in E090_001), so a recording shows only the parts its save and choices played.

  evt_jumps.py [--why] [E450_101 ...]      (no ids: every recorded scene; E9xx left out; --why: the last choice and the last
  script step before each jump, and the skipped part's first line; the jump's own CONDITION, a flag or a count F9's "bit" /
  "bitoff" / "count" lines can set - E762_001's rush plays "if flag 3839 on", 2026-12-03; a part another recording of the
  scene played, <id>_b2 and the like, is not listed)
Lists each jump the recording TOOK (no picture or line between the jump and its target, pictures after it) whose skipped frames hold
game lines or people placed - content no description has seen. Then the scene's script (tools\\evt_timeline.py), its .flow
(scene_scripts.decompiled) and a recording with the right state (scene_capture.py "450_101=confidant 13 10|...") show the rest.
"""
import io, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evt_timeline as et

D = os.path.dirname(HERE)
REC = os.path.join(D, "screenshots", "scenes")


def seen_frames(code):
    folder = os.path.join(REC, code)
    fr = set()
    for f in os.listdir(folder):
        m = re.fullmatch(r"f(\d{5})(?:_line)?\.jpg", f)
        if m: fr.add(int(m.group(1)))
    p = os.path.join(folder, "lines.txt")
    if os.path.exists(p):
        for l in io.open(p, encoding="utf-8", errors="replace"):
            m = re.match(r"(\d+)\t", l)
            if m: fr.add(int(m.group(1)))
    return sorted(fr)


def main():
    ids = [a.upper() for a in sys.argv[1:] if not a.startswith("--")]
    codes = ids or sorted(d for d in os.listdir(REC) if re.fullmatch(r"E\d{3}_\d{3}", d) and not d.startswith("E9"))
    n = 0
    for code in codes:
        path = et.find(code)
        if not path: continue
        e = et.Evt(path)
        jumps = [(c["start"], e.ints(c["data"])[0]) for c in e.commands
                 if c["tag"] == "FrJ_" and len(c["data"]) >= 4 and not c["off"]]
        if not jumps: continue
        fr = seen_frames(code)
        if not fr: continue
        # a part another recording of the scene played (<id>_b2, _n1 ... beside the main one) is seen
        alsos = [seen_frames(d) for d in os.listdir(REC) if d.startswith(code + "_") and "_prev" not in d
                 and os.path.isdir(os.path.join(REC, d))]
        lines = {}
        try:
            lines = et.lines_of(code)
        except Exception:
            pass
        for s, t in sorted(set(jumps)):
            if t <= s + 30: continue                                    # a loop back or a tiny step
            inside = [f for f in fr if s + 3 < f < t - 3]
            after = [f for f in fr if f >= t - 3]
            if inside or not after: continue                            # the jump was not taken (or the recording ended)
            if any(len([f for f in o if s + 3 < f < t - 3]) >= 2 for o in alsos): continue   # another recording played it
            skipped = [c for c in e.commands if s < c["start"] < t]
            talk = [c for c in skipped if c["tag"] == "Msg_"]
            people = sorted({e.who(c["obj"]) for c in skipped if c["tag"] == "MSD_" and e.objects.get(c["obj"])})
            if not talk and not people: continue
            n += 1
            print("%s\tjump %d -> %d (%.1f - %.1f s)\t%d lines\t%s" % (code, s, t, s / 30.0, t / 30.0, len(talk), ", ".join(people)[:120]))
            if "--why" in sys.argv:
                when = sorted({et.Evt.cond_text(c) for c in e.commands
                               if c["tag"] == "FrJ_" and c["start"] == s and len(c["data"]) >= 4 and e.ints(c["data"])[0] == t
                               and not c["off"]})
                print("      taken %s (the skipped part plays when it is not)" % " / ".join(when))
                # by start frame (the file's order is not the clock's): the last of each is the one just before the jump
                before = sorted((c for c in e.commands if c["start"] <= s and c["tag"] in ("Msg_", "Scr_")), key=lambda c: c["start"])
                ch = [c for c in before if c["tag"] == "Msg_" and len(c["data"]) >= 4 and e.ints(c["data"][:4])[0] & 2]
                sc = [c for c in before if c["tag"] == "Scr_" and len(c["data"]) >= 8]
                if ch:
                    print("      last choice at %d: %s" % (ch[-1]["start"], et.line_text(lines, ch[-1]["data"], e.e)[1][-110:]))
                if sc:
                    print("      last script step at %d: procedure %d" % (sc[-1]["start"], e.ints(sc[-1]["data"][:8])[1]))
                if talk:
                    print("      skipped, first line: %s" % et.line_text(lines, talk[0]["data"], e.e)[1][:110])
    print("%d jumps taken over lines or people" % n)


if __name__ == "__main__":
    main()
