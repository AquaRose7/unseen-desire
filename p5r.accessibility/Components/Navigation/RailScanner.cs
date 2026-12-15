using System.Collections.Concurrent;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE STATION MAP'S SCANNER (Haru, 2026-12-05: "when you open the city map the pathfinder will be there and it will have, city spots and
/// hangout spots"; plan `database\plans\2026-12-05-station-map-scanner.md`). On the station map - the city's own and a friend's hangout map -
/// the scanner's keys list the stations the cursor can reach:
///   own map: City spots (the stations the player can go to now: the map's can-go list) and Hangout spots (the rest, "dimmed": the game draws
///            them grey and refuses to go there alone);
///   hangout map: Available spots and Unavailable spots (Haru: "it'll be cleaner").
/// A row: "Ueno, hangout spot, dimmed, 3 right, 1 up, 4 of 12" - the presses from the cursor, planned on the game's own neighbour table
/// (<see cref="RailRoute"/>), fewest first. P starts a ROUTE to the row ("Ueno. 3 right, 1 up."): FieldMap then says each move as the station's
/// name and what is left, and the full line on arrival. P on the routed row again: off.
/// Keys as the field scanner's: - = (Home End) the category, [ ] (Page Up Down) the row, Shift + [ ] the first / last, \ the row again, P; they
/// answer only while the station map takes input (<see cref="RailMap.TryOpen"/>) - FieldNavigator's P, \ and Shift + Backspace stand down there.
/// </summary>
internal sealed class RailScanner
{
    private readonly BlockingCollection<Action> _jobs = new(8);
    private readonly Thread _thread;

    // the selection (the worker thread only): the category and the station, for the map work they were picked on
    private nint _map;
    private int _visit = -1;
    private int _category = -1;
    private int _station = -1;
    private readonly Dictionary<int, string> _names = new();
    private readonly sbyte[] _links = new sbyte[RailRoute.Stations * 4];
    private readonly bool[] _canGo = new bool[RailRoute.Stations];

    private readonly record struct Row(int Id, string Name, int Presses);

    internal RailScanner()
    {
        Key("station map previous category", Hotkeys.VkMinus, () => Category(-1));
        Key("station map next category", Hotkeys.VkEquals, () => Category(+1));
        Key("station map previous category (Home)", Hotkeys.VkHome, () => Category(-1));
        Key("station map next category (End)", Hotkeys.VkEnd, () => Category(+1));
        // [ ] and P without Ctrl: Ctrl + P [ ] are the speech history
        Key("station map previous station", Hotkeys.VkLeftBracket, () => Step(-1), shift: false, ctrl: false);
        Key("station map next station", Hotkeys.VkRightBracket, () => Step(+1), shift: false, ctrl: false);
        Key("station map first station", Hotkeys.VkLeftBracket, () => Step(-1, jump: true), shift: true, ctrl: false);
        Key("station map last station", Hotkeys.VkRightBracket, () => Step(+1, jump: true), shift: true, ctrl: false);
        Key("station map previous station (Page Up)", Hotkeys.VkPageUp, () => Step(-1));
        Key("station map next station (Page Down)", Hotkeys.VkPageDown, () => Step(+1));
        Key("station map row again", Hotkeys.VkBackslash, Again);
        Key("station map route", Hotkeys.VkP, Route, ctrl: false);
        _thread = new Thread(Work) { IsBackground = true, Name = "P5RAccess.RailScanner" };
        _thread.Start();
    }

    private void Key(string name, int vk, Action job, bool? shift = null, bool? ctrl = null)
        => Hotkeys.Register(name, vk, () => { if (RailMap.TryOpen(out _)) _jobs.TryAdd(job); }, shift, ctrl: ctrl);

