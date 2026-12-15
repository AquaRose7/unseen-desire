"""Hunt the player's world position (a vec3 of floats) in the running P5R by movement diffing.

The snapshot-diff method, specialised for coordinates. Instead of snapshotting all 4 GB, the
first pass keeps only addresses that LOOK like a vec3 (three finite floats, horizontal
components not near zero, plausible magnitude) — that filter alone removes >99% of memory.
Later passes only re-read the surviving addresses, so they are fast.

Workflow (blind-user friendly — they only ever "move" or "stand still"):

    python hunt_pos.py snap      # 1. player standing still  -> builds the candidate set
    python hunt_pos.py changed   # 2. AFTER the player walks -> keep values that CHANGED
    python hunt_pos.py same      # 3. AFTER standing still   -> keep values that held STILL
    python hunt_pos.py changed   # 4. after walking again    -> narrows further
    python hunt_pos.py show      # print survivors as x/y/z

Repeating changed/same a few times zigzags down to the real position. `show` prints each
survivor with its neighbouring floats so the struct layout is visible.

State lives in hunt_pos_state.npz next to this script.
"""
import ctypes, os, subprocess, sys
from ctypes import wintypes

try:
    import numpy as np
except ImportError:
    sys.exit("needs numpy")

MEM_COMMIT = 0x1000
MEM_PRIVATE = 0x20000
READ_MASK = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80
PAGE_GUARD = 0x100
PAGE_NOACCESS = 0x01

STATE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "hunt_pos_state.npz")

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k32.VirtualQueryEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t]


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p),
                ("AllocationProtect", wintypes.DWORD), ("PartitionId", wintypes.WORD),
                ("RegionSize", ctypes.c_size_t), ("State", wintypes.DWORD),
                ("Protect", wintypes.DWORD), ("Type", wintypes.DWORD)]


def open_p5r():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            h = k32.OpenProcess(0x0410, False, int(parts[1].strip(b'"')))
            if not h:
                sys.exit("OpenProcess failed — run elevated?")
            return h
    sys.exit("P5R.exe is not running")


H = open_p5r()


def rpm(addr, size):
    buf = ctypes.create_string_buffer(size)
    got = ctypes.c_size_t()
    if k32.ReadProcessMemory(H, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)):
        return buf.raw[:got.value]
    return None


def private_regions():
    out, addr, mbi = [], 0, MBI()
    while addr < 0x7FFFFFFF0000:
        if not k32.VirtualQueryEx(H, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
            break
        base = mbi.BaseAddress or 0
        size = mbi.RegionSize
        if (mbi.State == MEM_COMMIT and mbi.Type == MEM_PRIVATE and (mbi.Protect & READ_MASK)
                and not (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS))):
            out.append((base, size))
        addr = base + size
        if size == 0:
            break
    return out


def plausible(a):
    """True where a[i] could be a world coordinate."""
    return np.isfinite(a) & (np.abs(a) >= 1.0) & (np.abs(a) <= 1.0e6)


