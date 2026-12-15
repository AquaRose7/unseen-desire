"""cmm_abilities.py <CMM.BIN> [row ...]: the Confidant abilities by row (cmmFunctionTable.ctd) with their names (cmmFunctionName.ctd).
PAK: u32 count, then name[32], u32 size, data (all big-endian). Table rows at 0x30, one per Confidant x 0x78 = 10 entries x 0xC
{u16 flags, s16 rank (< 0 end), u16 ability (name id), u16, u32 flag} (RE_FINDINGS 88a). Names: 64-byte rows at 0x30."""
import struct
import sys

NUL = bytes([0])
data = open(sys.argv[1], "rb").read()

pak, o = {}, 4
for _ in range(struct.unpack_from(">I", data, 0)[0]):
    name = data[o:o + 32].split(NUL)[0].decode("ascii", "replace")
    size = struct.unpack_from(">I", data, o + 32)[0]
    pak[name] = data[o + 36:o + 36 + size]
    o += 36 + size

table = pak["cmmFunctionTable.ctd"]
names = pak["cmmFunctionName.ctd"]


def name_of(i):
    s = names[0x30 + i * 0x40: 0x30 + i * 0x40 + 0x40].split(NUL)[0]
    return s.decode("ascii", "replace")


want = [int(a) for a in sys.argv[2:]]
rows = (len(table) - 0x30) // 0x78
for r in range(rows):
    if want and r not in want:
        continue
    print(f"row {r}:")
    for e in range(10):
        p = 0x30 + r * 0x78 + e * 0xC
        flags, rank, ability, u, flag = struct.unpack_from(">HhHHI", table, p)
        if rank < 0:
            break
        print(f"    rank {rank}: ability {ability} {name_of(ability)!r} (flags {flags:#x}, u {u}, flag {flag:#x})")