    private void Work()
    {
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            try { job(); }
            catch (Exception ex) { LogError($"[RailScanner] {ex.GetType().Name}: {ex.Message}"); }
        }
    }

    /// <summary>The map now: its work, the cursor's station, its tables; a new work or visit forgets the old selection. The map up with a table
    /// it cannot read says so (review, 2026-12-05: the key was silent) - no list is guessed.</summary>
    private bool Read(out nint map, out int sel, out bool hangout)
    {
        sel = -1;
        hangout = false;
        if (!RailMap.TryOpen(out map)) return false;
        int visit = RailRoute.Visit;
        if (map != _map || visit != _visit) { (_map, _visit, _category, _station) = (map, visit, -1, -1); _names.Clear(); }
        sel = RailMap.Selected(map);
        if (sel < 0 || !RailMap.Links(map, _links) || !RailMap.CanGo(map, _canGo))
        {
            Speech.SayAsync(ModWords.Get("nav.rail.map_not_ready", "Map not ready."));
            return false;
        }
        hangout = RailMap.Hangout();
        return true;
    }

    /// <summary>The two categories' rows: the stations a press reaches from the cursor, with a name; fewest presses first, then by name.</summary>
    private List<Row>[] Lists(nint map, int sel)
    {
        var presses = RailRoute.Presses(_links, sel);
        var lists = new[] { new List<Row>(), new List<Row>() };
        for (int id = 0; id < RailRoute.Stations; id++)
            if (presses[id] >= 0 && Name(map, id) is { } name) lists[_canGo[id] ? 0 : 1].Add(new Row(id, name, presses[id]));
        foreach (var list in lists)
            list.Sort((a, b) => a.Presses != b.Presses ? a.Presses.CompareTo(b.Presses) : string.CompareOrdinal(a.Name, b.Name));
        return lists;
    }

    // a name is kept once read; an unread one is asked again next time (review, 2026-12-05: a blank kept for good hid that station all visit)
    private string? Name(nint map, int id)
    {
        if (_names.TryGetValue(id, out var name)) return name;
        nint record = RailMap.Station(map, id);
        name = record != 0 ? DialogueReader.ReadText(record).Trim() : "";
        if (name.Length == 0) return null;
        _names[id] = name;
        return name;
    }

    private static int Kind(int category, bool hangout) => (hangout ? 0 : 2) + (category == 0 ? 0 : 1);

    private static string CategoryName(int category, bool hangout)
        => ModWords.List("nav.rail.cat", "Available spots", "Unavailable spots", "City spots", "Hangout spots")[Kind(category, hangout)];

    private string Line(Row row, int category, bool hangout, int sel, int index, int count)
    {
        string kind = ModWords.List("nav.rail.kind", "available", "unavailable", "city spot", "hangout spot")[Kind(category, hangout)];
        string route = RailRoute.Path(_links, sel, row.Id) is { } path ? RailRoute.Words(path) : ModWords.Get("nav.rail.no_route", "no route");
        // "dimmed" on the own map's hangout spots; on the hangout map the category says it (Haru: "demt before the route")
        return RailRoute.Row(row.Name, kind, !hangout && category == 1, route, index, count);
    }

    private void Category(int dir)
    {
        if (!Read(out nint map, out int sel, out bool hangout)) return;
        var lists = Lists(map, sel);
        // categories WRAP and an empty one is skipped (the field scanner's rule); landing on the first row
        int[] order = _category < 0 ? (dir > 0 ? new[] { 0, 1 } : new[] { 1, 0 }) : new[] { 1 - _category, _category };
        int k = Array.FindIndex(order, i => lists[i].Count > 0);
        if (k < 0) { Speech.SayAsync(ModWords.Get("nav.rail.nothing_here", "Nothing here.")); return; }
        int c = order[k];
        _category = c;
        _station = lists[c][0].Id;
        Audio.UiSounds.Category?.Play();
        Speech.SayAsync(ModWords.Fill("nav.rail.category_line", "{s1}, {s2}. {s3}", ("s1", CategoryName(c, hangout)), ("s2", lists[c].Count), ("s3", Line(lists[c][0], c, hangout, sel, 0, lists[c].Count))));
    }

    private void Step(int dir, bool jump = false)
    {
        if (!Read(out nint map, out int sel, out bool hangout)) return;
        var lists = Lists(map, sel);
        if (_category < 0) _category = lists[0].Count > 0 ? 0 : 1;
        var list = lists[_category];
        if (list.Count == 0) { Speech.SayAsync(ModWords.List("nav.rail.none", "No available spots.", "No unavailable spots.", "No city spots.", "No hangout spots.")[Kind(_category, hangout)]); return; }
        // no wrap: the ends are landmarks; the selection kept by station (the order follows the cursor)
        int was = list.FindIndex(r => r.Id == _station);
        int at = jump ? (dir < 0 ? 0 : list.Count - 1) : was < 0 ? (dir > 0 ? 0 : list.Count - 1) : Math.Clamp(was + dir, 0, list.Count - 1);
        _station = list[at].Id;
        if (was >= 0 && was == at) Audio.UiSounds.Edge?.Play();
        else Audio.UiSounds.Item?.Play();
        Speech.SayAsync(Line(list[at], _category, hangout, sel, at, list.Count));
    }

    private void Again()
    {
        if (!Read(out nint map, out int sel, out bool hangout)) return;
        var lists = Lists(map, sel);
        int at = _category < 0 ? -1 : lists[_category].FindIndex(r => r.Id == _station);
        if (at < 0) { Speech.SayAsync(ModWords.Get("nav.rail.nothing_selected", "Nothing selected.")); return; }
        Speech.SayAsync(Line(lists[_category][at], _category, hangout, sel, at, lists[_category].Count));
    }

    /// <summary>P: the route to the row (Haru: "a route will start that will tell you where to go like 2 up 1 right"); again on it: off.</summary>
    private void Route()
    {
        if (!Read(out nint map, out int sel, out _)) return;
        if (_station < 0 || Name(map, _station) is not { } name) { Speech.SayAsync(ModWords.Get("nav.rail.nothing_selected", "Nothing selected.")); return; }
        if (RailRoute.TargetFor(map) == _station) { RailRoute.ClearTarget(); Speech.SayAsync(ModWords.Get("nav.rail.route_off", "Route off.")); return; }
        if (_station == sel) { Speech.SayAsync(ModWords.Fill("nav.rail.you_are_on", "You are on {s1}.", ("s1", name))); return; }
        if (RailRoute.Path(_links, sel, _station) is not { } path) { Speech.SayAsync(ModWords.Fill("nav.rail.no_route_to", "No route to {s1}.", ("s1", name))); return; }
        RailRoute.SetTarget(map, _visit, _station);
        Speech.SayAsync(ModWords.Fill("nav.rail.name_route", "{s1}. {s2}.", ("s1", name), ("s2", RailRoute.Words(path))));
    }
}
