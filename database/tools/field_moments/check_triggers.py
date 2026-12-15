r"""Do the field moments' descriptions trigger RIGHT? (Haru, 2026-11-28: "check that they trigger right, mean if we go to a puzzle and
press on it and we do cancel or another choice they won't miss trigger".)

  python -X utf8 check_triggers.py <moments json dir> <database\field_moments dir>

For every "^fragment" (said before a line): every line of its moment holding the fragment must be preceded, on ITS branch, by what the
description is about (the nearest animation or fixed shot before it) and that must play on every path that shows the line - its story
flags "n=v" and the player's choices "sel:<label>=k" all among the line's (a script's test of the place, "?...", is no player's cancel). A line reachable after
"Maybe later" while the action needs "Use the medal" FAILS. For "@fragment" (said once the line's window closes): the next action after
the line (an animation, a shot, a fade to black) must play whenever the line did. Prints each anchor with the choices it rides on; exits 1 on a FAIL."""
import json, os, re, sys

ANCHOR = re.compile(r"^([\^@])(.*?)=>(.*)$")


STRICT = re.compile(r"^(\d+=\d|!?sel:.+|selx:.+)$")     # a story flag or a PLAYER'S CHOICE: what a cancel or another answer changes


def is_shown(s, after=False):
    """What a description can be about: an animation (an action, a held pose), a fixed shot, or - after a line - a fade to black."""
    if s["op"] == "anim":
        return s["index"] not in (0, None)
    if s["op"] == "camera":
        return not s["computed"]
    return after and s["op"] == "fade" and s["dir"] == "out"


def anchors_of(path):
    out, proc = [], None
    for raw in open(path, encoding="utf-8"):
        line = raw.strip()
        if line.startswith("=="):
            proc = line[2:].strip()
            continue
        m = ANCHOR.match(line)
        if m and proc:
            out.append((proc, m.group(1), m.group(2).strip(), m.group(3).strip()))
    return out


COND = re.compile(r"^([?!])(\d+)\s*")


def own_terms(text):
    """The description's own flag conditions, written first in its text (SceneScript.Conditioned: "?n" said only while flag n is on,
    "!n" only while it is off): they hold whenever it is said, so they count among its line's terms."""
    terms = set()
    m = COND.match(text)
    while m:
        terms.add(f"{m.group(2)}={1 if m.group(1) == '?' else 0}")
        text = text[m.end():]
        m = COND.match(text)
    return terms


def check(moments, proc, kind, frag, text=""):
    """[(verdict, detail)] for every line of the moment(s) named proc that holds frag."""
    res, f = [], frag.lower()
    for m in moments:
        if m["proc"] != proc:
            continue
        steps = m["steps"]
        for i, s in enumerate(steps):
            if s["op"] != "msg" or f not in (s["text"] or "").lower():
                continue
            line_terms = set(s["when"]) | own_terms(text)
            if kind == "^":
                acts = [a for a in steps[:i] if is_shown(a)]
                if not acts:
                    res.append(("FAIL", f"{m['script']}: nothing plays before \"{frag}\""))
                    continue
                act = acts[-1]
            else:
                acts = [a for a in steps[i + 1:] if is_shown(a, after=True)]
                if not acts:
                    res.append(("FAIL", f"{m['script']}: nothing plays after \"{frag}\""))
                    continue
                act = acts[0]
            missing = {t for t in set(act["when"]) - line_terms if STRICT.match(t)}       # the place's own tests are no cancel
            choices = sorted(t for t in line_terms if "sel" in t[:5])
            if missing:
                res.append(("FAIL", f"{m['script']}: the action needs {sorted(missing)} that \"{frag}\" does not (line under {sorted(line_terms)})"))
            else:
                res.append(("OK", f"{m['script']}: rides on {choices or 'no choice'}"))
    if not res:
        res.append(("FAIL", f"no line holds \"{frag}\""))
    return res


def selftest():
    """The check catches a cancel: the action plays only on "Use the medal" (sel=0), the anchored line shows on "Maybe later" too."""
    def moment(line_when, act_when):
        return [{"proc": "P", "script": "T", "actors": {}, "steps": [
            {"op": "sel", "label": "L", "when": []},
            {"op": "anim", "actor": "h", "index": 60, "when": act_when},
            {"op": "msg", "text": "Looks like it worked", "when": line_when}]}]
    assert check(moment(["sel:L=0"], ["sel:L=0"]), "P", "^", "Looks like")[0][0] == "OK"
    assert check(moment([], ["sel:L=0"]), "P", "^", "Looks like")[0][0] == "FAIL"              # the line on every answer
    assert check(moment(["sel:L=1"], ["sel:L=0"]), "P", "^", "Looks like")[0][0] == "FAIL"     # the line on the other answer
    assert check(moment([], ["selx:var5 != 0"]), "P", "^", "Looks like")[0][0] == "FAIL"       # a choice tested another way
    assert check(moment([], ["?sVar0 >= 0"]), "P", "^", "Looks like")[0][0] == "OK"            # the script's own test of a model
    assert check(moment([], []), "P", "^", "not there")[0][0] == "FAIL"
    assert check(moment([], ["7630=0"]), "P", "^", "Looks like")[0][0] == "FAIL"                   # the action on a flag, the line not
    assert check(moment([], ["7630=0"]), "P", "^", "Looks like", "!7630 A statue.")[0][0] == "OK"  # the description says it only then
    assert check(moment([], ["7630=0"]), "P", "^", "Looks like", "?7630 A statue.")[0][0] == "FAIL"  # the wrong way round
    print("selftest OK")


def main():
    if sys.argv[1:] == ["--selftest"]:
        return selftest()
    jdir, tdir = sys.argv[1], sys.argv[2]
    bad = 0
    for name in sorted(os.listdir(tdir)):
        if not name.endswith(".txt"):
            continue
        field = name[:-4]
        jp = os.path.join(jdir, field + ".json")
        if not os.path.exists(jp):
            continue
        moments = json.load(open(jp, encoding="utf-8"))
        for proc, kind, frag, text in anchors_of(os.path.join(tdir, name)):
            for verdict, detail in check(moments, proc, kind, frag, text):
                print(f"{verdict} {field} {proc} {kind}{frag} - {detail}")
                bad += verdict == "FAIL"
    print("ALL OK" if bad == 0 else f"{bad} FAIL")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
