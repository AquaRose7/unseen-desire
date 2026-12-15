using System.Runtime.InteropServices;
using System.Text.Json;
using p5r.accessibility.Audio;
using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE MOD MENU — a spoken settings menu, nothing drawn (option C of database\MOD_MENU_PLAN.md, P4G
/// Access's design; Haru chose it 2026-09-27). F1 opens and closes it, anywhere the game has focus;
/// only the keyboard opens it for now, but once open the pad drives it too.
///   Up / Down (d-pad)     sections, then rows — both wrap
///   Left / Right (d-pad)  change a value; a sound's volume (plays the sound)
///   Enter (A)             open a section; turn a checkbox or a sound on / off
///   Escape (B)            back; closes from the top
/// Moving between sections plays the scanner's category sound, between rows its item sound (Haru).
/// Every row says name, value, description, position; a change says name and new value. Every change
/// is saved at once (<see cref="ModSettings"/>).
///
/// While it is open the GAME gets no keyboard and no pad input (<see cref="InputBlock"/>) and the mod's
/// other keys wait (<see cref="Hotkeys.Suspended"/>). Keys are read here with GetAsyncKeyState, which
/// the block does not touch; the pad through <see cref="InputBlock.PadButtons"/>.
/// </summary>
internal sealed class ModMenu
{
    private const int PollMs = 15;
    private const int VkF1 = 0x70, VkUp = 0x26, VkDown = 0x28, VkLeft = 0x25, VkRight = 0x27, VkReturn = 0x0D, VkEscape = 0x1B;
    private const long ConfirmMs = 5000;

    internal static volatile bool IsOpen;

    private enum Kind { Choice, Check, Sound }

    private sealed class Row
    {
        public string Name = "", Desc = "";
        public Kind Kind;
        public string[] Options = Array.Empty<string>();   // Choice: the value names, index = value
        public Func<int> Get = () => 0;                      // Choice: index; Check: 0 / 1
        public Action<int> Set = _ => { };                   // apply now + save
        public ModSound Sound;                               // Sound rows
        public OneShot? Preview;                             // Sound rows: played at the new volume
    }

    /// <param name="Tree">A tree section's own pages (About); null = Help's.</param>
    private sealed record Section(string Name, Row[] Rows, bool IsHelp = false, bool IsRestore = false, bool IsSetup = false, bool IsUpdate = false,
                                  List<HelpNode>? Tree = null);

    // The Help text: help_content.json, flat in the mod folder — editable without a rebuild: "help" = the keyboard's mod keys,
    // "controller" = the pad's, "tips" = how things work (the keys' lists say only the key and what it does).
    private sealed class HelpItem { public string Name { get; set; } = ""; public string Text { get; set; } = ""; }
    private sealed class HelpGroup { public string Name { get; set; } = ""; public HelpItem[] Items { get; set; } = Array.Empty<HelpItem>(); }
    private sealed class HelpFile
    {
        public HelpGroup[] Help { get; set; } = Array.Empty<HelpGroup>();
        public HelpGroup[] Controller { get; set; } = Array.Empty<HelpGroup>();
        public HelpGroup[] Tips { get; set; } = Array.Empty<HelpGroup>();
        public HelpGroup[] Guides { get; set; } = Array.Empty<HelpGroup>();
    }

    // HELP IS A TREE (Haru, 2026-10-26: "-keybord -controlor; in keybord you can check mods keys and games keys … in game keys if
    // you can get the real key for the game not the defalte … I think the game split them to katagurys … and same with
    // controlor"): Keyboard and Controller, each with the mod's keys (the file) and the GAME's keys — the Key Configuration's
    // own categories and rows with the player's LIVE bindings, read each time they are opened.
    private sealed class HelpNode
    {
        public string Name = "";
        public string Text = "";                              // a leaf's
        public Func<List<HelpNode>>? Children;                // null = a leaf
        public Action? Act;                                   // a leaf Enter does something on (About: copy a link)
    }

    // ABOUT, in the menu itself (Haru, 2026-12-05: "let's put the about in the main mod menu not in help"): the mod, its version (its own
    // ModConfig.json), who made it, the links - COPIED on Enter, not opened (a browser takes the game out of focus, and P5R pauses)
    private const string Website = "https://heavenay.com/unseenDesire/";
    private const string DiscordInvite = "https://discord.gg/dwZ9GyUeKT";   // Haru's server, an invite that never expires (2026-12-05; the old one expired)

    private static List<HelpNode> AboutNodes()
    {
        var list = new List<HelpNode>
        {
            new() { Name = "Unseen Desire", Text = ModWords.Fill("menu.about.version", "Version {s1}.", ("s1", UpdateCheck.InstalledVersion())) },
            new() { Name = ModWords.Get("menu.about.author", "Author"), Text = ModWords.Get("menu.about.made_by", "Made by Haru.") },
            new() { Name = ModWords.Get("menu.about.website", "Website"), Text = ModWords.Get("menu.about.website_text", "heavenay.com/unseenDesire. Press Enter to copy the link."), Act = () => Copy(Website) },
        };
        if (DiscordInvite.Length > 0)
            list.Add(new() { Name = ModWords.Get("menu.about.discord", "Discord server"), Text = ModWords.Get("menu.about.discord_text", "Press Enter to copy the invite link."), Act = () => Copy(DiscordInvite) });
        return list;
    }

    private static void Copy(string link)
        => Speech.SayAsync(ClipboardText.Set(link) ? ModWords.Get("menu.link_copied", "Link copied. Paste it in your browser.") : ModWords.Get("menu.link_failed", "The link could not be copied."));

    private readonly Section[] _sections;
    private readonly List<HelpNode> _helpRoot;
    private readonly List<(List<HelpNode> Level, int Index)> _helpPath = new();   // the levels entered, the innermost last

    private int _depth;              // 0 = the sections, 1 = a section's rows or the Help tree (_helpPath)
    private int _section, _row;
    private long _confirmUntil;      // Restore defaults: the second Enter must come before this

    private enum Key { F1, Up, Down, Left, Right, Enter, Back }
    // each button's new press, the keyboard and the pad apart: a stuck Escape kept B from going back (Haru, 2026-12-05)
    private readonly ButtonEdges _edges = new(7);

    internal ModMenu()
    {
        _helpRoot = BuildHelp(LoadHelp());
        _sections = new[]
        {
            // Haru, 2026-10-25: "sort all the mod settings cleanly now with all our edits" — what is read, what is said while
            // exploring, the camera and walking, how the sounds behave, then every sound's volume, the help, the defaults.
            // 2026-10-26: "some of them are only had 2 settings, let's put back the general settings and put everything except
            // sounds settings" — the three in ONE General section, in that order; the sound settings and the sounds stay apart.
            new Section(ModWords.Get("menu.section.general", "General"), GeneralRows()),
            new Section(ModWords.Get("menu.section.sound_settings", "Sound settings"), SoundSettingRows()),
            new Section(ModWords.Get("menu.section.sounds", "Sounds"), SoundRows()),
            new Section(ModWords.Get("menu.section.help", "Help"), Array.Empty<Row>(), IsHelp: true),
            new Section(ModWords.Get("menu.section.about", "About"), Array.Empty<Row>(), IsHelp: true, Tree: AboutNodes()),
            new Section(ModWords.Get("menu.section.updates", "Check for updates"), Array.Empty<Row>(), IsUpdate: true),
            new Section(ModWords.Get("menu.section.setup", "Run the setup again"), Array.Empty<Row>(), IsSetup: true),
            new Section(ModWords.Get("menu.section.restore", "Restore defaults"), Array.Empty<Row>(), IsRestore: true),
        };
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ModMenu" }.Start();
        Log("[ModMenu] ready (F1); help: Controls (Keyboard, Controller), Tips, Guides");
    }

    // ── the rows ─────────────────────────────────────────────────────────────────────────

    // GENERAL in three groups - speech, descriptions, walking - with the Windows voice last (Haru, 2026-12-05: "let's make it in these 3 sections
    // as you said but all in general, and make the windows voice last of the list")
    private static readonly string[] GeneralOrder =
    {
        "Read dialogue", "Anime subtitles", "Say a screen's keys when it opens", "Controller buttons stop speech",
        "Cutscene descriptions", "Menu and animation descriptions", "Place descriptions", "Character descriptions", "Object descriptions",
        "Persona descriptions", "Skill descriptions",
        "Street names", "Say objects nearby", "Describe rooms and corridors", "Room details", "Say junctions and stairs", "Say cover jumps",
        "Shadows can't see you while you stand still",
        "Limit auto walk to 20 meters", "Always lock the camera to north",
        "Check for updates at start", "Windows voice when no screen reader runs",
    };

    /// <summary>General's rows in <see cref="GeneralOrder"/>; a row not named there goes just before the last.</summary>
    private static Row[] GeneralRows()
    {
        double Rank(Row r) { int i = Array.IndexOf(GeneralOrder, r.Name); return i < 0 ? GeneralOrder.Length - 1.5 : i; }
        return ReadingRows().Concat(ExploringRows()).Concat(WalkingRows()).OrderBy(Rank).ToArray();
    }

    private static Row[] ReadingRows() => new[]
    {
        // Haru, 2026-11-25: "it should read every time you open the menu, and it'll be the last thing to read"
        new Row
        {
            Name = "Say a screen's keys when it opens", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.say_a_screen_s_keys_when_it_opens", "When a menu opens, after its name and its description, say its keys as the game's bar at the bottom shows them, with your own keys, then the mod's keys there. F2 says them again anytime, checked or not."),
            Get = () => KeyHelp.OnOpen ? 1 : 0,
            Set = v => ModSettings.SetBool(KeyHelp.OnOpenKey, v == 1),
        },
        new Row
        {
            Name = "Read dialogue", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.read_dialogue", "Read the game's dialogue lines aloud. Unchecked is voice mode: the lines with voice acting are not read, so you hear the voice; lines with no voice, messages like saving and loading, choices, tutorials and the mod's own lines are still read. Shift and <slash> switches it anywhere."),
            Get = () => DialogueReader.ReaderOn ? 1 : 0,
            Set = v => ModSettings.SetBool(DialogueReader.ReaderKey, v == 1),
        },
        new Row
        {
            Name = "Cutscene descriptions", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.cutscene_descriptions", "Describe the anime cutscenes and some story scenes as they play: what the picture shows, between the voices, never cutting them off."),
            Get = () => CutsceneDescriptions.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(CutsceneDescriptions.EnabledKey, v == 1),
        },
        new Row
        {
            Name = "Controller buttons stop speech", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.controller_buttons_stop_speech", "Any button on the controller stops what is being read the moment you press it. What the button itself brings up is still read. The triggers do not stop it."),
            Get = () => PadSilence.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(PadSilence.EnabledKey, v == 1),
        },
        new Row
        {
            Name = "Anime subtitles", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.anime_subtitles", "Read the subtitles of the anime cutscenes as they appear, whether dialogue is read or not. Unchecked, they only go into the speech history."),
            Get = () => AnimeSubtitles.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(AnimeSubtitles.EnabledKey, v == 1),
        },
        new Row
        {
            Name = "Menu and animation descriptions", Kind = Kind.Choice, Options = Looks.ModeNames,
            Desc = ModWords.Get("menu.desc.menu_and_animation_descriptions", "How often a description is read: the short description of what a screen looks like, and of an animation such as the All-Out Attack and its finish."),
            Get = () => Looks.Mode,
            Set = v => Looks.Mode = v,
        },
        new Row
        {
            Name = "Skill descriptions", Kind = Kind.Choice, Options = Describe.SkillLooks.ModeNames,
            // no boss, Persona or skill named here: a settings row is read on any day of the game (Haru, 2026-12-05: Kamoshida's skill named "a red
            // flag on our spoiler rule")
            Desc = ModWords.Get("menu.desc.skill_descriptions", "How often a special skill's description is read after its name in battle: the rarest Persona skills, and an enemy's own attacks."),
            Get = () => Describe.SkillLooks.Mode,
            Set = v => Describe.SkillLooks.Mode = v,
        },
        new Row
        {
            Name = "Place descriptions", Kind = Kind.Choice, Options = Looks.ModeNames,
            Desc = ModWords.Get("menu.desc.place_descriptions", "How often a place's description is read by itself when you enter it. Ctrl and <Y> reads it any time."),
            Get = () => Describe.PlaceDescriptions.Auto.Mode,
            Set = v => Describe.PlaceDescriptions.Auto.Mode = v,
        },
        new Row
        {
            Name = "Object descriptions", Kind = Kind.Choice, Options = Looks.ModeNames,
            Desc = ModWords.Get("menu.desc.object_descriptions", "How often a thing's description is read after its prompt, when you walk up to something you can examine. <Y> reads it any time, while its prompt is up or while it is selected."),
            Get = () => Describe.ObjectDescriptions.Auto.Mode,
            Set = v => Describe.ObjectDescriptions.Auto.Mode = v,
        },
        new Row
        {
            Name = "Character descriptions", Kind = Kind.Choice, Options = Looks.ModeNames,
            Desc = ModWords.Get("menu.desc.character_descriptions", "How often a character's look is read by itself, the first time they appear in a dialogue in an outfit. <Y> reads the person talking any time."),
            Get = () => Describe.SpeakerDescriptions.Auto.Mode,
            Set = v => Describe.SpeakerDescriptions.Auto.Mode = v,
        },
        new Row
        {
            Name = "Persona descriptions", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.persona_descriptions", "Describe what each Persona and Shadow looks like: read last when its page or panel opens, and a Description row on <I> <J> <K> <L>."),
            Get = () => PersonaDescriptions.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(PersonaDescriptions.EnabledKey, v == 1),
        },
    };

    private static Row[] ExploringRows() => new[]
    {
        // Haru, 2026-10-18: "remove all the numpad shortcuts except 7" — Numpad 9's switch lives here now, and is kept
        new Row
        {
            Name = "Street names", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.street_names", "Say the name of the street, the doorway or the small room you walk into. In a Palace, the doorways."),
            Get = () => ZoneTracker.StreetNamesOn ? 1 : 0,
            Set = v => ModSettings.SetBool(ZoneTracker.StreetNamesKey, v == 1),
        },
        new Row
        {
            Name = "Say objects nearby", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.say_objects_nearby", "Say an object's name when you walk up to it, like Sofa, Counter or Stairs, in a Palace and in the real world."),
            Get = () => NearbyObjects.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(NearbyObjects.EnabledKey, v == 1),
        },
        new Row
        {
            Name = "Describe rooms and corridors", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.describe_rooms_and_corridors", "In a Palace, when you walk into a room say its shape, its size and its ways out by compass, like L-shaped room, about 16 by 10 meters. 3 ways out: north east; south east; south west, door. In a corridor say the way it runs, like Corridor, north to south, 18 meters. Each is said again once you have been 4 meters away; quiet while a P route or auto-walk runs. Slash says the room or corridor you are in either way."),
            Get = () => RoomGuide.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(RoomGuide.EnabledKey, v == 1),
        },
        new Row
        {
            Name = "Room details", Kind = Kind.Choice, Options = new[] { RoomGuide.DetailNames[1], RoomGuide.DetailNames[0] },
            Desc = ModWords.Get("menu.desc.room_details", "What a room says when you walk in. Full: each thing with its direction, and what lies beyond each way, like north, door, to a corridor. Short: its shape, its ways out and how many things are in it, like In it: 2 treasures, 1 Shadow, 3 hiding spots. Slash always says it in full. A way to a part of the map you have not explored yet says unexplored."),
            Get = () => RoomGuide.FullOnEntry ? 0 : 1,
            Set = v => ModSettings.SetInt(RoomGuide.DetailKey, 1 - v),
        },
        new Row
        {
            Name = "Say junctions and stairs", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.say_junctions_and_stairs", "In a Palace, when you walk into a junction say its ways out by compass, like Junction: north, east, stairs up west; say Stairs up, east, 2 meters where a flight of stairs leads on; and say Dead end at the start of a corridor that goes nowhere, unless the wall sounds are on. Each is said again once you have been 4 meters away. Quiet while a P route or auto-walk runs."),
            Get = () => CorridorGuide.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(CorridorGuide.EnabledKey, v == 1),
        },
        new Row
        {
            Name = "Say cover jumps", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.say_cover_jumps", "In a Palace, while you hide behind cover, say where the game would jump you, like Jump: cover, south west, 6 meters, or Jump: ambush the Shadow, north, 3 meters, each time it changes, with a beacon from there. Left and Right pick another target when there are several; Confirm jumps."),
            Get = () => CoverGuide.Enabled ? 1 : 0,
            Set = v => ModSettings.SetBool(CoverGuide.EnabledKey, v == 1),
        },
    };

    private static Row[] WalkingRows() => new[]
    {
        new Row
        {
            Name = "Shadows can't see you while you stand still", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.shadows_can_t_see_you_while_you_stand_st", "In a Palace, while you stand still, a Shadow that has not spotted you cannot see you, and one that is only suspicious loses you; the moment you move, they can see you again. A Shadow that has already spotted you or is chasing you still sees you."),
            Get = () => Navigation.StillHidden.On ? 1 : 0,
            Set = v => ModSettings.SetBool(Navigation.StillHidden.Key, v == 1),
        },
        new Row
        {
            Name = "Check for updates at start", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.check_for_updates_at_start", "Once each time you start the game, at the title, the mod asks the site for a newer version; when one is out, a chime plays and you hear which. Check for updates in this menu asks any time."),
            Get = () => UpdateCheck.AtStart ? 1 : 0,
            Set = v => ModSettings.SetBool(UpdateCheck.AtStartKey, v == 1),
        },
        new Row
        {
            Name = "Always lock the camera to north", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.always_lock_the_camera_to_north", "When checked, the camera faces north and stays there every time the game starts, as with Shift and <I> pressed twice. Shift and <K> still lets it go for the session."),
            Get = () => ModSettings.GetBool(Camera.AlwaysNorthKey, Defaults.AlwaysCameraNorth) ? 1 : 0,
            Set = v => { ModSettings.SetBool(Camera.AlwaysNorthKey, v == 1); if (v == 1) { Camera.GiveBack(); Camera.Hold(0); } },   // the player's own hold: targeting's ends
        },
        // Haru, 2026-10-25: "a check box in mod settings limit auto walk to 20 meters … default on"
        new Row
        {
            Name = "Limit auto walk to 20 meters", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.limit_auto_walk_to_20_meters", "When checked, Backspace walks you, or drives the car in Mementos, only to something within 20 meters; farther, it says how far it is, and <P> guides you there instead."),
            Get = () => StickWalker.LimitOn ? 1 : 0,
            Set = v => ModSettings.SetBool(StickWalker.LimitKey, v == 1),
        },
        // the LAST of General (Haru, 2026-10-29: "move the check box for the speech with Windows voices to the last of the general
        // settings list")
        new Row
        {
            Name = "Windows voice when no screen reader runs", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.windows_voice_when_no_screen_reader_runs", "When no screen reader is running, the mod speaks with a Windows voice instead. Unchecked, it stays silent until a screen reader starts. A screen reader that starts is used again by itself within a few seconds."),
            Get = () => ModSettings.GetBool(Defaults.WindowsVoiceKey, Defaults.WindowsVoice) ? 1 : 0,
            Set = v => { ModSettings.SetBool(Defaults.WindowsVoiceKey, v == 1); Voice.PrismOutput.SetWindowsVoice(v == 1); },
        },
    };

    // Haru, 2026-10-17: "this setting and the 3d sound let's move them to general" — kept together, ahead of the volumes
    private static Row[] SoundSettingRows() => new[]
    {
        new Row
        {
            Name = "3D sound (HRTF)", Kind = Kind.Check,
            Desc = NavAudio.Hrtf != null
                ? ModWords.Get("menu.desc.hrtf", "For headphones. Every sound that comes from a place is heard from its real direction, behind and above or below included, through a measured head (the Neumann KU100 of the SADIE II database). Off: left and right only, through a simpler stereo head.")
                : ModWords.Get("menu.desc.hrtf_missing", "3D sound unavailable: the head file is missing from the mod's hrtf folder. Sounds use left and right panning."),
            Get = () => BeaconVoice.Hrtf3D ? 1 : 0,
            Set = v => { if (NavAudio.Hrtf == null) return; ModSettings.SetBool(NavAudio.Hrtf3DKey, v == 1); BeaconVoice.Hrtf3D = v == 1; },
        },
        new Row
        {
            Name = "Always turn on wall sounds", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.always_turn_on_wall_sounds", "When checked, the wall sounds are on every time the game starts. Shift and <period> still turn them off for the session."),
            Get = () => ModSettings.GetBool(WallTones.AlwaysOnKey, Defaults.AlwaysWallSounds) ? 1 : 0,
            Set = v => { ModSettings.SetBool(WallTones.AlwaysOnKey, v == 1); if (v == 1) WallTones.Enabled = true; },
        },
        new Row
        {
            Name = "Where the opening sound plays", Kind = Kind.Choice, Options = new[] { OpeningWinds.WhereNames[1], OpeningWinds.WhereNames[0] },
            Desc = ModWords.Get("menu.desc.where_the_opening_sound_plays", "The wind when a wall you walked along ends in a way through: everywhere you walk, or only in the Metaverse, the Palaces and Mementos. Its volume and on and off are the Opening sound row in Sounds."),
            Get = () => OpeningWinds.Where == 1 ? 0 : 1,
            Set = v => ModSettings.SetInt(OpeningWinds.WhereKey, 1 - v),
        },
        new Row
        {
            Name = "Shadow sounds", Kind = Kind.Choice, Options = new[] { SpotSounds.ShadowModeNames[1], SpotSounds.ShadowModeNames[0] },
            Desc = ModWords.Get("menu.desc.shadow_sounds", "When the Shadows in a Palace sound from where they are, within 20 meters: always, or only while you hold the Third Eye."),
            Get = () => SpotSounds.ShadowMode == 1 ? 0 : 1,
            Set = v => ModSettings.SetInt(SpotSounds.ShadowModeKey, 1 - v),
        },
        // Haru, 2026-10-18: "the one for when they face or chase you a toggle below it and default on"
        new Row
        {
            Name = "Shadows facing or chasing you", Kind = Kind.Check,
            Desc = ModWords.Get("menu.desc.shadows_facing_or_chasing_you", "A Shadow within 20 meters that faces you or chases you sounds from where it is even without the Third Eye, and its sound is higher."),
            Get = () => SpotSounds.SeenOn ? 1 : 0,
            Set = v => ModSettings.SetBool(SpotSounds.SeenKey, v == 1),
        },
    };

    /// <summary>The Sounds section's order, by what they are for (every <see cref="ModSound"/> once).</summary>
    private static readonly ModSound[] SoundOrder =
    {
        // guiding you
        ModSound.BeaconRealWorld, ModSound.BeaconMetaverse, ModSound.ThirdEye, ModSound.TurnCue, ModSound.Arrival, ModSound.Countdown,
        // around you
        ModSound.Walls, ModSound.Door, ModSound.Opening, ModSound.Bump, ModSound.MapCursor, ModSound.CursorYou,
        // Palaces and Mementos
        ModSound.Shadow, ModSound.TreasureDemon, ModSound.ShadowLine, ModSound.ChaseLost, ModSound.AmbushPrompt, ModSound.GrapplePrompt, ModSound.Loot, ModSound.Action, ModSound.Stairs, ModSound.WayOut, ModSound.Hazard,
        // people
        ModSound.Npc,
        // lists
        ModSound.Category, ModSound.Item, ModSound.ListEnd, ModSound.MenuSounds,
        // minigames
        ModSound.MinigameTone, ModSound.MinigameCue, ModSound.MinigameMiss,
    };

    private static Row[] SoundRows()
    {
        var rows = new Row[SoundOrder.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var s = SoundOrder[i];
            rows[i] = new Row
            {
                Name = SoundSettings.All[(int)s].Name, Desc = SoundSettings.All[(int)s].Desc, Kind = Kind.Sound, Sound = s,
                // Previews at the loudest each sound plays in use (the gains at the sound's call site).
                Preview = s switch
                {
                    ModSound.BeaconRealWorld => OneShot.Load("beacon2.wav", 0.8f),
                    ModSound.BeaconMetaverse => OneShot.Load("beacon3.wav", 0.8f),
                    ModSound.ThirdEye => OneShot.Load(RouteGuide.EyeFile, 0.6f * RouteGuide.EyeGain),
                    ModSound.TurnCue => UiSounds.TurnCue,
                    ModSound.Arrival => UiSounds.Arrival,
                    ModSound.Category => UiSounds.Category,
                    ModSound.Item => UiSounds.Item,
                    ModSound.Walls => OneShot.Load("wallNorth.wav", WallTones.SideMax),
                    ModSound.Shadow => OneShot.Load(SpotSounds.ShadowFile, SpotSounds.TargetGain),
                    ModSound.TreasureDemon => OneShot.Load(SpotSounds.TreasureFile, SpotSounds.TreasureGain),
                    ModSound.ShadowLine => OneShot.Load(ShadowLine.File, ShadowLine.Gain),
                    ModSound.AmbushPrompt => CheckPrompt.AmbushSound,
                    ModSound.GrapplePrompt => GrappleGuide.PromptSound,
                    ModSound.Loot => OneShot.Load(SpotSounds.LootFile, SpotSounds.LootGain),
                    ModSound.Npc => OneShot.Load(SpotSounds.NpcFile, SpotSounds.NpcGain),
                    ModSound.Action => OneShot.Load(SpotSounds.ActionFile, SpotSounds.ActionGain),
                    ModSound.Stairs => OneShot.Load(SpotSounds.StairsUpFile, SpotSounds.StairsGain),
                    ModSound.WayOut => OneShot.Load(SpotSounds.WayFile, SpotSounds.WayGain),
                    ModSound.Bump => OneShot.Load("bump2.wav", WallBump.Gain),
                    ModSound.Opening => OneShot.Load(OpeningWinds.SideFile, OpeningWinds.Gain),
                    ModSound.MapCursor => OneShot.Load(MapCursor.TickFile, MapCursor.TickGain),
                    ModSound.ListEnd => UiSounds.Edge,
                    ModSound.MinigameTone => OneShot.FromSamples(AimTone.PreviewSamples()),
                    ModSound.MinigameCue => OneShot.FromSamples(MinigameCue.Samples()),
                    ModSound.MinigameMiss => OneShot.FromSamples(MinigameCue.MissSamples()),
                    ModSound.Countdown => OneShot.FromSamples(CountdownTicks.PreviewSamples(), 0.8f),
                    ModSound.MenuSounds => OneShot.FromSamples(MenuSounds.PreviewSamples(), 0.45f),
                    ModSound.ChaseLost => OneShot.FromSamples(MenuSounds.ChaseLostSamples(), 0.6f),
                    ModSound.CursorYou => OneShot.FromSamples(MenuSounds.YouSamples(), SpotSounds.YouGain),
                    _ => OneShot.Load("wallDoor.wav", WallTones.DoorMax),
                },
            };
        }
        return rows;
    }

    private static HelpFile LoadHelp()
    {
        try
        {
            string path = DataPath("help_content.json");
            if (!File.Exists(path)) { Log("[ModMenu] help_content.json not found — the mod keys' help is empty"); return new HelpFile(); }
            return JsonSerializer.Deserialize<HelpFile>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new HelpFile();
        }
        catch (Exception ex) { LogError($"[ModMenu] help load failed: {ex.GetType().Name}: {ex.Message}"); return new HelpFile(); }
    }

    private static List<HelpNode> BuildHelp(HelpFile file)
    {
        static List<HelpNode> Groups(HelpGroup[] groups, bool pad = false) => groups.Where(g => g.Items.Length > 0).Select(g => new HelpNode
        {
            Name = ModWords.Help(g.Name),
            // the keyboard's words name the keys the player's keyboard prints (KeyWords tokens: <minus>, <P>; keys by place, 2026-12-10);
            // each text in the game's language first (ModWords.Help), the keys after
            Children = () => g.Items.Select(i => pad ? new HelpNode { Name = Input.PadWords.Say(ModWords.Help(i.Name)), Text = Input.PadWords.Say(ModWords.Help(i.Text)) }
                                                     : new HelpNode { Name = Input.KeyLayout.Say(ModWords.Help(i.Name)), Text = Input.KeyLayout.Say(ModWords.Help(i.Text)) }).ToList(),
        }).ToList();
        static HelpNode Device(string name, HelpGroup[] mod, bool pad) => new()
        {
            Name = name,
            Children = () => new List<HelpNode>
            {
                new() { Name = ModWords.Get("menu.help.mod_keys", "Mod keys"), Children = () => Groups(mod, pad) },
                new() { Name = ModWords.Get("menu.help.game_keys", "Game keys"), Children = () => GameKeys(pad) },
            },
        };
        // Controls and Tips (Haru, 2026-10-26: "when going to help put controls and tipps"): the keys, clean, for each device; then
        // how things work
        return new List<HelpNode>
        {
            new() { Name = ModWords.Get("menu.help.controls", "Controls"), Children = () => new List<HelpNode> { Device(ModWords.Get("menu.help.keyboard", "Keyboard"), file.Help, pad: false),
                                                                              Device(ModWords.Get("menu.help.controller", "Controller"), file.Controller, pad: true) } },
            new() { Name = ModWords.Get("menu.help.tips", "Tips"), Children = () => Groups(file.Tips) },
            // GUIDES under Help itself, each a page (Haru, 2026-12-05: "put the guide under help" - the true ending's)
            new() { Name = ModWords.Get("menu.help.guides", "Guides"), Children = () => (file.Guides ?? Array.Empty<HelpGroup>()).SelectMany(g => g.Items).Select(i => new HelpNode { Name = Input.KeyLayout.Say(ModWords.Help(i.Name)), Text = Input.KeyLayout.Say(ModWords.Help(i.Text)) }).ToList() },
        };
    }

    /// <summary>The game's keys as its Key Configuration lists them — the categories, then each row with what it is bound to NOW
    /// on that device (a key changed in the game's settings is read as changed).</summary>
    private static List<HelpNode> GameKeys(bool pad)
        => KeyConfigMenu.AllRows().Select(c => new HelpNode
        {
            Name = c.Category,
            Children = () => c.Rows.Select(r => new HelpNode
            {
                Name = r.Name,
                Text = Sentence((pad ? KeyBindings.Buttons(r.Action) : KeyBindings.KeyboardKeys(r.Action)) ?? ModWords.Get("menu.not_bound", "Not bound")),
            }).ToList(),
        }).ToList();

    private static string Sentence(string s)
    {
        if (s.Length == 0) return s;
        s = char.ToUpperInvariant(s[0]) + s[1..];                // "left stick" → "Left stick."
        return ".?!".Contains(s[^1]) ? s : s + ".";
    }

    // ── input ────────────────────────────────────────────────────────────────────────────

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[ModMenu] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(500); }
        }
    }

    private static bool[] KeysDown() => new[]
    {
        KeyDown(VkF1), KeyDown(VkUp), KeyDown(VkDown), KeyDown(VkLeft), KeyDown(VkRight), KeyDown(VkReturn), KeyDown(VkEscape),
    };

    private bool[] PadDown()
    {
        ushort pad = IsOpen ? InputBlock.PadButtons : (ushort)0;
        return new[]
        {
            PadKeys.MenuChord,   // LT + RT + Start on a pad (Haru, 2026-10-26)
            (pad & InputBlock.PadUp) != 0, (pad & InputBlock.PadDown) != 0, (pad & InputBlock.PadLeft) != 0, (pad & InputBlock.PadRight) != 0,
            (pad & InputBlock.PadA) != 0, (pad & InputBlock.PadB) != 0,
        };
    }

    private readonly bool[] _pressed = new bool[7];

    private void Tick()
    {
        // unfocused: every key counts as held, so one still down at the refocus must be let go first (review minor, 10-26)
        if (!GameHasFocus()) { _edges.HoldAll(); return; }
        var pressed = _pressed;
        _edges.Pressed(KeysDown(), PadDown(), pressed);

        if (SetupWizard.IsOpen) return;   // the wizard has the keys (it opens over the title menu)
        if (pressed[(int)Key.F1]) { if (IsOpen) Close(); else Open(); return; }
        if (!IsOpen) return;

        if (pressed[(int)Key.Up]) Move(-1);
        else if (pressed[(int)Key.Down]) Move(+1);
        else if (pressed[(int)Key.Left]) Adjust(-1);
        else if (pressed[(int)Key.Right]) Adjust(+1);
        else if (pressed[(int)Key.Enter]) Enter();
        else if (pressed[(int)Key.Back]) Back();
    }

    private void Open()
    {
        IsOpen = true;
        InputBlock.Block(InputBlock.Menu);
        Hotkeys.Suspended = true;
        // A key or button already down (the pad's state was not read while closed) must be let go
        // and pressed again to count.
        _edges.Reset(KeysDown(), PadDown());
        (_depth, _section, _confirmUntil) = (0, 0, 0);
        MenuSounds.Open?.Play();
        Speech.SayAsync(ModWords.Fill("menu.open", "Mod menu. {s1}", ("s1", SectionLine())));
        Log("[ModMenu] open");
    }

    private void Close()
    {
        CloseQuietly();
        MenuSounds.Close?.Play();
        Speech.SayAsync(ModWords.Get("menu.closed", "Mod menu closed."));
    }

    /// <summary>Closed with no line: the setup wizard takes over and speaks.</summary>
    private void CloseQuietly()
    {
        IsOpen = false;
        InputBlock.Release(InputBlock.Menu);
        Hotkeys.Suspended = false;
        Log("[ModMenu] closed");
    }

    // ── actions ──────────────────────────────────────────────────────────────────────────

    private Section Current => _sections[_section];

    private static int Wrap(int v, int n) => ((v % n) + n) % n;

    private void Move(int dir)
    {
        _confirmUntil = 0;
        if (_depth == 0)
        {
            _section = Wrap(_section + dir, _sections.Length);
            UiSounds.Category?.Play();
            Speech.SayAsync(SectionLine());
        }
        else if (_depth == 1 && Current.IsHelp)
        {
            var (level, index) = _helpPath[^1];
            _helpPath[^1] = (level, Wrap(index + dir, level.Count));
            (level[_helpPath[^1].Index].Children == null ? UiSounds.Item : UiSounds.Category)?.Play();
            Speech.SayAsync(NodeLine());
        }
        else if (_depth == 1)
        {
            _row = Wrap(_row + dir, Current.Rows.Length);
            UiSounds.Item?.Play();
            Speech.SayAsync(RowLine());
        }
    }

    private void Adjust(int dir)
    {
        _confirmUntil = 0;
        if (_depth != 1 || Current.IsHelp) return;
        var row = Current.Rows[_row];
        switch (row.Kind)
        {
            case Kind.Choice:
                row.Set(Wrap(row.Get() + dir, row.Options.Length));
                MenuSounds.Choice(dir)?.Play();
                Speech.SayAsync($"{Said(row.Name)}, {ValueText(row)}.");
                break;
            case Kind.Check:
                row.Set(1 - row.Get());
                (row.Get() == 1 ? MenuSounds.On : MenuSounds.Off)?.Play();
                Speech.SayAsync($"{Said(row.Name)}, {ValueText(row)}.");
                break;
            case Kind.Sound:
                int volume = Math.Clamp(SoundSettings.Volume(row.Sound) + dir * 10, 0, 200);
                SoundSettings.SetVolume(row.Sound, volume);
                row.Preview?.PlayAt(volume / 100f);
                Speech.SayAsync(ModWords.Fill("menu.volume", "{s1}, {s2} percent.", ("s1", Said(row.Name)), ("s2", volume)));
                break;
        }
    }

    private void Enter()
    {
        if (_depth == 0)
        {
            if (Current.IsRestore) { Restore(); return; }
            if (Current.IsSetup) { CloseQuietly(); SetupWizard.Requested = true; return; }
            if (Current.IsUpdate) { UpdateCheck.Run(); return; }
            _confirmUntil = 0;
            if (Current.IsHelp)
            {
                _helpPath.Clear();
                _helpPath.Add((Current.Tree ?? _helpRoot, 0));
                _depth = 1;
                MenuSounds.Enter?.Play();
                Speech.SayAsync($"{Current.Name}. {NodeLine()}");
                return;
            }
            (_depth, _row) = (1, 0);
            MenuSounds.Enter?.Play();
            Speech.SayAsync($"{Current.Name}. {RowLine()}");
            return;
        }
        if (_depth == 1 && Current.IsHelp)
        {
            var node = _helpPath[^1].Level[_helpPath[^1].Index];
            if (node.Children == null) { if (node.Act != null) node.Act(); else Speech.SayAsync(NodeLine()); return; }   // a leaf: its action, else said again
            var children = node.Children();
            if (children.Count == 0) { Speech.SayAsync(ModWords.Fill("menu.nothing_here", "{s1}: nothing here.", ("s1", node.Name))); return; }
            _helpPath.Add((children, 0));
            MenuSounds.Enter?.Play();
            Speech.SayAsync($"{node.Name}. {NodeLine()}");
            return;
        }

        var row = Current.Rows[_row];
        if (row.Kind != Kind.Sound) { Adjust(+1); return; }
        bool on;
        if (row.Sound == ModSound.Walls) on = WallTones.Enabled = !WallTones.Enabled;
        else { on = !SoundSettings.On(row.Sound); SoundSettings.SetOn(row.Sound, on); }
        // on: the sound itself says it (its preview); off: the menu's own snip
        if (on) row.Preview?.PlayAt(SoundSettings.Volume(row.Sound) / 100f);
        else MenuSounds.Off?.Play();
        Speech.SayAsync($"{Said(row.Name)}, {(on ? ModWords.Get("menu.on", "on") : ModWords.Get("menu.off", "off"))}.");
    }

    private void Back()
    {
        _confirmUntil = 0;
        if (_depth == 1 && Current.IsHelp && _helpPath.Count > 1) { _helpPath.RemoveAt(_helpPath.Count - 1); MenuSounds.Back?.Play(); Speech.SayAsync(NodeLine()); }
        else if (_depth == 1) { _depth = 0; MenuSounds.Back?.Play(); Speech.SayAsync(SectionLine()); }
        else Close();
    }

    private void Restore()
    {
        long now = Environment.TickCount64;
        if (now >= _confirmUntil)
        {
            _confirmUntil = now + ConfirmMs;
            Speech.SayAsync(ModWords.Get("menu.restore_again", "Press Enter again to put every setting back to its default."));
            return;
        }
        _confirmUntil = 0;
        Looks.Mode = Defaults.MenuDescriptions;
        Describe.SkillLooks.Mode = Defaults.SkillDescriptions;
        Describe.PlaceDescriptions.Auto.Reset();
        Describe.ObjectDescriptions.Auto.Reset();
        Describe.SpeakerDescriptions.Auto.Reset();
        ModSettings.SetBool(Camera.AlwaysNorthKey, Defaults.AlwaysCameraNorth);
        ModSettings.SetBool(WallTones.AlwaysOnKey, Defaults.AlwaysWallSounds);
        ModSettings.SetBool(NavAudio.Hrtf3DKey, Defaults.Hrtf3D);
        ModSettings.SetBool(NearbyObjects.EnabledKey, Defaults.ObjectsNearby);
        ModSettings.SetBool(CorridorGuide.EnabledKey, Defaults.JunctionsAndStairs);
        ModSettings.SetBool(RoomGuide.EnabledKey, Defaults.DescribeRooms);
        ModSettings.SetInt(RoomGuide.DetailKey, Defaults.RoomDetail);
        ModSettings.SetBool(CoverGuide.EnabledKey, Defaults.CoverJumps);
        ModSettings.SetBool(KeyHelp.OnOpenKey, Defaults.ScreenKeysOnOpen);
        ModSettings.SetBool(CutsceneDescriptions.EnabledKey, Defaults.CutsceneDescriptions);
        ModSettings.SetBool(PersonaDescriptions.EnabledKey, Defaults.PersonaDescriptions);
        ModSettings.SetBool(AnimeSubtitles.EnabledKey, Defaults.AnimeSubtitles);
        ModSettings.SetBool(PadSilence.EnabledKey, Defaults.PadStopsSpeech);
        ModSettings.SetBool(UpdateCheck.AtStartKey, Defaults.UpdateCheckAtStart);
        ModSettings.SetBool(Navigation.StillHidden.Key, Defaults.StillHidden);
        ModSettings.SetBool(DialogueReader.ReaderKey, Defaults.DialogueReader);
        ModSettings.SetInt(SpotSounds.ShadowModeKey, Defaults.ShadowSounds);
        ModSettings.SetInt(OpeningWinds.WhereKey, Defaults.OpeningWhere);
        ModSettings.SetBool(SpotSounds.SeenKey, Defaults.ShadowsSeeingYou);
        ModSettings.SetBool(ZoneTracker.StreetNamesKey, Defaults.StreetNames);
        ModSettings.SetBool(StickWalker.LimitKey, Defaults.AutoWalkLimit);
        BeaconVoice.Hrtf3D = NavAudio.Hrtf != null && Defaults.Hrtf3D;
        foreach (ModSound s in Enum.GetValues<ModSound>())
        {
            SoundSettings.SetVolume(s, Defaults.Volume);
            if (s != ModSound.Walls) SoundSettings.SetOn(s, Defaults.SoundOn);
        }
        Speech.SayAsync(ModWords.Get("menu.restored", "Every setting is back to its default."));
        Log("[ModMenu] defaults restored");
    }

    /// <summary>A row's or an option's name as said: the rows keep their English names inside (GeneralOrder ranks by them).</summary>
    internal static string Said(string english) => (_said ??= BuildSaid()).TryGetValue(english, out var said) ? said : english;
    private static Dictionary<string, string>? _said;
    private static Dictionary<string, string> BuildSaid() => new()
    {
        ["3D sound (HRTF)"] = ModWords.Get("menu.row.3d_sound_hrtf", "3D sound (HRTF)"),
        ["Always lock the camera to north"] = ModWords.Get("menu.row.always_lock_the_camera_to_north", "Always lock the camera to north"),
        ["Always turn on wall sounds"] = ModWords.Get("menu.row.always_turn_on_wall_sounds", "Always turn on wall sounds"),
        ["Anime subtitles"] = ModWords.Get("menu.row.anime_subtitles", "Anime subtitles"),
        ["Character descriptions"] = ModWords.Get("menu.row.character_descriptions", "Character descriptions"),
        ["Check for updates at start"] = ModWords.Get("menu.row.check_for_updates_at_start", "Check for updates at start"),
        ["Controller buttons stop speech"] = ModWords.Get("menu.row.controller_buttons_stop_speech", "Controller buttons stop speech"),
        ["Cutscene descriptions"] = ModWords.Get("menu.row.cutscene_descriptions", "Cutscene descriptions"),
        ["Describe rooms and corridors"] = ModWords.Get("menu.row.describe_rooms_and_corridors", "Describe rooms and corridors"),
        ["Limit auto walk to 20 meters"] = ModWords.Get("menu.row.limit_auto_walk_to_20_meters", "Limit auto walk to 20 meters"),
        ["Menu and animation descriptions"] = ModWords.Get("menu.row.menu_and_animation_descriptions", "Menu and animation descriptions"),
        ["Object descriptions"] = ModWords.Get("menu.row.object_descriptions", "Object descriptions"),
        ["Persona descriptions"] = ModWords.Get("menu.row.persona_descriptions", "Persona descriptions"),
        ["Place descriptions"] = ModWords.Get("menu.row.place_descriptions", "Place descriptions"),
        ["Read dialogue"] = ModWords.Get("menu.row.read_dialogue", "Read dialogue"),
        ["Room details"] = ModWords.Get("menu.row.room_details", "Room details"),
        ["Say a screen's keys when it opens"] = ModWords.Get("menu.row.say_a_screen_s_keys_when_it_opens", "Say a screen's keys when it opens"),
        ["Say cover jumps"] = ModWords.Get("menu.row.say_cover_jumps", "Say cover jumps"),
        ["Say junctions and stairs"] = ModWords.Get("menu.row.say_junctions_and_stairs", "Say junctions and stairs"),
        ["Say objects nearby"] = ModWords.Get("menu.row.say_objects_nearby", "Say objects nearby"),
        ["Shadow sounds"] = ModWords.Get("menu.row.shadow_sounds", "Shadow sounds"),
        ["Shadows can't see you while you stand still"] = ModWords.Get("menu.row.shadows_can_t_see_you_while_you_stand_st", "Shadows can't see you while you stand still"),
        ["Shadows facing or chasing you"] = ModWords.Get("menu.row.shadows_facing_or_chasing_you", "Shadows facing or chasing you"),
        ["Skill descriptions"] = ModWords.Get("menu.row.skill_descriptions", "Skill descriptions"),
        ["Street names"] = ModWords.Get("menu.row.street_names", "Street names"),
        ["Where the opening sound plays"] = ModWords.Get("menu.row.where_the_opening_sound_plays", "Where the opening sound plays"),
        ["Windows voice when no screen reader runs"] = ModWords.Get("menu.row.windows_voice_when_no_screen_reader_runs", "Windows voice when no screen reader runs"),
        ["Always"] = ModWords.Get("menu.option.always", "Always"),
        ["Everywhere"] = ModWords.Get("menu.option.everywhere", "Everywhere"),
        ["Full"] = ModWords.Get("menu.option.full", "Full"),
        ["Metaverse only"] = ModWords.Get("menu.option.metaverse_only", "Metaverse only"),
        ["Never"] = ModWords.Get("menu.option.never", "Never"),
        ["Once ever"] = ModWords.Get("menu.option.once_ever", "Once ever"),
        ["Once per battle"] = ModWords.Get("menu.option.once_per_battle", "Once per battle"),
        ["Once per session"] = ModWords.Get("menu.option.once_per_session", "Once per session"),
        ["Only with the Third Eye"] = ModWords.Get("menu.option.only_with_the_third_eye", "Only with the Third Eye"),
        ["Short"] = ModWords.Get("menu.option.short", "Short"),
    };

    // ── what is said ─────────────────────────────────────────────────────────────────────

    private string SectionLine()
    {
        string line = $"{Current.Name}, {ModWords.Of(_section + 1, _sections.Length)}.";
        if (Current.IsSetup) return $"{line} {ModWords.Get("menu.setup_hint", "Press Enter for the setup's questions: voice mode, subtitles, headphones, descriptions, auto walk.")}";
        if (Current.IsUpdate) return $"{line} {ModWords.Get("menu.update_hint", "Press Enter to check the site for a newer version.")}";
        return Current.IsRestore ? $"{line} {ModWords.Get("menu.restore_hint", "Press Enter twice to put every setting back to its default.")}" : line;
    }

    private string RowLine()
    {
        var row = Current.Rows[_row];
        return $"{Said(row.Name)}, {ValueText(row)}. {Input.KeyLayout.Say(row.Desc)} {ModWords.Of(_row + 1, Current.Rows.Length)}.";
    }

    /// <summary>The Help row the cursor is on: "Keyboard, 1 of 2." — a leaf with its text, "Confirm/Action. Space or Enter. 5 of 12."</summary>
    private string NodeLine()
    {
        var (level, index) = _helpPath[^1];
        var node = level[index];
        return node.Children == null ? $"{node.Name}. {node.Text} {ModWords.Of(index + 1, level.Count)}." : $"{node.Name}, {ModWords.Of(index + 1, level.Count)}.";
    }

    private static string ValueText(Row row) => row.Kind switch
    {
        Kind.Choice => Said(row.Options[Math.Clamp(row.Get(), 0, row.Options.Length - 1)]),
        Kind.Check => row.Get() == 1 ? ModWords.Get("menu.checked", "checked") : ModWords.Get("menu.not_checked", "not checked"),
        _ => ModWords.Fill("menu.sound_value", "{s1}, {s2} percent", ("s1", SoundOn(row.Sound) ? ModWords.Get("menu.on", "on") : ModWords.Get("menu.off", "off")), ("s2", SoundSettings.Volume(row.Sound))),
    };

    private static bool SoundOn(ModSound s) => s == ModSound.Walls ? WallTones.Enabled : SoundSettings.On(s);

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    private static bool KeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
}
