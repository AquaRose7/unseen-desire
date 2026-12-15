"""THE STICK WALK AGAINST THE RAIL (plan 2026-11-12-stick-walk.md, Task 6; Haru: "the auto walk won't be worse than the old one at all"):
two outputs of palace_sweep.py on the same fields — the rail's (OLD) and the stick walk's (NEW) — row by row, by the row's name without its
direction and distance. A row is WORSE when the old walk ended on the prompt (PROMPT) and the new one did not, or the new one stopped / timed
out where the old one did not. Prints every worse row, the per-field counts, and the walking time of both (slower is not worse: Haru chose
walking speed). Exit 1 when any row is worse.
Usage: python sweep_compare.py <old.txt> <new.txt>      python sweep_compare.py --selftest"""
import re
import sys

ROW = re.compile(r"^  (\S[^ ]*(?: PROMPT)?)\s+(.*?)\s+prompt '([^']*)'.*?(?:\[(\d+\.\d) s\])?\s*$")
GOOD = {"PROMPT"}
BAD_NEW = {"STOPPED", "TIMEOUT"}


def base_name(row):
    row = re.sub(r",? \d+ of \d+$", "", row.strip())
    return re.split(r", (?:north|south|east|west|here|above|below)", row)[0].strip()


def parse(text):
    """{field: {name: (key, seconds)}}"""
    out, field = {}, None
    for line in text.splitlines():
        m = re.match(r"=== (\d+_\d+): ", line)
        if m:
            field = m.group(1)
            out.setdefault(field, {})
            continue
        if field is None or not line.startswith("  ") or line.startswith("  skip") or line.startswith("  gone") or line.startswith("  ("):
            continue
        m = ROW.match(line)
        if not m:
            continue
        key = m.group(1)
        # a row the walk key answered with "X, here." did not walk at all (the rail's 154_2 rows, the night of 2026-11-13: "Stairs Down 2" -> "Door,
        # here." in 0.0 s, counted as reached against a stick walk that went 69 m): HERE, compared only with another HERE
        if HERE.search(line):
            key = "HERE"
        out[field][base_name(m.group(2))] = (key, float(m.group(4)) if m.group(4) else None)
    return out


HERE = re.compile(r"prompt '[^']*'\s+[^\[]*, here\. \[0\.0 s\]")


def comparable(old_key, new_key):
    return (old_key == "HERE") == (new_key == "HERE")


def worse(old_key, new_key):
    if not comparable(old_key, new_key):
        return False
    if old_key in GOOD and new_key not in GOOD:
        return True
    return new_key in BAD_NEW and old_key not in BAD_NEW


def compare(old, new):
    lines, any_worse = [], False
    for field in sorted(set(old) | set(new)):
        o, n = old.get(field, {}), new.get(field, {})
        bad = [(name, o[name][0], n[name][0]) for name in sorted(set(o) & set(n)) if worse(o[name][0], n[name][0])]
        better = [name for name in set(o) & set(n) if n[name][0] in GOOD and o[name][0] not in GOOD and comparable(o[name][0], n[name][0])]
        apart = [name for name in set(o) & set(n) if not comparable(o[name][0], n[name][0])]
        ot = sum(v[1] or 0 for v in o.values()); nt = sum(v[1] or 0 for v in n.values())
        lines.append(f"{field}: old {sum(1 for v in o.values() if v[0] in GOOD)}/{len(o)} on the prompt, new {sum(1 for v in n.values() if v[0] in GOOD)}/{len(n)};"
                     f" better {len(better)}, WORSE {len(bad)}; walking {ot:.0f} s -> {nt:.0f} s"
                     + (f"; only old: {len(set(o) - set(n))}, only new: {len(set(n) - set(o))}" if set(o) ^ set(n) else "")
                     + (f"; not compared (one did not walk): {', '.join(sorted(apart))}" if apart else ""))
        for name, ok, nk in bad:
            lines.append(f"    WORSE  {name}: {ok} -> {nk}")
        any_worse |= bool(bad)
    return lines, any_worse


def selftest():
    old = ("=== 153_2: x\n"
           "  PROMPT     Chest, north, 4.0 meters, 1 of 2               prompt 'Chest'  [3.0 s]\n"
           "  PROMPT     Door, east, 9.0 meters, 2 of 2                 prompt 'Door'  [5.0 s]\n"
           "=== 153_2 totals {}\n")
    new = ("=== 153_2: x\n"
           "  PROMPT     Chest, south, 2.0 meters, 1 of 2               prompt 'Chest'  [4.0 s]\n"
           "  STOPPED    Door, east, 9.0 meters, 2 of 2                 prompt ''  stuck [9.0 s]\n"
           "=== 153_2 totals {}\n")
    lines, bad = compare(parse(old), parse(new))
    assert bad and any("WORSE  Door: PROMPT -> STOPPED" in l for l in lines), lines
    assert "walking 8 s -> 13 s" in lines[0], lines
    same, bad2 = compare(parse(old), parse(old))
    assert not bad2, same
    # the rail's "Door, here." (it never walked) against a stick walk that arrived without a prompt: not worse, not compared
    here_old = ("=== 154_2: x\n"
                "  PROMPT     Stairs Down 2, north east, 118 meters                prompt ''  Door, here. [0.0 s]\n")
    walked = ("=== 154_2: x\n"
              "  NO PROMPT  Stairs Down 2, north east, 68 meters                 prompt '' turned to yaw -140  [20.8 s]\n")
    lines3, bad3 = compare(parse(here_old), parse(walked))
    assert not bad3 and "not compared (one did not walk): Stairs Down 2" in lines3[0], lines3
    # a row whose OWN target is here (both walkers): still compared, and equal
    both = "=== 154_1: x\n  PROMPT     Bank Entrance, north, 0.3 meters, sealed             prompt ''  Bank Entrance, here. [0.0 s]\n"
    lines4, bad4 = compare(parse(both), parse(both))
    assert not bad4 and "not compared" not in lines4[0], lines4
    print("selftest OK")


if __name__ == "__main__":
    if sys.argv[1:] == ["--selftest"]:
        selftest()
        sys.exit(0)
    old, new = (parse(open(p, encoding="utf-8", errors="replace").read()) for p in sys.argv[1:3])
    lines, bad = compare(old, new)
    print("\n".join(lines))
    sys.exit(1 if bad else 0)
