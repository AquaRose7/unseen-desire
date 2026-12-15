# Which game FLAGS (BIT_ON / BIT_OFF / BIT_CHK ids) does P5R itself reference? — to pick a flag nothing uses (the mod
# tutorial's "seen" flag, plans\2026-10-19-action-sound-and-tutorial.md 2d). RE_FINDINGS §81.
#
# Flag ids: SECTIONED = section << 28 | index (what the tables and the engine use; sections 0..5 hold 3072, 3072, 5120,
# 512, 512, 512 flags — read live from 0x142511310), or FLAT in a script (bit n: 0..3071 = section 0, 3072.. = section 1,
# 6144.. = section 2, 11264.. = 3, 11776.. = 4, 12288.. = 5; RE_FINDINGS §64: BIT_ON(6516) = 0x20000174).
#
# Three passes, each a superset (false positives only cost a candidate, never let a used flag through):
#   1. every FlowScript (every "FLW0" header, inside any archive): the argument of each BIT_CHK / BIT_ON / BIT_OFF /
#      BIT_SYNC call when it is a literal (PUSHI / PUSHIS just before the COMM); computed ones are counted and listed;
#   2. every other file but media: each 4-byte value, at every byte offset, both byte orders, that is a SECTIONED id of
#      sections 1..5 (a section-0 id is a small number — indistinguishable from any other — so section 0 is not offered);
#   3. P5R.exe (the dumped image): the same raw scan.
#   python -I database\tools\flag_usage.py [--root D:\P5R_Extracted] [--exe C:\p5r_re\P5R_dumped.exe] [--out flags.json]
import argparse, json, os, struct, sys
from collections import Counter, defaultdict
import numpy as np

SIZES = [3072, 3072, 5120, 512, 512, 512]
FLAT_BASE = np.cumsum([0] + SIZES)   # 0, 3072, 6144, 11264, 11776, 12288, 12800
BIT_FUNCS = {0x0C: "BIT_CHK", 0x0D: "BIT_ON", 0x0E: "BIT_OFF", 0xD4: "BIT_SYNC"}
(PUSHI, PUSHF, PUSHIX, PUSHIF, PUSHREG, POPIX, POPFX, PROC, COMM, END, JUMP, CALL, RUN, GOTO, ADD, SUB, MUL, DIV, MINUS,
 NOT, OR, AND, EQ, NEQ, S, L, SE, LE, IF, PUSHIS, PUSHLIX, PUSHLFX, POPLIX, POPLFX, PUSHSTR) = range(35)
MEDIA = {".usm", ".adx", ".awb", ".acb", ".cpk", ".dds", ".gmd", ".gfs", ".gap", ".epl", ".tmx", ".spd", ".mp4", ".wav",
         ".hca", ".bmp", ".png", ".tga", ".ogg", ".amd", ".gsc"}


def norm(v):
    """(section, index) of a flag id, flat or sectioned; None when it is not one."""
    if v < 0:
        return None
    s = v >> 28
    if s:
        i = v & 0x0FFFFFFF
        return (s, i) if s < len(SIZES) and i < SIZES[s] else None
    if v >= FLAT_BASE[-1]:
        return None
    s = int(np.searchsorted(FLAT_BASE, v, side="right") - 1)
    return (s, v - int(FLAT_BASE[s]))


def scan_bf(data, at, where, literal, computed):
    """One FlowScript whose header starts at `at` (magic FLW0 at at + 8)."""
    if at < 0 or at + 0x20 > len(data):
        return False
    size_le = struct.unpack_from("<I", data, at + 4)[0]
    big = not (0x20 <= size_le <= len(data) - at)
    e = ">" if big else "<"
    size = struct.unpack_from(e + "I", data, at + 4)[0]
    sections = struct.unpack_from(e + "I", data, at + 0x10)[0]
    if not (0x20 <= size <= len(data) - at) or not (1 <= sections <= 16):
        return False
    for k in range(sections):
        stype, esize, count, first = struct.unpack_from(e + "IIII", data, at + 0x20 + k * 16)
        if stype != 2 or esize != 4:
            continue
        if first + count * 4 > size:
            return False
        code = data[at + first: at + first + count * 4]
        ops = [struct.unpack_from(e + "HH", code, i * 4) for i in range(count)]
        # A tiny constant folder over the VM's stack: the compiler writes BIT_ON(6516) as PUSHIS 372, PUSHI 0x20000000,
        # ADD, COMM — the index plus the section's base — and often through a variable (POPLIX n … PUSHLIX n). Each stack
        # value is the SET of numbers it can be (None = unknown); a variable keeps every value stored into it in this script
        # (a superset: a flag is never missed for a variable written twice).
        def fold(a, b, f):
            if a is None or b is None or len(a) * len(b) > 256:
                return None
            return frozenset(f(x, y) for x in a for y in b)
        stack, local, glob = [], defaultdict(set), defaultdict(set)
        def pop():
            return stack.pop() if stack else None
        def store(table, n):
            v = pop()
            table[n].update(v if v is not None else {None})
        def load(table, n):
            vals = table.get(n)
            stack.append(None if not vals or None in vals else frozenset(vals))
        i = 0
        while i < count:
            op, arg = ops[i]
            if op == PUSHI and i + 1 < count:
                stack.append(frozenset({struct.unpack_from(e + "i", code, (i + 1) * 4)[0]}))
                i += 2
                continue
            if op == PUSHF:
                stack.append(None)
                i += 2
                continue
            if op == PUSHIS:
                stack.append(frozenset({struct.unpack_from(e + "h", code, i * 4 + 2)[0]}))
            elif op in (ADD, SUB, MUL):
                b, a = pop(), pop()
                stack.append(fold(a, b, (lambda x, y: x + y) if op == ADD else (lambda x, y: x - y) if op == SUB else (lambda x, y: x * y)))
            elif op == MINUS:
                a = pop()
                stack.append(None if a is None else frozenset(-x for x in a))
            elif op == COMM:
                if arg in BIT_FUNCS:
                    v = stack[-1] if stack else None
                    hits = [n for n in (norm(x) for x in v) if n is not None] if v is not None else []
                    for n in hits:
                        literal[n].add(where)
                    if not hits:
                        computed.append((where, BIT_FUNCS[arg], i))
                stack = []
            elif op == POPLIX:
                store(local, arg)
            elif op == POPIX:
                store(glob, arg)
            elif op == PUSHLIX:
                load(local, arg)
            elif op == PUSHIX:
                load(glob, arg)
            elif op in (PUSHIF, PUSHREG, PUSHLFX, PUSHSTR):
                stack.append(None)
            elif op in (POPFX, POPLFX, IF):
                pop()
            elif op in (EQ, NEQ, S, L, SE, LE, OR, AND, DIV):
                pop(); pop()
                stack.append(None)
            elif op == NOT:
                pop()
                stack.append(None)
            elif op == PROC:
                stack = []
                local = defaultdict(set)
            else:   # END, JUMP, CALL, RUN, GOTO
                stack = []
            i += 1
    return True


