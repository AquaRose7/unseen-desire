using p5r.accessibility.Components;
using p5r.accessibility.Configuration;
using p5r.accessibility.Template;
using p5rpc.lib.interfaces;
using Reloaded.Hooks.ReloadedII.Interfaces;
using Reloaded.Mod.Interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility;

/// <summary>
/// Unseen Desire — screen-reader accessibility for Persona 5 Royal (renamed from P5R Access, Haru 2026-10-29).
/// Skeleton (first light): Tolk speech online + crash-report plumbing.
/// Components attach here as they are built, same shape as P4G Access.
/// </summary>
public class Mod : ModBase // <= Do not Remove.
{
    private readonly IReloadedHooks? _hooks;
    private readonly ILogger _logger;
    private readonly IModConfig _modConfig;
    private readonly IModLoader _modLoader;
    private readonly IMod _owner;

    private Config _configuration;

    // p5rpc.lib — flowscript builtins + Sequencer ("what screen am I on").
    private IP5RLib? _p5rLib;
    private SequenceTracker? _sequenceTracker;   // rooted (event subscriptions)
    private DialogueReader? _dialogueReader;     // rooted (hook delegate)
    private SelectionCursor? _selectionCursor;   // rooted (poll thread)
    private TitleMenu? _titleMenu;               // rooted (poll thread)
    private ConfigMenu? _configMenu;             // rooted (poll thread)
    private SaveLoadMenu? _saveLoadMenu;         // rooted (poll thread)
    private KeyConfigMenu? _keyConfigMenu;       // rooted (poll thread)
    private MessagePanel? _messagePanel;         // rooted (poll thread)
    private BootScreens? _bootScreens;           // rooted (poll thread)
    private ConfidantCard? _confidantCard;       // rooted (poll thread)
    private GenericSelect? _genericSelect;       // rooted (poll thread)
    private JobListings? _jobListings;           // rooted (poll thread): the part-time job magazine
    private ItemSelect? _itemSelect;             // rooted (poll thread): "What should I do?" item lists (the fishing bait)
    private DartsPartners? _dartsPartners;       // rooted (poll thread): the darts bar's "Who should I invite?"
    private Crossword? _crossword;               // rooted (poll thread): Leblanc's crossword
    private Darts? _darts;                       // rooted (poll thread + its aim tone): the darts board
    private DartsRankUp? _dartsRankUp;           // rooted (poll thread): the darts Baton Pass "RANK UP!!" banner
    private Batting? _batting;                   // rooted (poll thread + its aim tone): the batting cages
    private Fishing? _fishing;                   // rooted (poll thread + its aim tone): the fishing ponds
    private RetroGames? _retroGames;             // rooted (poll thread + its aim tone): the console's retro games
    private FriendSelect? _friendSelect;         // rooted (poll thread): the jazz club's friend list
    private MoneyPanel? _moneyPanel;             // rooted (poll thread): the scripts' money panel
    private VintageShop? _vintageShop;           // rooted (poll thread): Kichijoji's secondhand clothes shop
    private MementosShop? _mementosShop;         // rooted (poll thread): Jose's shop in Mementos
    private RequestBanner? _requestBanner;       // rooted (poll thread): the Mementos request banner
    private CampRequest? _campRequest;           // rooted (poll thread): camp → Request, the list and its Info page
    private MementosCard? _mementosCard;         // rooted (poll thread): the Mementos floor-change card
    private EveryoneAnswers? _everyoneAnswers;   // rooted (poll thread): Everyone's Answers, Alt on a question in class
    private ActivityLog? _activityLog;           // rooted (poll thread): Everyone's Activity Log (the Thieves Guild)
    private PhanSitePoll? _phanSitePoll;         // rooted (poll thread + Shift + comma): the Phan-Site poll
    private SceneTest? _sceneTest;               // rooted: Claude's hidden scene player (event_test)
    private BattleTest? _battleTest;             // rooted: Claude's hidden battle tester, F9 (event_test)
    private ModTutorial? _modTutorial;           // rooted (poll thread): the mod's own tutorials, in the game's window
    private AutoAdvance? _autoAdvance;           // rooted (poll thread): the dialogue's Auto mode said when it changes
    private HistoryKeys? _historyKeys;           // rooted: Ctrl + P [ ] — the speech history
    private DialoguePanel? _dialoguePanel;       // rooted (poll thread): a dialogue's name / line on I / K
    private Components.Describe.DescribeKeys? _describeKeys;   // rooted: Y what is in front of you, Ctrl + Y the place
    private BookMenu? _bookMenu;                 // rooted (poll thread)
    private DenMusic? _denMusic;                 // rooted (poll thread): the Thieves Den's music player
    private DenMovies? _denMovies;               // rooted (poll thread): the Thieves Den's movies
    private DenGallery? _denGallery;             // rooted (poll thread): the Thieves Den's gallery
    private DenAwards? _denAwards;               // rooted (poll thread): the Thieves Den's awards + the award pop-ups
    private Tycoon? _tycoon;                     // rooted (poll thread): the Thieves Den's card game
    private DenPalaceMaker? _denPalaceMaker;     // rooted (poll thread): the Thieves Den's Palace Maker
    private StatUpPanel? _statUpPanel;           // rooted (poll thread)
    private Components.Navigation.RailScanner? _railScanner;   // rooted (key worker): the station map's scanner
    private UpdateNotice? _updateNotice;         // rooted (its thread): the title's update notice
    private Components.Navigation.StillHidden? _stillHidden;   // rooted (its thread): Shadows can't see a Joker standing still
    private Components.Battle.TutorialPrompts? _tutorialPrompts;   // rooted (its thread): what a tutorial battle waits for
    private NamePicker? _namePicker;   // rooted (its thread): a name typed with a controller
    private CraftMenu? _craftMenu;               // rooted (poll thread)
    private ItemGetPanel? _itemGetPanel;         // rooted (poll thread)
    private AssistMenu? _assistMenu;             // rooted (poll thread)
    private HideoutMenu? _hideoutMenu;           // rooted (poll thread)
    private VelvetMenus? _velvetMenus;           // rooted (poll thread)
    private FusionScreens? _fusionScreens;       // rooted (poll thread)
    private StatusPagePanel? _statusPagePanel;   // rooted (poll thread + I J K L)
    private ChallengeBattle? _challengeBattle;   // rooted (poll thread)
    private InfiltrationLog? _infiltrationLog;   // rooted (poll thread)
    private ThiefAssist? _thiefAssist;           // rooted (poll thread)
    private PasscodePad? _passcodePad;           // rooted (poll thread)
    private VaultSwitches? _vaultSwitches;       // rooted (poll thread)
    private PersonaStockFull? _personaStockFull; // rooted (poll thread)
    private Components.Battle.BattleCommand? _battleCommand;   // rooted (poll thread)
    private Components.Battle.BattleKeys? _battleKeys;         // rooted (poll thread + F2): the battle keys, the first battle and F2
    private Components.KeyHelp? _keyHelp;                     // rooted (F2 outside battle): the screen's keys, its bar as the game draws it
    private Components.Battle.BattleSkills? _battleSkills;     // rooted (poll thread)
    private Components.Battle.BattleFeed? _battleFeed;         // rooted (poll thread)
    private Components.Battle.BattlePanels? _battlePanels;     // rooted (poll thread + battle keys)
    private Components.Battle.BattleParty? _battleParty;       // rooted (keys): O, ; and '
    private Components.Battle.ChallengeResult? _challengeResult; // rooted (poll thread): a Challenge Battle's result page
    private Components.Battle.SpecialOrder? _specialOrder;     // rooted (poll thread): a boss's special order (who goes)
    private Components.Battle.BattleGoals? _battleGoals;       // rooted (poll thread + period key): a boss fight's goals
    private Components.CountdownTicks? _countdownTicks;          // rooted (poll thread): the last five seconds of the game's countdown tick
    private Components.Navigation.ChaseWatch? _chaseWatch;        // rooted (poll thread): the chains when no Shadow chases Joker any more
    private Components.Battle.BattleStrip? _battleStrip;       // rooted (poll thread): the status strip (hints, "reverted")
    private PersonaLevelUp? _personaLevelUp;                    // rooted (poll thread): a Persona's level-up after a battle
    private Components.Battle.BattleHoldUp? _battleHoldUp;     // rooted (poll thread)
    private Components.Battle.BattleResults? _battleResults;   // rooted (poll thread)
    private Components.Battle.BattleItems? _battleItems;       // rooted (poll thread)
    private Components.Battle.BattleOrder? _battleOrder;       // rooted (poll thread)
    private Components.Battle.BattleStart? _battleStart;       // rooted (poll thread)
    private DayChange? _dayChange;               // rooted (poll thread + hotkey)
    private NetworkPrompt? _networkPrompt;       // rooted (poll thread)
    private ReturnTitlePrompt? _returnTitle;     // rooted (poll thread): System → Return to Title's Yes / No
    private EventPause? _eventPause;             // rooted (poll thread): a paused cutscene's skip overlay
    private PadSilence? _padSilence;             // rooted (poll thread): a controller button stops the speech (setting)
    private PicturePuzzle? _picturePuzzle;       // rooted (poll thread): Futaba's mural picture puzzles
    private Components.Navigation.DigitRowWatch? _digitRows;   // rooted (poll thread): the Chamber of Guilt's pedestal rows
    private NotifyWindow? _notifyWindow;         // rooted (poll thread)
    private NameEntry? _nameEntry;               // rooted (poll thread): "Sign your name"
    private DifficultySelect? _difficulty;       // rooted (poll thread): "Select the difficulty"
    private CutsceneDescriptions? _cutscenes;    // rooted (poll thread): the movies and key events described
    private Components.Describe.FieldMoments? _fieldMoments;   // rooted (poll thread): the field scripts' moments described
    private Components.Describe.SpecialHooks? _specialHooks;   // rooted (poll thread): the special grappling hooks described
    private AnimeSubtitles? _subtitles;          // rooted (poll thread): the anime movies' subtitles
    private OpeningContract? _openingContract;   // rooted (poll thread)
    private CampSystemMenu? _campSystemMenu;     // rooted (poll thread)
    private CampMenu? _campMenu;                 // rooted (poll thread)
    private CampStory? _campStory;               // rooted (poll thread)
    private CampTutorial? _campTutorial;         // rooted (poll thread)
    private CampItem? _campItem;                 // rooted (poll thread)
    private CampSkill? _campSkill;               // rooted (poll thread)
    private CampEquip? _campEquip;               // rooted (poll thread)
    private CampPersona? _campPersona;           // rooted (poll thread)
    private CampStats? _campStats;               // rooted (poll thread)
    private CampConfidant? _campConfidant;       // rooted (poll thread)
    private CampCalendar? _campCalendar;         // rooted (poll thread)
    private FieldMap? _fieldMap;                 // rooted (poll thread)
    private PhoneChat? _phoneChat;               // rooted (poll thread)
    private TextLog? _textLog;                   // rooted (poll thread): the game's text log (B in a talk)
    private PersonaSkillCursor? _personaSkillCursor;  // rooted (poll thread)
    private ShopMenu? _shopMenu;                 // rooted (poll thread)
    private PublicShop? _publicShop;             // rooted (poll thread)
    private CheckPrompt? _checkPrompt;           // rooted (poll thread)
    private SayuriPaintings? _sayuriPaintings;   // rooted (poll thread): Madarame's Sayuri puzzle, each painting described
    private Components.Navigation.FieldNavigator? _fieldNavigator;   // rooted (hotkey handlers)
    private Components.Navigation.WallTones? _wallTones;             // rooted (poll thread)
    private Components.Navigation.ZoneTracker? _zoneTracker;         // rooted (poll thread)
    private Components.Navigation.SpotSounds? _spotSounds;           // rooted (poll thread)
    private Components.Navigation.MovingCollision? _movingCollision; // rooted (poll thread): the pose of the Palace's moving collision
    private Components.Navigation.MementosTracker? _mementosTracker; // rooted (poll thread): the Mementos floor, explored pieces, pickups
    private Components.Navigation.CoverGuide? _coverGuide;           // rooted (poll thread): the jump from cover
    private Components.Navigation.GrappleGuide? _grappleGuide;       // rooted (poll thread): the grappling hook's prompt
    private Components.Navigation.SecurityLevel? _securityLevel;     // rooted (poll thread): the Palace's security level on Third Eye
    private Components.Navigation.ShadowsIgnore? _shadowsIgnore;     // rooted (poll thread): the hidden test switch "shadows_ignore"
    private Components.Navigation.MapCursor? _mapCursor;             // rooted (worker + keys): the map cursor (G)
    private Components.Navigation.MapScreen? _mapScreen;             // rooted (worker + keys): the cursor on the game's map screen (M)
    private Components.Navigation.WallBump? _wallBump;               // rooted (poll thread)
    private Components.Navigation.OpeningWinds? _openingWinds;       // rooted (poll thread)
    private Components.Navigation.ShadowLine? _shadowLine;           // rooted (poll thread)
    private Components.Navigation.ChaseLine? _chaseLine;             // rooted (poll thread): where a chased person stopped (the bandit)
    private ModMenu? _modMenu;                  // rooted (poll thread)
    private SetupWizard? _setupWizard;          // rooted (poll thread)

