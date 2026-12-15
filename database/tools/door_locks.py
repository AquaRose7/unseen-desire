#!/usr/bin/env python3
"""DOORS A SCRIPT KEEPS SHUT (RE_FINDINGS §131): a Palace door's procedure in FIELD\\DOOR\\FDOOR<major>_<minor>.BF (door_%04X, the id = room
key x 1600 + resId, §57f) that refuses under story flags - `if (BIT_CHK(7550) == 1 && BIT_CHK(7613) == 0) { NOT_OPEN(); ... } else
{ NORMAL_OPEN(); }` (155_3's door 1602: Yusuke's "It does not seem to be opening... some type of special door"). The walk map leaves
every door out, so the mod routed through it. Read here: the condition of a NOT_OPEN branch made only of BIT_CHK comparisons joined by
&&, in the door procedure or the one it calls; a refusal that hangs on anything else (the side he comes from, a count, an item) is
printed and left out.

Writes p5r.accessibility\\navmesh\\door_locks.txt: "F155_003 1602 7550=1 7613=0" = field, door id, the flowscript bits that hold
it shut (all of them as written).
Usage: python door_locks.py [--write] [filter]     (filter: FDOOR stem prefix, default FDOOR1)"""
import glob, os, re, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import action_hits as ah  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "door_locks.txt")
COND = re.compile(r"\(?BIT_CHK\((\d+)\) == ([01])\)?")


def flow_text(src):
    os.makedirs(ah.DOOR_CACHE, exist_ok=True)
    flow = os.path.join(ah.DOOR_CACHE, os.path.basename(src)[:-3] + ".flow")
    if not os.path.exists(flow): subprocess.run([ah.BF_DECOMPILER, src, flow], capture_output=True)
    return open(flow, encoding="utf-8", errors="replace").read() if os.path.exists(flow) else ""


def lock_of(body):
    """The bits of the `if (...) { NOT_OPEN(); ...} else { NORMAL_OPEN(); }` in this body: [(bit, value)], or None (no such branch),
    or "other" (a NOT_OPEN under a condition this reader does not take)."""
    if "NOT_OPEN();" not in body: return None
    if "if (" not in body and "switch" not in body: return []   # refuses always (155_6's door 7: `NOT_OPEN();` alone)
    m = re.search(r"if \((.*?)\)\s*\{\s*NOT_OPEN\(\);(.*?)\}\s*else\s*\{\s*NORMAL_OPEN\(\);", body, re.S)
    if not m: return "other"
    parts = [p.strip() for p in m.group(1).split("&&")]
    conds = []
    for p in parts:
        c = COND.fullmatch(p) or COND.fullmatch(p.strip("()"))
        if not c: return "other"
        conds.append((int(c.group(1)), int(c.group(2))))
    return conds


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "FDOOR1")
    if write and any(not a.startswith("--") for a in sys.argv[1:]):
        sys.exit("--write rewrites the whole table: run it without a filter (a filter would leave only its own rows)")
    src_dir = os.path.join(ah.dm.EXTRACT.replace("BASE", "EN"), "FIELD", "DOOR")
    rows = []
    for src in sorted(glob.glob(os.path.join(src_dir, flt + "*.BF"))):
        m = re.fullmatch(r"FDOOR(\d+)_(\d{3})\.BF", os.path.basename(src))
        if not m: continue
        field = "F%03d_%s" % (int(m.group(1)), m.group(2))
        text = flow_text(src)
        bodies = dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
        for name, body in bodies.items():
            d = re.fullmatch(r"door_([0-9A-Fa-f]{4})", name)
            if not d: continue
            lock = lock_of(body)
            if lock is None:
                for callee in re.findall(r"(\w+)\(\);", body):
                    if callee in bodies and callee != name:
                        lock = lock_of(bodies[callee])
                        if lock is not None: break
            if lock is None: continue
            door = int(d.group(1), 16)
            if lock == "other":
                print(f"{field} door {door}: refuses under another condition - left out")
                continue
            rows.append((field, door, lock))
            print(f"{field} door {door}: shut while " + " and ".join(f"bit {b} {'on' if v else 'off'}" for b, v in lock))
    print(len(rows), "doors")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as o:
            o.write("# door_locks.py --write: field, door id (room key x 1600 + resId), the flowscript bits that keep it shut while all hold (bit=1 on, bit=0 off)\n")
            o.write("\n".join(f"{f} {d} " + " ".join(f"{b}={v}" for b, v in lock) for f, d, lock in rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
