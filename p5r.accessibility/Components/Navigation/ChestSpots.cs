using System.Buffers.Binary;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A Palace field's TREASURE CHESTS and WILL SEEDS (RE_FINDINGS §64d), listed in the Treasures category while still closed.
///   <c>FIELD\DATA\Fmmm_nnn_DD.FBN</c> block 9   40-byte entries: u32 0, position (3 f32) @ +4, quaternion, u16 model major
///                                              @ +32 (351 Kamoshida … the chest model; 300 = a WILL SEED, `seed_get()`), u16
///                                              model minor @ +34 (2 = a LOCKED chest: `rare_dng_tbox`, "Huh, it's locked...",
///                                              needs a Lockpick), u16 object id @ +36. The ORDER is the chest's index.
///   the opened flag (FLD_GET_TBOX_FLAG = FUN_141067E40 / FUN_141066C20): <c>FIELD\FTD\FLDDNGPACK.FTD</c> — per (major - 150)
///                                              a list, the minor's entry at list + (minor + 1) * 0x10, u16 @ +2 = a record of
///                                              <c>FLDOBJFLAG.FTD</c>: 0xA0 bytes = 10 x {u32 flag, …} by chest index.
/// The chest scripts (<c>FBOX*.BF</c>) test exactly this flag: set = opened / taken. Live in slot 6: the Central Hall's two
/// ground-floor chests closed, the locked one upstairs opened. No mod sound: the game has its own (Haru, 2026-09-28).
/// Cached per field division; any thread.
/// </summary>
internal static class ChestSpots
{
    internal sealed record Chest(string Name, float X, float Y, float Z, uint Flag, int Index);

    private const int SeedModel = 300, LockedMinor = 2, Records = 10;
    private static readonly object _lock = new();
    private static (int, int, int) _key = (-1, -1, -1);
    private static IReadOnlyList<Chest> _chests = Array.Empty<Chest>();

    internal static IReadOnlyList<Chest> For(int major, int minor, int div)
    {
        lock (_lock)
        {
            if (_key != (major, minor, div))
            {
                try { _chests = Load(major, minor, div); }
                catch (Exception ex) { LogError($"[Chests] F{major:D3}_{minor:D3}: {ex.GetType().Name}: {ex.Message}"); _chests = Array.Empty<Chest>(); }
                _key = (major, minor, div);
            }
            return _chests;
        }
    }

    /// <summary>Still closed: its flag readable and clear. No flag (0) or an unreadable one = not listed.</summary>
    internal static bool Closed(Chest c) => c.Flag != 0 && GameFlags.IsSet(c.Flag) == false;

    private static IReadOnlyList<Chest> Load(int major, int minor, int div)
    {
        if (!Field.IsMetaverse(major)) return Array.Empty<Chest>();
        string root = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD");
        string fbn = Path.Combine(root, "DATA", $"F{major:D3}_{minor:D3}_{div:D2}.FBN");
        if (!File.Exists(fbn)) return Array.Empty<Chest>();
        var entries = FieldTargets.List(File.ReadAllBytes(fbn), 9, 40);
        if (entries.Count == 0) return Array.Empty<Chest>();

        uint[] flags = Flags(Path.Combine(root, "FTD"), major, minor);
        var chests = new List<Chest>();
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            int model = BinaryPrimitives.ReadUInt16BigEndian(e.AsSpan(32)), variant = BinaryPrimitives.ReadUInt16BigEndian(e.AsSpan(34));
            string name = model == SeedModel ? "Will Seed" : variant == LockedMinor ? "Locked Chest" : "Chest";
            chests.Add(new Chest(name, BinaryPrimitives.ReadSingleBigEndian(e.AsSpan(4)), BinaryPrimitives.ReadSingleBigEndian(e.AsSpan(8)),
                                 BinaryPrimitives.ReadSingleBigEndian(e.AsSpan(12)), i < flags.Length ? flags[i] : 0, i));
        }
        Log($"[Chests] F{major:D3}_{minor:D3}_{div:D2}: {chests.Count} ({string.Join(", ", chests.Select(c => $"{c.Name} {c.Flag:X8}"))})");
        return chests;
    }

    private static uint[] Flags(string ftdDir, int major, int minor)
    {
        string packFile = Path.Combine(ftdDir, "FLDDNGPACK.FTD"), objFile = Path.Combine(ftdDir, "FLDOBJFLAG.FTD");
        if (!File.Exists(packFile) || !File.Exists(objFile)) return Array.Empty<uint>();
        byte[] pack = File.ReadAllBytes(packFile), obj = File.ReadAllBytes(objFile);
        int u = major - 150;
        if (u < 0 || u >= BinaryPrimitives.ReadUInt16BigEndian(pack.AsSpan(0x0E))) return Array.Empty<uint>();
        int list = (int)BinaryPrimitives.ReadUInt32BigEndian(pack.AsSpan(0x10 + u * 4));
        if (minor >= (int)BinaryPrimitives.ReadUInt32BigEndian(pack.AsSpan(list + 8))) return Array.Empty<uint>();
        int index = BinaryPrimitives.ReadUInt16BigEndian(pack.AsSpan(list + (minor + 1) * 0x10 + 2));
        int record = (int)BinaryPrimitives.ReadUInt32BigEndian(obj.AsSpan(0x10)) + 0x10 + index * 0xA0;
        if (record + Records * 16 > obj.Length) return Array.Empty<uint>();
        var flags = new uint[Records];
        for (int i = 0; i < Records; i++) flags[i] = BinaryPrimitives.ReadUInt32BigEndian(obj.AsSpan(record + i * 16));
        return flags;
    }
}
