using System.Runtime.InteropServices;
using p5r.accessibility.Audio;
using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE SETUP WIZARD (Haru, 2026-10-28: "a setup wizard for the mod start to let the player choose between few important
/// settings"; the design approved with changes, plans\2026-10-29-overnight-stairs-colours.md §4). It opens by itself the first
/// time the TITLE MENU's option row is up with the mod installed (<see cref="DoneKey"/> not saved yet), and again from the mod
/// menu's "Run the setup again". Spoken, nothing drawn, like the mod menu: the game gets no input while it is open
/// (<see cref="InputBlock"/>), the mod's other keys wait. Each question is a little menu (Haru, 2026-10-29: "like a menu"): the
/// question on top with the scanner's category sound, its choices below with the item sound. Each question opens on the
/// question itself, read whole (Haru: "put the cursor on question one so the mod will read it, then the player can read it,
/// then move to answer"); Down goes to its choices. Up / Down (d-pad) move — up from the first choice reads the question again,
/// past either end the list's edge sound —, Enter (A) chooses and goes on (on the question: keeps the setting as it is), Escape
/// (B) skips the rest (their values stay as they are). Each answer is saved at once (<see cref="ModSettings"/>). The wording
/// and the order are Haru's (2026-10-29).
/// After it, at the title, the main menu's own description is read once whatever the descriptions setting
/// (<see cref="TitleMenu.SayAgain"/>; Haru: "when the wizard finishes let it read the description for the main menu").
/// It opens the moment the title menu's row is up: a wait of 1.5 s for the title's own line let Haru choose Load Game first
/// (2026-10-29, under a second) and it never opened.
/// Not asked (Haru: "the best way to play is to change between"): the camera's north lock and the wall sounds.
/// </summary>
internal sealed class SetupWizard
{
    internal const string DoneKey = "setup_done";
    private const int PollMs = 15;
    private const int VkUp = 0x26, VkDown = 0x28, VkLeft = 0x25, VkRight = 0x27, VkReturn = 0x0D, VkEscape = 0x1B;

    /// <summary>Open now (the wizard's own thread or the mod menu's row).</summary>
    internal static volatile bool IsOpen;
    /// <summary>The mod menu's "Run the setup again": the wizard opens at its next poll.</summary>
    internal static volatile bool Requested;

    private sealed record Question(string Text, string[] Options, Func<int> Get, Action<int> Set);

    private List<Question> _questions = new();
    private int _step, _choice;   // _choice -1 = on the question itself
    private bool _dataWarned;
    private readonly ButtonEdges _edges = new(4);   // the keyboard and the pad apart (a stuck Escape hid B: Haru, 2026-12-05)

    internal SetupWizard() => new Thread(Poll) { IsBackground = true, Name = "P5RAccess.SetupWizard" }.Start();

    // Each question with a short word on what it does (Haru, 2026-12-05: "put a small explanation on each question like in the subtitles"; then
    // "make it simpler like do you want to turn on dialog reading"); the descriptions in two questions: places, characters and objects share
    // their choices, skills have their own ("the skill in another one since they have one choice different")
    private static List<Question> Questions()
    {
        var list = new List<Question>
        {
            new(ModWords.Get("setup.q.dialogue", "Do you want to turn on dialogue reading? Turning this on lets the mod read the voiced dialogue, and turning it off reads only the unvoiced dialogue."),
                new[] { ModWords.Get("setup.yes", "Yes"), ModWords.Get("setup.no", "No") },
                () => DialogueReader.ReaderOn ? 0 : 1,
                v => ModSettings.SetBool(DialogueReader.ReaderKey, v == 0)),
            new(ModWords.Get("setup.q.subtitles", "Do you want to turn on the anime subtitles? Turning this on lets the mod read the subtitles of the anime cutscenes."),
                new[] { ModWords.Get("setup.yes", "Yes"), ModWords.Get("setup.no", "No") },
                () => AnimeSubtitles.Enabled ? 0 : 1,
                v => ModSettings.SetBool(AnimeSubtitles.EnabledKey, v == 0)),
        };
        if (NavAudio.Hrtf != null)
            list.Add(new(ModWords.Get("setup.q.hrtf", "Do you want to turn on the 3D sounds? You need headphones for it. Turning this on, every sound that comes from a place is heard from its real direction: in front, behind, to the side, above or below."),
                new[] { ModWords.Get("setup.yes", "Yes"), ModWords.Get("setup.no", "No") },
                () => BeaconVoice.Hrtf3D ? 0 : 1,
                v => { ModSettings.SetBool(NavAudio.Hrtf3DKey, v == 0); BeaconVoice.Hrtf3D = v == 0; }));
        list.Add(new(ModWords.Get("setup.q.cutscenes", "Do you want to turn on the movie and cutscene descriptions? Turning this on lets the mod describe what the picture shows in the anime movies and the story scenes, between the voices."),
            new[] { ModWords.Get("setup.yes", "Yes"), ModWords.Get("setup.no", "No") },
            () => CutsceneDescriptions.Enabled ? 0 : 1,
            v => ModSettings.SetBool(CutsceneDescriptions.EnabledKey, v == 0)));
        list.Add(new(ModWords.Get("setup.q.menus", "How do you want to hear the descriptions for the animations and menus? They say what a screen looks like when it opens, and what an animation shows."),
            Choices(Looks.ModeNames, -1),
            () => Looks.Mode,
            v => Looks.Mode = v));
        list.Add(new(ModWords.Get("setup.q.places", "How do you want to hear the descriptions of places, characters and objects? They say what a place, the person talking or a thing you can examine looks like."),
            Choices(Looks.ModeNames, Looks.OnceEver),
            () => Describe.PlaceDescriptions.Auto.Mode,
            SetDescriptions));
        list.Add(new(ModWords.Get("setup.q.skills", "How do you want to hear the descriptions of special skills? In a battle, after a special skill's name, they say what it looks like."),
            Choices(Describe.SkillLooks.ModeNames, Describe.SkillLooks.OncePerBattle),
            () => Describe.SkillLooks.Mode,
            v => Describe.SkillLooks.Mode = v));
        list.Add(new(ModWords.Get("setup.q.auto_walk", "Limit auto walk to 20 meters? When it is limited, Backspace walks you only to something within 20 meters; farther, it says how far it is, and <P> guides you there instead."),
            new[] { ModWords.Get("setup.limit_yes", "Yes, limit it. Recommended"), ModWords.Get("setup.limit_no", "No limit") },
            () => StickWalker.LimitOn ? 0 : 1,
            v => ModSettings.SetBool(StickWalker.LimitKey, v == 0)));
        return list;
    }

    /// <summary>A choice list as the menu names it, capitalised, the default marked "Recommended" (-1: none).</summary>
    private static string[] Choices(string[] names, int recommended)
        => names.Select(ModMenu.Said).Select((n, i) => char.ToUpperInvariant(n[0]) + n[1..] + (i == recommended ? ModWords.Get("setup.recommended", ". Recommended") : "")).ToArray();

    /// <summary>Places, characters and objects at one choice; the Personas' look with them, on unless "Don't read them".</summary>
    private static void SetDescriptions(int v)
    {
        Describe.PlaceDescriptions.Auto.Mode = v;
        Describe.ObjectDescriptions.Auto.Mode = v;
        Describe.SpeakerDescriptions.Auto.Mode = v;
        ModSettings.SetBool(PersonaDescriptions.EnabledKey, v != Looks.Never);
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Setup] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(500); }
        }
    }

    private void Tick()
    {
        if (!GameHasFocus()) { _edges.HoldAll(); return; }   // a key held across a refocus is not a new press
        if (!IsOpen)
        {
            if (Requested) { Requested = false; Open(again: true); return; }
            // the first time the title menu is up, never while the mod menu is open
            if (TitleMenu.OptionRowUp && !ModMenu.IsOpen && !ModSettings.GetBool(DoneKey, false)) { Open(again: false); return; }
            // no game data (the installer's extraction missing): said once, at the title
            if (TitleMenu.OptionRowUp && !GameDataReady && !GameDataSetup.Extracting && !_dataWarned)
            {
                _dataWarned = true;
                Speech.SayEventAsync(ModWords.Get("setup.no_data", "The mod's game data is missing, so the scanner, the maps and the Palace guides stay silent. Run the installer again to extract it from your game."));
            }
            return;
        }

        ushort pad = InputBlock.PadButtons;
        var keys = new[] { KeyDown(VkUp) || KeyDown(VkLeft), KeyDown(VkDown) || KeyDown(VkRight), KeyDown(VkReturn), KeyDown(VkEscape) };
        var pads = new[]
        {
            (pad & (InputBlock.PadUp | InputBlock.PadLeft)) != 0, (pad & (InputBlock.PadDown | InputBlock.PadRight)) != 0,
            (pad & InputBlock.PadA) != 0, (pad & InputBlock.PadB) != 0,
        };
        var pressed = new bool[keys.Length];
        _edges.Pressed(keys, pads, pressed);

        if (pressed[0]) Pick(-1);
        else if (pressed[1]) Pick(+1);
        else if (pressed[2]) Choose();
        else if (pressed[3]) Finish(skipped: true);
    }

    private void Open(bool again)
    {
        _questions = Questions();
        (_step, _choice) = (0, -1);
        IsOpen = true;   // first: the title's poll stays quiet from here
        // a key or button already down must be let go and pressed again to count
        _edges.HoldAll();
        UiSounds.Category?.Play();
        Speech.SayAsync(ModWords.Fill("setup.open", "Mod setup. {s1}", ("s1", QuestionLine())));
        InputBlock.Block(InputBlock.Wizard);   // last: after everything that can throw (CLAUDE.md)
        Hotkeys.Suspended = true;
        Log($"[Setup] open ({(again ? "from the mod menu" : "first title")})");
    }

    private string QuestionLine() => ModWords.Fill("setup.question", "Question {s1}. {s2}", ("s1", ModWords.Of(_step + 1, _questions.Count)), ("s2", Input.KeyLayout.Say(_questions[_step].Text)));

    private string OptionLine() => $"{_questions[_step].Options[_choice]}, {ModWords.Of(_choice + 1, _questions[_step].Options.Length)}.";

    /// <summary>One row up or down: the question (-1) on top, its choices below; past either end the edge sound and the row again.</summary>
    private void Pick(int dir)
    {
        int n = _questions[_step].Options.Length, to = _choice + dir;
        bool edge = to < -1 || to >= n;
        if (!edge) _choice = to;
        (edge ? UiSounds.Edge : _choice < 0 ? UiSounds.Category : UiSounds.Item)?.Play();
        Speech.SayAsync(_choice < 0 ? QuestionLine() : OptionLine());
    }

    private void Choose()
    {
        var q = _questions[_step];
        // Enter on the question itself: the settings stay as they are - not set again from the answer they read as (the descriptions
        // question stands for five settings: a mix made in the menu is kept)
        if (_choice < 0) Log($"[Setup] {_step + 1}: kept");
        else { q.Set(_choice); Log($"[Setup] {_step + 1}: {q.Options[_choice]}"); }
        if (_step == _questions.Count - 1) { Finish(skipped: false); return; }
        _step++;
        _choice = -1;
        UiSounds.Category?.Play();
        Speech.SayAsync(QuestionLine());
    }

    private void Finish(bool skipped)
    {
        ModSettings.SetBool(DoneKey, true);
        IsOpen = false;
        InputBlock.Release(InputBlock.Wizard);
        Hotkeys.Suspended = false;
        // no key summary: the mod's own tutorial teaches the keys (Haru, 2026-10-29: "the mod tutorial already deals with it")
        string Menu = Input.PadWords.Say(ModWords.Get("setup.menu_hint", "You can open the mod menu to edit any setting with F1, or LT, RT and Start."));
        Speech.SayAsync(skipped ? ModWords.Fill("setup.skipped", "Setup skipped. {s1}", ("s1", Menu)) : ModWords.Fill("setup.done", "Setup done. {s1}", ("s1", Menu)));
        // after the line: the title's own line is queued behind it, and a SayAsync after it would have dropped it (review, 2026-10-29)
        if (TitleMenu.OptionRowUp) TitleMenu.SayAgain = true;
        Log(skipped ? "[Setup] skipped" : "[Setup] done");
    }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    private static bool KeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
}
