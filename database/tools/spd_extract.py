#!/usr/bin/env python3
"""THE GAME'S MENU ART (2026-12-06, the looks' art pass): an Atlus sprite sheet (.SPD, magic "SPR0") to PNG sheets + a sprite index.

  python spd_extract.py <file.SPD | folder> [--out <folder>, default database/screenshots/spd] [--crops]

Layout (read from P5CAMP_00SPD.SPD): header 0x20 - u16 + 0x14 textures, u16 + 0x16 sprites, u32 + 0x18 the texture table, u32 + 0x1C
the sprite table. A texture entry is 0x30 bytes: u32 + 0 its id, u32 + 8 the DDS's offset, u32 + 0xC its size, u32 + 0x10 / + 0x14
width / height, + 0x20 its name (16 bytes). A sprite entry is 0xA0 bytes: u32 + 0 its id, u32 + 4 the texture's ID (not its index),
u32 + 0x20 .. + 0x2C x, y, w, h on that texture, + 0x70 a comment (cp932, the developers' own name for the piece, 0x30 bytes).
Output: <out>/<sheet>/<texture>.png and sprites.tsv (id, texture, x, y, w, h, comment); --crops also each sprite as its own PNG.
"""
import io, os, re, struct, sys
from PIL import Image


def read_spd(path):
    d = open(path, "rb").read()
    if d[:4] != b"SPR0":
        raise ValueError(f"{path}: not an SPD")
    tex_n, spr_n = struct.unpack_from("<HH", d, 0x14)
    tex_off, spr_off = struct.unpack_from("<II", d, 0x18)
    textures, used = {}, set()
    for i in range(tex_n):
        b = tex_off + i * 0x30
        tid, _, off, size, w, h = struct.unpack_from("<IIIIII", d, b)
        # a file name from the file: only safe characters (review 31), and two of one name kept apart
        name = re.sub(r"[^\w.-]", "_", d[b + 0x20:b + 0x30].split(b"\0")[0].decode("ascii", "replace")) or f"tex{tid}"
        if name in used:
            name = f"{name}_{tid}"
        used.add(name)
        textures[tid] = (name, d[off:off + size], w, h)
    sprites = []
    for i in range(spr_n):
        b = spr_off + i * 0xA0
        sid, tid = struct.unpack_from("<II", d, b)
        x, y, w, h = struct.unpack_from("<IIII", d, b + 0x20)
        comment = d[b + 0x70:b + 0xA0].split(b"\0")[0].decode("cp932", "replace")
        sprites.append((sid, tid, x, y, w, h, comment))
    return textures, sprites


def extract(path, out_root, crops):
    textures, sprites = read_spd(path)
    # with its folder: the Den's three sheets are all MENU.SPD (AWARD, MOVIE, SOUND)
    sheet = os.path.basename(os.path.dirname(os.path.abspath(path))) + "_" + os.path.splitext(os.path.basename(path))[0]
    out = os.path.join(out_root, sheet)
    os.makedirs(out, exist_ok=True)
    images = {}
    for tid, (name, dds, w, h) in textures.items():
        try:
            im = Image.open(io.BytesIO(dds)).convert("RGBA")
        except Exception as ex:   # a format Pillow cannot read: say so, keep going
            print(f"  {sheet}/{name}: unreadable ({ex})")
            continue
        im.save(os.path.join(out, f"{name}.png"))
        images[tid] = (name, im)
    with open(os.path.join(out, "sprites.tsv"), "w", encoding="utf-8") as f:
        f.write("id\ttexture\tx\ty\tw\th\tcomment\n")
        for sid, tid, x, y, w, h, comment in sprites:
            tname = images[tid][0] if tid in images else (textures[tid][0] if tid in textures else f"?{tid}")
            f.write(f"{sid}\t{tname}\t{x}\t{y}\t{w}\t{h}\t{comment}\n")
            if crops and tid in images and w > 0 and h > 0:
                cdir = os.path.join(out, "crops")
                os.makedirs(cdir, exist_ok=True)
                images[tid][1].crop((x, y, x + w, y + h)).save(os.path.join(cdir, f"{sid:04d}.png"))
    print(f"{sheet}: {len(images)} of {len(textures)} textures, {len(sprites)} sprites -> {out}")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    # never into D:\P5R_Extracted: the mod's GameData links there (CLAUDE.md)
    out_root = (sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv
                else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "spd"))
    if "--out" in sys.argv:
        args.remove(out_root)
    if os.path.abspath(out_root).lower().startswith(os.path.abspath(r"D:\P5R_Extracted").lower()):
        sys.exit("refused: D:\\P5R_Extracted is the mod's game data (its GameData links there) - give another --out")
    crops = "--crops" in sys.argv

    def one(path):
        try:
            extract(path, out_root, crops)
        except Exception as ex:   # one damaged sheet does not end the run (review 31)
            print(f"  {path}: skipped ({type(ex).__name__}: {ex})")

    for a in args:
        if os.path.isdir(a):
            for root, _, files in os.walk(a):
                for fn in files:
                    if fn.upper().endswith(".SPD"):
                        one(os.path.join(root, fn))
        else:
            one(a)


if __name__ == "__main__":
    main()
