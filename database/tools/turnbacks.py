#!/usr/bin/env python3
"""TURN-BACK LINES (Haru, 2026-11-14, Futaba's 155_11: "there is a place the game telling me to not go to but all the routes lead to it"; RE_FINDINGS
section 129). A Palace walk-in hit (no prompt, no name) whose scene pushes Joker back from where he stands - the field script it runs moves his model by
a fixed step off his own position (FLD_MODEL_GET_*_TRANSLATE of FLD_PC_GET_RESHND(0), then FLD_MODEL_SET_TRANSLATE(pc, x, y, (z + 75), ...)): 155_11's
D155_11_GATEKEEPER_01 plays Makoto's "We should retreat for now, Joker" and steps him 75 cm back while BIT 7564 is clear (the way out not yet
secured); with it set the same line starts the fight (FLD_START_BOSS 27). Such a line is a wall while it turns him back: a fences.txt-style row
(Fences.cs reads navmesh\\turnbacks.txt beside fences.txt) - the hit's own quad (FBN trigger, + 0x2C four corners), the flag that ends the push (the
hit procedure's `if (BIT_CHK(n) == 0)` around the pushing branch) and the flag that raises it (the hit's first presence slot).
From the game's files only:
  - the hit (BASE\\FIELD\\HIT\\<stem>.HTB, block 5) and its trigger (BASE\\FIELD\\DATA\\<stem>.FBN, block 1, 0x64 bytes);
  - its procedure (EN\\FIELD\\HIT\\FHIT_<stem>.BF) and the branch's script (FLD_SCRIPT_READ(m, n, k) -> EN\\SCRIPT\\FIELD\\FSCR0mmm_nnn_kkk.BF),
    its procedure of the same event name (D04_03_e295_051_START -> D04_03_e295_051).
Usage: python turnbacks.py [--write] [filter]     (filter: a stem prefix, default F1)"""
import glob, os, re, struct, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import EX, hits, procedures, BF_DECOMPILER, CACHE  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "turnbacks.txt")
SECTIONS = (3072, 3072, 5120, 512, 512, 512)


def script_number(full):
    """A flag's full id (0x20000579) as the scripts' BIT number (7545)."""
    sec, n = full >> 28, full & 0x0FFFFFFF
    return sum(SECTIONS[:sec]) + n


