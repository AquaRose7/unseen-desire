using System.Buffers.Binary;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The NAME of the place the player is in, from the game's own tables — the line the game draws
/// bottom-right ("Shujin Academy / Classroom Building 2F"). Nothing authored, nothing guessed:
///
///   FLDPLACENO.FTD      one list per field MAJOR (0..25), one 8-byte entry per MINOR:
///                       { u16 area, u16 place for division 0, division 1, division 2 }
///   FLDDNGPLACENO.FTD   the same for the Metaverse, list 0 = major 150
///   FLDPLACENAME.FTD    the strings those numbers index
///
/// Checked against the screen (RE_FINDINGS.md §30): 2_2 div 1 = "Shujin Academy, Classroom
/// Building 2F" exactly as drawn; 3_2 = "Café Leblanc, Inside" / "Attic"; 9_2 = "Yongen-Jaya,
/// Backstreets"; 151_1 = "Kamoshida's Palace, Castle Gate".
/// Spoiler rule: only ever asked for the field the player is standing in.
/// </summary>
internal static class FieldNames
{
    private const int MetaverseBase = 150;
    private static Dictionary<(int major, int minor), ushort[]>? _table;
    private static string[] _names = Array.Empty<string>();

    internal static string? Of(int major, int minor, int div)
    {
        Load();
        if (TryHidden(out int hm, out int hn, out string shownArea, out string shownPlace) && (hm, hn) == (major, minor)) return Join(shownArea, shownPlace);
        if (!_table!.TryGetValue((major, minor), out var e)) return SafeRoom(major, minor) ?? MementosLevel(major, minor) ?? MementosEntrance(major);
        string area = Name(e[0]);
        string place = Name(e[Math.Clamp(div, 0, 2) + 1]);
        if (place == "") place = Name(e[1]);                      // divisions past the table share the first
        return Join(area, place);
    }

    /// <summary>The ROWS of the name <see cref="Of"/> gives from the table (the same in all nine languages): its area and place part (0 for a part it
    /// leaves out) and its last part - what <see cref="PlaceKinds"/> asks. (0, 0, 0) for a field the table does not name (a safe room, Mementos).</summary>
    internal static (int Area, int Place, int Last) NameIds(int major, int minor, int div)
    {
        Load();
        if (!_table!.TryGetValue((major, minor), out var e)) return (0, 0, 0);
        int area = Name(e[0]) != "" ? e[0] : 0;
        int place = Name(e[Math.Clamp(div, 0, 2) + 1]) != "" ? e[Math.Clamp(div, 0, 2) + 1] : Name(e[1]) != "" ? e[1] : 0;
        if (area != 0 && place != 0 && Name(area) == Name(place)) area = 0;   // Join's "area == place": the place alone
        return (area, place, place != 0 ? place : area);
    }

    private static string? Join(string area, string place)
    {
        if (area == "" || area == place) return place == "" ? null : place;
        return place == "" ? area : $"{area}, {place}";
    }

    /// <summary>The game's own word for a place it hides, in its language (FLDPLACENAME 250: "???", "¿¿??", "？？？").</summary>
    internal static string HiddenWord
    {
        get
        {
            Load();
            return HiddenRow < _names.Length && _names[HiddenRow] is { Length: > 0 } word ? word : "???";
        }
    }
    private const int HiddenRow = 250;
    private const int PrologueCasino = 150;   // F150_002 "???, Main Floor" / F150_003 "???, Staff-Only Area": the Palace hidden, the places shown

    /// <summary>
    /// THE GAME HIDES WHERE HE IS: the label it shows for the field he stands in (<see cref="Field.TryGetPlaceLabel"/>) is a hidden name, "???" or
    /// "??? Entryway", where the table holds the real one - a field script's FLD_PLACE_NAME_SET_NO: Maruki's Palace on its October visit (439, 439 until
    /// flag 10579; the mod said "Maruki's Palace, Laboratory Entryway", a player's report, 2026-11-28), Kamoshida's castle on the first visit (250, 250).
    /// Only then is the shown label taken: a safe room's fast-travel name and the rest keep the table's (RE §144).
    /// </summary>
    private static bool TryHidden(out int major, out int minor, out string area, out string place)
    {
        area = place = "";
        if (!Field.TryGetCurrent(out major, out minor, out _) || !Field.TryGetPlaceLabel(out int a, out int p)) return false;
        (area, place) = (Drawn(a), Drawn(p));
        return IsHidden(area) || IsHidden(place);
    }

