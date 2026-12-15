using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Messages of a BMD the game keeps behind a static, looked up by their NAME ("commu01_lv02").
/// Such files are loaded and relocated exactly like message-window files, so
/// <see cref="Components.MessagePanel.ReadMessageAt"/> reads them; this adds the name index,
/// built once per loaded copy (the file can be reloaded at a new address).
/// </summary>
internal sealed unsafe class NamedMessages
{
    private readonly nint _static;
    // The loaded copy's index both ways, replaced WHOLE (several readers' threads ask): NameOf scanned the whole name dictionary
    // (up to 5,000 entries) on every call, the Confidant page twice a poll (full review, 2026-10-26).
    private sealed record Index(nint Bmd, Dictionary<string, int> ByName, Dictionary<int, string> ByIndex);
    private volatile Index _index = new(0, new(), new());

    internal NamedMessages(long staticAddress) => _static = unchecked((nint)staticAddress);

    internal string? Read(string name)
    {
        nint bmd = Current(out var idx);
        return bmd != 0 && idx.ByName.TryGetValue(name, out int i) ? Components.MessagePanel.ReadMessageAt(bmd, i) : null;
    }

    /// <summary>Message <paramref name="index"/> by number, as a table of message indices gives it.</summary>
    internal string? Read(int index)
    {
        nint bmd = Current(out _);
        return bmd != 0 ? Components.MessagePanel.ReadMessageAt(bmd, index) : null;
    }

    /// <summary>The name of message <paramref name="index"/> ("const24_01"), or null.</summary>
    internal string? NameOf(int index)
        => Current(out var idx) != 0 && idx.ByIndex.TryGetValue(index, out string? name) ? name : null;

    private nint Current(out Index idx)
    {
        idx = _index;
        nint bmd = 0;
        if (!TryReadRaw(_static, &bmd, 8) || bmd < 0x10000) return 0;
        if (bmd != idx.Bmd) { idx = Build(bmd); _index = idx; }
        return bmd;
    }

    private static Index Build(nint bmd)
    {
        var map = new Dictionary<string, int>();
        var names = new Dictionary<int, string>();
        uint count = 0;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || count > 5000) return new(bmd, map, names);
        byte* name = stackalloc byte[24];
        for (int i = 0; i < count; i++)
        {
            nint entry = bmd + 0x20 + (nint)i * 8;
            uint offset = 0;
            if (!TryReadRaw(entry + 4, &offset, 4) || offset == 0 || offset > 0x400000) continue;
            if (!TryReadRaw(entry + 4 + (nint)offset, name, 24)) continue;
            int len = 0;
            while (len < 24 && name[len] != 0) len++;
            if (len == 0) continue;
            string key = System.Text.Encoding.ASCII.GetString(name, len);
            if (map.TryAdd(key, i)) names[i] = key;   // the first message of a name, as before
        }
        return new(bmd, map, names);
    }
}