def trigger_quad(stem, index):
    d = open(os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN"), "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == 1 and lo:
            e = o + 32 + index * 0x64
            if d[e + 5] != 2: return None                                   # only a quad (shape 2) makes a wall here
            cs = [struct.unpack_from(">3f", d, e + 0x2C + k * 12) for k in range(4)]
            return cs
        o += size
    return None


def script_text(major, minor, k):
    src = os.path.join(EX, "EN", "SCRIPT", "FIELD", "FSCR%04d_%03d_%03d.BF" % (major, minor, k))
    if not os.path.exists(src): return ""
    os.makedirs(CACHE, exist_ok=True)
    flow = os.path.join(CACHE, "FSCR%04d_%03d_%03d.flow" % (major, minor, k))
    if not os.path.exists(flow): subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
    return open(flow, encoding="utf-8", errors="replace").read() if os.path.exists(flow) else ""


PUSH = re.compile(r"(\w+) = FLD_MODEL_GET_Z_TRANSLATE\((\w+)\);.*?FLD_MODEL_SET_TRANSLATE\(\2, \w+, \w+, \(\1 [+-] [\d.]+f?\)", re.S)
PUSH_X = re.compile(r"(\w+) = FLD_MODEL_GET_X_TRANSLATE\((\w+)\);.*?FLD_MODEL_SET_TRANSLATE\(\2, \(\1 [+-] [\d.]+f?\)", re.S)
# a RELATIVE step of the player's model: 155_7's spike corridor (D04_155_007_GIM01 / 02) FLD_MODEL_ADD_TRANSLATE(pc, 0, 0, 100, 5) - Haru, 2026-11-14:
# "the mod took me to a route that has trap so I couldn't go to it and it didn't take me from the other side that I can walk in"
PUSH_ADD = re.compile(r"FLD_MODEL_ADD_TRANSLATE\((\w+), (-?[\d.]+)f?, (-?[\d.]+)f?, (-?[\d.]+)f?")
PC = re.compile(r"(\w+) = FLD_PC_GET_RESHND\(0\);")


def steps(text, pcvars=()):
    """The text moves the player model off its own place: a get-and-set by a constant, or a relative add that is not nothing - the player's handle
    taken in the text or before it (pcvars: 155_7's GIM01 takes it before its `if`)."""
    if PUSH.search(text) or PUSH_X.search(text): return True
    pcs = set(pcvars) | set(PC.findall(text))
    return any(m.group(1) in pcs and any(abs(float(v)) > 1e-3 for v in m.groups()[1:]) for m in PUSH_ADD.finditer(text))


def pushes_back(body, by_name, major, minor, depth=2, events=frozenset(), pcvars=()):
    """The branch's scene steps Joker off his own place: a FLD_SCRIPT_READ'd script whose procedure of the branch's event name (the called
    procedure's name with _START cut, and its _AF) moves the player model (FLD_PC_GET_RESHND) by a constant from its own position; or the
    branch's own body does."""
    if steps(body, pcvars): return True
    for m, n, k in re.findall(r"FLD_SCRIPT_READ\((\d+), (\d+), (\d+)\)", body):
        text = script_text(int(m), int(n), int(k))
        procs = dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
        for name, pbody in procs.items():
            # a scene that ASKS (SEL: "fight it?") and steps him back only on a no is a choice, not a wall: 155_11's e295_061 once the way out is secured
            if name in events and "FLD_PC_GET_RESHND" in pbody and "SEL(" not in pbody and steps(pbody): return True
    if depth > 0:
        for callee in re.findall(r"(\w+)\(\);", body):
            if callee in by_name and pushes_back(by_name[callee], by_name, major, minor, depth - 1, events | event_names(callee)): return True
    return False


def event_names(callee):
    """D04_03_e295_051_START -> the script's D04_03_e295_051 (and its _AF)."""
    base = re.sub(r"_START$", "", callee)
    return frozenset({base, base + "_AF"})


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    rows = []
    for p in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(p)[:-4]
        if not re.fullmatch(r"F1[5-6]\d_\d{3}_\d{2}", stem): continue
        major, minor = int(stem[1:4]), int(stem[5:8])
        by_index, by_name = procedures(stem)
        for i, h in enumerate(hits(stem)):
            if len(h) < 0x1F or h[0x19] != 0 or struct.unpack_from("<h", h, 0x1A)[0] != 0 or h[0x1E] == 14 or h[0x1C] not in by_index: continue
            name, body = by_index[h[0x1C]]
            # the push under a story flag: if (BIT_CHK(n) == 0) { <pushes> } else { ... }  - the wall stands while n is clear
            slots = struct.unpack_from("<6I", h, 0)
            up = script_number(slots[0]) if slots[0] != 0xFFFFFFFF else 0
            m = re.search(r"if \(BIT_CHK\((\d+)\) == 0\)\s*\{(.*?)\}\s*else\s*\{(.*?)\}", body, re.S)
            # ... or with nothing to do once it is set (155_7's trap: if (BIT_CHK(10947) == 0) { the push } and no else)
            lone = None if m else re.search(r"if \(BIT_CHK\((\d+)\) == 0\)\s*\{(.*?)\}(?!\s*else)", body, re.S)
            if m:
                flag, clear_branch, set_branch = int(m.group(1)), m.group(2), m.group(3)
                if not pushes_back(clear_branch, by_name, major, minor, events=event_names(name)) \
                        or pushes_back(set_branch, by_name, major, minor, events=event_names(name)): continue
            elif lone and pushes_back(lone.group(2), by_name, major, minor, events=event_names(name), pcvars=PC.findall(body)) \
                    and not pushes_back(body.replace(lone.group(0), ""), by_name, major, minor, events=event_names(name)):
                flag = int(lone.group(1))
            elif "if (" not in body and pushes_back(body, by_name, major, minor, events=event_names(name)):
                # an UNCONDITIONAL push (155_3's D155_03_L_01: "no-go", 1.5 m back): a wall for as long as the hit is there - its own presence flags,
                # one that raises it (slot 0) and one that takes it away (slot 3); any other slot used, or none to take it away: left out (silence)
                used = [k for k, v in enumerate(slots) if v != 0xFFFFFFFF]
                if not set(used) <= {0, 3} or 3 not in used:
                    print(f"{stem} hit {i} {name}: pushes back always, its presence flags {['%d:%d' % (k, script_number(slots[k])) for k in used]} "
                          f"do not fit a wall row: LEFT OUT")
                    continue
                flag = script_number(slots[3])
            else:
                if pushes_back(body, by_name, major, minor, events=event_names(name)):
                    print(f"{stem} hit {i} {name}: pushes back under another condition: LEFT OUT")
                continue
            quad = trigger_quad(stem, i)
            if quad is None:
                print(f"{stem} hit {i} {name}: pushes back while BIT {flag} is clear, but its trigger is no quad: LEFT OUT")
                continue
            c0, c1, c2, c3 = quad
            # A-B one long side, C-D the other (Fences): the quad's triangles C0 C1 C2 / C1 C3 C2 - its sides C0-C2 and C1-C3 face each other
            ab, cd = ((c0, c2), (c1, c3)) if abs(c0[0] - c2[0]) + abs(c0[2] - c2[2]) >= abs(c0[0] - c1[0]) + abs(c0[2] - c1[2]) else ((c0, c1), (c2, c3))
            y = min(c[1] for c in quad)
            print(f"{stem} hit {i} {name}: a wall while BIT {flag} is clear{f' and BIT {up} set' if up else ''}, quad x {min(c[0] for c in quad):.0f}..{max(c[0] for c in quad):.0f} "
                  f"z {min(c[2] for c in quad):.0f}..{max(c[2] for c in quad):.0f} y {y:.0f}")
            # the hit's own presence slots that take it away (3 - 5: set = no hit), but the one that already ends the push: a 13th column (Fences.Gone).
            # 155_7's trap triggers go once BIT 7544 is set. Only for a line found the new way: the rows of 155_3 and 155_11 stay as they were
            gone = [script_number(slots[k]) for k in (3, 4, 5) if slots[k] != 0xFFFFFFFF and script_number(slots[k]) != flag] if lone else []
            rows.append(f"F{major:03d}_{minor:03d} {flag} {ab[0][0]:.0f} {ab[0][2]:.0f} {ab[1][0]:.0f} {ab[1][2]:.0f} {cd[0][0]:.0f} {cd[0][2]:.0f} {cd[1][0]:.0f} {cd[1][2]:.0f} {y:.0f}"
                        + (f" {up} {gone[0]}" if gone else f" {up}" if up else ""))
    print(len(rows), "rows")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as o:
            o.write("# turnbacks.py --write: a walk-in line whose scene steps Joker back, as fences.txt: field, the flag that ends the push, its quad's corners "
                    "A B C D (x z), its floor y, and the flag that raises it (its hit's first presence slot)\n")
            o.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
