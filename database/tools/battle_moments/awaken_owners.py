r"""WHO GETS WHICH THIRD-AWAKENING SKILL (2026-11-30): the tables do not say (plans/2026-11-30-skill-looks-list.md), so a test launch
from slot 9 runs the F9 tester's `evolve 2` ... `evolve 10` (PERSONA_EVOLUTION_02: each member to Persona 242 - 250) and then READS
each member's equipped Persona from memory, from outside (ReadProcessMemory only): the party block at 0x142851A90 + member * 0x2A0
(the builtin's own address), its current Persona index u16 at + 0x40, the Persona records of 0x30 from + 0x44 (u16 id at + 2, eight
u16 skills at + 0xC - checked on Joker's own record first). Nothing is saved; the game is closed after.
  python -X utf8 awaken_owners.py [--no-launch]"""
import ctypes, ctypes.wintypes as wt, os, struct, subprocess, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import encounters as e                       # noqa: E402
from special_skills import names             # noqa: E402

PARTY, STRIDE = 0x142851A90, 0x2A0
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenProcess.restype = wt.HANDLE


def pid():
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
    return int(out.split(",")[1].strip('"')) if "P5R.exe" in out else None


def reader(p):
    h = k32.OpenProcess(0x0010 | 0x0400, False, p)          # VM_READ | QUERY_INFORMATION

    def read(addr, n):
        buf = ctypes.create_string_buffer(n)
        got = ctypes.c_size_t()
        ok = k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got))
        return buf.raw[:got.value] if ok else None
    return read


def main():
    nm = e.sections(open(os.path.join(e.EX, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read())
    skills, personas = names(nm, 1), names(nm, 4)
    if "--no-launch" not in sys.argv:
        from night_capture import launch
        if not launch(9):
            raise SystemExit("launch failed")
        import battle_live
        battle_live.test([f"evolve {m}" for m in range(2, 11)])
        time.sleep(15)
    read = reader(pid())
    for member in range(1, 11):
        block = read(PARTY + member * STRIDE, STRIDE)
        if not block:
            print(member, "unreadable")
            continue
        cur = struct.unpack_from("<H", block, 0x40)[0]
        rec = block[0x44 + cur * 0x30:0x44 + cur * 0x30 + 0x30] if cur < 12 else b""
        pid_ = struct.unpack_from("<H", rec, 2)[0] if len(rec) >= 4 else 0
        sk = [struct.unpack_from("<H", rec, 0xC + k * 2)[0] for k in range(8)] if len(rec) >= 0x1C else []
        print(member, "persona", pid_, personas[pid_] if pid_ < len(personas) else "?", "|",
              ", ".join(f"{s} {skills[s]}" if s < len(skills) else str(s) for s in sk if s))


if __name__ == "__main__":
    main()
