using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// What the Thieves Den's viewers share (RE_FINDINGS §100): the P MEDALS (int 0x1428DF238, 0..9999, PC-wide like the rest of
/// the Den), the PC-wide bit arrays by entry id (one bit per id: id >> 5 words, id &amp; 31 bits), and each viewer's message file,
/// loaded behind its resource task.
/// </summary>
internal static unsafe class DenShared
{
    private const int PMedals = 0x28DF238;

    internal static int? Medals()
    {
        int medals = 0;
        return TryReadRaw(BaseAddress + PMedals, &medals, 4) && medals is >= 0 and <= 9999 ? medals : null;
    }

    internal static string MedalsLine() => Medals() is int m ? MedalsWord(m) + "." : "";

    /// <summary>"12 P Medals" in the game's language.</summary>
    internal static string MedalsWord(int m) => ModWords.Plural("ty.p_medals", m, "{n} P Medal", "{n} P Medals").Replace("{n}", ModWords.Number(m));   // lang: id (a slot)

    /// <summary>" You have 130 P Medals." — said after a row with a price, as the compendium says the yen.</summary>
    internal static string YouHave() => Medals() is int m ? ModWords.Fill("shop.you_have", " You have {s1}.", ("s1", MedalsWord(m))) : "";

    /// <summary>Bit <paramref name="id"/> of the bit array at image + <paramref name="array"/>.</summary>
    internal static bool Bit(int array, int id)
    {
        uint word = 0;
        return id >= 0 && TryReadRaw(BaseAddress + array + (id >> 5) * 4, &word, 4) && (word >> (id & 31) & 1) != 0;
    }

    /// <summary>Message <paramref name="index"/> of the file the resource task <paramref name="resTask"/> keeps at work +
    /// <paramref name="offset"/>, its lines joined — null when it is not there.</summary>
    internal static string? Message(string resTask, int offset, int index, Func<int, string?>? variables = null)
    {
        nint res = TaskRegistry.WorkOf(TaskRegistry.FindNode(resTask)), bmd = 0;
        if (res == 0 || !TryReadRaw(res + offset, &bmd, 8)) return null;
        string? text = MessagePanel.ReadMessageAt(bmd, index, variables: variables);
        return string.IsNullOrWhiteSpace(text) ? null : string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>A question's answer once two polls agree (a step resets it on its first frame): "Question? Yes", then "Yes" / "No".
    /// Returns the line to say, or null.</summary>
    internal static string? Answer(short answer, ref int seen, ref int spoken, Func<string> question)
    {
        if (answer is not (0 or 1)) return null;
        bool stable = answer == seen;
        seen = answer;
        if (!stable || answer == spoken) return null;
        string word = answer == 0 ? ScreenWords.Get("camp.yes", "Yes") : ScreenWords.Get("camp.no", "No");
        if (spoken == -1) word = $"{question()} {word}";
        spoken = answer;
        return word;
    }
}
