"""READ-ONLY (ReadProcessMemory, no injection): the STORY PIECES the engine lays out at run time in each area the game visits (plan
2026-12-02 phase 3; RE §147: the attic's pieces are laid-out models, kind 13, flags + 0x18 with 0x40 on the run-time ones, 0x8 hidden).
Polls every 2 s: the field (work + 0x1F0 / + 0x1F2 / + 0x1FA) and every kind-13 model in the registry bucket (0x1429048C0 + 13 * 8,
chain + 0x2C8), and writes each NEW (date, area, model, flags) to runtime_pieces.txt - run it beside any capture that walks the city.
Usage: python runtime_pieces_watch.py [seconds]      (default 3600)"""
import ctypes, os, struct, subprocess, sys, time

k32 = ctypes.WinDLL("kernel32")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "runtime_pieces.txt")


def pid():
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
    return int(out.split(",")[1].strip('"')) if "," in out else None


def main():
    end = time.time() + (int(sys.argv[1]) if len(sys.argv) > 1 else 3600)
    p = pid()
    if not p: sys.exit("P5R is not running")
    h = k32.OpenProcess(0x410, False, p)

    def rd(a, n):
        if not (0x10000 < a < 0x7FFFFFFFFFFF): return None
        b = ctypes.create_string_buffer(n); g = ctypes.c_size_t()
        return b.raw if k32.ReadProcessMemory(h, ctypes.c_void_p(a), b, n, ctypes.byref(g)) and g.value == n else None

    def q(a):
        b = rd(a, 8)
        return struct.unpack("<Q", b)[0] if b else 0

    seen = set()
    if os.path.exists(OUT):
        for l in open(OUT, encoding="utf-8"):
            seen.add(tuple(l.split("\t")[1:4]))
    log = open(OUT, "a", encoding="utf-8")
    while time.time() < end:
        time.sleep(2)
        work = q(q(0x142900BF8) + 0x48)
        f = rd(work + 0x1F0, 12) if work else None
        cal = rd(q(0x14286C188), 4)
        if not f or not cal: continue
        major, minor = struct.unpack_from("<HH", f, 0)
        div = struct.unpack_from("<H", f, 0x0A)[0]
        day = struct.unpack_from("<H", cal, 0)[0]
        area = f"{major:03d}_{minor:03d}_{div}"
        m = q(0x1429048C0 + 13 * 8)
        n = 0
        while m and n < 600:
            head = q(m)
            flags = struct.unpack("<I", rd(m + 0x18, 4) or bytes(4))[0]
            if head >> 58 == 13 and flags & 0x40:
                model = f"{(head >> 20) & 0xFFF:03d}_{head & 0xFFFF:03d}"
                key = (area, model, "hidden" if flags & 0x8 else "shown")
                if key not in seen:
                    seen.add(key)
                    log.write(f"day {day}\t{area}\t{model}\t{key[2]}\tflags {flags:#x}\n"); log.flush()
            m = q(m + 0x2C8); n += 1
    log.close()


if __name__ == "__main__":
    main()
