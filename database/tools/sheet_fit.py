"""WHERE A FIELD'S WALK MAP LIES ON ITS MINIMAP DRAWING (RE_FINDINGS §108c): the row's origin against the best one.

  python sheet_fit.py fit 2 5 002_5_0 [row_x row_y]   one field on one drawing: the offset (sheet pixel of world 0, 0) whose
                                                      overlay puts the most walkable ground on drawn pixels (FFT correlation)
  python sheet_fit.py survey                          every REAL-WORLD row (major < 100) with a walk map and a drawing: the share
                                                      of its walk map the row's origin puts on drawn pixels, and the best origin

15.627 cm a pixel (RE §64a). Found 2026-10-27 (36 rows): the rows with flags bit 0 (0x3) fit their own origin — 70 - 100 %,
the best offset within a few pixels — save where the walk map runs past the drawing (1_2 div 1 on 1_12, 9_2, 11_4: as low at
the best offset; 11_6: 48 % against 67 % 94 px away — unclear); rows without it (0x2: Shujin's rooftop 2_5, 2_12, 3_2, 10_x)
carry stand-in origins ((225, 600) for unrelated fields) — the mod opens those drawings without placing Joker
(PalaceMap.Map.Placed). Small rooms fit anywhere (10_4, 10_12: 100 % at several offsets): a high best share proves nothing there.
"""
import os, struct, sys
import numpy as np

CM = 15.627
HERE = os.path.dirname(os.path.abspath(__file__))
NAV = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh")
ROAD = r"D:\P5R_Extracted\BASE\FIELD\PANEL\ROADMAP"
TBL = r"D:\P5R_Extracted\EN\FIELD\PANEL\ROADMAP\ROADMAP.TBL"