def do_snap():
    addrs, vals = [], []
    regions = private_regions()
    total = sum(s for _, s in regions)
    print("scanning %.1f MB across %d regions..." % (total / 1048576.0, len(regions)))
    done = 0
    for base, size in regions:
        off = 0
        CH = 1 << 24
        while off < size:
            n = int(min(CH, size - off))
            blob = rpm(base + off, n)
            if blob and len(blob) >= 16:
                m = len(blob) // 4 * 4
                a = np.frombuffer(blob[:m], dtype="<f4")
                if a.size >= 3:
                    x, y, z = a[:-2], a[1:-1], a[2:]
                    # vec3 shape: x and z plausible, y finite and not absurd
                    mask = (plausible(x) & plausible(z) & np.isfinite(y)
                            & (np.abs(y) <= 1.0e6) & (x != z))
                    idx = np.nonzero(mask)[0]
                    if idx.size:
                        addrs.append(base + off + idx.astype(np.uint64) * 4)
                        vals.append(x[idx])
            off += n
            done += n
        if total and (done * 20 // total) != ((done - size) * 20 // max(total, 1)):
            print("  %d%%" % (done * 100 // total), end="\r")
    A = np.concatenate(addrs) if addrs else np.array([], dtype=np.uint64)
    V = np.concatenate(vals) if vals else np.array([], dtype=np.float32)
    np.savez(STATE, addrs=A, vals=V)
    print("\ncandidates: %d" % A.size)


def reread(A):
    """Read the float at each address in A (grouped for speed)."""
    out = np.zeros(A.size, dtype=np.float32)
    if A.size == 0:
        return out
    order = np.argsort(A)
    As = A[order]
    i = 0
    while i < As.size:
        start = As[i]
        j = i
        while j + 1 < As.size and As[j + 1] - start < (1 << 20):
            j += 1
        span = int(As[j] - start) + 4
        blob = rpm(int(start), span)
        if blob and len(blob) >= span:
            buf = np.frombuffer(blob[:span // 4 * 4], dtype="<f4")
            rel = ((As[i:j + 1] - start) // 4).astype(np.int64)
            ok = rel < buf.size
            tmp = np.full(j + 1 - i, np.nan, dtype=np.float32)
            tmp[ok] = buf[rel[ok]]
            out[order[i:j + 1]] = tmp
        else:
            out[order[i:j + 1]] = np.nan
        i = j + 1
    return out


def do_filter(mode):
    if not os.path.exists(STATE):
        sys.exit("no state — run 'snap' first")
    d = np.load(STATE)
    A, V = d["addrs"], d["vals"]
    if A.size == 0:
        sys.exit("candidate set is empty")
    now = reread(A)
    if mode == "changed":
        keep = np.isfinite(now) & (now != V)
    else:
        keep = np.isfinite(now) & (now == V)
    A2, V2 = A[keep], now[keep]
    np.savez(STATE, addrs=A2, vals=V2)
    print("%s: %d -> %d survivors" % (mode, A.size, A2.size))
    if A2.size <= 40:
        do_show()


def do_watch(mode, secs):
    """Sample the survivors repeatedly over `secs` seconds.

    moving : keep addresses that change in MOST samples (the player is walking continuously)
    still  : keep addresses that NEVER change (the player is standing perfectly still)

    Far stronger than a single before/after diff: one-off changes (streaming, loads, a camera
    settle) look nothing like a value that ticks on every single sample.
    """
    import time
    if not os.path.exists(STATE):
        sys.exit("no state — run 'snap' first")
    d = np.load(STATE)
    A = d["addrs"]
    if A.size == 0:
        sys.exit("candidate set is empty")
    prev = reread(A)
    changes = np.zeros(A.size, dtype=np.int32)
    samples = 0
    t_end = time.time() + secs
    while time.time() < t_end:
        time.sleep(0.4)
        now = reread(A)
        changes += (np.isfinite(now) & np.isfinite(prev) & (now != prev)).astype(np.int32)
        prev = now
        samples += 1
    if samples == 0:
        sys.exit("no samples taken")
    if mode == "moving":
        # 0.5, not higher: the user needs a few seconds to alt-tab back into the game after
        # telling us to start, so the first samples legitimately show no movement.
        keep = changes >= max(1, int(samples * 0.5))
    else:
        keep = changes == 0
    A2, V2 = A[keep], prev[keep]
    np.savez(STATE, addrs=A2, vals=V2)
    print("%s over %d samples: %d -> %d survivors" % (mode, samples, A.size, A2.size))
    if A2.size <= 40:
        do_show()


def do_straight(secs):
    """Keep values that move MONOTONICALLY while the player walks in a straight line.

    The sharpest filter in this tool. Walking one direction without turning drives a coordinate
    steadily one way; animation, oscillators and blend weights wobble both ways. Non-strict
    monotonic, so hitting a wall (value simply stops) still passes.
    """
    import time
    d = np.load(STATE)
    A = d["addrs"]
    if A.size == 0:
        sys.exit("candidate set is empty")
    series = [reread(A)]
    t_end = time.time() + secs
    while time.time() < t_end:
        time.sleep(0.4)
        series.append(reread(A))
    S = np.vstack(series)
    diffs = np.diff(S, axis=0)
    finite = np.isfinite(S).all(axis=0)
    up = (diffs >= -1e-6).all(axis=0)
    down = (diffs <= 1e-6).all(axis=0)
    moved = np.abs(S[-1] - S[0]) > 1e-3
    keep = finite & moved & (up | down)
    A2, V2 = A[keep], S[-1][keep]
    np.savez(STATE, addrs=A2, vals=V2)
    print("straight over %d samples: %d -> %d survivors" % (S.shape[0], A.size, A2.size))
    if A2.size <= 40:
        do_show()


def do_reversal(secs, eps=0.01):
    """Keep values that go BOTH up and down while the player walks back and forth.

    The killer filter for the false positives the `straight` pass leaves behind: elapsed-time and
    animation clocks rise monotonically forever, so they survive a straight-line walk. A real
    coordinate reverses the moment the player reverses. Requires a significant rise AND a
    significant fall somewhere in the series, so it needs no timing precision from the user —
    they just wander forward and back.
    """
    import time
    d = np.load(STATE)
    A = d["addrs"]
    if A.size == 0:
        sys.exit("candidate set is empty")
    series = [reread(A)]
    t_end = time.time() + secs
    while time.time() < t_end:
        time.sleep(0.35)
        series.append(reread(A))
    S = np.vstack(series)
    diffs = np.diff(S, axis=0)
    finite = np.isfinite(S).all(axis=0)
    with np.errstate(invalid="ignore"):
        rose = (diffs > eps).any(axis=0)
        fell = (diffs < -eps).any(axis=0)
    keep = finite & rose & fell
    A2, V2 = A[keep], S[-1][keep]
    np.savez(STATE, addrs=A2, vals=V2)
    print("reversal over %d samples: %d -> %d survivors" % (S.shape[0], A.size, A2.size))
    if A2.size <= 60:
        do_show()


def do_analyze():
    """Structural triage of the survivor set — needs no player input.

    Two signals separate a real player-position field from animation/geometry data:
      * CLUSTERING — bone matrices and vertex buffers live in big contiguous runs; an object's
        position field sits alone in its struct. Huge runs are almost never what we want.
      * VALUE SHARING — the player's position is COPIED to several consumers (camera target,
        party follow, collision capsule, minimap marker), so the identical float turns up at
        several distant addresses. Animation floats are all distinct.
    """
    d = np.load(STATE)
    A, V = d["addrs"], d["vals"]
    order = np.argsort(A)
    A, V = A[order], V[order]
    print("%d survivors" % A.size)

    gaps = np.diff(A.astype(np.int64))
    breaks = np.nonzero(gaps > 64)[0]
    starts = np.concatenate(([0], breaks + 1))
    ends = np.concatenate((breaks, [A.size - 1]))
    sizes = ends - starts + 1
    print("\ncontiguous runs (gap>64B splits): %d" % starts.size)
    big = np.argsort(-sizes)[:10]
    for i in big:
        print("  run of %6d at 0x%012X .. 0x%012X" % (sizes[i], A[starts[i]], A[ends[i]]))
    print("  survivors inside runs >= 32 wide: %d" % int(sizes[sizes >= 32].sum()))
    print("  survivors in runs < 8 wide (isolated): %d" % int(sizes[sizes < 8].sum()))

    uniq, inv, counts = np.unique(V, return_inverse=True, return_counts=True)
    shared = counts[inv] >= 2
    print("\nvalue sharing: %d survivors share their exact value with another address"
          % int(shared.sum()))
    multi = np.argsort(-counts)[:12]
    print("  most-duplicated values:")
    for i in multi:
        if counts[i] < 2:
            break
        addrs = A[V == uniq[i]]
        print("    %14.4f  x%d   e.g. %s" % (uniq[i], counts[i],
              ", ".join("0x%X" % q for q in addrs[:5])))


def do_isolate(max_run=16, need_shared=False):
    """Drop survivors that live inside a big contiguous run of changing floats.

    A player-position field sits alone inside an object struct; bone matrices, vertex buffers and
    particle arrays come in runs of hundreds or thousands. `need_shared` additionally demands the
    exact value appear at 2+ addresses (position gets copied to camera/party/minimap consumers) —
    powerful but riskier, so it is off by default.
    """
    d = np.load(STATE)
    A, V = d["addrs"], d["vals"]
    order = np.argsort(A)
    A, V = A[order], V[order]
    gaps = np.diff(A.astype(np.int64))
    breaks = np.nonzero(gaps > 64)[0]
    starts = np.concatenate(([0], breaks + 1))
    ends = np.concatenate((breaks, [A.size - 1]))
    sizes = ends - starts + 1
    run_of = np.zeros(A.size, dtype=np.int64)
    for s, e, n in zip(starts, ends, sizes):
        run_of[s:e + 1] = n
    keep = run_of < max_run
    if need_shared:
        uniq, inv, counts = np.unique(V, return_inverse=True, return_counts=True)
        keep &= counts[inv] >= 2
    A2, V2 = A[keep], V[keep]
    np.savez(STATE, addrs=A2, vals=V2)
    print("isolate: %d -> %d survivors" % (A.size, A2.size))
    if A2.size <= 40:
        do_show()


def do_show():
    d = np.load(STATE)
    A, V = d["addrs"], d["vals"]
    print("%d survivors" % A.size)
    for a, v in list(zip(A, V))[:60]:
        blob = rpm(int(a) - 16, 48)
        if not blob or len(blob) < 48:
            print("0x%012X  %.3f  (context unreadable)" % (a, v))
            continue
        f = np.frombuffer(blob, dtype="<f4")
        ctx = " ".join("%12.3f" % q for q in f)
        print("0x%012X  x=%.3f\n      [-16..+32] %s" % (a, v, ctx))


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "show"
    if cmd == "snap":
        do_snap()
    elif cmd in ("changed", "same"):
        do_filter(cmd)
    elif cmd in ("moving", "still"):
        do_watch(cmd, float(sys.argv[2]) if len(sys.argv) > 2 else 20.0)
    elif cmd == "reversal":
        do_reversal(float(sys.argv[2]) if len(sys.argv) > 2 else 25.0)
    elif cmd == "straight":
        do_straight(float(sys.argv[2]) if len(sys.argv) > 2 else 20.0)
    elif cmd == "analyze":
        do_analyze()
    elif cmd == "isolate":
        do_isolate(int(sys.argv[2]) if len(sys.argv) > 2 else 16,
                   len(sys.argv) > 3 and sys.argv[3] == "shared")
    elif cmd == "show":
        do_show()
    else:
        sys.exit(__doc__)
