using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// THE BATTLE KEYS (Haru, 2026-10-19: "the battle here is not a ring menu like p4, so … make the mod speak the keys in the
/// first battle only, then say f2 to repeat the help in battles"; "make it the commands you can use in the battle"). After
/// the FIRST turn line of the first battle the mod ever hears ("Joker's turn. Sacrificial Pyrekeeper, 100 percent."), it
/// queues the command screen's commands with the player's own keys (KeyBindings, the Key Configuration's battle actions);
/// F2 says them again in any battle. Heard once on this computer (<see cref="HeardKey"/> in mod_settings.json, not the
/// menu-descriptions setting).
/// The commands = the six the game's command screen always shows: ATTACK, PERSONA, GUN, ITEM, GUARD and RUSH (the prologue's
/// first battle, live 2026-10-19 — its screen draws exactly these, and Q / S there do nothing), then choosing a target.
/// Analyze, Order, Baton Pass, Showtime and the others come with their battles: not said until the game's own sign of them
/// is read (the battle-fixes session).
/// F2 ON EACH SCREEN (Haru, 2026-12-06: "when you open a persona panel, you guard, you hold a shadow, you open the skill menu they read the
/// same and that's wrong"): the screen's own key bar, as the game draws it (screenshots 3139 - 3147 of Haru's Berith fight: the skill list
/// N Persona Stats, C Back, Space Confirm, Q / E Change Persona; Persona Stats Ctrl Background, N Skills, C Back, Space Persona Change; the
/// Guard box Space Yes, C No; Order C Back, Space Confirm; Analyze C Close; the item list C Back, Space Confirm; the gun C Back, Space Fire;
/// Intel N Persona Stats, A D Target, C Back; a skill's target Q Analyze, C Back, Space Confirm), each with the player's own keys, and the
/// mod's rows where it has them. Change Persona only on Joker's turn (only he can). The Hold Up's three buttons from its own work (BattleHoldUp).
/// A screen not written here says Confirm and Back.
/// </summary>
internal sealed class BattleKeys
{
    internal const string HeardKey = "battle_keys_heard";
    // the Key Configuration's battle actions (frida\keycfg_capture.txt; the keys live: Space, E, W, R, C, Tab, A / D)
    private const int Attack = 66, Persona = 68, Gun = 61, Item = 69, Guard = 67, Rush = 74, TargetLeft = 63, TargetRight = 64;
    private const int Menu = 2, Details = 3, PageLeft = 16, PageRight = 17, Background = 49, Analyze = 70;

    internal BattleKeys()
    {
        Hotkeys.Register("battle keys", Hotkeys.VkF2, Speak, battle: true);
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.BattleKeys" }.Start();
    }