    /// <summary>The game hides this Palace now (<see cref="TryHidden"/> for the field he stands in, of <paramref name="major"/>).</summary>
    internal static bool HidesNow(int major)
    {
        Load();
        return TryHidden(out int hm, out _, out _, out _) && hm == major;
    }

    private static bool IsHidden(string name) => HiddenNames.IsHidden(name);   // every language's way of writing it ("Entrada ???", "？？？・入口")

    /// <summary>A name as the game DRAWS it: its hidden "???" names kept; blank, "NULL" and number-only entries are nothing.</summary>
    private static string Drawn(int index)
    {
        if (index <= 0 || index >= _names.Length) return "";
        string n = _names[index];
        return HiddenNames.IsBlank(n) && !HiddenNames.IsHidden(n) ? "" : n;   // blank, NULL, a number: nothing; a hidden "???" stays
    }

    /// <summary>A place name by its FLDPLACENAME id as the game draws it (a live prompt's), null when blank.</summary>
    internal static string? DrawnPlace(int id)
    {
        Load();
        return Drawn(id) is { Length: > 0 } n ? n : null;
    }

    /// <summary>Another field of a Palace the game hides now: the minimap's own title for it where that is a hidden one (162_2 "??? Entrance Hall"),
    /// else the hidden word - never the table's name.</summary>
    private static string HiddenOther(int major, int minor)
        => PalaceMap.Title(major, minor) is { } title && IsHidden(title) ? title : HiddenWord;

    /// <summary>A MEMENTOS field with no entry (the generated floors, the rest stops): its LEVEL's name from the game's dungeon
    /// table ("Qimranut: Area 1", as the game draws it bottom-right) — only for the field the player is on, whose level that is.</summary>
    private static string? MementosLevel(int major, int minor)
        => major is > 190 and < 200 && Field.TryGetCurrent(out int cm, out int cn, out _) && (cm, cn) == (major, minor)   // 190 = the entrance
           && DungeonTable.TryPlaceHere(out int place) && Name(place) is { Length: > 0 } level ? level : null;

    /// <summary>The field outside the gates: "Mementos Entrance", the game's own name for it, the line it draws bottom-right (screenshot 2592). The comma key said "Field 190, 1, Metaverse".</summary>
    private static string? MementosEntrance(int major)
        => major == MementosEntranceMajor && Array.IndexOf(_names, MementosEntranceName) >= 0 ? MementosEntranceName : null;
    private const int MementosEntranceMajor = 190;
    private const string MementosEntranceName = "Mementos Entrance";

    /// <summary>The PLACE alone, without the area ("West Building 1F", "Safe Room") — what a door into that field is called;
    /// <paramref name="div"/> for a way into another division ("Subway Platform" under Shibuya's Underground Walkway).</summary>
    internal static string? PlaceOf(int major, int minor, int div = 0)
    {
        Load();
        bool hidden = TryHidden(out int hm, out int hn, out _, out string shownPlace) && hm == major;
        if (hidden && hn == minor) return shownPlace == "" ? null : shownPlace;
        // another field of the hidden Palace: hidden only where the table WOULD name it - a field it names nothing (Mementos' generated floors
        // around 191_050, whose script shows "Mementos, ???") stays nameless, never a new "???" (2026-11-28 night)
        string? place = TablePlaceOf(major, minor, div);
        // the game hides the PALACE's name alone and draws each place's own (the prologue's casino: "???, Main Floor", then "???, Staff-Only Area"):
        // another field keeps its name, or its minimap title where that is a hidden one. Named "???" there, the casino's way into the Staff-Only Area
        // fell out of Exits (Haru, 2026-12-14: "the staff area was appearing before in exits"). The prologue's casino only (field 150, its two
        // areas both drawn so): a Palace hiding its name elsewhere keeps "???" for its other fields - one could hide a place this label does not
        // show (review, 2026-12-14: silence beats a wrong name)
        if (hidden && place != null && major == PrologueCasino && shownPlace.Length > 0 && !IsHidden(shownPlace))
            return PalaceMap.Title(major, minor) is { } title && IsHidden(title) ? title : place;
        return hidden && place != null ? HiddenOther(major, minor) : place;
    }

