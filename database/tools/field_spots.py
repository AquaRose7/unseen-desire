#!/usr/bin/env python3
"""Every interaction spot of a field, by KIND, named through the table the mod uses for that kind (RE_FINDINGS §57b):
sub-type 9 = FLDACTIONNAME (Crawl, Pull Lever), 11 = FLDPLACENAME (exits), else FLDDNGCHECKNAME (Palaces; overworld
spots print with the dungeon table too — use FLDCHECKNAME there). Sub-type 14 is printed with its +0x1C byte (a running
number per field: cover spots? not confirmed live). One line per FBN/HTB pair: "s<sub-type>/p<prompt> name xCount".
Usage: python field_spots.py F151      (every file whose name starts with that)"""
import struct, glob, os, sys, collections
EX = r"D:\P5R_Extracted"
def ftd(name):
    d = open(os.path.join(EX, "EN", "FIELD", "FTD", name), "rb").read()
    n = struct.unpack_from(">H", d, 0x0E)[0]; out = []
    for i in range(n):
        off = struct.unpack_from(">i", d, 0x10 + i*4)[0]
        if off <= 0 or off + 4 > len(d): out.append(""); continue
        ln = min(d[off], len(d) - off - 4)
        out.append(bytes(b for b in d[off+4:off+4+ln] if 32 <= b < 127).decode().strip())
    return out
CHK, ACT, PLACE = ftd("FLDDNGCHECKNAME.FTD"), ftd("FLDACTIONNAME.FTD"), ftd("FLDPLACENAME.FTD")
def blocks(d, want, esize):
    o = 0
    while o + 16 <= len(d):
        t, v, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == want and lo:
            n = struct.unpack_from(">i", d, o+16)[0]
            return [d[o+32+i*esize:o+32+(i+1)*esize] for i in range(n) if o+32+(i+1)*esize <= o+size]
        o += size
    return []
flt = sys.argv[1] if len(sys.argv) > 1 else "F151"
for fbn in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "DATA", flt + "*.FBN"))):
    stem = os.path.basename(fbn)[:-4]
    htb = os.path.join(EX, "BASE", "FIELD", "HIT", stem + ".HTB")
    if not os.path.exists(htb): continue
    tr = blocks(open(fbn,"rb").read(), 1, 0x64); hi = blocks(open(htb,"rb").read(), 5, 0x3C)
    rows = collections.Counter()
    for t, h in zip(tr, hi):
        prompt, tid, sub, b1c = h[0x19], struct.unpack_from("<h", h, 0x1A)[0], h[0x1E], h[0x1C]
        flags = [struct.unpack_from("<I", h, s*4)[0] for s in range(6)]
        tab = ACT if sub == 9 else PLACE if sub == 11 else CHK
        name = tab[tid] if 0 < tid < len(tab) else ""
        if sub == 14: name = f"(cover? +1C={b1c})"; 
        rows[(sub, prompt, name)] += 1
    print(stem, " | ".join(f"s{s}/p{p} {n}" + (f" x{c}" if c > 1 else "") for (s, p, n), c in sorted(rows.items())))
