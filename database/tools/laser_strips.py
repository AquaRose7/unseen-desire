#!/usr/bin/env python3
"""LASER LINES WITH NO WAY THROUGH (RE_FINDINGS section 115): a nameless hit whose procedure calls FLD_GIMMICK_RAY_HIT pushes Joker back and raises the
security, with no prompt. The field's hit script says which: a strip on each side of a net of beams (153_2's D153_02_LASER_BACK01 / 02; 153_3, 153_6, 156_7). The mod
closes each in the walk map while the game has it on (Native\\Beams): whether it is, its flags and its rectangle come from the game's own records at that index.

Writes navmesh/laser_strips.txt: "F153_002 46 47", a field and its hit indexes.
Usage: python laser_strips.py [--write]"""
import glob
import os
import re
import shutil
import subprocess
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import hits, procedures  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = os.path.join(HERE, "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
OUT = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh", "laser_strips.txt")
CALL = "FLD_GIMMICK_RAY_HIT"


def main():
    write = "--write" in sys.argv
    rows = []
    with tempfile.TemporaryDirectory() as work:
        for bf in sorted(glob.glob(r"D:\P5R_Extracted\EN\FIELD\HIT\FHIT_1*_00.BF")):
            name = os.path.basename(bf)
            copy = os.path.join(work, name)
            shutil.copy2(bf, copy)
            subprocess.run([TOOL, copy], capture_output=True, timeout=180)
            flow = copy[:-3] + ".flow"
            if not os.path.exists(flow):
                continue
            text = open(flow, encoding="utf-8", errors="replace").read()
            if CALL not in text:
                continue
            calling = {m.group(1) for m in re.finditer(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S) if CALL in m.group(2)}
            stem = "F" + name[5:-3]
            by_index, _ = procedures(stem)
            found = [i for i, h in enumerate(hits(stem)) if h[0x1C] in by_index and by_index[h[0x1C]][0] in calling]
            if found:
                rows.append(f"{stem[:8]} " + " ".join(str(i) for i in found))
                print(stem, len(found), "strips", flush=True)
    print(len(rows), "fields")
    if write:
        with open(OUT, "w", newline="\n") as f:
            f.write("# laser_strips.py --write: a field and the hits that push Joker back from a laser line\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
