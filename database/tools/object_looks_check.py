"""CHECK object_looks.txt (plan 2026-12-02-object-descriptions.md, Task 4): every `MMM_NNN#ID` names a check-table spot that area really has
(its HTB hits, any division), every `*#ID` an id some real-world area has; no key twice. Prints the problems and the counts.
Run: python object_looks_check.py      (exit 1 on a problem)   Runs WITHOUT -I (imports place_object_capture beside it)."""
import glob, os, struct, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import place_object_capture as po

LOOKS = os.path.join(HERE, "..", "gamedata", "object_looks.txt")


def area_ids():
    real = po.names(os.path.join(po.GAME, "EN", "FIELD", "FTD", "FLDCHECKNAME.FTD"))
    dng = po.names(os.path.join(po.GAME, "EN", "FIELD", "FTD", "FLDDNGCHECKNAME.FTD"))
    out = {}
    for htb in glob.glob(os.path.join(po.GAME, "BASE", "FIELD", "HIT", "F*.HTB")):
        stem = os.path.basename(htb)[:-4]
        if not stem[1:4].isdigit(): continue
        major = int(stem[1:4])
        if not (major <= 22 or 150 <= major < 190): continue
        chk = real if major <= 22 else dng   # a Palace's checks name from its own table (phase 4)
        for h in po.entries(open(htb, "rb").read(), 5, 0x3C):
            sub, tid = h[0x1E], struct.unpack_from("<h", h, 0x1A)[0]
            if sub not in (9, 10, 11) and 0 < tid < len(chk):   # 12 = a shop you enter: its name is the check table's too
                out.setdefault(stem[1:8], set()).add(tid)
    return out


def main():
    have = area_ids()
    every = set().union(*have.values())
    keys, bad = [], 0
    for raw in open(LOOKS, encoding="utf-8"):
        raw = raw.rstrip("\r\n")
        if not raw or raw[0] == "#" or "\t" not in raw: continue
        key = raw.split("\t", 1)[0]
        keys.append(key)
        area, _, sid = key.partition("#")
        if not sid.isdigit():
            print("BAD KEY:", key); bad += 1; continue
        if area == "*":
            if int(sid) not in every: print("NO SUCH ID anywhere:", key); bad += 1
        elif int(sid) not in have.get(area, set()):
            print("NOT IN THAT AREA:", key); bad += 1
    dupes = {k for k in keys if keys.count(k) > 1}
    for d in sorted(dupes): print("TWICE:", d); bad += 1
    print(f"{len(keys)} lines, {bad} problems")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
