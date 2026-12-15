"""Read-only hunt for the Reaper's in-car clock across ALL private writable memory (outside the game).
  python clock_hunt.py scan <t0_epoch>      -> candidates.npz: every f32 / i32 whose value fits the seconds since t0 (the car
                                              entry): elapsed (s), remaining (180 - s), elapsed or remaining in frames (30 / 60)
  python clock_hunt.py check <t0_epoch>     -> re-read the candidates, keep those that still fit; prints the survivors"""
import ctypes, ctypes.wintypes as W, os, struct, sys, time
import numpy as np
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd

HERE = os.path.dirname(os.path.abspath(__file__))
CAND = os.path.join(HERE, "reaper", "candidates.npz")


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p), ("AllocationProtect", W.DWORD),
                ("PartitionId", W.WORD), ("RegionSize", ctypes.c_size_t), ("State", W.DWORD), ("Protect", W.DWORD), ("Type", W.DWORD)]


k32.VirtualQueryEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.POINTER(MBI), ctypes.c_size_t]
k32.VirtualQueryEx.restype = ctypes.c_size_t
h = k32.OpenProcess(0x0410, False, pid_of())


def regions():
    a, mbi = 0, MBI()
    while a < 0x7FFFFFFF0000 and k32.VirtualQueryEx(h, ctypes.c_void_p(a), ctypes.byref(mbi), ctypes.sizeof(mbi)):
        base, size = mbi.BaseAddress or 0, mbi.RegionSize
        if mbi.State == 0x1000 and mbi.Type == 0x20000 and mbi.Protect in (0x04, 0x40) and size <= 0x40000000:
            yield base, size
        a = base + size


def windows(s):
    # (kind, lo, hi): f32 seconds elapsed / remaining; i32 frames elapsed / remaining at 30 and 60 fps (±20 %)
    w = [("f_el", s - 3, s + 3), ("f_rem", 180 - s - 3, 180 - s + 3),
         ("f_frac", (s - 3) / 180, (s + 3) / 180), ("f_remfrac", (180 - s - 3) / 180, (180 - s + 3) / 180),
         ("f_el30", (s - 3) * 30, (s + 3) * 30), ("f_el60", (s - 3) * 60, (s + 3) * 60)]
    for fps in (30, 60):
        w += [(f"i_el{fps}", s * fps * 0.8, s * fps * 1.2), (f"i_rem{fps}", (180 - s) * fps * 0.8, (180 - s) * fps * 1.2)]
    return w


def scan(t0):
    s = time.time() - t0
    addrs, kinds = [], []
    total = 0
    for base, size in regions():
        for off in range(0, size, 0x400000):
            n = min(0x400000, size - off)
            b = rd(h, base + off, n)
            if not b: continue
            total += len(b)
            f = np.frombuffer(b[:len(b) // 4 * 4], dtype="<f4")
            i = np.frombuffer(b[:len(b) // 4 * 4], dtype="<i4")
            for k, lo, hi in windows(s):
                arr = f if k.startswith("f") else i
                idx = np.nonzero((arr >= lo) & (arr <= hi))[0]
                if k.startswith("i"): idx = idx[(i[idx] != 0)]
                addrs.append(base + off + idx.astype(np.int64) * 4)
                kinds += [k] * len(idx)
    a = np.concatenate(addrs) if addrs else np.zeros(0, np.int64)
    np.savez(CAND, addrs=a, kinds=np.array(kinds))
    print(f"scanned {total / 1e9:.2f} GB at {s:.1f} s: {len(a)} candidates")


def check(t0, show=40):
    d = np.load(CAND)
    a, k = d["addrs"], d["kinds"]
    order = np.argsort(a)
    a, k = a[order], k[order]
    s = time.time() - t0
    keep = []
    w = {kk: (lo, hi) for kk, lo, hi in windows(s)}
    pages = a // 0x1000
    starts = np.nonzero(np.r_[True, pages[1:] != pages[:-1]])[0]
    ends = np.r_[starts[1:], len(a)]
    for st, en in zip(starts, ends):
        base = int(pages[st]) * 0x1000
        b = rd(h, base, 0x1000)
        w = {kk: (lo, hi) for kk, lo, hi in windows(time.time() - t0)}
        if not b: continue
        offs = (a[st:en] - base).astype(np.int64)
        fv = np.frombuffer(b, dtype="<f4")[offs // 4]
        iv = np.frombuffer(b, dtype="<i4")[offs // 4]
        for j in range(en - st):
            kind = str(k[st + j])
            v = float(fv[j]) if kind.startswith("f") else int(iv[j])
            lo, hi = w[kind]
            if lo <= v <= hi: keep.append((int(a[st + j]), kind, v))
    np.savez(CAND, addrs=np.array([x[0] for x in keep], np.int64), kinds=np.array([x[1] for x in keep]))
    print(f"at {s:.1f} s: {len(keep)} survive")
    for addr, kind, v in keep[:show]:
        print(f"  {addr:#x} {kind} {v}")


if __name__ == "__main__":
    {"scan": scan, "check": check}[sys.argv[1]](float(sys.argv[2]))
