#!/usr/bin/env python3
"""Disassemble a VA range of the DISK exe (C:\\p5r_re\\P5R.exe) with capstone — for small code
stubs Ghidra shows only as LAB_ jump targets. python disasm.py <start_va> <length>"""
import sys
import capstone
import pefile

pe = pefile.PE(r"C:\p5r_re\P5R.exe", fast_load=True)
start, length = int(sys.argv[1], 0), int(sys.argv[2], 0)
rva = start - pe.OPTIONAL_HEADER.ImageBase
data = pe.get_data(rva, length)
md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
for ins in md.disasm(data, start):
    note = ""
    # resolve RIP-relative operands so statics are readable
    if "rip" in ins.op_str:
        import re
        m = re.search(r"rip ([+-]) (0x[0-9a-f]+)", ins.op_str)
        if m:
            off = int(m.group(2), 16) * (1 if m.group(1) == "+" else -1)
            note = f"   ; -> {ins.address + ins.size + off:#x}"
    print(f"{ins.address:#x}  {ins.mnemonic:8} {ins.op_str}{note}")
