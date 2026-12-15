r"""BATTLE MOMENTS: every cutscene a story battle's event script plays, with its lines and the conditions on its path (plan
database\plans\2026-11-29-battle-moments.md; RE_FINDINGS §146).

  python -X utf8 battle_moments.py <decompiled battle event scripts dir> <out dir> [ENC_HEX ...]

The scripts are EN\BATTLE\EVENT\SCRIPT\<encounter, 4 hex>.BF decompiled (BfDecompiler) to .flow / .msg. A moment = one cutscene call:
`h = BTL_CUTSCENE_LOAD(enc, n); BTL_CUTSCENE_LOADSYNC(h); BTL_CUTSCENE_PLAY(h, a, b, c, d); <lines>; [BTL_CUTSCENE_SYNC(h);]
BTL_CUTSCENE_END(h)` - its lines are the MSG / MSG_DEVIL / MSG_MIND / MSG_SYSTEM shown between PLAY and END (SEL choices too).
PLAY's arguments may name the script's globals (sVar0 = the boss's unit): their values come from the script's EXTRA procedure, one set per
flag branch (Kamoshida: 201 / 203 / 202, or 465 / 467 / 466 while BIT 11521 is on). Out: <out>\<ENC>.json, a list of
{proc, n, play: [a, b, c, d], cond: [if-texts on the path], lines: [{label, speaker, text}], sync}; and the globals per branch."""
import json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "field_moments"))
from moments import read_msgs   # noqa: E402

PROC = re.compile(r"^void (\w+)\(\)")
LOAD = re.compile(r"(\w+) = BTL_CUTSCENE_LOAD\(([^,]+), ([^)]+)\);")
PLAY = re.compile(r"BTL_CUTSCENE_PLAY\((\w+), ([^,]+), ([^,]+), ([^,]+), ([^)]+)\);")
END = re.compile(r"BTL_CUTSCENE_END\((\w+)\);")
SYNC = re.compile(r"BTL_CUTSCENE_SYNC\((\w+)\);")
MSG = re.compile(r"\b(MSG|MSG_DEVIL|MSG_MIND|MSG_SYSTEM)\((\w+), ")
SEL = re.compile(r"\bSEL\((\w+)\)")
ASSIGN = re.compile(r"^(sVar\d+) = (-?\w+);")
CALL = re.compile(r"^(\w+)\(\);$")


def num(tok):
    tok = tok.strip()
    try:
        return int(tok, 0)
    except ValueError:
        return tok


def procedures(lines):
    out, name, depth, body = {}, None, 0, []
    for raw in lines:
        s = raw.strip()
        m = PROC.match(s)
        if m and depth == 0:
            name, body = m.group(1), []
            continue
        if name is None:
            continue
        if s == "{":
            depth += 1
            if depth == 1:
                continue
        elif s == "}":
            depth -= 1
            if depth == 0:
                out[name] = body
                name = None
                continue
        body.append(s)
    return out


def globals_by_branch(procs):
    """The EXTRA procedure's global assignments: [(condition or None, {sVar: value})]."""
    extra = next((b for n, b in procs.items() if n.endswith("_EXTRA")), [])
    branches, cond, cur = [], None, {}
    for s in extra:
        if s.startswith("if (") or s.startswith("else if ("):
            if cur:
                branches.append((cond, cur))
            cond, cur = s, {}
        elif s == "else":
            if cur:
                branches.append((cond, cur))
            cond, cur = "else", {}
        else:
            m = ASSIGN.match(s)
            if m:
                cur[m.group(1)] = num(m.group(2))
    if cur:
        branches.append((cond, cur))
    return branches


def moments_of(procs, msgs, proc, stack=None, depth=0, seen=None):
    """The cutscene calls of one procedure (callees inlined, 3 deep), in order, each with the if-texts on its path."""
    stack = list(stack or [])
    seen = seen or set()
    out, open_cut, pending, conds = [], {}, None, []
    for s in procs.get(proc, []):
        if s.startswith("if (") or s.startswith("else if ("):
            pending = s
            continue
        if s == "else":
            pending = "else"
            continue
        if s == "{":
            conds.append(pending or "{")
            pending = None
            continue
        if s == "}":
            if conds:
                conds.pop()
            continue
        here = stack + [c for c in conds if c != "{"]
        m = LOAD.match(s)
        if m:
            open_cut[m.group(1)] = {"proc": proc, "enc": num(m.group(2)), "n": num(m.group(3)), "play": None, "cond": here,
                                    "lines": [], "sync": False}
            continue
        m = PLAY.search(s)
        if m and m.group(1) in open_cut:
            open_cut[m.group(1)]["play"] = [num(m.group(i)) for i in range(2, 6)]
            continue
        m = SYNC.search(s)
        if m and m.group(1) in open_cut:
            open_cut[m.group(1)]["sync"] = True
            continue
        m = END.search(s)
        if m and m.group(1) in open_cut:
            out.append(open_cut.pop(m.group(1)))
            continue
        for mm in list(MSG.finditer(s)) + list(SEL.finditer(s)):
            label = mm.group(2) if mm.re is MSG else mm.group(1)
            speaker, text = msgs.get(label, ("", ""))
            for c in open_cut.values():
                if c["play"] is not None:
                    c["lines"].append({"label": label, "speaker": speaker, "text": text})
        m = CALL.match(s)
        if m and m.group(1) in procs and depth < 3 and m.group(1) not in seen and not m.group(1).endswith("_EXTRA"):
            out += moments_of(procs, msgs, m.group(1), here, depth + 1, seen | {proc})
    return out


def main():
    src, dst = sys.argv[1], sys.argv[2]
    want = {a.upper() for a in sys.argv[3:]}
    os.makedirs(dst, exist_ok=True)
    total = 0
    for name in sorted(os.listdir(src)):
        if not name.endswith(".flow"):
            continue
        enc = name[:-5].upper()
        if want and enc not in want:
            continue
        lines = open(os.path.join(src, name), encoding="utf-8", errors="replace").read().splitlines()
        procs = procedures(lines)
        msgs = read_msgs(os.path.join(src, enc + ".msg"))
        moments = []
        for proc in procs:
            if proc.endswith("_EXTRA"):
                continue
            moments += moments_of(procs, msgs, proc)
        # a callee's moments also appear inlined in its caller: keep each (proc of the LOAD, n, cond) once
        uniq, keys = [], set()
        for m in moments:
            k = (m["proc"], m["n"], tuple(m["cond"]), tuple(l["label"] for l in m["lines"]))
            if k not in keys:
                keys.add(k)
                uniq.append(m)
        out = {"encounter": enc, "globals": globals_by_branch(procs), "moments": uniq}
        json.dump(out, open(os.path.join(dst, enc + ".json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
        total += len(uniq)
        print(f"{enc}: {len(uniq)} cutscene calls, {len({m['n'] for m in uniq})} distinct cutscenes, "
              f"{sum(1 for m in uniq if m['lines'])} with lines")
    print(total, "cutscene calls")


if __name__ == "__main__":
    main()
