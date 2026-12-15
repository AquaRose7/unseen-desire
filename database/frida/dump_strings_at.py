"""Dump a memory region from the running P5R as offset-tagged printable strings.

Usage: python dump_strings_at.py <addr_hex> [span_hex=0x1000] [minlen=4]

Purpose: when scan_text.py finds a hit that looks like it sits inside a TABLE of strings,
this shows the neighbours and their spacing so the record stride / layout is obvious.
"""
import ctypes, subprocess, sys

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def open_p5r():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            return k32.OpenProcess(0x0410, False, int(parts[1].strip(b'"')))
    sys.exit("P5R not running")


def main():
    addr = int(sys.argv[1], 16)
    span = int(sys.argv[2], 16) if len(sys.argv) > 2 else 0x1000
    minlen = int(sys.argv[3]) if len(sys.argv) > 3 else 4
    h = open_p5r()
    buf = ctypes.create_string_buffer(span)
    got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, span, ctypes.byref(got)):
        sys.exit("read failed at 0x%X" % addr)
    blob = buf.raw[:got.value]

    cur, start = [], 0
    for i, c in enumerate(blob):
        if 32 <= c < 127:
            if not cur:
                start = i
            cur.append(chr(c))
        else:
            if len(cur) >= minlen:
                print("+0x%04X (0x%012X)  %s" % (start, addr + start, "".join(cur)))
            cur = []
    if len(cur) >= minlen:
        print("+0x%04X (0x%012X)  %s" % (start, addr + start, "".join(cur)))


if __name__ == "__main__":
    main()
