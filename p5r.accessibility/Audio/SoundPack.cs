using System.Security.Cryptography;
using System.Text;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Audio;

/// <summary>
/// The SOUNDS of a release, in one locked file: sounds.pak in the mod's folder (Haru, 2026-10-29: "I want to encrypt the sounds
/// file that my friend uses" — Saul's sounds are his; a loose .wav would be copied out in a second). Built by
/// database\tools\release\sound_pack.py; read here once, in memory only, never written out. It keeps the files from being
/// simply copied, not from someone who takes the mod apart (the key has to be in the mod to play them).
///   "UDSP" · version 1 · 16-byte salt · the body XORed with SHA-256(key ‖ salt ‖ block counter, u32 LE) blocks;
///   the body: "SNDS" · u32 count · per sound: u16 name length · its name (UTF-8) · u32 length · the WAV's bytes.
/// A loose .wav (the developer's PC) always wins: <see cref="BeaconVoice.TryLoadMono"/> asks here only when there is none.
/// </summary>
internal static class SoundPack
{
    private const string FileName = "sounds.pak";
    private static byte[] Key => SoundPackKey.Bytes;   // its own file: the public copy holds a dummy (github_export.py)
    private static readonly object _lock = new();
    private static Dictionary<string, byte[]>? _sounds;

    /// <summary>The WAV file's bytes for this name, or false when there is no pack or no such sound in it.</summary>
    internal static bool TryGet(string name, out byte[] wav)
    {
        lock (_lock)
        {
            _sounds ??= Load();
            return _sounds.TryGetValue(name, out wav!);
        }
    }

    private static Dictionary<string, byte[]> Load()
    {
        var map = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string path = Path.Combine(ModDir, FileName);
            if (!File.Exists(path)) return map;
            byte[] all = File.ReadAllBytes(path);
            if (all.Length < 21 || Encoding.ASCII.GetString(all, 0, 4) != "UDSP" || all[4] != 1) { LogError("[SoundPack] not a sound pack"); return map; }   // lang: id
            byte[] salt = all.AsSpan(5, 16).ToArray();
            byte[] body = all.AsSpan(21).ToArray();
            Unlock(body, salt);
            if (Encoding.ASCII.GetString(body, 0, 4) != "SNDS") { LogError("[SoundPack] the pack does not unlock"); return map; }   // lang: id
            int at = 4;
            uint count = BitConverter.ToUInt32(body, at); at += 4;
            for (uint i = 0; i < count; i++)
            {
                int nameLen = BitConverter.ToUInt16(body, at); at += 2;
                string name = Encoding.UTF8.GetString(body, at, nameLen); at += nameLen;
                int len = (int)BitConverter.ToUInt32(body, at); at += 4;
                map[name] = body.AsSpan(at, len).ToArray(); at += len;
            }
            Log($"[SoundPack] {map.Count} sounds");
        }
        catch (Exception ex) { LogError($"[SoundPack] {ex.GetType().Name}: {ex.Message}"); }
        return map;
    }

    private static void Unlock(byte[] data, byte[] salt)
    {
        var seed = new byte[Key.Length + salt.Length + 4];
        Key.CopyTo(seed, 0);
        salt.CopyTo(seed, Key.Length);
        for (int block = 0, off = 0; off < data.Length; block++, off += 32)
        {
            BitConverter.TryWriteBytes(seed.AsSpan(Key.Length + salt.Length), (uint)block);
            byte[] stream = SHA256.HashData(seed);
            for (int k = 0; k < 32 && off + k < data.Length; k++) data[off + k] ^= stream[k];
        }
    }
}
