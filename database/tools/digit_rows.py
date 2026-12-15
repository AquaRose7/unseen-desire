#!/usr/bin/env python3
"""ROWS OF PEDESTALS THAT SPELL A CODE (Futaba's Chamber of Guilt, 155_3; RE_FINDINGS §131): each row is a five-digit number the
game keeps in one flowscript COUNT, a leading 1 before the digits (101010 = "B01010"). A pedestal's hit runs D155_03_GIM_<row><nn>
(FHIT), which reads an event script whose `<proc>_SET` names the digit it flips (`sVar5 = 10000` ... `1`) and calls COUNT_FLAG_CHECK
(GET_COUNT(160) / GET_COUNT(164)): the digit 0 -> 1, 1 -> 0. The row's procedure with no digit is its check (the Shining Coffin). The
game compares the whole COUNT with the code (FSCR0155_003_110: 101010, then 110011 and 101100), so the code's first digit is the
10000s - the order the rows are listed in.

Writes p5r.accessibility\\navmesh\\digit_rows.txt: "F155_003_00 17 B 1 160 10000" = HTB stem, hit index, the row's letter (the
code's own: B01010, R01100), the digit's place in the code (1 - 5; 0 = the row's check), the COUNT, the digit's place value.
Usage: python digit_rows.py [--write] [filter]     (filter: a stem prefix, default F1)"""
import glob, os, re, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import walkin_exits as we  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "digit_rows.txt")
PLACES = {10000: 1, 1000: 2, 100: 3, 10: 4, 1: 5}


def event_script(major, minor, k):
    """{name: body} of FSCR0mmm_nnn_kkk (EN first, then BASE), decompiled once into the hit cache."""
    for side in ("EN", "BASE"):
        src = os.path.join(we.EX, side, "SCRIPT", "FIELD", "FSCR%04d_%03d_%03d.BF" % (major, minor, k))
        if not os.path.exists(src): continue
        flow = os.path.join(we.CACHE, "FSCR%04d_%03d_%03d.flow" % (major, minor, k))
        if not os.path.exists(flow): subprocess.run([we.BF_DECOMPILER, src, flow], capture_output=True)
        if os.path.exists(flow):
            return dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", open(flow, encoding="utf-8", errors="replace").read(), re.S))
    return {}


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    if write and any(not a.startswith("--") for a in sys.argv[1:]):
        sys.exit("--write rewrites the whole table: run it without a filter (a filter would leave only its own rows)")
    rows = []
    for p in sorted(glob.glob(os.path.join(we.EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(p)[:-4]
        if not re.fullmatch(r"F1\d\d_\d{3}_\d{2}", stem): continue
        hits = we.hits(stem)
        by_index, by_name = we.procedures(stem)
        major, minor = int(stem[1:4]), int(stem[5:8])
        for i, h in enumerate(hits):
            if len(h) < 0x1F or h[0x1C] not in by_index: continue
            name, body = by_index[h[0x1C]]
            m = re.fullmatch(r"(\w+)_GIM_([A-Z])(\d\d)", name)
            if not m: continue
            main_call = re.search(r"(\w+)\(\);", body)
            main_body = by_name.get(main_call.group(1), "") if main_call else ""
            read = re.search(r"FLD_SCRIPT_READ\((\d+), (\d+), (\d+)\)", main_body)
            if not read: continue
            script = event_script(int(read.group(1)), int(read.group(2)), int(read.group(3)))
            check = script.get("COUNT_FLAG_CHECK", "")
            count = re.search(r"GET_COUNT\((\d+)\)", check)
            proc = script.get(name + "_SET")
            if not count or proc is None: continue
            value = re.search(r"sVar5 = (\d+);", proc)
            model = re.search(r"sVar6 = FLD_OBJ_CNV_RESHND\((\d+)\);", proc)   # the pedestal's model: its animation is the light
            place = PLACES.get(int(value.group(1))) if value else 0
            if value and place is None: continue
            rows.append((stem, i, m.group(2), place, int(count.group(1)), int(value.group(1)) if value else 0, int(model.group(1)) if model else -1))
            print(f"{stem} hit {i} {name}: row {m.group(2)}, " + (f"digit {place} (COUNT {count.group(1)} x {value.group(1)})" if value else f"its check (COUNT {count.group(1)})"))
    rows.sort(key=lambda r: (r[0], r[2], r[3] if r[3] else 9))
    print(len(rows), "rows")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as o:
            o.write("# digit_rows.py --write: HTB stem, hit index, the row's letter, the digit's place in the code (1 - 5, 0 = the row's check), "
                    "the flowscript COUNT holding the row (a leading 1, then the digits), the digit's place value, the pedestal's model "
                    "(its laid-out id; its animation is the light: 1 then 2 lit, 3 then 0 dark; -1 none)\n")
            o.write("\n".join(" ".join(str(x) for x in r) for r in rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
