"""Dump the LOADED (Denuvo-decrypted) P5R.exe module out of the running process.

Why: P5R PC ships with Denuvo, so the on-disk exe is partly encrypted — static analysis of it
lies. ASLR is disabled (base 0x140000000), so a runtime dump maps 1:1 onto the addresses the
mod will use, and Ghidra can analyse the REAL code.

Usage:  python dump_module.py [out_path] [--proc P5R.exe]

Method: read the PE headers from memory, then write each section's VIRTUAL bytes to a file with
PointerToRawData/SizeOfRawData rewritten to match (the standard "memory dump" layout, like
Scylla). Unreadable pages are zero-filled and reported.

Known limitation: the IAT in a dump holds RESOLVED function addresses, not import names, so
Ghidra shows calls into unmapped space instead of e.g. kernel32!ReadFile. Code analysis still
works; import naming needs separate reconstruction if it ever matters.
"""
import ctypes, ctypes.wintypes as w, struct, subprocess, sys, os

PROCESS_QUERY_INFORMATION = 0x0400
PROCESS_VM_READ = 0x0010

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
psapi = ctypes.WinDLL("psapi", use_last_error=True)

k32.OpenProcess.restype = w.HANDLE
k32.OpenProcess.argtypes = [w.DWORD, w.BOOL, w.DWORD]
k32.ReadProcessMemory.argtypes = [w.HANDLE, ctypes.c_void_p, ctypes.c_void_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def pid_of(name="P5R.exe"):
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq %s" % name, "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b",")
        if len(parts) > 1 and name.encode().lower().rstrip(b".exe") in parts[0].lower():
            return int(parts[1].strip(b'"'))
    return None


class MODULEINFO(ctypes.Structure):
    _fields_ = [("lpBaseOfDll", ctypes.c_void_p),
                ("SizeOfImage", w.DWORD),
                ("EntryPoint", ctypes.c_void_p)]


def module_info(h):
    """Return (base, size_of_image) for the process's MAIN module."""
    arr = (ctypes.c_void_p * 1024)()
    needed = w.DWORD()
    if not psapi.EnumProcessModulesEx(h, arr, ctypes.sizeof(arr), ctypes.byref(needed), 0x03):
        raise OSError("EnumProcessModulesEx failed: %d" % ctypes.get_last_error())
    psapi.GetModuleInformation.argtypes = [w.HANDLE, ctypes.c_void_p,
                                           ctypes.POINTER(MODULEINFO), w.DWORD]
    mi = MODULEINFO()
    if not psapi.GetModuleInformation(h, ctypes.c_void_p(arr[0]), ctypes.byref(mi),
                                      ctypes.sizeof(mi)):
        raise OSError("GetModuleInformation failed: %d" % ctypes.get_last_error())
    return int(arr[0]), int(mi.SizeOfImage)


def read(h, addr, size):
    """Read memory, chunked; returns (data, n_failed_chunks). Bad chunks are zero-filled."""
    buf = bytearray()
    failed = 0
    CH = 0x10000
    got = ctypes.c_size_t()
    off = 0
    while off < size:
        n = min(CH, size - off)
        tmp = ctypes.create_string_buffer(n)
        if k32.ReadProcessMemory(ctypes.c_void_p(h), ctypes.c_void_p(addr + off),
                                 tmp, n, ctypes.byref(got)) and got.value == n:
            buf += tmp.raw
        else:
            buf += b"\x00" * n
            failed += 1
        off += n
    return bytes(buf), failed


def align(v, a):
    return (v + a - 1) // a * a


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else r"C:\p5r_re\P5R_dumped.exe"
    proc = "P5R.exe"
    if "--proc" in sys.argv:
        proc = sys.argv[sys.argv.index("--proc") + 1]

    pid = pid_of(proc)
    if not pid:
        sys.exit("%s is not running" % proc)
    print("pid %d" % pid)

    h = k32.OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, False, pid)
    if not h:
        sys.exit("OpenProcess failed: %d (try running elevated)" % ctypes.get_last_error())

    base, size = module_info(h)
    print("base 0x%X  SizeOfImage 0x%X (%.1f MB)" % (base, size, size / 1048576.0))

    hdr, f = read(h, base, 0x1000)
    if hdr[:2] != b"MZ":
        sys.exit("no MZ at base — wrong module?")
    e_lfanew = struct.unpack_from("<I", hdr, 0x3C)[0]
    if hdr[e_lfanew:e_lfanew + 4] != b"PE\0\0":
        sys.exit("no PE signature")
    coff = e_lfanew + 4
    nsec, = struct.unpack_from("<H", hdr, coff + 2)
    opt_size, = struct.unpack_from("<H", hdr, coff + 16)
    opt = coff + 20
    file_align, = struct.unpack_from("<I", hdr, opt + 36)
    size_of_headers, = struct.unpack_from("<I", hdr, opt + 60)
    print("sections %d  FileAlignment 0x%X  SizeOfHeaders 0x%X" % (nsec, file_align, size_of_headers))

    sect_tbl = opt + opt_size
    headers = bytearray(read(h, base, size_of_headers)[0])

    # Read every section's VIRTUAL bytes, rewrite its raw pointer/size to match.
    chunks = []
    raw_cursor = align(size_of_headers, file_align)
    total_failed = 0
    for i in range(nsec):
        e = sect_tbl + i * 40
        name = bytes(headers[e:e + 8]).rstrip(b"\x00").decode("latin-1", "replace")
        vsize, vaddr = struct.unpack_from("<II", headers, e + 8)
        rsize, rptr = struct.unpack_from("<II", headers, e + 16)
        take = align(max(vsize, rsize), file_align)
        data, failed = read(h, base + vaddr, take)
        total_failed += failed
        struct.pack_into("<II", headers, e + 16, take, raw_cursor)   # SizeOfRawData, PointerToRawData
        chunks.append(data)
        print("  %-10s VA 0x%08X vsize 0x%-8X -> raw 0x%08X size 0x%-8X %s"
              % (name, vaddr, vsize, raw_cursor, take,
                 "(%d unreadable chunks)" % failed if failed else ""))
        raw_cursor += take

    with open(out, "wb") as fh:
        fh.write(headers)
        fh.write(b"\x00" * (align(size_of_headers, file_align) - len(headers)))
        for c in chunks:
            fh.write(c)

    k32.CloseHandle(h)
    print("\nwrote %s  (%.1f MB)" % (out, os.path.getsize(out) / 1048576.0))
    if total_failed:
        print("NOTE: %d chunks were unreadable and zero-filled." % total_failed)
    print("Import into Ghidra as a normal PE; it maps at 0x%X." % base)


if __name__ == "__main__":
    main()
