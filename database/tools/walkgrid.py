"""Top-down walk grid from a field's collision meshes (see gfs_collision.py).
  python walkgrid.py <file.GFS> <node|*> <floorY> <startX,startZ> [cell=20] [testX,testZ ...]
seal:x1,z1,x2,z2 = extra blocking segment (an exit trigger from the FBN) to close a doorway.
blocked = any triangle edge/area whose height span crosses [floorY+15, floorY+160] (walls, furniture);
floor   = a flat triangle within 30 of floorY. Flood fill from start over floor & !blocked (4-neighbour)."""
import sys, math
from collections import deque
from gfs_collision import load
path, which, floorY = sys.argv[1], sys.argv[2], float(sys.argv[3])
sx, sz = map(float, sys.argv[4].split(",")); cell = float(sys.argv[5]) if len(sys.argv) > 5 else 20.0
seals = [tuple(map(float, s[5:].split(","))) for s in sys.argv[6:] if s.startswith("seal:")]
tests = [tuple(map(float, s.split(","))) for s in sys.argv[6:] if not s.startswith("seal:")]
tris = []
for n in load(path):
    if which != "*" and n["name"] != which: continue
    for v, tr, mat in n["meshes"]:
        for a, b, c in tr: tris.append((v[a], v[b], v[c]))
xs = [p[0] for t in tris for p in t]; zs = [p[2] for t in tris for p in t]
x0, z0 = min(xs), min(zs); W = int((max(xs)-x0)/cell)+2; H = int((max(zs)-z0)/cell)+2
floor = [[False]*W for _ in range(H)]; block = [[False]*W for _ in range(H)]
def cellof(x, z): return int((x-x0)/cell), int((z-z0)/cell)
def raster(t, grid):
    (ax, _, az), (bx, _, bz), (cx, _, cz) = t
    i0, j0 = cellof(min(ax,bx,cx), min(az,bz,cz)); i1, j1 = cellof(max(ax,bx,cx), max(az,bz,cz))
    area = (bx-ax)*(cz-az) - (cx-ax)*(bz-az)
    for j in range(max(j0,0), min(j1,H-1)+1):
        for i in range(max(i0,0), min(i1,W-1)+1):
            px, pz = x0+(i+.5)*cell, z0+(j+.5)*cell
            if abs(area) < 1e-3:                       # vertical: distance to the segment footprint
                best = 1e9
                for (ux,uz),(vx,vz) in (((ax,az),(bx,bz)),((bx,bz),(cx,cz)),((cx,cz),(ax,az))):
                    dx, dz = vx-ux, vz-uz; L = dx*dx+dz*dz
                    k = 0 if L == 0 else max(0, min(1, ((px-ux)*dx+(pz-uz)*dz)/L))
                    best = min(best, math.hypot(px-(ux+k*dx), pz-(uz+k*dz)))
                if best <= cell*0.71: grid[j][i] = True
            else:
                d1 = (px-bx)*(az-bz)-(ax-bx)*(pz-bz); d2 = (px-cx)*(bz-cz)-(bx-cx)*(pz-cz); d3 = (px-ax)*(cz-az)-(cx-ax)*(pz-az)
                if not ((d1<0 or d2<0 or d3<0) and (d1>0 or d2>0 or d3>0)): grid[j][i] = True
nflat = nwall = 0
for t in tris:
    ys = [p[1] for p in t]; lo, hi = min(ys), max(ys)
    if hi - lo < 5 and abs(lo - floorY) < 30: raster(t, floor); nflat += 1
    elif hi > floorY + 15 and lo < floorY + 160: raster(t, block); nwall += 1
for x1, z1, x2, z2 in seals:                          # exit trigger lines/boxes (FBN) close the doorways
    raster(((x1, 0, z1), (x2, 0, z2), (x2, 0, z2)), block)
print("tris %d: floor %d, blocking %d, grid %dx%d @%gcm, origin (%.0f, %.0f)" % (len(tris), nflat, nwall, W, H, cell, x0, z0))
reach = [[False]*W for _ in range(H)]
si, sj = cellof(sx, sz); q = deque([(si, sj)]); reach[sj][si] = True
while q:
    i, j = q.popleft()
    for di, dj in ((1,0),(-1,0),(0,1),(0,-1)):
        a, b = i+di, j+dj
        if 0 <= a < W and 0 <= b < H and not reach[b][a] and floor[b][a] and not block[b][a]:
            reach[b][a] = True; q.append((a, b))
n = sum(map(sum, reach)); print("reachable cells %d = %.1f m2; touches grid edge: %s" % (n, n*cell*cell/1e4,
      any(reach[0]) or any(reach[-1]) or any(r[0] or r[-1] for r in reach)))
for x, z in tests:
    i, j = cellof(x, z); print("  (%g, %g): floor %s blocked %s reachable %s" % (x, z, floor[j][i], block[j][i], reach[j][i]))
marks = {cellof(x, z): "@" for x, z in tests}
for j in range(H):                                    # north (-Z) at the top
    row = "".join(marks.get((i, j)) or ("." if reach[j][i] else "#" if block[j][i] else " ") for i in range(W))
    if row.strip(): print(row.rstrip())
