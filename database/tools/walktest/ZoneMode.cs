using System.Buffers.Binary;
using System.Numerics;
using p5r.accessibility.Components.Navigation;

/// <summary>walktest &lt;dir&gt; --zones [filter]: every field trigger with a prompt (FBN block 1 + HTB block 5): is there a stop inside it where Joker's body fits, on the
/// floor it stands over? The game's trigger is where the prompt comes (PromptZone, RE_FINDINGS §112); the walk and the guide stop in it. WT_ZONES=1 lists the ones with none.
/// walktest &lt;dir&gt; --stand M m x y z shape mode cx cz radius c0x c0z c1x c1z c2x c2z c3x c3z: one trigger by hand.</summary>
internal static class ZoneMode
{
    internal const string Data = @"D:\P5R_Extracted\BASE\FIELD";

    internal static void Stand(string[] a)
    {
        float F(int i) => float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
        var map = WalkMap.For(int.Parse(a[2]), int.Parse(a[3]))!;
        var from = new Vector3(F(4), F(5), F(6));
        var zone = new PromptZone(int.Parse(a[7]), int.Parse(a[8]), new(F(9), F(10)), F(11), new(F(12), F(13)), new(F(14), F(15)), new(F(16), F(17)), new(F(18), F(19)));
        if (Environment.GetEnvironmentVariable("WT_ZONES") == "1")
            for (float z = zone.Centre.Y - 160; z <= zone.Centre.Y + 160; z += 20)
            {
                var row = new System.Text.StringBuilder($"z {z,6:F0}: ");
                for (float x = zone.Centre.X - 160; x <= zone.Centre.X + 160; x += 20)
                    row.Append(zone.Contains(x, z) ? $"[{map.BodyRoom(new(x, from.Y, z))}]" : $" {map.BodyRoom(new(x, from.Y, z))} ");
                Console.WriteLine(row);
            }
        var s = map.StandIn(zone, from, from.Y);
        Console.WriteLine($"stand: {(s is { } v ? $"({v.X:F0}, {v.Y:F0}, {v.Z:F0}), in it {zone.Contains(v.X, v.Z)}, room {map.BodyRoom(v)}, face {zone.FaceFrom(v.X, v.Z)}" : "none")}");
        var path = map.FindStandingPathIn(from, zone, from.Y);
        Console.WriteLine($"path: {(path == null ? "none" : string.Join(" ", path.Select(c => $"({c.X:F0}, {c.Z:F0})")))}");
    }

    internal static List<byte[]> Block(byte[] file, int blockType, int size)
    {
        var rows = new List<byte[]>();
        int o = 0;
        while (o + 16 <= file.Length)
        {
            int type = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o)), length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 8)), list = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 12));
            if (length < 16 || o + length > file.Length) break;
            if (type == blockType && list != 0)
            {
                int count = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 16)), first = o + 32;
                for (int i = 0; i < count && first + (i + 1) * size <= o + length; i++) rows.Add(file.AsSpan(first + i * size, size).ToArray());
                break;
            }
            o += length;
        }
        return rows;
    }

    internal static PromptZone ZoneOf(byte[] t)
    {
        float F(int o) => BinaryPrimitives.ReadSingleBigEndian(t.AsSpan(o));
        Vector2 C(int o) => new(F(o), F(o + 8));
        float radius = t[5] == PromptZone.Circle ? F(0x20) : 0f;
        return new PromptZone(t[5], t[7], new(F(0x08), F(0x10)), radius, C(0x2C), C(0x38), C(0x44), C(0x50));
    }

    internal static void Run(string[] a)
    {
        string filter = a.Length > 2 ? a[2] : "F151";
        bool list = Environment.GetEnvironmentVariable("WT_ZONES") == "1";
        int total = 0, stands = 0, none = 0, noFloor = 0;
        foreach (string fbn in Directory.GetFiles(Path.Combine(Data, "DATA"), "F*_00.FBN").OrderBy(p => p))
        {
            string stem = Path.GetFileNameWithoutExtension(fbn);
            if (!stem.StartsWith(filter)) continue;
            string htb = Path.Combine(Data, "HIT", stem + ".HTB");
            if (!File.Exists(htb) || WalkMap.For(int.Parse(stem[1..4]), int.Parse(stem[5..8])) is not { } map) continue;
            var triggers = Block(File.ReadAllBytes(fbn), 1, 0x64);
            var hits = Block(File.ReadAllBytes(htb), 5, 0x3C);
            int fieldTotal = 0, fieldNone = 0;
            for (int i = 0; i < Math.Min(triggers.Count, hits.Count); i++)
            {
                if (hits[i][0x19] != 2) continue;
                var zone = ZoneOf(triggers[i]);
                if (!zone.HasArea) continue;
                float y = BinaryPrimitives.ReadSingleBigEndian(triggers[i].AsSpan(0x0C));
                var at = new Vector3(zone.Centre.X, y, zone.Centre.Y);
                // from the zone's own floor: the island the trigger stands on
                bool floor = map.TrySnap(at, out _, 20);
                total++; fieldTotal++;
                if (!floor) { noFloor++; continue; }
                if (map.StandIn(zone, at, y) is { } s) stands++;
                else
                {
                    none++; fieldNone++;
                    if (list) Console.WriteLine($"  {stem} #{i}: shape {zone.Shape} mode {zone.Mode} centre ({zone.Centre.X:F0}, {y:F0}, {zone.Centre.Y:F0}) corners {zone.C0} {zone.C1} {zone.C2} {zone.C3}");
                }
            }
            if (fieldNone > 0) Console.WriteLine($"{stem}: {fieldTotal} prompts, {fieldNone} with no stop inside");
        }
        Console.WriteLine($"TOTAL prompts {total}: a stop inside {stands}, none {none}, no floor near {noFloor}");
    }
}
