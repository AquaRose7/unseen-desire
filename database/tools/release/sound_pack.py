"""The release's SOUNDS in one locked file, sounds.pak (Haru, 2026-10-29: "I want to encrypt the sounds file that my friend uses").
The mod reads it in memory only (p5r.accessibility\\Audio\\SoundPack.cs — the format and the key are the same there).

  python database\\tools\\release\\sound_pack.py <folder with the .wav files> <out sounds.pak>     (build_release.py calls pack())

  "UDSP" · version 1 · 16-byte salt · the body XORed with SHA-256(key ‖ salt ‖ block counter, u32 LE) blocks;
  the body: "SNDS" · u32 count · per sound: u16 name length · its name (UTF-8) · u32 length · the WAV's bytes.
It stops the files being copied out of the folder, not someone who takes the mod apart (the mod must hold the key to play them).
"""
import hashlib, os, re, struct, sys

# the key is the mod's own (p5r.accessibility\Audio\SoundPackKey.cs, private: the public copy holds a dummy there)
_KEY_CS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "p5r.accessibility", "Audio", "SoundPackKey.cs")
KEY = bytes.fromhex(re.search(r'FromHexString\("([0-9a-fA-F]{64})"\)', open(_KEY_CS, encoding="utf-8").read()).group(1))


def lock(data: bytearray, salt: bytes):
    for block, off in enumerate(range(0, len(data), 32)):
        stream = hashlib.sha256(KEY + salt + struct.pack("<I", block)).digest()
        for k in range(min(32, len(data) - off)):
            data[off + k] ^= stream[k]


def pack(wavs, out_path):
    """wavs: [(name, path)] — written in name order; returns the count."""
    body = bytearray(b"SNDS" + struct.pack("<I", len(wavs)))
    for name, path in sorted(wavs, key=lambda w: w[0].lower()):
        n = name.encode("utf-8")
        data = open(path, "rb").read()
        body += struct.pack("<H", len(n)) + n + struct.pack("<I", len(data)) + data
    # the salt from the sounds themselves: the same sounds give the same file, so an update does not send 5 MB again
    salt = hashlib.sha256(KEY + bytes(body)).digest()[:16]
    lock(body, salt)
    with open(out_path, "wb") as f:
        f.write(b"UDSP" + bytes([1]) + salt + bytes(body))
    return len(wavs)


def unpack(path):
    """For checking: {name: bytes}."""
    b = open(path, "rb").read()
    assert b[:4] == b"UDSP" and b[4] == 1
    salt, body = b[5:21], bytearray(b[21:])
    lock(body, salt)
    assert body[:4] == b"SNDS"
    at, (count,) = 8, struct.unpack_from("<I", body, 4)
    out = {}
    for _ in range(count):
        (nl,) = struct.unpack_from("<H", body, at); at += 2
        name = body[at:at + nl].decode("utf-8"); at += nl
        (ln,) = struct.unpack_from("<I", body, at); at += 4
        out[name] = bytes(body[at:at + ln]); at += ln
    return out


if __name__ == "__main__":
    src, out = sys.argv[1], sys.argv[2]
    names = [f for f in os.listdir(src) if f.lower().endswith(".wav")]
    print(pack([(f, os.path.join(src, f)) for f in names], out), "sounds ->", out)
