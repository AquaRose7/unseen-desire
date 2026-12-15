r"""Which story moments of a Palace to REPLAY live (scene_live.py): batch.py's story moments, scored by what MOVES in them (objects x3,
people and clones x2, the party's own moves x1), variants of one scene kept once (the same first line), those already written left out,
and a procedure that calls a battle itself marked (replay it last: the battle ends the run).

  python -X utf8 pick_scenes.py <moments json dir> <decompiled flow root> "<field glob, e.g. F153_*>" [--min 6] > list.txt
Out: "field script procedure" lines for replay_batch, most action first; a "#" line before each with its score and first line."""
import collections, glob, json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import batch   # noqa: E402

WRITTEN = os.path.join(HERE, "..", "..", "field_moments")


def written():
    done = set()
    for p in glob.glob(os.path.join(WRITTEN, "F*.txt")):
        for line in open(p, encoding="utf-8"):
            if line.startswith("=="):
                done.add(line[2:].strip())
    return done


def body(flow_root, script, proc):
    path = os.path.join(flow_root, "EN", "SCRIPT", "FIELD", script + ".flow")
    if not os.path.exists(path):
        return ""
    out, on = [], False
    for line in open(path, encoding="utf-8", errors="replace"):
        if re.match(rf"void {re.escape(proc)}\(\)", line):
            on = True
        elif on and line.startswith("// Procedure Index"):
            break
        if on:
            out.append(line)
    return "".join(out)


def main():
    jdir, flow, pattern = sys.argv[1], sys.argv[2], sys.argv[3]
    least = int(sys.argv[sys.argv.index("--min") + 1]) if "--min" in sys.argv else 6
    done, seen, rows = written(), set(), []
    for path in sorted(glob.glob(os.path.join(jdir, pattern + ".json"))):
        field = os.path.basename(path)[:-5]
        moments = {(m["script"], m["proc"]): m for m in json.load(open(path, encoding="utf-8"))}
        for script, proc, first in batch.story_moments(path):
            m = moments.get((script, proc))
            if m is None or proc in done or not script.startswith("FSCR"):
                continue
            acts = collections.Counter(m["actors"].get(s["actor"], {}).get("who", "?").split(":")[0]
                                       for s in m["steps"] if s["op"] == "anim" and s["index"] not in (0, None))
            score = acts["obj"] * 3 + (acts["npcid"] + acts["clone"] + acts["char"]) * 2 + acts["pc"] + acts["member"] + acts["party"]
            key = (field, (first or "")[:40])
            if score < least or key in seen:
                continue
            seen.add(key)
            b = body(flow, script, proc)
            battle = bool(re.search(r"CALL_BATTLE|CALL_ENCOUNT|BATTLE\(", b))
            rows.append((battle, -score, field, script, proc, first or ""))
    rows.sort()
    for battle, score, field, script, proc, first in rows:
        print(f"# {-score}{' BATTLE' if battle else ''} | {first[:70]}")
        print(f"{field} {script} {proc}")
    print(f"# {len(rows)} scenes", file=sys.stderr)


if __name__ == "__main__":
    main()
