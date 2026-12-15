using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE RETRO GAMES on the attic's console — the five challenges the play scenes (E760_721 … 791, also the friends' visits
/// E760_701) start through CMM_*_BUTTON_ACTION2 / CMM_MEMORY_GAME_START (2026-10-22, RE_FINDINGS §95; `C:\p5r_re\scripts\
/// cmm_buttons*.out`). Each is its own task; the game's own help line before it is already read with the keys. Haru's design
/// (2026-10-22): say what the screen shows, I J K L rows for the keys the command and the memory row show ("from left to
/// right"), and a wrong key or a lost round is a SOUND (<see cref="MinigameCue.Miss"/>, "make the fail a sound not text").
///   MASH "rapidButtonEventProc" (FUN_141482F50): int + 0 state (3 running, 4 done, 5 out of time, 6 closing) · + 0xC presses
///     left · + 0x10 presses asked · + 0x14 ms left. The key is action 77 (Enter): "Mash Enter, 25 times, 7 seconds." … "Done!".
///   COMMAND "commandButtonEventProc" (FUN_1413DC7D0, input FUN_1413DC150): int + 0 state (2 running, 6 over) · + 0x10 ms left ·
///     + 0x20 length · + 0x24 the next step (a wrong key or a too-slow roll sends it back to 0) · + 0x2C … the steps in numpad
///     notation (1 down-left … 9 up-right, 10 = action 77; the game's table at 0x1419044E0). "Down, down-right, right, then
///     Enter. 3 seconds." The arrows are on screen while its clock runs (no pause before it): the rows stay up until it ends.
///   DICE "daiceButtonEventProc" (FUN_1413E8CC0): int + 0 state (2 rolling, 4 stopped, 6 closing) · + 0x10 / + 0x1C the two
///     dice (GET_DAICE 0 / 1; every script reads both). "6 and 5, 11."
///   GOLF "golfButtonEventProc" (FUN_14145ECC0, the bar FUN_14145E8F0): int + 0 state (2 waiting for the start press, 3 the bar
///     climbs, 4 in the zone, 5 missed) · + 0xC / + 0x10 the zone's place and width (start 20 / 30 / 40, minus 0 / 1 / 2; width
///     5 / 7 / 9) · + 0x18 the bar 0 … 64 (= 64 − 64 cos angle) · float + 0x1C the angle in degrees (stops at 90) · float + 0x48
///     degrees a frame (~0.77: ~2 s). The aim tone while it climbs, the cue a reaction time before the zone.
///   MEMORY "MEMORY_BUTTON_GAME" (FUN_14145F060): short + 2 state (5 shown, 7 input, 8 / 9 over) · + 4 count · + 6 … the
///     buttons (0 right, 1 down, 2 left, 3 up; 4 / 5 / 6 / 7 = actions 53 / 54 / 56 / 55, keys 1 2 4 3 by default) · int + 0x18
///     ms to answer · short + 0x24 sub-step (in 5: 0 revealing one by one, 2 "PUSH Enter BUTTON", 3 hiding; in 7: 2 input,
///     3 done) · short + 0x30 the next button (−1 when all are in) · + 0x32 … the buttons drawn (8 = blank).
/// </summary>
internal sealed unsafe class RetroGames
{
    private enum Kind { None, Mash, Command, Dice, Golf, Memory }

    private static readonly (Kind kind, string name, int function)[] Tasks =
    {
        (Kind.Mash, "rapidButtonEventProc", 0x1482F50),
        (Kind.Command, "commandButtonEventProc", 0x13DC7D0),
        (Kind.Dice, "daiceButtonEventProc", 0x13E8CC0),
        (Kind.Golf, "golfButtonEventProc", 0x145ECC0),
        (Kind.Memory, "MEMORY_BUTTON_GAME", 0x145F060),
    };

    private const int ActionKey = 77, Read = 0x70;
    private const float Reaction = 0.27f, OutputDelay = 0.12f;   // as the batting cue (P4G's measured reaction)

