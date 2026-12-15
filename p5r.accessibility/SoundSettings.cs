namespace p5r.accessibility;

/// <summary>Every sound the mod makes, one entry per row of the mod menu's Sounds section.</summary>
internal enum ModSound { BeaconRealWorld, BeaconMetaverse, ThirdEye, TurnCue, Arrival, Category, Item, Walls, Door, Shadow, TreasureDemon, ShadowLine, AmbushPrompt, Loot, Npc, Action, Bump, MapCursor, ListEnd, MinigameTone, MinigameCue, MinigameMiss, GrapplePrompt, Stairs, WayOut, Hazard, Opening, Countdown, MenuSounds, ChaseLost, CursorYou }

/// <summary>
/// The player's volume and on / off for each <see cref="ModSound"/>, set in the mod menu and saved in
/// <see cref="ModSettings"/>. The sounds read <see cref="Gain"/> each time they play (or every audio
/// tick), so a change is heard at once. Effective loudness = the gain each sound was tuned to (a
/// constant at its call site) × this; 100 % = that tuned loudness.
///
/// The WALLS' on / off is not here: it is Shift + period's state (<c>WallTones.Enabled</c>, this session),
/// and whether walls start on is the Sound settings row "Always turn on wall sounds" (Haru, 2026-09-27).
/// </summary>
internal static class SoundSettings
{
    internal sealed record Info(string Key, Func<string> SaidName, Func<string> SaidDesc)
    {
        /// <summary>The name and description in the game's language (read when asked: this table is built before the language is known).</summary>
        public string Name => SaidName();
        public string Desc => SaidDesc();
    }

