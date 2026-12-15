using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// The SPECIAL grappling hooks described as they fire (Haru, 2026-11-28: "there are few grappling hooks that have great animation and
/// most of them are normal. I want to write for the great ones"). While the game offers a hook (task FLD_PANEL_WIRE_TARGET, work + 0x20
/// shown, as GrappleGuide reads it) the zone Joker stands in names its anchor (<see cref="HookZones"/>: two hooks can share one anchor spot,
/// Madarame's treasure hall); as the hook fires Joker's action state turns 11 (<see cref="Field.PlayerState"/>), and the anchor offered last
/// (within <see cref="OfferedMs"/>) is looked up in database\gamedata\hook_looks.txt (<see cref="HookLookText"/>). A normal hook has no row and
/// says nothing new. Under "Cutscene descriptions". Free reads.
/// </summary>
internal sealed class SpecialHooks
{
    private const string TaskName = "FLD_PANEL_WIRE_TARGET";
    private const int OffShown = 0x20, Grapple = 11;
    private const long OfferedMs = 3000;

    private readonly List<HookLookText.Row> _rows;
    private ushort _offered;
    private long _offeredAt;
    private int _lastState = -1;

    internal SpecialHooks()
    {
        string path = DataPath("hook_looks.txt", "gamedata");
        _rows = File.Exists(path) ? HookLookText.Parse(File.ReadAllText(path)) : new List<HookLookText.Row>();
        Log($"[Hooks] {_rows.Count} special hooks described");
        if (_rows.Count > 0) new Thread(Run) { IsBackground = true, Name = "P5RAccess.SpecialHooks" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(50);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Hooks] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private unsafe void Tick()
    {
        long now = Environment.TickCount64;
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
        uint shown = 0;
        if (work != 0 && TryReadRaw(work + OffShown, &shown, 4) && shown != 0
            && Field.TryGetDungeonPosition(out float x, out float y, out float z) && HookZones.TryInside(new(x, y, z), out _, out ushort anchor))
        {
            _offered = anchor;
            _offeredAt = now;
        }
        int state = Field.PlayerState();
        bool fired = state == Grapple && _lastState != Grapple;
        _lastState = state;
        if (!fired || _offeredAt == 0 || now - _offeredAt > OfferedMs || !CutsceneDescriptions.Enabled) return;
        if (!Field.TryGetCurrent(out int major, out int minor, out _)) return;
        string field = $"F{major:000}_{minor:000}";
        var row = HookLookText.Find(_rows, field, _offered);
        _offeredAt = 0;
        if (row == null || SceneCues.Render(row.Text) is not { } said) return;
        Speech.SayDescriptionAsync(said);
        Log($"[Hooks] {field} special hook {row.Id} (anchor 0x{_offered:X4})");
    }
}
