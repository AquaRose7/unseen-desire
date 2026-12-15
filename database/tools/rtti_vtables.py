"""
Resolve MSVC RTTI class names to their VTABLES in the disk exe (C:\\p5r_re\\P5R.exe) — offline, no Ghidra.

The battle system is a C++ class tree in namespace `btl` whose RTTI names survive in the exe
(".?AVGui@btl@@", ".?AVTargetSelect@btl@@", …). For each name:
  TypeDescriptor  = the name string - 0x10
  CompleteObjectLocator (x64) = {u32 signature 1, u32 offset, u32 cdOffset, u32 TD rva, u32 CHD rva, u32 self rva}
  vtable          = (address of a pointer to the COL) + 8
Constructors write the vtable address — xrefs to it (Ghidra FindXrefsMulti.py) find them.

Usage:  python rtti_vtables.py <regex over the class name, e.g. "@btl@@$"> [entries]
Prints: class, vtable VA, object offset of that vtable, and the first `entries` slots (0 = none).
"""
import re
import struct
import sys

import pefile

EXE = r"C:\p5r_re\P5R.exe"
BASE = 0x140000000

pattern = re.compile(sys.argv[1] if len(sys.argv) > 1 else r"@btl@@$")
entries = int(sys.argv[2]) if len(sys.argv) > 2 else 0

pe = pefile.PE(EXE, fast_load=True)
data = open(EXE, "rb").read()


def off_to_va(off):
    for s in pe.sections:
        if s.PointerToRawData <= off < s.PointerToRawData + s.SizeOfRawData:
            return BASE + s.VirtualAddress + (off - s.PointerToRawData)
    return None


def va_to_off(va):
    rva = va - BASE
    for s in pe.sections:
        if s.VirtualAddress <= rva < s.VirtualAddress + max(s.Misc_VirtualSize, s.SizeOfRawData):
            return s.PointerToRawData + (rva - s.VirtualAddress)
    return None


def is_code(va):
    rva = va - BASE
    for s in pe.sections:
        if s.VirtualAddress <= rva < s.VirtualAddress + s.Misc_VirtualSize:
            return bool(s.Characteristics & 0x20000000)   # IMAGE_SCN_MEM_EXECUTE
    return False


names = []
for m in re.finditer(rb"\.\?AV([A-Za-z0-9_@?$]+)@@\x00", data):
    name = m.group(1).decode() + "@@"
    if pattern.search(name) and not name.startswith("?$"):
        names.append((name, m.start()))

for name, soff in names:
    td_va = off_to_va(soff) - 0x10
    td_rva = struct.pack("<I", td_va - BASE)
    found = False
    for cm in re.finditer(re.escape(td_rva), data):
        p = cm.start() - 0xC
        if p < 0:
            continue
        sig, obj_off, _cd, _td, _chd, self_rva = struct.unpack_from("<IIIIII", data, p)
        col_va = off_to_va(p)
        if sig != 1 or col_va is None or self_rva != col_va - BASE:
            continue
        for vm in re.finditer(re.escape(struct.pack("<Q", col_va)), data):
            vt_va = off_to_va(vm.start()) + 8
            found = True
            line = f"{name:48s} vtable 0x{vt_va:X}  (object +0x{obj_off:X})"
            if entries:
                slots = []
                o = va_to_off(vt_va)
                for i in range(entries):
                    fn = struct.unpack_from("<Q", data, o + i * 8)[0]
                    if not is_code(fn):
                        break
                    slots.append(f"{i}:0x{fn:X}")
                line += "\n    " + " ".join(slots)
            print(line)
    if not found:
        print(f"{name:48s} (no vtable found)")
