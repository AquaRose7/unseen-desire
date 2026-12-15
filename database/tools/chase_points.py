#!/usr/bin/env python3
"""A CHASE'S TRIGGER LINES (Haru, 2026-11-14, Futaba's bandit in 155_13: "the game want me to go from a side but the mod make a strate route to it
that doesn't work"; RE_FINDINGS section 128). The person runs between STOPS; each stop has walk-in hits beside it whose procedure acts only while
he stands at that stop (a local count, 49152 + n, compared first) and sends him on (FLD_NPC_STOP_PATHNODE). All read from the field's own files:
  - the hit script (EN\\FIELD\\HIT\\FHIT_<stem>.BF): a procedure that finds the person (FLD_NPCID_SEARCH_RESHND2(res, 0)), runs him
    (FLD_NPC_STOP_PATHNODE) and first compares the local count -> the stop it belongs to;
  - the field's start script (EN\\FIELD\\INIT\\FINI_<major>_<minor>.BF): the procedure that places him (FLD_NPC_SET_CURRENT_PATHNODE with a
    variable) maps each stop to his path node: "if (var3 == 4) { var2 = 11; }";
  - his row in the NPC table (BASE\\FIELD\\NPC\\FNT<stem>.BIN, 0x74-byte rows: u16 FBN id, u16 res) -> his FBN placement (block 14) -> the node's place.
Writes navmesh/chase_points.txt: "F155_013_00 <hit index> <res> <stop> <x> <y> <z>" = the hit belongs to the stop he stands at (x, y, z).
Usage: python chase_points.py [--write] [filter]     (filter: a stem prefix, default F1)"""
import glob, os, re, struct, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import EX, hits, procedures, BF_DECOMPILER, CACHE  # noqa: E402
import subprocess  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "chase_points.txt")


def flow_of(src, name):
    os.makedirs(CACHE, exist_ok=True)
    flow = os.path.join(CACHE, name + ".flow")
    if not os.path.exists(flow): subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
    return open(flow, encoding="utf-8", errors="replace").read() if os.path.exists(flow) else ""


def stop_nodes(major, minor, res):
    """{stop: path node} from the start script's procedure that places the person found by res."""
    text = flow_of(os.path.join(EX, "EN", "FIELD", "INIT", f"FINI_{major:03d}_{minor:03d}.BF"), f"FINI_{major:03d}_{minor:03d}")
    for name, body in re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S):
        if f"FLD_NPCID_SEARCH_RESHND2({res}, 0)" not in body: continue
        m = re.search(r"FLD_NPC_SET_CURRENT_PATHNODE\(var\d+, (var\d+)\)", body)
        if not m: continue
        target = m.group(1)
        table = {int(k): int(n) for v, k, t, n in re.findall(r"if \((var\d+) == (\d+)\)\s*\{\s*(var\d+) = (\d+);\s*\}", body) if t == target}
        if table: return table
    return {}


def fbn_nodes(stem, fbn_id):
    d = open(os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN"), "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == 14 and lo:
            n, e = struct.unpack_from(">i", d, o + 16)[0], o + 32
            for _ in range(n):
                nid, count = struct.unpack_from(">h", d, e + 0x1C)[0], struct.unpack_from(">h", d, e + 0x2C)[0]
                if nid == fbn_id: return [struct.unpack_from(">3f", d, e + 0x30 + k * 12) for k in range(count)]
                e += 0x30 + count * 12
        o += size
    return []


def fbn_id_of(stem, res):
    path = os.path.join(EX, "BASE", "FIELD", "NPC", "FNT" + stem[1:] + ".BIN")
    if not os.path.exists(path): return None
    d = open(path, "rb").read()
    for r in range(len(d) // 0x74):
        fid, rid = struct.unpack_from("<HH", d, r * 0x74)
        if fid != 0xFFFF and rid == res: return fid
    return None


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    rows = []
    for p in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(p)[:-4]
        by_index, _ = procedures(stem)
        found = []
        for i, h in enumerate(hits(stem)):
            if len(h) < 0x1D or h[0x1C] not in by_index: continue
            name, body = by_index[h[0x1C]]
            res = re.search(r"FLD_NPCID_SEARCH_RESHND2\((\d+), 0\)", body)
            first = re.search(r"(var\d+) = FLD_GET_LOCAL_COUNT\(\(49152 \+ \d+\)\);\s*if \(\1 == (\d+)\)", body)
            if not res or not first or "FLD_NPC_STOP_PATHNODE" not in body: continue
            found.append((i, name, int(res.group(1)), int(first.group(2))))
        if not found: continue
        major, minor = int(stem[1:4]), int(stem[5:8])
        for res in sorted({f[2] for f in found}):
            nodes_of_stop, fid = stop_nodes(major, minor, res), fbn_id_of(stem, res)
            nodes = fbn_nodes(stem, fid) if fid is not None else []
            for i, name, r, stop in found:
                if r != res: continue
                node = nodes_of_stop.get(stop)
                if node is None or node >= len(nodes):
                    print(f"{stem} hit {i} {name}: stop {stop} has no node (stops {nodes_of_stop}, {len(nodes)} nodes): LEFT OUT")
                    continue
                x, y, z = nodes[node]
                print(f"{stem} hit {i:2d} {name}: res {res}, stop {stop} = node {node} ({x:.0f}, {y:.0f}, {z:.0f})")
                rows.append(f"{stem} {i} {res} {stop} {x:.1f} {y:.1f} {z:.1f}")
    print(len(rows), "rows")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as o:
            o.write("# chase_points.py --write: field stem, hit index, the person's res id, the stop the hit acts at, the stop's place (x y z)\n")
            o.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
