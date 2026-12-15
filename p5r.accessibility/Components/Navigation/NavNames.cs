namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE MOD'S OWN NAMES FOR WHAT THE SCANNER LISTS, in the game's language (plan database\plans\2026-12-12-mod-words.md): "Door",
/// "Chest", "Stairs up", the Palace map's legend ... are the mod's English, and the code COMPARES them (an entry's name is also what
/// the auto walk matches, what "where next" looks for) - so they stay English inside and are translated only when SAID
/// (<see cref="Say"/>, from FieldNavigator.Label). A name the game gave (a check prompt, a place) is not in the list: said as it is.
/// The terms are the game's own where it has one (Will Seed = graine de convoitise, イシ; Mementos = Mémento; Safe Room = Abri).
/// </summary>
internal static class NavNames
{
    // built once per language (Haru's game keeps one; a test switches): the words are read when the list is first needed
    private static readonly PerLanguage<Words> Current = new(() => { string lang = Native.GameLanguage.Code; return new Words(Build(lang, ModWords.For(lang)), lang, ModWords.For(lang)); });

    private sealed record Words(Dictionary<string, string> Map, string Lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> Table);

    /// <summary>The name as said: a whole name of the list, else its first part before ", " ("Hiding spot, face east"), else as it is.</summary>
    internal static string Say(string name) => Say(name, Current.Value);

