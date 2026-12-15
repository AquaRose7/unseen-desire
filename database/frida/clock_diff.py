"""Read-only: the Reaper's clock by RATE. Two full snapshots of the game's private writable memory (D:\\p5r_snaps), each 4 MB
chunk timed; then every f32 / i32 whose change between them matches the chunk's elapsed time — seconds (±1/s), frames
(~25–35 or 50–70 /s), milliseconds (~1000/s), counting up or down.
  python clock_diff.py snap A|B
  python clock_diff.py diff <t_car_epoch>   -> candidates (with the value / rate = seconds since the clock's zero)"""
import ctypes, ctypes.wintypes as W, json, os, sys, time
import numpy as np
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd

DIR = r"D:\p5r_snaps"
os.makedirs(DIR, exist_ok=True)
CHUNK = 0x400000


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p), ("AllocationProtect", W.DWORD),
                ("PartitionId", W.WORD), ("RegionSize", ctypes.c_size_t), ("State", W.DWORD), ("Protect", W.DWORD), ("Type", W.DWORD)]


k32.VirtualQueryEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.POINTER(MBI), ctypes.c_size_t]
k32.VirtualQueryEx.restype = ctypes.c_size_t


def snap(name):
    h = k32.OpenProcess(0x0410, False, pid_of())
    a, mbi, index = 0, MBI(), []
    with open(os.path.join(DIR, name + ".bin"), "wb") as out:
        pos = 0
        while a < 0x7FFFFFFF0000 and k32.VirtualQueryEx(h, ctypes.c_void_p(a), ctypes.byref(mbi), ctypes.sizeof(mbi)):
            base, size = mbi.BaseAddress or 0, mbi.RegionSize
            if mbi.State == 0x1000 and mbi.Type == 0x20000 and mbi.Protect in (0x04, 0x40) and size <= 0x40000000:
                for off in range(0, size, CHUNK):
                    n = min(CHUNK, size - off)
                    t = time.time()
                    b = rd(h, base + off, n)
                    if not b or len(b) != n: continue
                    out.write(b)
                    index.append((base + off, n, pos, t))
                    pos += n
            a = base + size
    json.dump(index, open(os.path.join(DIR, name + ".json"), "w"))
    print(f"{name}: {pos / 1e9:.2f} GB, {len(index)} chunks")


def diff(t_car):
    ia = {c[0]: c for c in json.load(open(os.path.join(DIR, "A.json")))}
    ib = json.load(open(os.path.join(DIR, "B.json")))
    ma = np.memmap(os.path.join(DIR, "A.bin"), dtype=np.uint8, mode="r")
    mb = np.memmap(os.path.join(DIR, "B.bin"), dtype=np.uint8, mode="r")
    hits = []
    for va, n, pb, tb in ib:
        if va not in ia or ia[va][1] != n: continue
        _, _, pa, ta = ia[va]
        dt = tb - ta
        if dt <= 1: continue
        A = ma[pa:pa + n]; B = mb[pb:pb + n]
        fa, fb = A.view("<f4"), B.view("<f4")
        ia32, ib32 = A.view("<i4"), B.view("<i4")
        with np.errstate(invalid="ignore", over="ignore"):
            df = fb - fa
            for sign in (1, -1):
                m = np.isfinite(df) & (np.abs(df - sign * dt) < 0.15 * dt) & (np.abs(fb) < 1e5)
                for i in np.nonzero(m)[0]: hits.append((int(va + 4 * i), "f32", float(fa[i]), float(fb[i]), float(df[i]) / dt))
        di = ib32.astype(np.int64) - ia32.astype(np.int64)
        for lo, hi in ((25, 36), (50, 70), (900, 1100)):
            for sign in (1, -1):
                d = sign * di
                m = (d >= lo * dt) & (d <= hi * dt) & (np.abs(ib32) < 10_000_000)
                for i in np.nonzero(m)[0]: hits.append((int(va + 4 * i), "i32", int(ia32[i]), int(ib32[i]), float(di[i]) / dt))
    tb_mean = sum(c[3] for c in ib) / len(ib)
    since = tb_mean - t_car
    json.dump(hits, open(os.path.join(DIR, "hits.json"), "w"))
    print(f"{len(hits)} hits; B taken ~{since:.0f} s after the car")
    # the ones whose zero lies near the car entry (elapsed) or whose end lies 150-400 s ahead (a countdown)
    for va, typ, a, b, rate in hits:
        zero = b / rate if rate else 0          # seconds since the value was 0 (elapsed) / negative = until 0 (countdown)
        if (rate > 0 and abs(zero - since) < 25) or (rate < 0 and 100 < -zero < 600):
            print(f"  {va:#x} {typ} {a} -> {b}  {rate:+.2f}/s  zero {zero:+.0f} s")


