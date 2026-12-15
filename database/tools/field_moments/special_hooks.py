r"""The SPECIAL grappling hooks: the ones the game plays a cinematic animation for (Haru, 2026-11-28: "there are few grappling hooks
that have great animation and most of them are normal").

  python -X utf8 special_hooks.py [--json <out.json>]

FIELD\FTD\FLDWIREANIMDATA.FTD = the list: one table, 112-byte rows (big-endian u16): + 0x00 the id (101 / 102 Kamoshida's castle, 201 - 203
Madarame's museum, 301 Kaneshiro, 401 - 403 Futaba, 501 / 502 Okumura, 601 the casino, 701 / 702 Shido, 901 / 902, 1001 - 1005 Maruki),
+ 0x02 Joker's own pack for it (AF0001_<n>.GAP, one action), + 0x28 the field's major, + 0x2A its minor. A hook ANCHOR in the field's FBN
(block 25, 0x30-byte rows: + 0x06 u16 the special id, 0 on a normal hook; + 0x08 the anchor (x, y, z); + 0x28 u16 its id 0xFAnn) points
at a row; the ZONE Joker stands in for it (block 26, 0x64-byte rows: + 0x08 u16 the anchor's id, + 0x0C the zone's centre on the floor)."""
import glob, json, os, struct, sys

EXTRACT = r"D:\P5R_Extracted\BASE"


def wire_rows():
    d = open(os.path.join(EXTRACT, "FIELD", "FTD", "FLDWIREANIMDATA.FTD"), "rb").read()
    count = struct.unpack_from(">I", d, 0x28)[0]          # + 0x24 the table's size, + 0x28 its row count (22)
    out = []
    for i in range(count):
        e = d[0x30 + i * 112: 0x30 + (i + 1) * 112]
        w = struct.unpack(">56H", e)
        if w[0]:
            out.append({"id": w[0], "pack": w[1], "major": w[20], "minor": w[21]})
    return out


def blocks(fbn):
    d = open(fbn, "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, v, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16:
            break
        if lo:
            yield t, d[o + 16:o + size]
        o += size


def hooks_of(field):
    """[(special id, anchor id, anchor xyz, zone centre xyz)] of a field's FBNs."""
    out = []
    for fbn in sorted(glob.glob(os.path.join(EXTRACT, "FIELD", "DATA", field + "_*.FBN"))):
        anchors, zones = [], []
        for t, body in blocks(fbn):
            n = struct.unpack_from(">i", body, 0)[0]
            if t == 25:
                for i in range(n):
                    r = body[16 + i * 0x30: 16 + (i + 1) * 0x30]
                    anchors.append((struct.unpack_from(">H", r, 6)[0], struct.unpack_from(">H", r, 0x28)[0], struct.unpack_from(">3f", r, 8)))
            elif t == 26:
                for i in range(n):
                    r = body[16 + i * 0x64: 16 + (i + 1) * 0x64]
                    zones.append((struct.unpack_from(">H", r, 8)[0], struct.unpack_from(">3f", r, 0x0C)))
        for special, aid, at in anchors:
            if special:
                zone = next((c for zid, c in zones if zid == aid), None)
                out.append((special, aid, at, zone))
    return out


def main():
    rows = []
    for w in wire_rows():
        field = f"F{w['major']:03d}_{w['minor']:03d}"
        found = [h for h in hooks_of(field) if h[0] == w["id"]]
        pack = os.path.join(EXTRACT, "MODEL", "CHARACTER", "0001", "FIELD", f"AF0001_{w['pack']:03d}.GAP")
        for special, aid, at, zone in found or [(w["id"], None, None, None)]:
            rows.append({"id": w["id"], "field": field, "pack": pack if os.path.exists(pack) else None, "anchor_id": aid,
                         "anchor": [round(v, 1) for v in at] if at else None, "zone": [round(v, 1) for v in zone] if zone else None})
    for r in rows:
        print(r["id"], r["field"], os.path.basename(r["pack"] or "-"), hex(r["anchor_id"]) if r["anchor_id"] else "-", r["anchor"], r["zone"])
    if "--json" in sys.argv:
        json.dump(rows, open(sys.argv[sys.argv.index("--json") + 1], "w", encoding="utf-8"), indent=1)


if __name__ == "__main__":
    main()
