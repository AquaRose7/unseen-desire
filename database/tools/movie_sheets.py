"""Contact sheets and subtitles for describing P5R's anime cutscenes (2026-10-18 night; adapted from P4G Access's
database/tools/movie_sheets.py, the recipe its SCENE_DESCRIPTIONS.md settled on).

The movies are CRI USM files from MOVIE_JE.CPK (extracted to D:/P5R_Extracted/MOVIE_JE/MOVIE/MOVnnn.USM; MOV105 is in EN.CPK).
Inside: VP9 video in an IVF stream (the encoder path in memory says "p9hca_forPC"), HCA audio, and @SBT subtitle chunks.
ffmpeg can't open a USM, so this pulls the @SFV data chunks of video channel 0 into <CODE>.ivf and lets ffmpeg read that.
The video chunks are ENCRYPTED with CRI's USM mask (every chunk of 0x240 bytes and more, from byte 0x40): decrypted here with
the game's key, read from its memory 2026-10-19 (RE_FINDINGS section 77) — without it ffmpeg fails ("Invalid frame size in a
superframe", 2026-10-18).

Writes under D:/P5R_Extracted/movie_work/ (outside git — the streams are big):
  ivf/<CODE>.ivf            the video stream
  shots/<CODE>/NN.png       the writing set: the first frame of every shot + one every 2 s in long shots, 480 x 270,
                            the movie time burned in, 4 x 4 per sheet
  subs/<CODE>.txt           the @SBT subtitles, every language channel: "<lang> <start s>-<end s> text"
  range/<CODE>_<from>/NN.png  --range: one frame every <step> s between two movie times (filling a gap), 4 x 4 per sheet
Run: python movie_sheets.py --shots MOV001 ...   |   python movie_sheets.py --subs MOV001 ...   |   --info MOV001
     python movie_sheets.py --range MOV040 72 92 1.0
"""
import os
import struct
import subprocess
import sys

import numpy as np

MOVIES = r'D:\P5R_Extracted\MOVIE_JE\MOVIE'
MOVIES_EN = r'D:\P5R_Extracted\EN\MOVIE'   # MOV105 (the localized one) is only in EN.CPK
OUT = r'D:\P5R_Extracted\movie_work'
FFMPEG = r'C:\Program Files\tecwindow\SoundTranscriber\utilities\ffmpeg\ffmpeg.exe'
STAMP = ("drawtext=fontfile='C\\:/Windows/Fonts/arialbd.ttf':text='%{pts\\:hms}':x=12:y=12:fontsize=22:"
         "fontcolor=yellow:box=1:boxcolor=black@0.75:boxborderw=6")


def usm(code):
    p = os.path.join(MOVIES, code + '.USM')
    return p if os.path.exists(p) else os.path.join(MOVIES_EN, code + '.USM')


def chunks(usm_path):
    """Every chunk: (signature, channel, type (0 data, 1 header, 2 comment, 3 seek), frame time, frame rate, payload)."""
    d = open(usm_path, 'rb').read()
    p = 0
    while p + 0x20 <= len(d):
        sig = d[p:p + 4]
        size = struct.unpack_from('>I', d, p + 4)[0]
        off, pad = d[p + 9], struct.unpack_from('>H', d, p + 10)[0]
        chno, typ = d[p + 12], d[p + 15] & 3
        ftime, frate = struct.unpack_from('>II', d, p + 16)
        yield sig, chno, typ, ftime, frate, d[p + 8 + off:p + 8 + size - pad]
        p += 8 + size


KEY = 0x002341683D2FDBA6   # P5R's CRI Mana key: FUN_14035AF70 stores it at 0x14254D918 (read live 2026-10-19)


def _masks(key):
    """CRI's USM video masks from the 64-bit key (the game's own schedule: FUN_14035DA20)."""
    c = key.to_bytes(8, 'little')
    k = bytearray(0x20)
    k[0x00], k[0x01], k[0x02] = c[0], c[1], c[2]
    k[0x03] = (c[3] - 0x34) % 256; k[0x04] = (c[4] + 0xF9) % 256; k[0x05] = c[5] ^ 0x13; k[0x06] = (c[6] + 0x61) % 256
    k[0x07] = k[0x00] ^ 0xFF; k[0x08] = (k[0x02] + k[0x01]) % 256; k[0x09] = (k[0x01] - k[0x07]) % 256
    k[0x0A] = k[0x02] ^ 0xFF; k[0x0B] = k[0x01] ^ 0xFF; k[0x0C] = (k[0x0B] + k[0x09]) % 256
    k[0x0D] = (k[0x08] - k[0x03]) % 256; k[0x0E] = k[0x0D] ^ 0xFF; k[0x0F] = (k[0x0A] - k[0x0B]) % 256
    k[0x10] = (k[0x08] - k[0x0F]) % 256; k[0x11] = k[0x10] ^ k[0x07]; k[0x12] = k[0x0F] ^ 0xFF
    k[0x13] = k[0x03] ^ 0x10; k[0x14] = (k[0x04] - 0x32) % 256; k[0x15] = (k[0x05] + 0xED) % 256
    k[0x16] = k[0x06] ^ 0xF3; k[0x17] = (k[0x13] - k[0x0F]) % 256; k[0x18] = (k[0x15] + k[0x07]) % 256
    k[0x19] = (0x21 - k[0x13]) % 256; k[0x1A] = k[0x14] ^ k[0x17]; k[0x1B] = (k[0x16] + k[0x16]) % 256
    k[0x1C] = (k[0x17] + 0x44) % 256; k[0x1D] = (k[0x03] + k[0x04]) % 256; k[0x1E] = (k[0x05] - k[0x16]) % 256
    k[0x1F] = k[0x1D] ^ k[0x13]
    return bytes(k), bytes(b ^ 0xFF for b in k)