    internal static readonly Info[] All =
    {
        new("beacon_real", () => Components.ModWords.Get("sound.beacon_real", "Beacon, real world"), () => Components.ModWords.Get("sound.beacon_real.desc", "The beacon that leads you along a route, in the real world.")),
        new("beacon_metaverse", () => Components.ModWords.Get("sound.beacon_metaverse", "Beacon, Metaverse"), () => Components.ModWords.Get("sound.beacon_metaverse.desc", "The beacon that leads you along a route, in the Metaverse.")),
        new("third_eye", () => Components.ModWords.Get("sound.third_eye", "Third Eye tone"), () => Components.ModWords.Get("sound.third_eye.desc", "The steady tone from the next turn while you hold the Third Eye.")),
        new("turn_cue", () => Components.ModWords.Get("sound.turn_cue", "Turn cue"), () => Components.ModWords.Get("sound.turn_cue.desc", "The switch sound when you pass a turn while holding the Third Eye.")),
        new("arrival", () => Components.ModWords.Get("sound.arrival", "Arrival sound"), () => Components.ModWords.Get("sound.arrival.desc", "The sound when you reach the place you were guided or walked to.")),
        new("category", () => Components.ModWords.Get("sound.category", "Category sound"), () => Components.ModWords.Get("sound.category.desc", "The flip when you change category in the scanner, or section in this menu.")),
        new("item", () => Components.ModWords.Get("sound.item", "Item sound"), () => Components.ModWords.Get("sound.item.desc", "The tick when you move to another entry in the scanner, or row in this menu.")),
        new("walls", () => Components.ModWords.Get("sound.walls", "Wall sounds"), () => Components.ModWords.Get("sound.walls.desc", "The four wall sounds around you. On and off here is the same as Shift and <period>, for this session.")),
        new("door", () => Components.ModWords.Get("sound.door", "Door sound"), () => Components.ModWords.Get("sound.door.desc", "The sound of a door or a way through, heard with the wall sounds.")),
        new("shadow", () => Components.ModWords.Get("sound.shadow", "Shadow sound"), () => Components.ModWords.Get("sound.shadow.desc", "A Shadow, from where it is: when you select it in the Shadows list, and every Shadow near you while you hold the Third Eye.")),
        new("treasure_demon", () => Components.ModWords.Get("sound.treasure_demon", "Treasure Demon sound"), () => Components.ModWords.Get("sound.treasure_demon.desc", "The same for a Treasure Demon, the rare golden Shadow.")),
        new("shadow_line", () => Components.ModWords.Get("sound.shadow_line", "Shadow in line sound"), () => Components.ModWords.Get("sound.shadow_line.desc", "Ticks from a Shadow while it stands straight north, east, south or west of you with no wall between you, faster as it nears: within 15 meters in a Palace, 40 in Mementos.")),
        new("ambush_prompt", () => Components.ModWords.Get("sound.ambush_prompt", "Ambush prompt sound"), () => Components.ModWords.Get("sound.ambush_prompt.desc", "A bright double chime when the game offers an ambush on a Shadow: press now to strike first.")),
        new("treasure", () => Components.ModWords.Get("sound.treasure", "Treasure sound"), () => Components.ModWords.Get("sound.treasure.desc", "Something to steal in a Palace, from where it is: when you select it in the Treasures list, and every one near you while you hold the Third Eye.")),
        new("npc", () => Components.ModWords.Get("sound.npc", "NPC sound"), () => Components.ModWords.Get("sound.npc.desc", "A person near you, from where they are, while you walk: the people within 20 meters take turns. Quiet while you hold the Third Eye. Off here turns it off.")),
        new("action", () => Components.ModWords.Get("sound.action", "Action sound"), () => Components.ModWords.Get("sound.action.desc", "In a Palace, a climb, a jump or any other action you can walk to, from where it is: the ones within 20 meters take turns, while you walk and while you hold the Third Eye. Off here turns it off.")),
        new("bump", () => Components.ModWords.Get("sound.bump", "Bump sound"), () => Components.ModWords.Get("sound.bump.desc", "When you walk into a wall, or anything that stops you, the bump sound from the way you pushed.")),
        new("map_cursor", () => Components.ModWords.Get("sound.map_cursor", "Map cursor sound"), () => Components.ModWords.Get("sound.map_cursor.desc", "The tick of the map cursor (<G>) at each step, higher when it is higher up than where you stand: north up, under you, as you hear from the cursor. And its sound when it opens and closes. Its bump is the bump sound.")),
        new("list_end", () => Components.ModWords.Get("sound.list_end", "End of list sound"), () => Components.ModWords.Get("sound.list_end.desc", "When you press past the end of a list: the scanner's entries, the battle panels' <I> <J> <K> <L>.")),
        new("minigame_tone", () => Components.ModWords.Get("sound.minigame_tone", "Minigame aim tone"), () => Components.ModWords.Get("sound.minigame_tone.desc", "In darts while you hold the aim, in batting for the bat's angle, in fishing for the cast's length and the reel's needle: a tone that rises the farther you are from the right spot, and turns steady when you are on it.")),
        new("minigame_cue", () => Components.ModWords.Get("sound.minigame_cue", "Minigame cue"), () => Components.ModWords.Get("sound.minigame_cue.desc", "A short chime early enough that pressing when you hear it lands on time: the batting swing, the fishing cast, the golf bar of the retro games; and the fishing bite. With it, the soft tick when the fishing arrow points at a fish.")),
        new("minigame_miss", () => Components.ModWords.Get("sound.minigame_miss", "Minigame miss sound"), () => Components.ModWords.Get("sound.minigame_miss.desc", "In the retro games on the console: a low buzz when a wrong key sends a command or a memory row back to its start, when the time runs out, and when a golf shot misses.")),
        new("grapple_prompt", () => Components.ModWords.Get("sound.grapple_prompt", "Grapple prompt sound"), () => Components.ModWords.Get("sound.grapple_prompt.desc", "The ambush prompt's chime when the game offers the grappling hook: press its key now to swing.")),
        new("stairs", () => Components.ModWords.Get("sound.stairs", "Stairs sound"), () => Components.ModWords.Get("sound.stairs.desc", "Stairs, three rising steps for up and three falling for down: from where they are while you walk near them on their floor, when you select them in the scanner, and as you start up or down a flight.")),
        new("way_out", () => Components.ModWords.Get("sound.way_out", "Way out sound"), () => Components.ModWords.Get("sound.way_out.desc", "A way out of the room when you select it in the This room list, from where it is: higher when it leads to the unexplored.")),
        new("hazard", () => Components.ModWords.Get("sound.hazard", "Hazard sound"), () => Components.ModWords.Get("sound.hazard.desc", "In a Palace, while you hold the Third Eye, each hazard near you sounds from its nearest point: one sound for a hazard you can get past, a lower one for a hazard you cannot. Also once when you select it in the Hazards list.")),
        new("opening", () => Components.ModWords.Get("sound.opening", "Opening sound"), () => Components.ModWords.Get("sound.opening.desc", "A wind when a wall you were walking along ends in a way through, from that side: a whoosh for a way left or right, a whistle for a way ahead, or lower for a way behind. On foot everywhere and in the Mementos car; a hazard that blocks the way counts as a wall once the game has shown it.")),
        new("countdown", () => Components.ModWords.Get("sound.countdown", "Countdown ticks"), () => Components.ModWords.Get("sound.countdown.desc", "In the last five seconds of a countdown the game shows on screen, a tick each second, each one higher than the one before.")),
        new("menu_sounds", () => Components.ModWords.Get("sound.menu_sounds", "Mod menu sounds"), () => Components.ModWords.Get("sound.menu_sounds.desc", "This menu's own sounds: a paper swish and chain links when it opens and closes, a page turn when you go into a section and another when you go back out, a card flick when you change a choice, higher to the right and lower to the left, a paper snip when you turn something on or off.")),
        new("chase_lost", () => Components.ModWords.Get("sound.chase_lost", "Lost you sound"), () => Components.ModWords.Get("sound.chase_lost.desc", "A rattle of chains falling free when the Shadows that found you give up: none is after you any more.")),
        new("cursor_you", () => Components.ModWords.Get("sound.cursor_you", "You in the map cursor"), () => Components.ModWords.Get("sound.cursor_you.desc", "While the map cursor is open, two knocks on wood from where you stand, heard from the cursor, so you always know where you are.")),
    };

    private static readonly int[] _volume = new int[All.Length];
    private static readonly bool[] _on = new bool[All.Length];

    internal static void Load()
    {
        for (int i = 0; i < All.Length; i++)
        {
            _volume[i] = Math.Clamp(ModSettings.GetInt("vol_" + All[i].Key, Defaults.Volume), 0, 200);
            _on[i] = ModSettings.GetBool("on_" + All[i].Key, Defaults.SoundOn);
        }
    }

    /// <summary>The multiplier a sound plays at: 0 when turned off, 1 at 100 %.</summary>
    internal static float Gain(ModSound s) => (s == ModSound.Walls || _on[(int)s]) ? _volume[(int)s] / 100f : 0f;

    internal static int Volume(ModSound s) => _volume[(int)s];
    internal static void SetVolume(ModSound s, int percent)
    {
        _volume[(int)s] = Math.Clamp(percent, 0, 200);
        ModSettings.SetInt("vol_" + All[(int)s].Key, _volume[(int)s]);
    }

    internal static bool On(ModSound s) => _on[(int)s];
    internal static void SetOn(ModSound s, bool on)
    {
        _on[(int)s] = on;
        ModSettings.SetBool("on_" + All[(int)s].Key, on);
    }
}
