r"""Index every texture in the field texture archives (FIELD_TEX\TEXTURES\*.BIN, PAK v1) without reading their data:
name -> archive, offset, size. Writes tex_index.tsv beside this script. python tex_index.py"""
import os, struct, glob
SRC = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX\TEXTURES"
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "tex_index.tsv")
rows = 0
with open(out, "w", encoding="utf-8") as w:
    for f in sorted(glob.glob(os.path.join(SRC, "*.BIN"))):
        size_all = os.path.getsize(f)
        with open(f, "rb") as r:
            pos = 0
            while pos + 256 <= size_all:
                r.seek(pos); h = r.read(256)
                name = h[:252].split(bytes(1))[0].decode("ascii", "replace").strip()
                size = struct.unpack_from("<I", h, 252)[0]
                if not name or size > size_all: break
                if name.lower().endswith(".dds"):
                    w.write(f"{name.lower()}\t{os.path.basename(f)}\t{pos + 256}\t{size}\n"); rows += 1
                pos = (pos + 256 + size + 63) & ~63
print(rows, "textures indexed into", out)
