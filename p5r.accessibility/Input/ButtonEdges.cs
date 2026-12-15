namespace p5r.accessibility.Input;

/// <summary>
/// A menu's NEW presses, each button read from the keyboard and from the pad SEPARATELY (the mod menu, the setup wizard): a key held - or one
/// Windows still thinks is held - never hides a press of the same button on the pad, nor the other way round. Read as one button (Escape OR B),
/// a stuck Escape kept B from ever going back in the mod menu (Haru, 2026-12-05: Windows kept Escape "down" until it was pressed again).
/// Pure: tested in modtests (ButtonEdgesTests).
/// </summary>
internal sealed class ButtonEdges
{
    private readonly bool[] _key, _pad;

    internal ButtonEdges(int count)
    {
        _key = new bool[count];
        _pad = new bool[count];
    }

    /// <summary>Every button counts as held: one down now must be let go and pressed again (a refocus, a menu opening).</summary>
    internal void HoldAll()
    {
        Array.Fill(_key, true);
        Array.Fill(_pad, true);
    }

    /// <summary>What is down now counts as held (a menu opening on a key still down).</summary>
    internal void Reset(bool[] keys, bool[] pads)
    {
        Array.Copy(keys, _key, _key.Length);
        Array.Copy(pads, _pad, _pad.Length);
    }

    /// <summary>This poll's states in; <paramref name="pressed"/>[i] = button i newly pressed on either.</summary>
    internal void Pressed(bool[] keys, bool[] pads, bool[] pressed)
    {
        for (int i = 0; i < _key.Length; i++)
        {
            pressed[i] = keys[i] && !_key[i] || pads[i] && !_pad[i];
            _key[i] = keys[i];
            _pad[i] = pads[i];
        }
    }
}