    public Mod(ModContext context)
    {
        _modLoader = context.ModLoader;
        _hooks = context.Hooks;
        _logger = context.Logger;
        _owner = context.Owner;
        _configuration = context.Configuration;
        _modConfig = context.ModConfig;

        Initialise(_logger, _configuration, _modLoader);

        // Catch managed exceptions that escape background threads before the CLR
        // terminates the process. AccessViolationException cannot be caught on .NET 9 —
        // those still kill the process silently; for everything else this at least
        // lands a stack trace in the Reloaded log. (P4G lesson.)
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            // LogError writes at once: the queued Log would lose the one crash line when the process dies (full review)
            var ex = e.ExceptionObject as Exception;
            LogError($"[CRASH] UnhandledException (terminating={e.IsTerminating}): {ex?.GetType().Name}: {ex?.Message}");
            if (ex?.StackTrace != null) LogError($"[CRASH] {ex.StackTrace}");
        };
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogError($"[CRASH] UnobservedTaskException: {e.Exception.GetType().Name}: {e.Exception.Message}");
            if (e.Exception.StackTrace != null) LogError($"[CRASH] {e.Exception.StackTrace}");
            e.SetObserved();
        };

        ModDir = _modLoader.GetDirectoryForModId(_modConfig.ModId);

        // THE GAME DATA the navigation reads (field placements, maps, name tables): extracted from the player's own CPKs by the
        // installer into the mod's GameData folder — nothing of the game is shipped (release prep, 2026-10-29). A folder set in
        // the mod's config wins (a full extraction on the developer's PC). In memory only: the config file is not written.
        // READY = its stamp says it is this game's (Native\GameDataFiles.Ready: a folder alone is not — an extraction cut short or
        // made old by a game update is extracted again; review, 2026-10-29).
        GameDataCustom = !string.IsNullOrWhiteSpace(_configuration.ExtractedDataRoot) && Directory.Exists(_configuration.ExtractedDataRoot);
        if (GameDataCustom)
            GameDataReady = Directory.Exists(Path.Combine(_configuration.ExtractedDataRoot, "BASE", "FIELD", "DATA"));
        else
        {
            _configuration.ExtractedDataRoot = Path.Combine(ModDir, Native.GameDataFiles.Folder);
            GameDataReady = Native.GameDataFiles.Ready(ModDir, Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "");
        }
        if (!GameDataReady) LogError("[GameData] the mod's game data is missing, incomplete or from before a game update: it is extracted again");
        else if (!GameDataCustom)
        {
            // an extraction an older installer gave up on leaves its GameData.tmp (a non-English game's, at EN.CPK): ready data
            // means no extraction runs now, so it is only taking room (review, 2026-12-11)
            string stale = Path.Combine(ModDir, Native.GameDataFiles.Folder) + ".tmp";
            try { if (Directory.Exists(stale)) { Directory.Delete(stale, recursive: true); Log("[GameData] removed an unfinished GameData.tmp"); } }
            catch (Exception ex) { LogError($"[GameData] could not remove GameData.tmp: {ex.Message}"); }
        }

        // The mod menu's saved settings, before any component reads one.
        ModSettings.Load();
        SoundSettings.Load();

        // The game's text language (all nine, 2026-12-10): before anything reads the game's data, text or tutorials. Its hidden test
        // switch (test_language) needs the settings above.
        try { Native.GameLanguageSetup.Initialise(_modLoader, _hooks, Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? ""); }
        catch (Exception ex) { LogError($"[Language] {ex.GetType().Name}: {ex.Message}"); }
        // the descriptions' table of that language (~1.4 MB) read now on a pool thread, not by the first line said - which can be a
        // scene cue inside SceneCues' lock (review, 2026-12-14). DescWords catches its own errors; Say never throws.
        System.Threading.Tasks.Task.Run(() => Components.Describe.DescWords.Say(""));
        // the tutorials of that language: our files handed to CriFs at its bind (Components\TutorialBinds)
        // (its own try: a missing CriFs interfaces assembly fails its compile, which would otherwise stop the whole start - review, 2026-12-11)
        try { Components.TutorialBinds.Initialise(_modLoader, ModDir); }
        catch (Exception ex) { LogError($"[Tutorials] {ex.GetType().Name}: {ex.Message}"); }
        // the player's keyboard (keys by place, 2026-12-10): before any key is read or named; its hidden test switch needs the settings
        try { Input.KeyLayout.Initialise(); }
        catch (Exception ex) { LogError($"[Keys] {ex.GetType().Name}: {ex.Message}"); }

        // 3D sound: the head first — every voice built after this makes its own Spatializer from it.
        Audio.NavAudio.LoadHrtf();
        Audio.BeaconVoice.Hrtf3D = Audio.NavAudio.Hrtf != null && ModSettings.GetBool(Audio.NavAudio.Hrtf3DKey, Defaults.Hrtf3D);

        // Speech through Prism (replaced Tolk, Haru 2026-10-29): prism.dll from the mod folder, the screen reader in use or, when
        // none runs and the setting allows, a Windows voice. A failure is logged and the mod keeps running, silent.
        Components.Voice.PrismOutput.Open(ModDir, ModSettings.GetBool(Defaults.WindowsVoiceKey, Defaults.WindowsVoice));
        Log($"[Speech] speaking through {Components.Voice.PrismOutput.Using ?? "nothing"}");
        // "Unseen Desire loaded" is said before the boot warning (BootScreens, LoadedLine), not here: here the game has no window yet

        Native.GameText.Initialise();   // the game's font table, before any hook needs it

        // p5rpc.lib: Sequencer + 2k flowscript builtins. Library mod, declared as a
        // dependency — if the controller is missing something is wrong with the install.
        var libController = _modLoader.GetController<IP5RLib>();
        if (libController != null && libController.TryGetTarget(out _p5rLib))
        {
            Log("[p5rpc.lib] IP5RLib controller acquired.");
            _sequenceTracker = new SequenceTracker(_p5rLib);

            // World navigation — flowscript builtins through one worker thread (Native\Flow.cs).
            try
            {
                Native.Flow.Initialise(_p5rLib.FlowCaller);
                Components.Navigation.WalkMap.BuildAside = true;   // a moving part's new pose built in the background (a key press waited on it)
                _fieldNavigator = new Components.Navigation.FieldNavigator();
                _wallTones = new Components.Navigation.WallTones();
                _zoneTracker = new Components.Navigation.ZoneTracker();
                _spotSounds = new Components.Navigation.SpotSounds();
                _movingCollision = new Components.Navigation.MovingCollision();
                _mementosTracker = new Components.Navigation.MementosTracker();
                _coverGuide = new Components.Navigation.CoverGuide();
                _grappleGuide = new Components.Navigation.GrappleGuide();
                _securityLevel = new Components.Navigation.SecurityLevel();
                _shadowsIgnore = new Components.Navigation.ShadowsIgnore();
                _mapCursor = new Components.Navigation.MapCursor();
                _mapScreen = new Components.Navigation.MapScreen();
                _wallBump = new Components.Navigation.WallBump();
                _openingWinds = new Components.Navigation.OpeningWinds();
                _shadowLine = new Components.Navigation.ShadowLine();
                _chaseLine = new Components.Navigation.ChaseLine();
                if (ModSettings.GetBool(Native.Camera.AlwaysNorthKey, Defaults.AlwaysCameraNorth)) Native.Camera.Hold(0);
                Native.Camera.Start();   // the player's own camera turns are spoken even when nothing else is listening
            }
            catch (Exception ex) { LogError($"[Nav] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        }
        else
        {
            LogError("[p5rpc.lib] Failed to acquire IP5RLib controller — Sequencer and flowscript features unavailable. Is the p5rpc.lib mod installed?");
        }

        // The mod menu (F1): a spoken settings menu. While it is open the game gets no keyboard and
        // no pad input (Input\InputBlock.cs).
        if (_hooks != null) Input.InputBlock.Install(_hooks);
        // the name box of the Asian games takes an input method's finished text only: the name picker types through it (RE §152)
        if (_hooks != null) { try { Input.ImeText.Install(_hooks); } catch (Exception ex) { LogError($"[ImeText] {ex.GetType().Name}: {ex.Message}"); } }
        if (_hooks != null) Input.SteamKeyboard.Install(_hooks);   // the name screen's own box, never Steam's unreadable keyboard
        // The mod's keys from a pad (Haru's map, 2026-10-26): the chords press the mod's own keys; the pad hook hides them.
        try { Input.PadKeys.Start(); }
        catch (Exception ex) { LogError($"[PadKeys] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _modMenu = new ModMenu(); }
        catch (Exception ex) { LogError($"[ModMenu] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _setupWizard = new SetupWizard(); }
        catch (Exception ex) { LogError($"[Setup] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        // a manual install's first start: the game data extracted from the player's game in the background
        try { GameDataSetup.StartIfMissing(); }
        catch (Exception ex) { LogError($"[GameData] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The dialogue reader. MessageDiag (the message-file-open probe) did its job —
        // it proved hooking works and decoded the BMD layout — and is retired.
        if (_hooks != null)
        {
            try { _dialogueReader = new DialogueReader(_hooks); }
            catch (Exception ex) { LogError($"[Dialogue] hook install FAILED: {ex.GetType().Name}: {ex.Message}"); }
        }

        // Choice-cursor watcher (read-only poll). Diagnostic pass: identifies which context
        // field tracks the highlighted option, then it can speak.
        try { _selectionCursor = new SelectionCursor(); }
        catch (Exception ex) { LogError($"[Cursor] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Title screen — first menu read through the task registry.
        try { _titleMenu = new TitleMenu(); }
        catch (Exception ex) { LogError($"[Title] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _configMenu = new ConfigMenu(); }
        catch (Exception ex) { LogError($"[Config] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _saveLoadMenu = new SaveLoadMenu(); }
        catch (Exception ex) { LogError($"[SaveLoad] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _keyConfigMenu = new KeyConfigMenu(); }
        catch (Exception ex) { LogError($"[KeyConfig] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _checkPrompt = new CheckPrompt(); }
        catch (Exception ex) { LogError($"[Check] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _sayuriPaintings = new SayuriPaintings(); }
        catch (Exception ex) { LogError($"[Sayuri] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _messagePanel = new MessagePanel(); }
        catch (Exception ex) { LogError($"[MsgPanel] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Boot → New Game → first control: the warning and logos, the Thieves Guild question, the
        // save-data sequencer's dialogs (voice language), the opening contract, the small camp menu.
        try { _bootScreens = new BootScreens(); }
        catch (Exception ex) { LogError($"[Boot] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _networkPrompt = new NetworkPrompt(); }
        catch (Exception ex) { LogError($"[Network] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _returnTitle = new ReturnTitlePrompt(); }
        catch (Exception ex) { LogError($"[ReturnTitle] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _eventPause = new EventPause(); }
        catch (Exception ex) { LogError($"[EventPause] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _padSilence = new PadSilence(); }
        catch (Exception ex) { LogError($"[PadSilence] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _picturePuzzle = new PicturePuzzle(); }
        catch (Exception ex) { LogError($"[PicturePuzzle] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _digitRows = new Components.Navigation.DigitRowWatch(); }
        catch (Exception ex) { LogError($"[DigitRows] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _notifyWindow = new NotifyWindow(); }
        catch (Exception ex) { LogError($"[Notify] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _cutscenes = new CutsceneDescriptions(); }
        catch (Exception ex) { LogError($"[Cutscene] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _fieldMoments = new Components.Describe.FieldMoments(); }
        catch (Exception ex) { LogError($"[FieldMoment] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _specialHooks = new Components.Describe.SpecialHooks(); }
        catch (Exception ex) { LogError($"[Hooks] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _subtitles = new AnimeSubtitles(); }
        catch (Exception ex) { LogError($"[Subtitles] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _difficulty = new DifficultySelect(); }
        catch (Exception ex) { LogError($"[Difficulty] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _nameEntry = new NameEntry(); }
        catch (Exception ex) { LogError($"[NameEntry] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _openingContract = new OpeningContract(); }
        catch (Exception ex) { LogError($"[Contract] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campSystemMenu = new CampSystemMenu(); }
        catch (Exception ex) { LogError($"[CampSystem] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The full camp menu: the command list, then each command's own screen.
        try { _campMenu = new CampMenu(); }
        catch (Exception ex) { LogError($"[Camp] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campStory = new CampStory(); }
        catch (Exception ex) { LogError($"[Story] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campTutorial = new CampTutorial(); }
        catch (Exception ex) { LogError($"[TutorialList] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campItem = new CampItem(); }
        catch (Exception ex) { LogError($"[Item] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campSkill = new CampSkill(); }
        catch (Exception ex) { LogError($"[Skill] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campEquip = new CampEquip(); }
        catch (Exception ex) { LogError($"[Equip] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campPersona = new CampPersona(); }
        catch (Exception ex) { LogError($"[Persona] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campStats = new CampStats(); }
        catch (Exception ex) { LogError($"[Stats] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campConfidant = new CampConfidant(); }
        catch (Exception ex) { LogError($"[Confidant] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The Confidant event: "I am thou…" and the tarot card (new, rank up, max).
        try { _confidantCard = new ConfidantCard(); }
        catch (Exception ex) { LogError($"[Coop] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // "…What should I do?" lists built by scripts (the library's books).
        try { _genericSelect = new GenericSelect(); }
        catch (Exception ex) { LogError($"[GenSel] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _jobListings = new JobListings(); }
        catch (Exception ex) { LogError($"[Jobs] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _itemSelect = new ItemSelect(); }
        catch (Exception ex) { LogError($"[ItemSel] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _dartsPartners = new DartsPartners(); }
        catch (Exception ex) { LogError($"[Darts] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _crossword = new Crossword(); }
        catch (Exception ex) { LogError($"[Crossword] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // the minigames' chime and tick join the mixer NOW, before any output runs (NavAudio: inputs only at construction);
        // built lazily they joined a live mixer from a poll thread, at the first — timing-critical — chime (review)
        try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Audio.MinigameCue).TypeHandle); }
        catch (Exception ex) { LogError($"[MinigameCue] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _darts = new Darts(); }
        catch (Exception ex) { LogError($"[Darts] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _dartsRankUp = new DartsRankUp(); }
        catch (Exception ex) { LogError($"[DartsRankUp] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _batting = new Batting(); }
        catch (Exception ex) { LogError($"[Batting] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _fishing = new Fishing(); }
        catch (Exception ex) { LogError($"[Fishing] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _retroGames = new RetroGames(); }
        catch (Exception ex) { LogError($"[RetroGames] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _friendSelect = new FriendSelect(); }
        catch (Exception ex) { LogError($"[Friends] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _moneyPanel = new MoneyPanel(); }
        catch (Exception ex) { LogError($"[Money] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _vintageShop = new VintageShop(); }
        catch (Exception ex) { LogError($"[Vintage] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _mementosShop = new MementosShop(); }
        catch (Exception ex) { LogError($"[Jose] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _requestBanner = new RequestBanner(); }
        catch (Exception ex) { LogError($"[Request] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campRequest = new CampRequest(); }
        catch (Exception ex) { LogError($"[Request] list start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _mementosCard = new MementosCard(); }
        catch (Exception ex) { LogError($"[MementosCard] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _everyoneAnswers = new EveryoneAnswers(); }
        catch (Exception ex) { LogError($"[EveryoneAnswers] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _activityLog = new ActivityLog(); }
        catch (Exception ex) { LogError($"[ActivityLog] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _phanSitePoll = new PhanSitePoll(); }
        catch (Exception ex) { LogError($"[PhanSitePoll] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _historyKeys = new HistoryKeys(); }
        catch (Exception ex) { LogError($"[History] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _dialoguePanel = new DialoguePanel(); }
        catch (Exception ex) { LogError($"[DialoguePanel] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _describeKeys = new Components.Describe.DescribeKeys(); }
        catch (Exception ex) { LogError($"[Describe] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _sceneTest = new SceneTest(); }
        catch (Exception ex) { LogError($"[SceneTest] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _battleTest = new BattleTest(); }
        catch (Exception ex) { LogError($"[BattleTest] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _modTutorial = new ModTutorial(); }
        catch (Exception ex) { LogError($"[ModTutorial] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _autoAdvance = new AutoAdvance(); }
        catch (Exception ex) { LogError($"[Auto] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _bookMenu = new BookMenu(); }
        catch (Exception ex) { LogError($"[Book] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _denMusic = new DenMusic(); }
        catch (Exception ex) { LogError($"[DenMusic] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _denMovies = new DenMovies(); }
        catch (Exception ex) { LogError($"[DenMovies] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _denGallery = new DenGallery(); }
        catch (Exception ex) { LogError($"[DenGallery] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _denAwards = new DenAwards(); }
        catch (Exception ex) { LogError($"[DenAwards] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _tycoon = new Tycoon(); }
        catch (Exception ex) { LogError($"[Tycoon] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _denPalaceMaker = new DenPalaceMaker(); }
        catch (Exception ex) { LogError($"[PalaceMaker] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Social stats star after a stat rises; the day change + date / time / weather (the period key).
        try { _statUpPanel = new StatUpPanel(); }
        catch (Exception ex) { LogError($"[StatUp] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The station map's scanner: city / hangout spots and routes as presses (Haru, 2026-12-05).
        try { _namePicker = new NamePicker(); }
        catch (Exception ex) { LogError($"[NamePicker] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _tutorialPrompts = new Components.Battle.TutorialPrompts(); }
        catch (Exception ex) { LogError($"[TutorialPrompts] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _stillHidden = new Components.Navigation.StillHidden(); }
        catch (Exception ex) { LogError($"[StillHidden] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _updateNotice = new UpdateNotice(); }
        catch (Exception ex) { LogError($"[Update] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _railScanner = new Components.Navigation.RailScanner(); }
        catch (Exception ex) { LogError($"[RailScanner] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Tool crafting at the attic work desk, and the "GET!!" panel after it (and field pickups).
        try { _craftMenu = new CraftMenu(); }
        catch (Exception ex) { LogError($"[Craft] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _itemGetPanel = new ItemGetPanel(); }
        catch (Exception ex) { LogError($"[ItemGet] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The Assist menu (Alt in the field): its buttons with the player's own keys, and its pages.
        try { _assistMenu = new AssistMenu(); }
        catch (Exception ex) { LogError($"[Assist] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The hideout's menu (calling card, meeting, Palace) and a Palace safe room's.
        try { _hideoutMenu = new HideoutMenu(); }
        catch (Exception ex) { LogError($"[Hideout] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The Velvet Room: Igor's menus + explanations; fusion pickers, preview, inheritance, search, compendium.
        try { _velvetMenus = new VelvetMenus(); }
        catch (Exception ex) { LogError($"[Velvet] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _fusionScreens = new FusionScreens(); }
        catch (Exception ex) { LogError($"[Fusion] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        // The Persona status page on I J K L wherever it shows outside battle (camp, Velvet Room, skill cards).
        try { _statusPagePanel = new StatusPagePanel(); }
        catch (Exception ex) { LogError($"[StatusPagePanel] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The twins' Challenge Battles: modes, level, rewards, score bonuses, rounds.
        try { _challengeBattle = new ChallengeBattle(); }
        catch (Exception ex) { LogError($"[Challenge] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The Infiltration Log on leaving a Palace.
        try { _infiltrationLog = new InfiltrationLog(); }
        catch (Exception ex) { LogError($"[InfiltrationLog] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Thief Assist, the Palace quick menu.
        try { _thiefAssist = new ThiefAssist(); }
        catch (Exception ex) { LogError($"[ThiefAssist] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // A vault's PIN pad (Kaneshiro's Palace): the key under the cursor, the digits entered.
        try { _passcodePad = new PasscodePad(); }
        catch (Exception ex) { LogError($"[PasscodePad] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Kaneshiro's vault switches: which way a ring's opening turned to ("Open: left.").
        try { _vaultSwitches = new VaultSwitches(); }
        catch (Exception ex) { LogError($"[VaultSwitches] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // After a battle: a Persona joins with the stock full — the list, its details, the release question.
        try { _personaStockFull = new PersonaStockFull(); }
        catch (Exception ex) { LogError($"[StockFull] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // BATTLE stage 1 (BATTLE_STAGE1_PLAN): the command screen, the skill list, what happened.
        try { _battleCommand = new Components.Battle.BattleCommand(); }
        catch (Exception ex) { LogError($"[BattleCommand] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _battleKeys = new Components.Battle.BattleKeys(); }
        catch (Exception ex) { LogError($"[BattleKeys] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _keyHelp = new Components.KeyHelp(); }
        catch (Exception ex) { LogError($"[KeyHelp] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _battleSkills = new Components.Battle.BattleSkills(); }
        catch (Exception ex) { LogError($"[BattleSkills] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _battleFeed = new Components.Battle.BattleFeed(); }
        catch (Exception ex) { LogError($"[BattleFeed] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        // The enemy / Persona panels with the IJKL cursor (battle keys).
        try { _battlePanels = new Components.Battle.BattlePanels(); }
        catch (Exception ex) { LogError($"[BattlePanels] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        // The party on demand: O whose turn, ; ' each member (battle and the Metaverse).
        try { _battleParty = new Components.Battle.BattleParty(); }
        catch (Exception ex) { LogError($"[BattleParty] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _challengeResult = new Components.Battle.ChallengeResult(); }
        catch (Exception ex) { LogError($"[ChallengeResult] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _specialOrder = new Components.Battle.SpecialOrder(); }
        catch (Exception ex) { LogError($"[SpecialOrder] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _battleGoals = new Components.Battle.BattleGoals(); }
        catch (Exception ex) { LogError($"[BattleGoals] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _countdownTicks = new Components.CountdownTicks(); }
        catch (Exception ex) { LogError($"[Countdown] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _chaseWatch = new Components.Navigation.ChaseWatch(); }
        catch (Exception ex) { LogError($"[Chase] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _battleStrip = new Components.Battle.BattleStrip(); }
        catch (Exception ex) { LogError($"[BattleStrip] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { _personaLevelUp = new PersonaLevelUp(); }
        catch (Exception ex) { LogError($"[PersonaLevelUp] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _battleHoldUp = new Components.Battle.BattleHoldUp(); }
        catch (Exception ex) { LogError($"[BattleHoldUp] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _battleResults = new Components.Battle.BattleResults(); }
        catch (Exception ex) { LogError($"[BattleResults] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _battleItems = new Components.Battle.BattleItems(); }
        catch (Exception ex) { LogError($"[BattleItems] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _battleOrder = new Components.Battle.BattleOrder(); }
        catch (Exception ex) { LogError($"[BattleOrder] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _battleStart = new Components.Battle.BattleStart(); }
        catch (Exception ex) { LogError($"[BattleStart] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // The 300 ms same-line guard works in battles only (P4G lesson) — "in battle" = Native\BattleState.
        Speech.InBattle = () => Native.BattleState.InBattle;

        try { _dayChange = new DayChange(); }
        catch (Exception ex) { LogError($"[Day] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _campCalendar = new CampCalendar(); }
        catch (Exception ex) { LogError($"[Calendar] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Field screens: the fast-travel map (RB / M) and its rail map.
        try { _fieldMap = new FieldMap(_hooks); }
        catch (Exception ex) { LogError($"[Map] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _phoneChat = new PhoneChat(); }
        catch (Exception ex) { LogError($"[Phone] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _textLog = new TextLog(); }
        catch (Exception ex) { LogError($"[TextLog] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        try { _personaSkillCursor = new PersonaSkillCursor(); }
        catch (Exception ex) { LogError($"[SkillCursor] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Shops: Takemi's clinic and the Airsoft shop share one engine (fcl_shop_base).
        try { _shopMenu = new ShopMenu(); }
        catch (Exception ex) { LogError($"[Shop] start FAILED: {ex.GetType().Name}: {ex.Message}"); }

        // Town shops, vending machines, Big Bang Burger…: their own engine (FCL_PUBLIC_SHOP_LIST).
        try { _publicShop = new PublicShop(); }
        catch (Exception ex) { LogError($"[PublicShop] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
    }

    #region For Exports, Serialization etc.

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    public Mod()
    {
    }
#pragma warning restore CS8618

    #endregion

    #region Standard Overrides

    public override void ConfigurationUpdated(Config configuration)
    {
        _configuration = configuration;
        _logger.WriteLine($"[{_modConfig.ModId}] Config Updated: Applying");
    }

    #endregion
}
