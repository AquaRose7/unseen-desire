using p5r.accessibility.Input;
using p5r.accessibility.Native;
using p5rpc.lib.interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// CLAUDE'S SCENE PLAYER (Haru, 2026-10-19: "is there a way so we can write descriptions for them" — the in-engine scenes):
/// F8 plays the scene named on the first line of <c>event_test.txt</c> in the mod folder ("100 2" = E100_002)
/// through the game's own builtin CALL_EVENT (FUN_140E287F0: starts the event, then returns 0 every frame until it ends —
/// the same wait the game's scripts do). Hidden like the teleport: off unless "event_test" is true in mod_settings.json
/// (database\tools\test_settings.py on); no menu row. For a throwaway game that is never saved: a scene's own script sets
/// story flags.
/// </summary>
internal sealed class SceneTest
{
    internal const string SettingKey = "event_test";

    internal SceneTest()
    {
        Hotkeys.Register("play test scene", Hotkeys.VkF8, () =>
        {
            if (!ModSettings.GetBool(SettingKey, false)) return;
            // one scene at a time: a press queued behind a playing scene would replay whatever the file names when its turn
            // came (2026-10-19: eight queued presses replayed E108_003)
            if (_playing && !_started && Flow.IsIdle) _playing = false;    // its job was dropped (the scripts were not ready)
            if (_playing) { Speech.SayAsync("Busy."); return; }
            _playing = true;
            _started = false;
            if (!Flow.TryPost(Play)) { _playing = false; Speech.SayAsync("Busy."); }
        });   // F8 (was Shift + Home, now the scanner's while running)
    }

    private static volatile bool _playing, _started;

    private static void Play(IFlowCaller f)
    {
        _started = true;
        try { PlayFile(f); }
        finally { _playing = false; }
    }

    /// <summary>
    /// Every line of the file, in order, one press (Haru, 2026-12-09: "I press f8 and all the scenes start after each
    /// other" - the Hawaii afternoons): "747 1 Ann" = E747_001, the words after the two numbers said as its name; a line
    /// starting with # is skipped. A one-line file (frida\scene_capture.py writes one) plays that scene alone, as before.
    /// </summary>
    private static void PlayFile(IFlowCaller f)
    {
        string path = Path.Combine(ModDir, "event_test.txt");
        var scenes = new List<(int Major, int Minor, string Name)>();
        foreach (string line in File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>())
        {
            string t = line.Trim();
            if (t.Length == 0 || t.StartsWith('#')) continue;
            string[] p = t.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 2 || !int.TryParse(p[0], out int major) || !int.TryParse(p[1], out int minor)) continue;
            scenes.Add((major, minor, p.Length > 2 ? p[2].Trim() : ""));
        }
        if (scenes.Count == 0) { Speech.SayAsync("No test scene."); return; }
        for (int i = 0; i < scenes.Count; i++)
        {
            var (major, minor, name) = scenes[i];
            if (i > 0) Thread.Sleep(1500);   // a breath between two scenes: the last one's end has settled
            Speech.SayAsync(name.Length > 0 ? $"Scene {major} {minor}, {name}." : $"Scene {major} {minor}.");
            Log($"[SceneTest] CALL_EVENT({major}, {minor}) {i + 1} of {scenes.Count}");
            f.CALL_EVENT(major, minor); Flow.Settle();
            Log($"[SceneTest] E{major:D3}_{minor:D3} ended");
        }
        if (scenes.Count > 1) Speech.SayAsync("All scenes played. Close the game without saving.");
    }
}