    /// <summary>The same in <paramref name="lang"/> from <paramref name="table"/> (the tests).</summary>
    internal static string Say(string name, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
        => Say(name, new Words(Build(lang, table), lang, table));

    private static string Say(string name, Words w)
    {
        if (name.Length == 0) return name;
        if (w.Map.TryGetValue(name, out var said)) return said;
        int cut = name.IndexOf(", ", StringComparison.Ordinal);
        return cut > 0 ? Part(w, name[..cut]) + SayTail(name[cut..], w) : Part(w, name);
    }

    /// <summary>A name's tail after its head (", Savage", ", face east"), each part said; "" stays "".</summary>
    internal static string SayTail(string tail) => SayTail(tail, Current.Value);

    internal static string SayTail(string tail, string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
        => SayTail(tail, new Words(Build(lang, table), lang, table));

    private static string SayTail(string tail, Words w)
        => !tail.StartsWith(", ", StringComparison.Ordinal) ? tail : ", " + string.Join(", ", tail[2..].Split(", ").Select(p => Part(w, p)));

    private const string DoorTo = "Door to ", Face = "face ", By = "by ";   // FieldTargets.DoorTo; a hiding spot's facing (FieldNavigator); a bookmark's "by" (its thing already said)

    private static string Part(Words w, string part)
        => w.Map.TryGetValue(part, out var said) ? said
         : part.StartsWith(DoorTo, StringComparison.Ordinal) ? ModWords.Fill("nav.name.door_to", "Door to {s1}", w.Lang, w.Table, ("s1", part[DoorTo.Length..]))
         : part.StartsWith(Face, StringComparison.Ordinal) ? ModWords.Fill("nav.name.face", "face {s1}", w.Lang, w.Table, ("s1", part[Face.Length..]))
         : part.StartsWith(By, StringComparison.Ordinal) ? ModWords.Fill("nav.name.by", "by {s1}", w.Lang, w.Table, ("s1", Part(w, part[By.Length..])))   // a thing still in English (a Mementos pickup) said too (review)
         : part;

    private static Dictionary<string, string> Build(string lang, Dictionary<(string Key, string Lang), (string Fp, string Text)> table)
    {
        return new(StringComparer.Ordinal)
        {
            ["Door"] = ModWords.Get("nav.name.door", "Door", lang, table),
            ["Bookmark"] = ModWords.Get("nav.name.bookmark", "Bookmark", lang, table),   // the player's own (MapCursor, MapScreen): "Bookmark, by Chest"
            // the objects nearby (navmesh\palace_objects.txt, the English game's names: said in the language, Haru's Japanese listen 2026-12-13)
            ["Barrel"] = ModWords.Get("nav.obj.barrel", "Barrel", lang, table),
            ["Bed"] = ModWords.Get("nav.obj.bed", "Bed", lang, table),
            ["Bench"] = ModWords.Get("nav.obj.bench", "Bench", lang, table),
            ["Bookshelf"] = ModWords.Get("nav.obj.bookshelf", "Bookshelf", lang, table),
            ["Cage"] = ModWords.Get("nav.obj.cage", "Cage", lang, table),
            ["Cart"] = ModWords.Get("nav.obj.cart", "Cart", lang, table),
            ["Chair"] = ModWords.Get("nav.obj.chair", "Chair", lang, table),
            ["Clock"] = ModWords.Get("nav.obj.clock", "Clock", lang, table),
            ["Coffin"] = ModWords.Get("nav.obj.coffin", "Coffin", lang, table),
            ["Counter"] = ModWords.Get("nav.obj.counter", "Counter", lang, table),
            ["Desk"] = ModWords.Get("nav.obj.desk", "Desk", lang, table),
            ["Elevator"] = ModWords.Get("nav.obj.elevator", "Elevator", lang, table),
            ["Fountain"] = ModWords.Get("nav.obj.fountain", "Fountain", lang, table),
            ["Machine"] = ModWords.Get("nav.obj.machine", "Machine", lang, table),
            ["Mirror"] = ModWords.Get("nav.obj.mirror", "Mirror", lang, table),
            ["Monitor"] = ModWords.Get("nav.obj.monitor", "Monitor", lang, table),
            ["Piano"] = ModWords.Get("nav.obj.piano", "Piano", lang, table),
            ["Pillar"] = ModWords.Get("nav.obj.pillar", "Pillar", lang, table),
            ["Plant"] = ModWords.Get("nav.obj.plant", "Plant", lang, table),
            ["Shelf"] = ModWords.Get("nav.obj.shelf", "Shelf", lang, table),
            ["Slot Machine"] = ModWords.Get("nav.obj.slot_machine", "Slot Machine", lang, table),
            ["Sofa"] = ModWords.Get("nav.obj.sofa", "Sofa", lang, table),
            ["Statue"] = ModWords.Get("nav.obj.statue", "Statue", lang, table),
            ["Table"] = ModWords.Get("nav.obj.table", "Table", lang, table),
            ["Tank"] = ModWords.Get("nav.obj.tank", "Tank", lang, table),
            ["Tree"] = ModWords.Get("nav.obj.tree", "Tree", lang, table),
            ["Truck"] = ModWords.Get("nav.obj.truck", "Truck", lang, table),
            ["TV"] = ModWords.Get("nav.obj.tv", "TV", lang, table),
            ["Weapons"] = ModWords.Get("nav.obj.weapons", "Weapons", lang, table),
            ["Shadow"] = ModWords.Get("nav.name.shadow", "Shadow", lang, table),
            ["Treasure Demon"] = ModWords.Get("nav.name.treasure_demon", "Treasure Demon", lang, table),
            ["Reaper"] = ModWords.Get("nav.name.reaper", "Reaper", lang, table),
            ["Savage"] = ModWords.Get("nav.name.savage", "Savage", lang, table),
            ["Car"] = ModWords.Get("nav.name.car", "Car", lang, table),
            ["Bandit"] = ModWords.Get("nav.name.bandit", "Bandit", lang, table),
            ["Listen"] = ModWords.Get("check.listen", "Listen", lang, table),        // FieldNavigator.ListenName: a pair to overhear
            ["Way out"] = ModWords.Get("nav.name.way_out", "Way out", lang, table),
            ["Wide way out"] = ModWords.Get("nav.name.wide_way_out", "Wide way out", lang, table),
            ["on the upper level"] = ModWords.Get("nav.room.upper_alone", "on the upper level", lang, table),
            ["on the lower level"] = ModWords.Get("nav.room.lower_alone", "on the lower level", lang, table),
            ["blue"] = ModWords.Get("nav.name.lever_blue", "blue", lang, table),       // a lever's colour (navmesh\lever_colours.txt)
            ["yellow"] = ModWords.Get("nav.name.lever_yellow", "yellow", lang, table),
            ["Green"] = ModWords.Get("nav.name.green", "Green", lang, table),
            ["Red"] = ModWords.Get("nav.name.red", "Red", lang, table),
            ["Yellow"] = ModWords.Get("nav.name.yellow", "Yellow", lang, table),
            ["Blue"] = ModWords.Get("nav.name.blue", "Blue", lang, table),
            ["Chained door"] = ModWords.Get("nav.name.chained_door", "Chained door", lang, table),
            ["Weak wall"] = ModWords.Get("nav.name.weak_wall", "Weak wall", lang, table),
            ["Exit"] = ModWords.Get("nav.name.exit", "Exit", lang, table),
            ["Entrance"] = ModWords.Get("nav.name.entrance", "Entrance", lang, table),
            ["Stairs"] = ModWords.Get("nav.name.stairs", "Stairs", lang, table),
            ["Stairs up"] = ModWords.Get("nav.name.stairs_up", "Stairs up", lang, table),
            ["Stairs down"] = ModWords.Get("nav.name.stairs_down", "Stairs down", lang, table),
            ["Stairs Up"] = ModWords.Get("nav.name.stairs_up", "Stairs up", lang, table),
            ["Stairs Down"] = ModWords.Get("nav.name.stairs_down", "Stairs down", lang, table),
            ["Laser wall"] = ModWords.Get("nav.name.laser_wall", "Laser wall", lang, table),
            ["Jump laser"] = ModWords.Get("nav.name.jump_laser", "Jump laser", lang, table),
            ["Slide laser"] = ModWords.Get("nav.name.slide_laser", "Slide laser", lang, table),
            ["Camera"] = ModWords.Get("nav.name.camera", "Camera", lang, table),
            ["Unexplored area"] = ModWords.Get("nav.name.unexplored_area", "Unexplored area", lang, table),
            ["Unexplored"] = ModWords.Get("nav.name.unexplored", "Unexplored", lang, table),
            ["Stamp podium"] = ModWords.Get("nav.name.stamp_podium", "Stamp podium", lang, table),
            ["Target"] = ModWords.Get("nav.name.target", "Target", lang, table),
            ["Chest"] = ModWords.Get("nav.name.chest", "Chest", lang, table),
            ["Opened Chest"] = ModWords.Get("nav.name.opened_chest", "Opened Chest", lang, table),
            ["Locked Chest"] = ModWords.Get("nav.name.locked_chest", "Locked Chest", lang, table),
            ["Item"] = ModWords.Get("nav.name.item", "Item", lang, table),
            ["Flower"] = ModWords.Get("nav.name.flower", "Flower", lang, table),
            ["Escalator down"] = ModWords.Get("nav.name.escalator_down", "Escalator down", lang, table),
            ["Escalator up"] = ModWords.Get("nav.name.escalator_up", "Escalator up", lang, table),
            ["Objective"] = ModWords.Get("nav.name.objective", "Objective", lang, table),
            ["Suspicious Spot"] = ModWords.Get("nav.name.suspicious_spot", "Suspicious Spot", lang, table),
            ["Treasure Point"] = ModWords.Get("nav.name.treasure_point", "Treasure Point", lang, table),
            ["Key"] = ModWords.Get("nav.name.key", "Key", lang, table),
            ["Locked Door"] = ModWords.Get("nav.name.locked_door", "Locked Door", lang, table),
            ["Sealed Door"] = ModWords.Get("nav.name.sealed_door", "Sealed Door", lang, table),
            ["Velvet Room"] = ModWords.Get("nav.name.velvet_room", "Velvet Room", lang, table),
            ["Save Point"] = ModWords.Get("nav.name.save_point", "Save Point", lang, table),
            ["Safe Room"] = ModWords.Get("nav.name.safe_room", "Safe Room", lang, table),
            ["Treasure"] = ModWords.Get("nav.name.treasure", "Treasure", lang, table),
            ["Will Seed"] = ModWords.Get("nav.name.will_seed", "Will Seed", lang, table),
            ["Story spot"] = ModWords.Get("nav.name.story_spot", "Story spot", lang, table),
            // a spot whose prompt is the panel's Examine alone (FieldTargets.ExamineName): the prompt's own word, as CheckPrompt says it
            // (Haru's Japanese game said "Examine 4" in the scanner and 調べる at the prompt, 2026-12-14)
            ["Examine"] = ModWords.Get("check.examine", "Examine", lang, table),
            ["Hiding spot"] = ModWords.Get("nav.name.hiding_spot", "Hiding spot", lang, table),
            ["Painting"] = ModWords.Get("nav.name.painting", "Painting", lang, table),
            ["Airlock"] = ModWords.Get("nav.name.airlock", "Airlock", lang, table),
            ["Mementos Entrance"] = ModWords.Get("nav.name.mementos_entrance", "Mementos Entrance", lang, table),
        };
    }
}