    private readonly byte[] _buf = new byte[Read];
    private readonly AimTone _tone = new();
    private Kind _kind;
    private int _task;
    private nint _work, _found;
    private int _lastState = -1, _lastStep, _spoken, _panels;
    private bool _said, _ended, _cued, _panelUp, _toneOn;
    private long _startTicks;
    private float _startAngle;

    internal RetroGames()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.RetroGames" }.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(_kind == Kind.None ? 40 : 10);
            try
            {
                if (!GameHasFocus()) { StopTone(); continue; }
                var (kind, name, function) = _kind == Kind.None ? Find() : Tasks[_task];
                nint work = _kind == Kind.None ? _found : TaskRegistry.WorkOf(TaskRegistry.FindNode(name, function));
                bool ok;
                fixed (byte* p = _buf) ok = kind != Kind.None && work != 0 && TryReadRaw(work, p, Read);
                if (!ok) { End(); continue; }
                if (work != _work || kind != _kind) { End(); _kind = kind; _work = work; }
                switch (_kind)
                {
                    case Kind.Mash: Mash(); break;
                    case Kind.Command: Command(); break;
                    case Kind.Dice: Dice(); break;
                    case Kind.Golf: Golf(); break;
                    case Kind.Memory: Memory(); break;
                }
            }
            catch (Exception ex)
            {
                StopTone();
                LogError($"[RetroGames] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The challenge that is up now (they never run together; its work in <see cref="_found"/>), or Kind.None.</summary>
    private (Kind, string, int) Find()
    {
        for (int t = 0; t < Tasks.Length; t++)
        {
            nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Tasks[t].name, Tasks[t].function));
            if (work == 0) continue;
            _task = t;
            _found = work;
            return Tasks[t];
        }
        return (Kind.None, "", 0);
    }

    // ---- MASH ----
    private void Mash()
    {
        int state = I(0), left = I(0xC), asked = I(0x10), ms = I(0x14);
        if (!_said && state is >= 1 and <= 3)
        {
            Speech.SayAsync(ModWords.Fill("retro.mash_times", "Mash {s1}, {s2} times, {s3}.", ("s1", Key()), ("s2", asked), ("s3", Seconds(ms))));
            _said = true;
        }
        if (state >= 4 && !_ended) MashEnd(left);
        _lastStep = left;
        _lastState = state;
    }

    private void MashEnd(int left)
    {
        _ended = true;
        if (left <= 0) Speech.SayAsync(ModWords.Get("retro.done", "Done!"));
        else MinigameCue.Miss?.Play();
    }

    // ---- COMMAND ----
    private void Command()
    {
        int state = I(0), ms = I(0x10), length = I(0x20), next = I(0x24);
        if ((uint)length is 0 or > 8) return;
        if (!_said && state is 1 or 2 && Enumerable.Range(0, length).All(i => I(0x2C + i * 4) is >= 1 and <= 10))
        {
            var steps = new List<string>(length);
            for (int i = 0; i < length; i++) steps.Add(Step(I(0x2C + i * 4)));
            string spoken = steps.Count > 1 && I(0x2C + (length - 1) * 4) == 10
                ? string.Join(", ", steps.Take(length - 1)) + ModWords.Get("nav.route.then_join", ", then ") + steps[^1]
                : string.Join(", ", steps);
            Speech.SayAsync($"{Cap(spoken)}. {Seconds(ms)}.");
            OfferPanel("Command", steps);
            _said = true;
            _lastStep = 0;
        }
        if (state == 2 && next < _lastStep) MinigameCue.Miss?.Play();   // a wrong key / a too-slow roll: back to the start
        if (state >= 6 && !_ended)
        {
            _ended = true;
            WithdrawPanel();
            if (next < length) MinigameCue.Miss?.Play();               // the time ran out (a done command has every step in)
        }
        _lastStep = next;
        _lastState = state;
    }

