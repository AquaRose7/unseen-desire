#!/usr/bin/env python3
"""Compare the MEMBERS of one btl_party_snap.py save with each other (read-only, temporary — the Showtime partner hunt,
2026-10-21): per object kind (participate / unit / dat / panel), the small-valued u32 offsets where the members differ,
one column per member.
  python party_snap_members.py LABEL"""
import os, pickle, struct, sys

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
snap = pickle.load(open(os.path.join(D, f"party_{sys.argv[1]}.bin"), "rb"))
kinds = {}
for key, (addr, blob) in snap.items():
    who, kind = key.split(".") if "." in key else (key, "panel")
    kinds.setdefault(kind, {})[who] = blob
for kind, members in kinds.items():
    names = sorted(members)
    print(f"== {kind}: {' | '.join(names)}")
    n = min(len(b) for b in members.values()) // 4 * 4
    for o in range(0, n, 4):
        vals = [struct.unpack_from("<I", members[w], o)[0] for w in names]
        if len(set(vals)) > 1 and all(v < 0x10000 or v >= 0xFFFF0000 for v in vals):
            print(f"  +{o:#05x}: " + "  ".join(f"{v:#x}" for v in vals))
