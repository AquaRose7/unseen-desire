"""Find a flowscript builtin's CODE address in the disk exe: python flow_builtin_addr.py FLD_GET_MAJOR ...
Table entry = {fn ptr, argc, name ptr} (RE_FINDINGS 19). Feed the address to BatchDecompile.py with a 0x prefix."""
import mmap, struct, sys
names = [a.encode() for a in sys.argv[1:]]
f = open(r"C:\p5r_re\P5R.exe", "rb"); m = mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ)
pe = struct.unpack_from("<I", m, 0x3C)[0]
nsec = struct.unpack_from("<H", m, pe+6)[0]; opt = struct.unpack_from("<H", m, pe+20)[0]
base = struct.unpack_from("<Q", m, pe+24+24)[0]
secs = []
for i in range(nsec):
    o = pe+24+opt+i*40
    nm = m[o:o+8].rstrip(b"\0").decode(); vs, va, rs, ro = struct.unpack_from("<IIII", m, o+8)
    secs.append((nm, va, vs, ro, rs))
def off2va(off):
    for nm, va, vs, ro, rs in secs:
        if ro <= off < ro+rs: return base+va+(off-ro)
def va2off(v):
    r = v-base
    for nm, va, vs, ro, rs in secs:
        if va <= r < va+max(vs,rs) and r-va < rs: return ro+(r-va)
for n in names:
    pat = b"\0"+n+b"\0"; pos = m.find(pat)
    while pos != -1:
        sva = off2va(pos+1)
        p = m.find(struct.pack("<Q", sva))
        while p != -1:
            ent = m[p-16:p+16]
            print(n.decode(), "fn=%X argc=%d"%(struct.unpack_from("<QI", m, p-16)))
            p = m.find(struct.pack("<Q", sva), p+1)
        pos = m.find(pat, pos+1)