    /// <summary>A command step: the game's numpad notation (the arrows it draws), 10 = the action key.</summary>
    private static string Step(int code) => code switch
    {
        1 => ModWords.Get("retro.down_left", "down-left"), 2 => ModWords.Get("darts.down", "down"), 3 => ModWords.Get("retro.down_right", "down-right"),
        4 => ModWords.Get("darts.left_dir", "left"), 6 => ModWords.Get("darts.right_dir", "right"), 7 => ModWords.Get("retro.up_left", "up-left"),
        8 => ModWords.Get("darts.up", "up"), 9 => ModWords.Get("retro.up_right", "up-right"),
        10 => Key(),
        _ => "?",
    };

    // ---- DICE ----
    private void Dice()
    {
        int state = I(0);
        if (!_said && state is 1 or 2)
        {
            Speech.SayAsync(ModWords.Fill("retro.dice_rolling_stops_them", "Dice rolling. {s1} stops them.", ("s1", Key())));
            _said = true;
        }
        if (state >= 4 && !_ended)
        {
            _ended = true;
            int a = I(0x10), b = I(0x1C);
            if (a is >= 1 and <= 6 && b is >= 1 and <= 6) Speech.SayAsync(ModWords.Fill("retro.and", "{s1} and {s2}, {s3}.", ("s1", a), ("s2", b), ("s3", a + b)));
        }
        _lastState = state;
    }

    // ---- GOLF ----
    private void Golf()
    {
        int state = I(0), place = I(0xC), width = I(0x10), bar = I(0x18);
        int lo = (place switch { 0 => 0x14, 1 => 0x1E, _ => 0x28 }) - (width switch { 0 => 0, 1 => 1, _ => 2 });
        int span = width switch { 0 => 5, 1 => 7, _ => 9 };
        if (state == 2 && !_said)
        {
            Speech.SayAsync(ModWords.Fill("retro.starts_the_bar", "{s1} starts the bar.", ("s1", Key())));
            _said = true;
        }
        if (state == 3)
        {
            float angle = F(0x1C), speed = F(0x48);
            if (_lastState != 3) { _startTicks = Environment.TickCount64; _startAngle = angle; _cued = false; }
            // the bar as the game draws it, smooth: 64 − 64 cos(angle)
            float now = 64f - 64f * MathF.Cos(angle * MathF.PI / 180f), centre = lo + span / 2f;
            bool inZone = now >= lo && now < lo + span;
            _tone.Set(Math.Clamp(MathF.Abs(now - centre) / 32f, 0f, 1f), 0f, inZone);
            _toneOn = true;
            // the cue: the angle's own rate (measured, else ~60 frames a second), the reaction time before the zone's centre
            float elapsed = (Environment.TickCount64 - _startTicks) / 1000f;
            float rate = elapsed > 0.1f && angle > _startAngle ? (angle - _startAngle) / elapsed : speed * 60f;
            float target = MathF.Acos(Math.Clamp(1f - centre / 64f, -1f, 1f)) * 180f / MathF.PI;
            if (!_cued && rate > 0f && float.IsFinite(rate))
            {
                float until = (target - angle) / rate;
                if (until <= 0f) _cued = true;                          // joined late: a late chime would mislead
                else if (until <= Reaction + OutputDelay) { MinigameCue.Cue?.Play(); _cued = true; }
            }
        }
        else StopTone();
        if (state is 4 or 5 && _lastState == 3 && !_ended)
        {
            _ended = true;
            if (state == 4) Speech.SayAsync(ModWords.Get("retro.in_the_zone", "In the zone!"));
            else
            {
                MinigameCue.Miss?.Play();
                Speech.SayAsync(bar < lo ? ModWords.Get("retro.too_early", "Too early.") : ModWords.Get("retro.too_late", "Too late."));
            }
        }
        _lastState = state;
    }