def raw_sectioned(data, counter, where, owners):
    """Every 4-byte value at every offset, both byte orders, that is a sectioned id of sections 1..5."""
    if len(data) < 4:
        return
    a = np.frombuffer(data, dtype=np.uint8)
    for off in range(4):
        n = (len(a) - off) // 4
        if n <= 0:
            continue
        chunk = a[off: off + n * 4]
        for dt in ("<u4", ">u4"):
            v = chunk.view(dt)
            s = v >> 28
            i = v & 0x0FFFFFFF
            ok = (s >= 1) & (s <= 5)
            if not ok.any():
                continue
            lim = np.array(SIZES, dtype=np.uint32)[np.clip(s, 0, 5)]
            ok &= i < lim
            vals, counts = np.unique(v[ok], return_counts=True)
            for val, c in zip(vals.tolist(), counts.tolist()):
                key = (val >> 28, val & 0x0FFFFFFF)
                counter[key] += c
                if len(owners[key]) < 5:
                    owners[key].add(where)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=r"D:\P5R_Extracted")
    ap.add_argument("--exe", default=r"C:\p5r_re\P5R_dumped.exe")
    ap.add_argument("--out", default=os.path.join(os.environ.get("TEMP", "."), "p5r_flag_usage.json"))
    args = ap.parse_args()

    literal = defaultdict(set)
    computed = []
    raw = Counter()
    owners = defaultdict(set)
    nbf = nfiles = 0
    for top in ("BASE", "EN"):
        for dirpath, _, files in os.walk(os.path.join(args.root, top)):
            for f in files:
                ext = os.path.splitext(f)[1].lower()
                if ext in MEDIA:
                    continue
                path = os.path.join(dirpath, f)
                rel = os.path.relpath(path, args.root)
                try:
                    data = open(path, "rb").read()
                except OSError:
                    continue
                nfiles += 1
                p = data.find(b"FLW0")
                while p >= 0:
                    if scan_bf(data, p - 8, rel + (f"@{p - 8:#x}" if p != 8 else ""), literal, computed):
                        nbf += 1
                    p = data.find(b"FLW0", p + 4)
                raw_sectioned(data, raw, rel, owners)
                if nfiles % 2000 == 0:
                    print(f"  {nfiles} files, {nbf} scripts", file=sys.stderr)
    exe = Counter()
    exe_owners = defaultdict(set)
    if os.path.exists(args.exe):
        raw_sectioned(open(args.exe, "rb").read(), exe, "P5R.exe", exe_owners)

    used = set(literal) | set(raw) | set(exe)
    out = {
        "files": nfiles, "scripts": nbf, "computed_calls": len(computed),
        "computed_sample": computed[:200],
        "literal": {f"{s}:{i}": sorted(w)[:5] for (s, i), w in sorted(literal.items())},
        "raw": {f"{s}:{i}": [c, sorted(owners[(s, i)])] for (s, i), c in sorted(raw.items())},
        "exe": {f"{s}:{i}": c for (s, i), c in sorted(exe.items())},
    }
    json.dump(out, open(args.out, "w", encoding="utf-8"), indent=0)
    print(f"{nfiles} files, {nbf} scripts, {len(computed)} computed BIT calls; literal flags {len(literal)}, raw sectioned "
          f"{len(raw)}, exe {len(exe)} -> {args.out}")
    for s in range(1, len(SIZES)):
        free = [i for i in range(SIZES[s]) if (s, i) not in used]
        # the longest run of unreferenced flags in this section
        best, run_start, prev = (0, 0), None, None
        for i in free:
            if prev is None or i != prev + 1:
                run_start = i
            if i - run_start + 1 > best[0]:
                best = (i - run_start + 1, run_start)
            prev = i
        lit = sum(1 for k in literal if k[0] == s)
        print(f"section {s}: {SIZES[s]} flags, {SIZES[s] - len(free)} referenced ({lit} by a script literal), "
              f"longest free run {best[0]} from index {best[1]} (flat {int(FLAT_BASE[s]) + best[1]})")


if __name__ == "__main__":
    main()
