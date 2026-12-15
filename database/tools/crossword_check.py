r"""THE CROSSWORD'S PUZZLES, offline (RE_FINDINGS 89; Components\Crossword.cs): every CROSSWORD_nn.PAK (D:\P5R_Extracted\EN\
MINIGAME\CROSSWORD; entries {char name[252], u32 size, data}, 64-aligned) — the question's word (the .dat header), the other
words (the table at + 0x240: x, y, direction), walked on the solution grid (+ 0x120), against the BMD's messages:
0 = the question's clue, 1 = its answer, 2 + k = word k's clue. 2026-10-21: 0-37 ok; 38-40 are unused copies.
    python -I database\tools\crossword_check.py"""
import os, re, struct, subprocess, sys

ROOT = r"D:\P5R_Extracted\EN\MINIGAME\CROSSWORD"
BMDDEC = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\BmdDecompiler\bin\Release\net9.0\BmdDecompiler.exe"
TMP = os.path.join(os.environ.get("TEMP", "."), "crossword_check")
os.makedirs(TMP, exist_ok=True)

def entries(path):
    data = open(path, "rb").read()
    at, out = 0, {}
    while at + 256 <= len(data):
        name = data[at:at + 252].split(b"\0")[0].decode()
        size = struct.unpack_from("<I", data, at + 252)[0]
        if not name:
            break
        out[name.strip().rsplit(".", 1)[-1]] = data[at + 256: at + 256 + size]
        at = (at + 256 + size + 63) & ~63
    return out

def letter(v):
    return chr((v & 0xFF) - 0x60) if (v >> 8) == 0x80 and 0xA1 <= (v & 0xFF) <= 0xBA else "?" if v not in (0xFFFE, 0xFFFF, 0) else "."

def solution(dat):
    return [[struct.unpack_from("<H", dat, 0x120 + r * 0x18 + c * 2)[0] for c in range(10)] for r in range(10)]

def walk(sol, x, y, d):
    s = ""
    while 0 <= x < 10 and 0 <= y < 10 and sol[y][x] not in (0xFFFE, 0xFFFF):
        s += letter(sol[y][x])
        if d: y += 1
        else: x += 1
    return s

bad = 0
for i in range(41):
    p = os.path.join(ROOT, "CROSSWORD_%02d.PAK" % i)
    e = entries(p)
    dat, bmd = e["dat"], e["bmd"]
    bp = os.path.join(TMP, "cw%02d.bmd" % i)
    open(bp, "wb").write(bmd)
    subprocess.run([BMDDEC, bp, bp + ".msg"], capture_output=True)
    text = open(bp + ".msg", encoding="utf-8").read()
    msgs = [m.strip() for m in re.findall(r"func_2_1\(\)\s*\n\s*(.*?)\n\s*<new line>", text)]
    mx, my, md, nsub, mlen = struct.unpack_from("<5H", dat, 0)
    sol = solution(dat)
    main = walk(sol, mx, my, md)
    subs = [struct.unpack_from("<3H", dat, 0x240 + k * 0x18) for k in range(nsub)]
    words = [walk(sol, x, y, d) for x, y, d, in subs]
    ok = main == msgs[1] and len(main) == mlen and all(m != "[XLOC_NOTUSED]" for m in msgs[2:2 + nsub])
    bad += not ok
    print("%02d %s main %-12s (%s, %d,%d %s) answer=%-12s | %s" % (i, "ok " if ok else "BAD", main, msgs[0], mx, my,
          "down" if md else "across", msgs[1], "; ".join("%s=%s" % (w, msgs[2 + k]) for k, w in enumerate(words))))
print("bad:", bad)