if __name__ == "__main__":
    if sys.argv[1] == "snap": snap(sys.argv[2])
    elif sys.argv[1] == "diff": diff(float(sys.argv[2]))


def diff3(t_car, out_txt):
    """A, B before the spawn, C after it: values that ran at a clock's rate from A to B and then did NOT continue at it."""
    idx = {n: {c[0]: c for c in json.load(open(os.path.join(DIR, n + ".json")))} for n in "ABC"}
    mm = {n: np.memmap(os.path.join(DIR, n + ".bin"), dtype=np.uint8, mode="r") for n in "ABC"}
    rows = []
    for va, (_, n, pb, tb) in idx["B"].items():
        if va not in idx["A"] or va not in idx["C"] or idx["A"][va][1] != n or idx["C"][va][1] != n: continue
        _, _, pa, ta = idx["A"][va]; _, _, pc, tc = idx["C"][va]
        dt, dt2 = tb - ta, tc - tb
        if dt <= 1 or dt2 <= 1: continue
        A, B, C = mm["A"][pa:pa + n], mm["B"][pb:pb + n], mm["C"][pc:pc + n]
        with np.errstate(invalid="ignore", over="ignore"):
            fa, fb, fc = A.view("<f4").astype(np.float64), B.view("<f4").astype(np.float64), C.view("<f4").astype(np.float64)
            r = (fb - fa) / dt
            ok = np.isfinite(r) & (np.abs(fb) < 1e5) & ((np.abs(np.abs(r) - 1) < 0.15) | (np.abs(np.abs(r) - 30) < 4) | (np.abs(np.abs(r) - 60) < 8))
            pred = fb + r * dt2
            dev = np.abs(fc - pred) > np.maximum(2 * np.abs(r), 0.5)
            for i in np.nonzero(ok & dev)[0]:
                rows.append((int(va + 4 * i), "f32", float(fa[i]), float(fb[i]), float(fc[i]), float(r[i])))
            ia, ib, ic = A.view("<i4").astype(np.int64), B.view("<i4").astype(np.int64), C.view("<i4").astype(np.int64)
            r = (ib - ia) / dt
            ok = (np.abs(ib) < 10_000_000) & ((np.abs(np.abs(r) - 30) < 6) | (np.abs(np.abs(r) - 60) < 10) | (np.abs(np.abs(r) - 1000) < 100))
            pred = ib + r * dt2
            dev = np.abs(ic - pred) > 2 * np.abs(r)
            for i in np.nonzero(ok & dev)[0]:
                rows.append((int(va + 4 * i), "i32", int(ia[i]), int(ib[i]), int(ic[i]), float(r[i])))
    tb_mean = sum(c[3] for c in idx["B"].values()) / len(idx["B"])
    since = tb_mean - t_car
    with open(out_txt, "w") as f:
        f.write(f"{len(rows)} rows; B ~{since:.0f} s after the car\n")
        for va, typ, a, b, c, r in sorted(rows, key=lambda x: abs((x[3] / x[5] if x[5] else 1e9) - since) if x[5] > 0 else abs(-(x[3] / x[5]) - (180 - since))):
            zero = b / r if r else 0
            f.write(f"{va:#x} {typ} {a} {b} {c} {r:+.2f}/s zero {zero:+.0f}\n")
    print(open(out_txt).read()[:4000])


if __name__ == "__main__" and sys.argv[1] == "diff3":
    diff3(float(sys.argv[2]), sys.argv[3])
