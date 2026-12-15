"""Diff two memory snapshots to find addresses that changed between two
game states. Filters changes to small/plausible patterns (single-byte writes,
4-byte int counters, bit flips).

Usage:
    python diff_snapshots.py snap_A snap_B
"""
import sys, os, json, struct

if len(sys.argv) < 3:
    print("usage: diff_snapshots.py PREFIX_A PREFIX_B"); sys.exit(1)

a_pre, b_pre = sys.argv[1], sys.argv[2]

def load(prefix):
    with open(prefix + ".json") as f:
        idx = json.load(f)
    with open(prefix + ".bin", "rb") as f:
        blob = f.read()
    # Map: base_addr -> (size, bytes)
    regions = {}
    for r in idx["regions"]:
        base = int(r["base"], 16) if r["base"].startswith("0x") else int(r["base"])
        regions[base] = (r["size"], blob[r["offset"]:r["offset"] + r["size"]])
    return regions

A = load(a_pre)
B = load(b_pre)

# Diff regions that exist in both, at the same base address.
common_bases = sorted(set(A.keys()) & set(B.keys()))
print(f"Common regions: {len(common_bases)}")

changes = []  # list of (addr, len, a_bytes, b_bytes)
for base in common_bases:
    asz, abuf = A[base]
    bsz, bbuf = B[base]
    if asz != bsz: continue
    n = min(len(abuf), len(bbuf))
    i = 0
    while i < n:
        if abuf[i] != bbuf[i]:
            j = i
            while j < n and abuf[j] != bbuf[j] and (j - i) < 32:
                j += 1
            changes.append((base + i, j - i, abuf[i:j], bbuf[i:j]))
            i = j
        else:
            i += 1

print(f"Total changed runs: {len(changes)}")

# Categorize and filter
def is_zero_to_nonzero(a, b):
    return all(x == 0 for x in a) and any(x != 0 for x in b)

def is_small_int_increment(a, b):
    if len(a) != 4 or len(b) != 4: return False
    av = struct.unpack("<I", a)[0]
    bv = struct.unpack("<I", b)[0]
    return abs(bv - av) < 100 and (av < 0x10000 or bv < 0x10000)

def is_bit_set(a, b):
    if len(a) != 1 or len(b) != 1: return False
    av, bv = a[0], b[0]
    # Exactly one new bit set
    diff = av ^ bv
    return diff != 0 and (diff & (diff - 1)) == 0 and (av & diff) == 0

# Bucket
zero_to_nonzero = []
counter_inc = []
bit_set = []
other_short = []

for addr, ln, a, b in changes:
    if is_bit_set(a, b):
        bit_set.append((addr, a, b))
    elif is_zero_to_nonzero(a, b):
        zero_to_nonzero.append((addr, a, b))
    elif is_small_int_increment(a, b):
        counter_inc.append((addr, a, b))
    elif ln <= 4:
        other_short.append((addr, ln, a, b))

print(f"\n=== Single-bit transitions 0->1 ({len(bit_set)}) ===")
for addr, a, b in bit_set[:30]:
    print(f"  0x{addr:X}  {a.hex()} -> {b.hex()}")

print(f"\n=== Zero-to-nonzero (multi-byte) ({len(zero_to_nonzero)}) ===")
for addr, a, b in zero_to_nonzero[:30]:
    print(f"  0x{addr:X}  {a.hex()} -> {b.hex()}")

print(f"\n=== Small int counter changes ({len(counter_inc)}) ===")
for addr, a, b in counter_inc[:20]:
    av = struct.unpack("<I", a)[0]; bv = struct.unpack("<I", b)[0]
    print(f"  0x{addr:X}  {av} -> {bv}  (diff {bv-av})")

print(f"\n=== Other short changes (len <= 4) â€” first 20 of {len(other_short)} ===")
for addr, ln, a, b in other_short[:20]:
    print(f"  0x{addr:X}  ({ln}b)  {a.hex()} -> {b.hex()}")