    // ---- MEMORY ----
    private void Memory()
    {
        int state = S(2), count = S(4), sub = S(0x24), next = S(0x30), ms = I(0x18);
        if (count is <= 0 or > 8) return;
        if (state == 5 && sub == 0)
        {
            // each button as it appears (the game draws them one by one, ~0.4 s apart)
            for (int i = _spoken; i < count && S(0x32 + i * 2) != 8; i++, _spoken++)
                Speech.SayEventAsync(Cap(Button(S(0x6 + i * 2))) + ".");
        }
        if (state == 5 && sub == 2 && !_said)
        {
            var buttons = new List<string>(count);
            for (int i = 0; i < count; i++) buttons.Add(Button(S(0x6 + i * 2)));
            for (; _spoken < count; _spoken++) Speech.SayEventAsync(Cap(buttons[_spoken]) + ".");
            Speech.SayEventAsync(ModWords.Fill("retro.when_ready", "{s1} when ready, {s2}.", ("s1", Key()), ("s2", Seconds(ms))));
            OfferPanel("Memory", buttons);
            _said = true;
        }
        if (state >= 6 || (state == 5 && sub == 3)) WithdrawPanel();   // the game hides the row now
        if (state == 7 && sub == 2)
        {
            if (next >= 0 && next < _lastStep) MinigameCue.Miss?.Play();   // a wrong key: back to the first button (−1 = all in)
            _lastStep = next;
        }
        if (state >= 8 && !_ended)
        {
            _ended = true;
            if (next != -1) MinigameCue.Miss?.Play();                   // out of time (a done row sets the next button to −1)
        }
        _lastState = state;
    }

    /// <summary>A memory button: the directions as words, the four buttons by the player's keys.</summary>
    private static string Button(int value) => value switch
    {
        0 => ModWords.Get("darts.right_dir", "right"), 1 => ModWords.Get("darts.down", "down"), 2 => ModWords.Get("darts.left_dir", "left"), 3 => ModWords.Get("darts.up", "up"),
        4 => KeyBindings.Keys(53) ?? "1", 5 => KeyBindings.Keys(54) ?? "2", 6 => KeyBindings.Keys(56) ?? "4", 7 => KeyBindings.Keys(55) ?? "3",
        _ => "?",
    };

    // ---- shared ----
    private void OfferPanel(string what, List<string> keys)
    {
        var items = keys.Select((k, i) => $"{Cap(k)}, {ModWords.Of(i + 1, keys.Count)}").ToList();
        MenuPanel.Set(this, $"retro.{what}.{++_panels}", new() { new($"{what}: {string.Join(", ", keys)}.", items) });
        _panelUp = true;
    }

    private void WithdrawPanel()
    {
        if (!_panelUp) return;
        MenuPanel.Clear(this);
        _panelUp = false;
    }

    /// <summary>The challenge is gone: a mash or a command that vanished before its last state was seen still ends.</summary>
    private void End()
    {
        if (_kind == Kind.Mash && _said && !_ended && _lastState == 3) MashEnd(_lastStep);
        WithdrawPanel();
        StopTone();
        _kind = Kind.None;
        _work = 0;
        _lastState = -1;
        _lastStep = 0;
        _spoken = 0;
        _said = _ended = _cued = false;
    }

    private void StopTone()
    {
        if (!_toneOn) return;
        _tone.Off();
        _toneOn = false;
    }

    private static string Key() => KeyBindings.Keys(ActionKey) ?? ModWords.Get("key.enter", "Enter");

    private static string Seconds(int ms)
    {
        int s = Math.Max(1, (ms + 999) / 1000);
        return ModWords.Plural("time.second", s, "{n} second", "{n} seconds").Replace("{n}", ModWords.Number(s));   // lang: id (a slot)
    }

    private static string Cap(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    private int I(int o) => BitConverter.ToInt32(_buf, o);
    private short S(int o) => BitConverter.ToInt16(_buf, o);
    private float F(int o) => BitConverter.ToSingle(_buf, o);
}
