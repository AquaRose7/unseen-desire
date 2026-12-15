using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE GRAPPLING HOOK (Haru, 2026-10-18: "something Joker uses to jump … it's in fixed places"; RE_FINDINGS §73d). Where the
/// game offers a grapple it draws its key ("V") over the anchor point — task <c>FLD_PANEL_WIRE_TARGET</c> (update
/// 0x1412EE8B0): work + 0x30 the anchor (x, y, z), + 0x20 non-zero while the prompt is up (0x64F, then 0x7CF / 0x7DF as V is
/// pressed, 0 once used). Seen in the casino's staff area: "Grapple: V. North east, 14 meters, 13 meters up." — said once per
/// anchor when it comes up, queued (movement brings it), the key read live (Key Configuration action 58). With it the ambush
/// prompt's chime (Haru, 2026-10-29: "we want to add a sound with that prompt" — "yes the ambush sound"), its own Sounds row.
/// </summary>
internal sealed class GrappleGuide
{
    private const string TaskName = "FLD_PANEL_WIRE_TARGET";
    private const int OffShown = 0x20, OffAnchor = 0x30, GrappleAction = 58;

    private (int X, int Y, int Z)? _said;

    // STANDING WHERE A HOOK CAN BE USED, its key not offered yet because its anchor is not on screen (Haru, 2026-11-02: "the mod will speak the derection of the graplink when you go inside
    // it and are able to use it now"): the way to it, said on going in, however he got there. Its own check, four times a second: the game's zones are read, not its prompt.
    private (int X, int Y, int Z)? _zoneSaid;
    private long _zoneSince, _zoneNextRead, _zoneSaidAt;
    private (int X, int Y, int Z)? _zoneIn;
    private bool _zoneDone;   // said, or the game has offered it, this stay
    private const long ZoneEveryMs = 250, ZoneSettleMs = 500, ZoneAgainMs = 8000;
    private const int LookUpAction = 0x1C;   // the game's camera actions: 0x1C .. 0x1F = I, K, J, L by default

    /// <summary>The prompt's chime: the ambush prompt's file and gain (<see cref="CheckPrompt.AmbushSound"/>), its own row.</summary>
    internal static readonly Audio.OneShot? PromptSound = Audio.OneShot.Load("ambushPrompt.wav", 0.5f, ModSound.GrapplePrompt);

    private unsafe struct Anchor { public fixed float At[3]; }   // x, y, z

    internal GrappleGuide()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.GrappleGuide" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(80);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Grapple] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private unsafe void Tick()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
        uint shown = 0;
        var anchor = new Anchor();
        float* at = anchor.At;              // a local struct, not stackalloc (CLAUDE.md: never stackalloc on a poll path)
        if (work == 0 || !TryReadRaw(work + OffShown, &shown, 4) || shown == 0 || !TryReadRaw(work + OffAnchor, at, 12)
            || !float.IsFinite(at[0]) || !float.IsFinite(at[1]) || !float.IsFinite(at[2]))
        {
            _said = null;
            InZone();
            return;
        }
        (_zoneIn, _zoneDone) = (((int)at[0], (int)at[1], (int)at[2]), true);   // the game's own line says it: no second one this stay, even if he turns the camera off it
        var key = ((int)at[0], (int)at[1], (int)at[2]);
        // (not JokerCanMove: the casino locks walking until the grapple is used - field flags 0x202, bit 0 clear)
        if (_said == key || !GameHasFocus() || BattleState.InBattle) return;
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float px, out float py, out float pz)) return;
        _said = key;
        float dx = at[0] - px, dy = at[1] - py, dz = at[2] - pz;
        float flat = MathF.Sqrt(dx * dx + dz * dz) / 100f;
        string head = KeyBindings.Keys(GrappleAction) is { } k ? ModWords.Fill("nav.grap.grapple_keys", "Grapple: {s1}", ("s1", k)) : ModWords.Get("nav.grap.grapple", "Grapple");
        string wind = Compass.Toward(dx, dz);
        string line = ModWords.Fill("nav.grap.line", "{s1}. {s2}, {s3}{s4}.", ("s1", head), ("s2", char.ToUpperInvariant(wind[0]) + wind[1..]),
            ("s3", ModWords.Meters(MathF.Round(flat), "F0")), ("s4", Height(dy)));
        PromptSound?.Play();
        Speech.SayEventAsync(line);
        LogDebug($"[Grapple] anchor ({at[0]:F0}, {at[1]:F0}, {at[2]:F0}), shown 0x{shown:X}: {line}");
    }

    /// <summary>", 3 meters up" past 1.5 m of height; "" below it.</summary>
    private static string Height(float dy)
    {
        if (MathF.Abs(dy) < 150f) return "";
        string m = ModWords.Meters(MathF.Round(MathF.Abs(dy) / 100f), "F0");
        return dy > 0 ? ModWords.Fill("nav.grap.up", ", {s1} up", ("s1", m)) : ModWords.Fill("nav.grap.down", ", {s1} down", ("s1", m));
    }

    private void InZone()
    {
        long now = Environment.TickCount64;
        if (now < _zoneNextRead) return;
        _zoneNextRead = now + ZoneEveryMs;
        if (!Field.TryGetCurrent(out int major, out _, out _) || !Field.IsMetaverse(major) || !Field.JokerCanMove()) return;
        if (!Field.TryGetDungeonPosition(out float x, out float y, out float z) || !HookZones.TryInside(new(x, y, z), out var anchor))
        {
            (_zoneIn, _zoneDone) = (null, false);
            return;
        }
        var key = ((int)anchor.X, (int)anchor.Y, (int)anchor.Z);
        if (_zoneIn != key) { (_zoneIn, _zoneSince, _zoneDone) = (key, now, false); return; }
        // a moment first: with the anchor on screen the game's own "Grapple: V" comes instead. Once a stay; stepping back in at its edge within a few seconds is the same stay
        if (_zoneDone || now - _zoneSince < ZoneSettleMs) return;
        _zoneDone = true;
        if (_zoneSaid == key && now - _zoneSaidAt < ZoneAgainMs) return;
        (_zoneSaid, _zoneSaidAt) = (key, now);
        float dx = anchor.X - x, dy = anchor.Y - y, dz = anchor.Z - z;
        string look = PromptZone.Anchor(anchor.X, anchor.Y, anchor.Z).AnchorHigh(x, y, z)
            ? ModWords.Fill("nav.grap.look_up", " Look up with {s1}.", ("s1", KeyBindings.Keys(LookUpAction) ?? ModWords.Get("nav.grap.the_camera", "the camera"))) : "";
        string line = ModWords.Fill("nav.grap.hook_line", "Grappling Hook, {s1}, {s2}{s3}.{s4}", ("s1", Compass.Toward(dx, dz)),
            ("s2", ModWords.Meters(MathF.Round(MathF.Sqrt(dx * dx + dz * dz) / 100f), "F0")), ("s3", Height(dy)), ("s4", look));
        Speech.SayEventAsync(line);
        LogDebug($"[Grapple] in its zone, the key not offered yet: anchor ({anchor.X:F0}, {anchor.Y:F0}, {anchor.Z:F0}), Joker ({x:F0}, {y:F0}, {z:F0}): {line}");
    }
}
