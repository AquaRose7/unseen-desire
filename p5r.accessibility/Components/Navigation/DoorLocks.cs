namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// DOORS A SCRIPT KEEPS SHUT (Haru, 2026-11-14, 155_3: "this room has a door that the mod sees as unlocked while the game shows it locked when I
/// interact with it"; RE_FINDINGS §131), pure (modtests). The walk map leaves every door out (a walk ends in front of a shut one and the player opens
/// it), so a door the game will not open was open ground - a route to the unexplored room behind 155_3's door 1602 went through it. The door's own
/// procedure says when it refuses (FIELD\DOOR\FDOOR*.BF, tools\door_locks.py -> navmesh\door_locks.txt: "F155_003 1602 7550=1 7613=0" = field, door
/// id, the flowscript bits that hold it shut while ALL hold; none = it always refuses). While it refuses and the game's own door list has it shut, its
/// shut pose is a wall (MovingCollision, as a sealed door's).
/// </summary>
internal static class DoorLocks
{
    internal readonly record struct Bit(int Number, bool On);

    internal static Dictionary<(string Field, int Door), Bit[]> Parse(IEnumerable<string> lines)
    {
        var table = new Dictionary<(string, int), Bit[]>();
        foreach (string line in lines)
        {
            if (line.StartsWith('#')) continue;
            string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 2 || !int.TryParse(p[1], out int door)) continue;
            var bits = new List<Bit>();
            bool ok = true;
            foreach (string c in p.Skip(2))
            {
                string[] kv = c.Split('=');
                if (kv.Length != 2 || !int.TryParse(kv[0], out int n) || kv[1] is not ("0" or "1")) { ok = false; break; }
                bits.Add(new Bit(n, kv[1] == "1"));
            }
            if (ok) table[(p[0], door)] = bits.ToArray();
        }
        return table;
    }

    /// <summary>Does the door refuse now: every bit as written (<paramref name="isSet"/>: a flowscript bit's value, null = not readable). A bit that cannot
    /// be read: not known - null (the door stays as the map has it).</summary>
    internal static bool? Refuses(Bit[] bits, Func<int, bool?> isSet)
    {
        foreach (var b in bits)
        {
            if (isSet(b.Number) is not { } on) return null;
            if (on != b.On) return false;
        }
        return true;
    }

    /// <summary>The game's door list has it OPEN: any animation but shut (0, 10) or none (-1) - 2 once opened, and it stays (DoorMatch).</summary>
    internal static bool OpenInGame(int state) => state is not (-1 or 0 or 10);
}
