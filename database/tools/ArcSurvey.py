"""
Survey .arc files: read the first 64 bytes of each and report the
leading u32, the name at offset 4 (first 32 bytes), and what magic
(if any) appears at offset 0x30.

Goal: confirm the per-archive header layout is uniform.
"""
import struct
import sys
from pathlib import Path

if len(sys.argv) < 2:
    print("Usage: ArcSurvey.py <pack_dir> [limit]")
    sys.exit(1)

pack = Path(sys.argv[1])
limit = int(sys.argv[2]) if len(sys.argv) > 2 else 20

arcs = sorted(pack.glob("*.arc"))
print(f"Surveying {len(arcs)} arcs (showing first {limit}):")
print(f"{'archive':<22} {'lead':>10} {'name':<14} {'size@36':>10} {'magic@48':<8} {'total':>8}")
print("-" * 80)

for arc in arcs[:limit]:
    data = arc.read_bytes()
    if len(data) < 64:
        continue
    lead = struct.unpack('<I', data[0:4])[0]
    name = data[4:36].rstrip(b'\x00').decode('ascii', errors='replace')
    size = struct.unpack('<I', data[36:40])[0]
    magic = data[48:52].decode('ascii', errors='replace')
    print(f"{arc.name:<22} {lead:>10x} {name:<14} {size:>10,} {magic:<8} {len(data):>8,}")