def drawn_mask(path):
    """Alpha >= 96 of a DXT5 drawing (MapDrawing.Classify's 'drawn'), or None."""
    b = open(path, "rb").read()
    if b[:4] != b"DDS " or b[84:88] != b"DXT5": return None
    h, w = struct.unpack_from("<ii", b, 12)
    bw, bh = w // 4, h // 4
    blocks = np.frombuffer(b, dtype=np.uint8, count=bw * bh * 16, offset=128).reshape(bh, bw, 16)
    a0 = blocks[..., 0].astype(np.int32); a1 = blocks[..., 1].astype(np.int32)
    bits = np.zeros((bh, bw), dtype=np.uint64)
    for k in range(6): bits |= blocks[..., 2 + k].astype(np.uint64) << np.uint64(8 * k)
    pal = np.zeros((bh, bw, 8), dtype=np.int32)
    pal[..., 0] = a0; pal[..., 1] = a1
    big = a0 > a1
    for k in range(1, 7): pal[..., k + 1] = np.where(big, ((7 - k) * a0 + k * a1) // 7, 0)
    for k in range(1, 5): pal[..., k + 1] = np.where(big, pal[..., k + 1], ((5 - k) * a0 + k * a1) // 5)
    pal[..., 6] = np.where(big, pal[..., 6], 0); pal[..., 7] = np.where(big, pal[..., 7], 255)
    out = np.zeros((h, w), dtype=np.float32)
    for p in range(16):
        idx = ((bits >> np.uint64(3 * p)) & np.uint64(7)).astype(np.int64)
        out[p // 4::4, p % 4::4] = np.take_along_axis(pal, idx[..., None], axis=2)[..., 0] >= 96
    return out


def walk_mask(major, minor):
    """The walk map's triangles rasterised at 15.627 cm (flat, all heights): (mask, x0, z0) in sheet-pixel units, or None."""
    p = os.path.join(NAV, f"F{major:03d}_{minor:03d}.tri")
    if not os.path.exists(p): return None
    b = open(p, "rb").read()
    n = struct.unpack_from("<i", b, 4)[0]
    if n == 0: return None
    v = np.array(struct.unpack_from(f"<{n * 9}f", b, 8)).reshape(n, 3, 3)
    xs, zs = v[:, :, 0] / CM, v[:, :, 2] / CM
    x0, z0 = int(np.floor(xs.min())), int(np.floor(zs.min()))
    W, H = int(np.ceil(xs.max())) - x0 + 2, int(np.ceil(zs.max())) - z0 + 2
    if W * H > 4_000_000: return None
    m = np.zeros((H, W), dtype=np.float32)
    for t in range(n):
        (ax, bx, cx), (az, bz, cz) = xs[t], zs[t]
        d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(d) < 1e-9: continue
        lx0, lx1 = int(np.floor(min(ax, bx, cx))) - x0, int(np.ceil(max(ax, bx, cx))) - x0 + 1
        lz0, lz1 = int(np.floor(min(az, bz, cz))) - z0, int(np.ceil(max(az, bz, cz))) - z0 + 1
        yy, xx = np.mgrid[lz0:lz1, lx0:lx1]
        sx, sz = xx + x0 + 0.5, yy + z0 + 0.5
        l1 = ((bz - cz) * (sx - cx) + (cx - bx) * (sz - cz)) / d
        l2 = ((cz - az) * (sx - cx) + (ax - cx) * (sz - cz)) / d
        m[lz0:lz1, lx0:lx1][(l1 >= -0.01) & (l2 >= -0.01) & (l1 + l2 <= 1.01)] = 1
    return m, x0, z0


def fit(walk, drawn, row=None):
    """(share at the row's origin or None, best share, best origin x, y)."""
    m, x0, z0 = walk
    H, W = m.shape
    Sy, Sx = drawn.shape
    pad = np.zeros((Sy + 2 * H, Sx + 2 * W), dtype=np.float32)
    pad[H:H + Sy, W:W + Sx] = drawn
    at = None
    if row:
        rx, ry = row
        y, x = H + ry + z0, W + rx + x0
        if 0 <= y and 0 <= x and y + H <= pad.shape[0] and x + W <= pad.shape[1]:
            at = float((pad[y:y + H, x:x + W] * m).sum() / m.sum())
        else: at = 0.0
    F = np.fft.rfft2(drawn, s=(Sy + H, Sx + W)); G = np.fft.rfft2(m[::-1, ::-1], s=(Sy + H, Sx + W))
    corr = np.fft.irfft2(F * G, s=(Sy + H, Sx + W))
    iy, ix = np.unravel_index(np.argmax(corr), corr.shape)
    return at, float(corr[iy, ix] / m.sum()), ix - W + 1 - x0, iy - H + 1 - z0


def tables():
    d = open(TBL, "rb").read()
    n = struct.unpack_from(">i", d, 0)[0]; o = 4; sec = {}
    for _ in range(n):
        name = d[o:o + 32].split(b"\0")[0].decode(); size = struct.unpack_from(">i", d, o + 32)[0]
        sec[name] = d[o + 36:o + 36 + size]; o += 36 + size
    rows, pack = sec["roadmap.bin"], sec["texpack.bin"]
    recs, g = {}, 0
    for o in range(0, len(pack) - 0x47, 0x48):
        sm = struct.unpack_from("<h", pack, o)[0]
        if sm < 0: g += 1; continue
        recs.setdefault(g, []).append((sm, struct.unpack_from("<h", pack, o + 2)[0], struct.unpack_from("<i", pack, o + 4)[0],
                                       struct.unpack_from("<I", pack, o + 12)[0]))
    return rows, recs


def survey():
    rows, recs = tables()
    for o in range(0, len(rows) - 15, 16):
        maj = struct.unpack_from("<h", rows, o)[0]
        if maj < 0: break
        if maj >= 100: continue
        mn, dv = rows[o + 2], rows[o + 3]
        rx, ry, grp = struct.unpack_from("<hhh", rows, o + 4)
        fl = struct.unpack_from("<I", rows, o + 12)[0]
        if grp not in recs: continue
        sm, sn, floors, _ = recs[grp][0]   # the real world takes the FIRST eligible record (Shujin's rooftop is laid over)
        w = walk_mask(maj, mn)
        if w is None: print(f"{maj}_{mn} div {dv}: no walk map"); continue
        best = None
        for f in range(floors):
            p = os.path.join(ROAD, f"RMAP_{sm:03d}_{sn}_{f}.DDS")
            if not os.path.exists(p): continue
            r = fit(w, drawn_mask(p), (rx, ry)) + (f,)
            if best is None or r[0] > best[0]: best = r
        if best is None: print(f"{maj}_{mn} div {dv}: no drawing ({sm}_{sn})"); continue
        at, share, bx, by, f = best
        print(f"{maj}_{mn} div {dv} flags 0x{fl:X} sheet {sm}_{sn} f{f}: row ({rx},{ry}) {at * 100:3.0f} %   best ({bx},{by}) "
              f"{share * 100:3.0f} %{'' if at >= 0.6 else '  <-- OFF'}")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "fit":
        major, minor, sheet = int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
        row = (int(sys.argv[5]), int(sys.argv[6])) if len(sys.argv) > 6 else None
        at, share, bx, by = fit(walk_mask(major, minor), drawn_mask(os.path.join(ROAD, f"RMAP_{sheet}.DDS")), row)
        print(f"F{major:03d}_{minor:03d} on {sheet}: best origin ({bx}, {by}), {share * 100:.0f} %"
              + (f"; the row's ({row[0]}, {row[1]}): {at * 100:.0f} %" if row else ""))
    else:
        survey()
