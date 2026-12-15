r"""Unpack a field's texture PAKs (FIELD_TEX\TEXTURES\TEX<mmm>_<nnn>_*.BIN, PAK v1: name[252] + LE u32 size + data, each entry
64-aligned) into <out>\<name>.dds. python unpak_tex.py <out> <mmm>_<nnn> [...]"""
import os, struct, sys, glob
SRC = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX\TEXTURES"
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
n_files = 0
for key in sys.argv[2:]:
    for f in sorted(glob.glob(os.path.join(SRC, f"TEX{key}_*.BIN"))):
        d = open(f, "rb").read(); pos = 0
        while pos + 256 <= len(d):
            name = d[pos:pos + 252].split(bytes(1))[0].decode("ascii", "replace").strip()
            size = struct.unpack_from("<I", d, pos + 252)[0]
            if not name or size > len(d): break
            if name.lower().endswith(".dds"):
                open(os.path.join(out, name), "wb").write(d[pos + 256:pos + 256 + size]); n_files += 1
            pos = (pos + 256 + size + 63) & ~63
print(n_files, "textures into", out)
