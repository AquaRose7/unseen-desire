"""movie_subs.py [BLOCK] [MOVnnn ...] - the anime movies' subtitles from the DISK exe's table (RE_FINDINGS 106: records of 0x648
bytes from file 0x1DE9750, 11 language blocks of 42 movies; a record: u64 movie number, up to 100 lines {u32 first, u32 last,
u64 -> UTF-8 text}, a time = frame x 1000 at 29.97 fps). Block 6 = the English with sound captions ("[car honks...]")."""
import struct, sys, pefile
pe = pefile.PE(r"C:\p5r_re\P5R.exe", fast_load=True)
data = open(r"C:\p5r_re\P5R.exe", "rb").read()
BASE = pe.OPTIONAL_HEADER.ImageBase
def va2off(va):
    return pe.get_offset_from_rva(va - BASE)
args = sys.argv[1:]
block = int(args.pop(0)) if args and args[0].isdigit() else 6   # "movie_subs.py MOV064" = block 6
if not 0 <= block < 11:
    sys.exit("block must be 0 - 10 (11 language blocks)")
want = set(args)

def clock(frames_x1000):
    t = round(frames_x1000 / 1000 / 29.97 * 10)                    # tenths of a second, so x:59.95 rolls to the next minute
    return "%d:%04.1f" % (t // 600, t % 600 / 10)
for r in range(42):
    off = 0x1DE9750 + (block * 42 + r) * 0x648
    num = struct.unpack_from("<Q", data, off)[0]
    name = "MOV%03d" % num
    if want and name not in want: continue
    print("==", name)
    for i in range(100):
        first, last, ptr = struct.unpack_from("<IIQ", data, off + 8 + i * 16)
        if first == 0xFFFFFFFF or ptr == 0: break
        o = va2off(ptr); e = data.index(b"\0", o)
        text = data[o:e].decode("utf-8", "replace").replace("<BR>", " / ")
        print("  %s-%s  %s" % (clock(first), clock(last), text))