_VK1, _VK2 = _masks(KEY)
_K2 = np.frombuffer(_VK2, dtype=np.uint8)


def decrypt_video(data):
    """One @SFV payload: bytes 0x140.. are XORed with a running mask (each byte with the plain byte 32 before it and
    mask 2: a cumulative XOR down 32-byte blocks), then 0x40..0x140 with mask 1 run through the plain 0x140..0x240."""
    d = bytearray(data)
    n = len(d) - 0x40
    if n < 0x200:
        return bytes(d)
    tail = n - 0x100
    blocks = (tail + 31) // 32
    c = np.zeros(blocks * 32, dtype=np.uint8)
    c[:tail] = np.frombuffer(bytes(d[0x140:0x40 + n]), dtype=np.uint8)
    d[0x140:0x40 + n] = np.bitwise_xor.accumulate(c.reshape(blocks, 32) ^ _K2, axis=0).reshape(-1)[:tail].tobytes()
    m = bytearray(_VK1)
    for i in range(0x100):
        m[i & 0x1F] ^= d[0x140 + i]
        d[0x40 + i] ^= m[i & 0x1F]
    return bytes(d)


def ivf_path(code):
    path = os.path.join(OUT, 'ivf', code + '.ivf')
    if not os.path.exists(path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        vid = bytearray()
        for sig, chno, typ, _, _, data in chunks(usm(code)):
            if sig == b'@SFV' and typ == 0 and chno == 0:
                vid += decrypt_video(data)
        open(path, 'wb').write(vid)
    return path


def shots(code, gap=2.0):
    ivf = ivf_path(code)
    out = os.path.join(OUT, 'shots', code)
    os.makedirs(out, exist_ok=True)
    for n in os.listdir(out):
        os.remove(os.path.join(out, n))
    subprocess.run([FFMPEG, '-hide_banner', '-v', 'error', '-y', '-i', ivf, '-vf',
                    f"select='gt(scene\\,0.2)+isnan(prev_selected_t)+gte(t-prev_selected_t\\,{gap})',"
                    f'scale=480:270,{STAMP},tile=4x4', '-vsync', 'vfr', os.path.join(out, '%02d.png')], check=True)
    print(code, len(os.listdir(out)), 'sheets in', out)


def frame_range(code, t0, t1, step):
    """One frame every <step> s from movie time t0 to t1 (s), the time burned in, 4 x 4 per sheet."""
    ivf = ivf_path(code)
    out = os.path.join(OUT, 'range', f'{code}_{t0:g}')
    os.makedirs(out, exist_ok=True)
    for n in os.listdir(out):
        os.remove(os.path.join(out, n))
    subprocess.run([FFMPEG, '-hide_banner', '-v', 'error', '-y', '-i', ivf, '-vf',
                    rf"select='between(t\,{t0}\,{t1})*(isnan(prev_selected_t)+gte(t-prev_selected_t\,{step - 0.01}))',"
                    f'scale=480:270,{STAMP},tile=4x4', '-vsync', 'vfr', os.path.join(out, '%02d.png')], check=True)
    print(code, len(os.listdir(out)), 'sheets in', out)


def subs(code):
    """@SBT data chunks: u32 language, u32 interval, u32 start, u32 duration (ms at interval 1000), u32 length, text."""
    lines = []
    for sig, chno, typ, ftime, frate, data in chunks(usm(code)):
        if sig != b'@SBT' or typ != 0 or len(data) < 20:
            continue
        lang, interval, start, dur, length = struct.unpack_from('<IIIII', data, 0)
        text = data[20:20 + length].split(b'\0')[0].decode('utf-8', 'replace').replace('\r\n', ' / ').replace('\n', ' / ')
        scale = interval or 1000
        lines.append(f'{lang} {start / scale:7.2f}-{(start + dur) / scale:7.2f} {text}')
    os.makedirs(os.path.join(OUT, 'subs'), exist_ok=True)
    open(os.path.join(OUT, 'subs', code + '.txt'), 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    print(code, len(lines), 'subtitle lines')


def info(code):
    kinds = {}
    for sig, chno, typ, *_ in chunks(usm(code)):
        kinds[(sig, chno, typ)] = kinds.get((sig, chno, typ), 0) + 1
    for k, v in sorted(kinds.items()):
        print(k, v)


if __name__ == '__main__':
    mode, codes = sys.argv[1], sys.argv[2:]
    if mode == '--range':
        frame_range(codes[0], float(codes[1]), float(codes[2]), float(codes[3]))
        sys.exit()
    for c in codes:
        {'--shots': shots, '--subs': subs, '--info': info}[mode](c)
