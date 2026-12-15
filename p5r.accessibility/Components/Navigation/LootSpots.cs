using System.Buffers.Binary;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A Palace field's LOOT spots — the vases, barrels, art pieces … the game draws "STEAL!" over (check-prompt kind 9), each
/// giving an item ONCE (RE_FINDINGS §59). They are not in the field's hit file but PLACED OBJECTS with a hit file of their
/// own, joined by their "taken" flag:
///   <c>FIELD\OBJECT_HIT\Fmmm_nnn.HTB</c>  block 5, 0x3C entries like the field HTB: six flag slots (slot 3 = taken, gone
///                                        while ON), +0x19 prompt 2, +0x1A u16 LE name id (FLDDNGCHECKNAME), +0x1E 6
///   <c>FIELD\OBJECT\Fmmm_nnn.OBL</c>      count u32 BE @ +0x48, 12-byte rows from +0x50: u16 object id (0xFAnn), u16 type,
///                                        u32 flag (= the hit's slot 3), u32
///   <c>FIELD\DATA\Fmmm_nnn_DD.FBN</c>     block 18, 44-byte placed objects: position @ +8, object id u16 @ +40
/// Offline over every Palace: 710 loot spots in 123 fields; 702 join by the flag, 669 of them to a placed object (the rest
/// are spawned by scripts — skipped, counted in the log). Names per Palace: Kamoshida Urn / Vase / Barrel / Shelf / Wooden
/// Box, Madarame Art Piece, Kaneshiro Piggy Bank …; "NULL" names are skipped. Whether one is still full = its flags,
/// read FREE (<see cref="GameFlags"/>) whenever asked — live in West Building 1F: 3 of 7 taken.
/// Cached per field division; any thread (the scanner's worker, the sound thread).
/// </summary>
internal static class LootSpots
{
    internal sealed record Spot(string Name, float X, float Y, float Z, uint[] Flags, int ObjectId);

    internal const int PromptLoot = 2, SubTypeLoot = 6, TakenSlot = 3;
    private static readonly object _lock = new();
    private static (int, int, int) _key = (-1, -1, -1);
    private static IReadOnlyList<Spot> _spots = Array.Empty<Spot>();

    /// <summary>Every loot spot of the division, full or taken (files parsed once per division).</summary>
    internal static IReadOnlyList<Spot> For(int major, int minor, int div)
    {
        lock (_lock)
        {
            if (_key != (major, minor, div))
            {
                try { _spots = Load(major, minor, div); }
                catch (Exception ex) { LogError($"[Loot] F{major:D3}_{minor:D3}: {ex.GetType().Name}: {ex.Message}"); _spots = Array.Empty<Spot>(); }
                _key = (major, minor, div);
            }
            return _spots;
        }
    }

    /// <summary>Still there to steal: the hit's own conditions — slots 0–2 need their flag ON, slots 3–5 OFF (slot 3 = taken).
    /// A flag that cannot be read = not listed (silence beats a wrong entry).</summary>
    internal static bool Available(Spot s)
    {
        for (int slot = 0; slot < 6; slot++)
        {
            if (!FieldTargets.IsUsed(s.Flags[slot])) continue;
            if (GameFlags.IsSet(s.Flags[slot]) is not bool on || (slot < 3 ? !on : on)) return false;
        }
        return true;
    }

    private static IReadOnlyList<Spot> Load(int major, int minor, int div)
    {
        if (!Field.IsMetaverse(major)) return Array.Empty<Spot>();
        string root = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD"), stem = $"F{major:D3}_{minor:D3}";
        string htb = Path.Combine(root, "OBJECT_HIT", stem + ".HTB"), obl = Path.Combine(root, "OBJECT", stem + ".OBL");
        string fbn = Path.Combine(root, "DATA", $"{stem}_{div:D2}.FBN");
        if (!File.Exists(htb) || !File.Exists(obl) || !File.Exists(fbn)) return Array.Empty<Spot>();

        // OBL: taken flag -> object id
        byte[] o = File.ReadAllBytes(obl);
        var objectOf = new Dictionary<uint, int>();
        int rows = o.Length >= 0x4C ? BinaryPrimitives.ReadInt32BigEndian(o.AsSpan(0x48)) : 0;
        for (int i = 0; i < rows && 0x50 + (i + 1) * 12 <= o.Length; i++)
        {
            int at = 0x50 + i * 12;
            objectOf.TryAdd(BinaryPrimitives.ReadUInt32BigEndian(o.AsSpan(at + 4)), BinaryPrimitives.ReadUInt16BigEndian(o.AsSpan(at)));
        }

        // FBN block 18: object id -> position
        var placed = new Dictionary<int, (float, float, float)>();
        foreach (var e in FieldTargets.List(File.ReadAllBytes(fbn), 18, 44))
            placed.TryAdd(BinaryPrimitives.ReadUInt16BigEndian(e.AsSpan(40)),
                (BinaryPrimitives.ReadSingleBigEndian(e.AsSpan(8)), BinaryPrimitives.ReadSingleBigEndian(e.AsSpan(12)),
                 BinaryPrimitives.ReadSingleBigEndian(e.AsSpan(16))));

        string[] names = FieldTargets.Names("FLDDNGCHECKNAME.FTD");
        var spots = new List<Spot>();
        int loot = 0;
        foreach (var h in FieldTargets.List(File.ReadAllBytes(htb), 5, 0x3C))
        {
            if (h[0x19] != PromptLoot || h[0x1E] != SubTypeLoot) continue;
            loot++;
            var flags = new uint[6];
            for (int s = 0; s < 6; s++) flags[s] = BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(s * 4));
            int nameId = BinaryPrimitives.ReadUInt16LittleEndian(h.AsSpan(0x1A));
            string name = nameId > 0 && nameId < names.Length ? names[nameId] : "";
            if (name == "" || name == "NULL") continue;   // lang: id
            if (!objectOf.TryGetValue(flags[TakenSlot], out int id) || !placed.TryGetValue(id, out var p)) continue;
            spots.Add(new Spot(name, p.Item1, p.Item2, p.Item3, flags, id));
        }
        Log($"[Loot] {stem}_{div:D2}: {spots.Count} loot spots of {loot} ({loot - spots.Count} without a name or a placed object)");
        return spots;
    }
}