    private static string? TablePlaceOf(int major, int minor, int div)
    {
        if (!_table!.TryGetValue((major, minor), out var e)) return SafeRoom(major, minor) != null ? Name(SafeRoomName) : null;
        string place = Name(e[Math.Clamp(div, 0, 2) + 1]);
        if (place == "") place = Name(e[1]);                      // divisions past the table share the first
        return place == "" ? null : place;
    }

    /// <summary>
    /// A Palace SAFE ROOM: every Palace keeps its safe rooms in fields _051 / _052 (each holds a "Consult" spot and one
    /// exit), and FLDDNGPLACENO stops before them in every Palace — so a safe room had no name and entering it was
    /// silent (2026-09-28). "Safe Room" is the game's own place name (FLDPLACENAME 259, the prompt outside the door).
    /// ⚠ The game's drawn label is the fast-travel NAME of that safe room ("Central Hall 2F", a row of
    /// FLDWHOLEMAPTABLEDNG chosen by a runtime value not traced yet — all safe rooms share field _051 div 0).
    /// </summary>
    private static string? SafeRoom(int major, int minor)
    {
        if (major is < MetaverseBase or >= 190 || minor is < 50 or >= 60) return null;
        string room = Name(SafeRoomName);
        if (room == "") return null;
        string palace = _table!.Where(kv => kv.Key.major == major).Select(kv => Name(kv.Value[0])).FirstOrDefault(n => n != "") ?? "";
        return palace == "" ? room : $"{palace}, {room}";
    }
    private const int SafeRoomName = 259;

    /// <summary>A FLDPLACENAME entry by its id (a Mementos level's name from the dungeon table); null when blank.</summary>
    internal static string? PlaceName(int id)
    {
        Load();
        return Name(id) is { Length: > 0 } n ? n : null;
    }

    private static string Name(int index)
    {
        if (index <= 0 || index >= _names.Length) return "";
        string n = _names[index];
        return HiddenNames.IsBlank(n) ? "" : n;   // "013", "???", "¿¿??", "？？？" = unused / hidden by the game
    }

    private static void Load()
    {
        if (_table != null) return;
        var table = new Dictionary<(int, int), ushort[]>();
        try
        {
            _names = FieldTargets.ReadNames(GameTablePath("FLDPLACENAME.FTD"));
            Read(GameTablePath("FLDPLACENO.FTD"), 0, table);
            Read(GameTablePath("FLDDNGPLACENO.FTD"), MetaverseBase, table);
            Log($"[FieldNames] {table.Count} fields named, {_names.Length} place names");
        }
        catch (Exception ex) { LogError($"[FieldNames] {ex.Message}"); }
        _table = table;
    }

    private static void Read(string path, int firstMajor, Dictionary<(int, int), ushort[]> into)
    {
        byte[] d = File.ReadAllBytes(path);
        int lists = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(0x0C));
        for (int li = 0; li < lists; li++)
        {
            int off = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(0x10 + li * 4));
            if (off <= 0 || off + 16 > d.Length) continue;
            int size = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(off + 4)), count = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(off + 8));
            if (count <= 0 || size / count != 8) continue;
            for (int minor = 0; minor < count && off + 16 + (minor + 1) * 8 <= d.Length; minor++)
            {
                var e = new ushort[4];
                for (int k = 0; k < 4; k++) e[k] = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(off + 16 + minor * 8 + k * 2));
                if (e.Any(v => v != 0)) into[(firstMajor + li, minor)] = e;
            }
        }
    }
}
