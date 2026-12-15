#!/usr/bin/env python3
"""Read the save-slot info array the way the GAME reaches it (RE_FINDINGS §12).

  job   = *(qword*)0x14254D430          the developers' "dataHeaderReadThread" job
  array = *(qword*)(job + 0x100)        count at job+0x108 (16), stride 0xE0

Each entry is the parsed header of one save file. Run it with the Load or Save screen open
(and once with it closed, to learn whether the chain survives the screen).
Read-only, external, crash-safe.  Also prints the `load` task's window cursor (work+0xE30).
"""
import ctypes, struct, subprocess, sys

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
JOB_STATIC = 0x14254D430
HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]


def pid_of(name="P5R.exe"):
    out = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {name}", "/FO", "CSV", "/NH"],
                         capture_output=True, text=True).stdout
    for line in out.splitlines():
        p = line.split('","')
        if len(p) > 1 and p[0].strip('"').lower() == name.lower():
            return int(p[1])
    return None


def rd(h, a, n):
    b = ctypes.create_string_buffer(n)
    g = ctypes.c_size_t()
    ok = k32.ReadProcessMemory(h, ctypes.c_void_p(a), b, n, ctypes.byref(g))
    return b.raw if ok and g.value == n else None


def cstr(b, o, n):
    return b[o:o + n].split(b"\0")[0].decode("utf-8", "replace")


def find_work(h, want):
    for head, nxt in HEADS:
        r = rd(h, head, 8)
        node = struct.unpack("<Q", r)[0] if r else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(h, node, 0x90)
            if not b:
                break
            np_ = struct.unpack_from("<Q", b, 0x18)[0]
            nb = rd(h, np_, 0x40) if 0x10000 < np_ < 0x7FFFFFFFFFFF else None
            if nb and nb.split(b"\0")[0] == want.encode():
                return struct.unpack_from("<Q", b, 0x48)[0]
            node = struct.unpack_from("<Q", b, nxt)[0]
    return 0


def main():
    pid = pid_of()
    if not pid:
        print("P5R.exe is not running"); return
    h = k32.OpenProcess(0x0410, False, pid)
    r = rd(h, JOB_STATIC, 8)
    job = struct.unpack("<Q", r)[0] if r else 0
    print(f"job   = {job:#x}")
    if job:
        jb = rd(h, job + 0x100, 0x10)
        arr, cnt = struct.unpack_from("<QI", jb) if jb else (0, 0)
        print(f"array = {arr:#x}  count = {cnt}")
        if arr and 0 < cnt <= 32:
            for i in range(cnt):
                e = rd(h, arr + i * 0xE0, 0xE0)
                if e is None:
                    print(f"  slot {i+1:2}: UNREADABLE"); continue
                st = struct.unpack_from("<i", e, 0)[0]
                if st != 1:
                    print(f"  slot {i+1:2}: state={st}"); continue
                print(f"  slot {i+1:2}: {cstr(e,0x1a,4)}/{cstr(e,0x1e,4)} ({cstr(e,0x22,8)}) "
                      f"{cstr(e,0x2a,0x18)} | {cstr(e,0x56,0x30)} | Lv {e[0x10]} "
                      f"{cstr(e,0x86,0x20)} {cstr(e,0xa6,0x20)} | {cstr(e,0x12,4)}h {cstr(e,0x16,4)}m "
                      f"| {cstr(e,0x42,0x14)} | star={e[0x11]}")
                if "-v" in sys.argv:
                    print("     ", e.hex())
    w = find_work(h, "load")
    print(f"load work = {w:#x}")
    if w:
        b = rd(h, w + 0xE30, 4)
        print("  window cursor (work+0xE30) =", struct.unpack("<I", b)[0] if b else None)


if __name__ == "__main__":
    main()
