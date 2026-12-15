using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE PLAYER'S BOOKMARK (Haru, 2026-10-27: "the boockmark idea is to put only one boockmark that will disapear when you exit a
/// map … if you put another it'll remove the first one so it can be uput in any map you can open"; the first build, 2026-10-26,
/// kept many in mod_bookmarks.json): ONE mark, in memory only — made with Backspace on any map the cursor reads (a Palace, a
/// Mementos floor, the real world: <see cref="MapScreen"/>), listed in the scanner's Bookmarks and routed to like any entry; a
/// new one replaces it, Backspace on it takes it away, and it is forgotten when Joker's field changes (the next loading screen:
/// <see cref="Forget"/>).
/// </summary>
internal static class CustomBookmarks
{
    internal sealed record Mark(int Major, int Minor, int Div, float X, float Y, float Z, string Name);

    private static volatile Mark? _mark;

    internal static Mark? Current => _mark;

    /// <summary>The bookmark when it lies in this field division (none or one).</summary>
    internal static List<Mark> For(int major, int minor, int div)
        => _mark is { } m && m.Major == major && m.Minor == minor && m.Div == div ? new() { m } : new();

    /// <summary>The bookmark is now <paramref name="m"/> (any other is gone).</summary>
    internal static void Set(Mark m)
    {
        _mark = m;
        Log($"[Bookmarks] set '{m.Name}' in {m.Major}_{m.Minor} div {m.Div} at ({m.X:F0}, {m.Y:F0}, {m.Z:F0})");
    }

    internal static void Clear()
    {
        if (_mark is not { } m) return;
        _mark = null;
        Log($"[Bookmarks] removed '{m.Name}'");
    }

    /// <summary>Joker stands in (major, minor, div): a bookmark of another field is forgotten.</summary>
    internal static void Forget(int major, int minor, int div)
    {
        if (_mark is not { } m || m.Major == major && m.Minor == minor && m.Div == div) return;
        _mark = null;
        Log($"[Bookmarks] '{m.Name}' forgotten: {m.Major}_{m.Minor} div {m.Div} left for {major}_{minor} div {div}");
    }
}