    private void Run()
    {
        long seen = Volatile.Read(ref BattleText.TurnSaidAt);
        while (!ModSettings.GetBool(HeardKey, false))
        {
            Thread.Sleep(200);
            try
            {
                long said = Volatile.Read(ref BattleText.TurnSaidAt);
                if (said == seen || !BattleState.InBattle) { seen = said; continue; }
                ModSettings.SetBool(HeardKey, true);
                Speech.SayEventAsync(Line(again: true));   // behind the turn line, never cutting it
                Log("[BattleKeys] the first battle's keys said");
            }
            catch (Exception ex) { LogError($"[BattleKeys] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(5000); }
        }
    }

    private static void Speak()
    {
        try { Speech.SayAsync(ScreenLine()); }
        catch (Exception ex) { LogError($"[BattleKeys] F2 failed: {ex.GetType().Name}: {ex.Message}"); Speech.SayAsync(Line(again: false)); }
    }

    private static string K(int action, string fallback) => KeyBindings.Keys(action) ?? fallback;
    private static string Pair(int a, int b, string fa, string fb) => $"{K(a, fa)}{ModWords.Get("nav.fn.and", " and ")}{K(b, fb)}";
    private static string Back => ModWords.Fill("bat.keys.back", "Back, {s1}.", ("s1", K(KeyBindings.Cancel, "Cancel")));
    private static string Confirm(string? label = null) => ModWords.Fill("bat.keys.labelled", "{s1}, {s2}.", ("s1", label ?? ModWords.Get("bat.keys.confirm", "Confirm")),
        ("s2", K(KeyBindings.Confirm, "Confirm")));
    private static string Targets => Pair(TargetLeft, TargetRight, "Select Target Left", "Select Target Right");
    // the mod's rows (BattlePanels): the right stick on a pad, I J K L on the keyboard
    private static string Rows => KeyBindings.PadInUse
        ? PadWords.Say(ModWords.Get("bat.keys.rows_pad", "The right stick up and down moves between its rows, left and right reads a row item by item."))
        : Input.KeyLayout.Say(ModWords.Get("bat.keys.rows_keys", "<I> and <K> move between its rows, <J> and <L> read a row item by item."));

    /// <summary>F2: the keys of the battle screen up now - the command screen's full line, or that screen's own bar.</summary>
    internal static string ScreenLine()
    {
        if (BattleHoldUp.ButtonsUp)
            return ModWords.Fill("bat.keys.holdup", "Hold Up. All-Out Attack, {s1}. Talk, {s2}. Break Formation, {s3}. The other enemies, {s4}.",
                ("s1", K(Menu, "Menu")), ("s2", K(KeyBindings.Confirm, "Confirm")), ("s3", K(KeyBindings.Cancel, "Cancel")), ("s4", Targets));
        if (BattleState.EnemyPanel() != null)
            return ModWords.Fill("bat.keys.enemy", "Enemy info. {s1} The other enemies, {s2}. Close, {s3}.", ("s1", Rows), ("s2", Targets), ("s3", K(KeyBindings.Cancel, "Cancel")));
        nint gui = BattleState.Gui(BattleState.Package);
        int phase = BattleState.CommandPhase(gui).Phase;
        bool joker = BattleState.Actor(gui) is { IsEnemy: false, Id: 1 };
        return phase switch
        {
            BattleState.PhaseSkillList => ModWords.Fill("bat.keys.skills", "Persona. Choose a skill, then {s1} {s2} Persona Stats, {s3}.", ("s1", Confirm()), ("s2", Back), ("s3", K(Details, "Details")))
                                          + (joker ? ModWords.Fill("bat.keys.change", " Change Persona, {s1}.", ("s1", Pair(PageLeft, PageRight, "Page Left", "Page Right"))) : ""),
            BattleState.PhaseStatusPage => ModWords.Fill("bat.keys.stats", "Persona Stats. {s1} Background, {s2}. Skills, {s3}. {s4}", ("s1", Rows), ("s2", K(Background, "Background")),
                                               ("s3", K(Details, "Details")), ("s4", Back))
                                           + (joker ? ModWords.Fill("bat.keys.stats_joker", " {s1} The previous and next Persona, {s2}.",
                                               ("s1", Confirm(ModWords.Get("bat.keys.persona_change", "Persona Change"))), ("s2", Pair(PageLeft, PageRight, "Page Left", "Page Right"))) : ""),
            BattleState.PhaseGuard => ModWords.Fill("bat.keys.guard", "Guard? Yes, {s1}. No, {s2}.", ("s1", K(KeyBindings.Confirm, "Confirm")), ("s2", K(KeyBindings.Cancel, "Cancel"))),
            BattleState.PhaseSwapConfirm => ModWords.Fill("bat.keys.swap", "Switch out? Yes, {s1}. No, {s2}.", ("s1", K(KeyBindings.Confirm, "Confirm")), ("s2", K(KeyBindings.Cancel, "Cancel"))),
            BattleState.PhaseOrder => ModWords.Fill("bat.keys.order", "Order. Choose with up and down, then {s1} {s2}", ("s1", Confirm()), ("s2", Back)),
            BattleState.PhaseItemList => ModWords.Fill("bat.keys.items", "Items. Choose an item, then {s1} {s2}", ("s1", Confirm()), ("s2", Back)),
            BattleState.PhaseTarget or BattleState.PhaseListToTarget or BattleState.PhaseShowtimeTarget
                => ModWords.Fill("bat.keys.target", "Choose a target with {s1}, then {s2} {s3} Analyze, {s4}. {s5}", ("s1", Targets), ("s2", Confirm()), ("s3", Back),
                       ("s4", K(Analyze, "Analyze")), ("s5", Rows)),
            BattleState.PhaseGunAim => ModWords.Fill("bat.keys.gun", "Gun. Choose a target with {s1}, then {s2} {s3}", ("s1", Targets),
                                           ("s2", Confirm(ModWords.Get("bat.keys.fire", "Fire"))), ("s3", Back)),
            BattleState.PhaseIntel => ModWords.Fill("bat.keys.intel", "Battle Intel. {s1} move between everyone. Persona Stats, {s2}. {s3}", ("s1", Targets), ("s2", K(Details, "Details")), ("s3", Back)),
            BattleState.PhaseBaton or BattleState.PhaseBatonOpening => ModWords.Fill("bat.keys.baton", "Baton Pass. Choose who gets it with {s1}, then {s2} {s3}", ("s1", Targets), ("s2", Confirm()), ("s3", Back)),
            BattleState.PhaseTactics or BattleState.PhaseSwapOut or BattleState.PhaseSwapIn => $"{Confirm()} {Back}",
            _ => Line(again: false),
        };
    }

    /// <summary>"Battle keys. Attack, Space. Persona, E. … F2 says this again in battle."</summary>
    internal static string Line(bool again)
    {
        string Key(int action, string fallback) => KeyBindings.Keys(action) ?? fallback;
        string line = ModWords.Fill("bat.keys.line", "Battle keys. Attack, {s1}. Persona, {s2}. Gun, {s3}. Item, {s4}. Guard, {s5}. Rush, {s6}. Choose a target with {s7} and {s8}; {s9} confirms, {s10} goes back.",
                    ("s1", Key(Attack, "Melee Attack")), ("s2", Key(Persona, "Skill")), ("s3", Key(Gun, "Aim Gun")), ("s4", Key(Item, "Items")), ("s5", Key(Guard, "Guard")),
                    ("s6", Key(Rush, "Rush")), ("s7", Key(TargetLeft, "Select Target Left")), ("s8", Key(TargetRight, "Select Target Right")),
                    ("s9", Key(KeyBindings.Confirm, "Confirm")), ("s10", Key(KeyBindings.Cancel, "Cancel")));
        // the party's keys (Haru, 2026-12-06); Futaba's only once she has joined (spoiler rule)
        bool pad = KeyBindings.PadInUse, oracle = Party.Joined(8);
        string navigator = Party.BattleName(8) ?? "Oracle";
        line += pad
            ? PadWords.Say(ModWords.Fill("bat.keys.party_pad", " Party: hold LT and press the d-pad, right, down, left or up, for each member{s1}; LT and X or B choose what they tell you.",
                ("s1", oracle ? ModWords.Fill("bat.keys.oracle_pad", ", A for {s1}'s SP", ("s1", navigator)) : "")))
            : Input.KeyLayout.Say(ModWords.Fill("bat.keys.party_keys", " Party: 1 to 4 for each member{s1}; <semicolon> and <apostrophe> choose what they tell you.",
                ("s1", oracle ? ModWords.Fill("bat.keys.oracle_keys", ", 5 for {s1}'s SP", ("s1", navigator)) : "")));
        // the repeat key of the device in use: F2, or both stick clicks on a pad (PadKeys)
        return again ? line + (pad ? ModWords.Get("bat.keys.again_pad", " Both stick clicks say this again in battle.") : ModWords.Get("bat.keys.again_keys", " F2 says this again in battle.")) : line;
    }
}
