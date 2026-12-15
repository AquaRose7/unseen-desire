namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The IJKL PANEL CURSOR, P4G's (its help: "too dense to read in one breath … explore any panel at your own pace"):
/// a panel is rows; I / K move between rows and read the row whole; J / L step through the row's items one at a time.
/// Thread-safe: the panel poller replaces the content, the key thread moves the cursor.
/// </summary>
internal sealed class PanelCursor
{
    /// <summary>A row: <paramref name="Text"/> is what I / K read; <paramref name="Items"/> what J / L step through.</summary>
    internal readonly record struct Row(string Text, IReadOnlyList<string> Items);

    private readonly object _lock = new();
    private string _key = "";
    private List<Row> _rows = new();
    private int _row, _item = -1;
    private bool _quiet, _rowsOnly;

    /// <summary>Replace the content. True when it is a NEW panel (another key): the cursor goes back to row 1 — or to
    /// <paramref name="row"/> when one is given (a chat's newest message).</summary>
    /// <param name="quietEdges">No end-of-list sound: rows that are keys of their own (a dialogue's name on I, its line on K).</param>
    /// <param name="rowsOnly">J / L say nothing: a screen where they are the GAME's keys (darts: they turn the oval).</param>
    internal bool Set(string key, List<Row> rows, int? row = null, bool quietEdges = false, bool rowsOnly = false)
    {
        lock (_lock)
        {
            bool fresh = key != _key;
            _key = key;
            _rows = rows;
            _quiet = quietEdges;
            _rowsOnly = rowsOnly;
            if (fresh) { _row = 0; _item = -1; }
            if (row is int at) { _row = at; _item = -1; }
            _row = Math.Clamp(_row, 0, Math.Max(0, _rows.Count - 1));
            return fresh;
        }
    }

    internal void Clear()
    {
        lock (_lock) { _key = ""; _rows = new(); _row = 0; _item = -1; _quiet = false; _rowsOnly = false; }
    }

    internal bool Open { get { lock (_lock) return _rows.Count > 0; } }

    internal string? Current() { lock (_lock) return _rows.Count > 0 ? _rows[_row].Text : null; }

    /// <summary>I (-1) / K (+1): the previous / next row, read whole; the edge row is read again (<paramref name="edge"/>).</summary>
    internal string? Move(int delta, out bool edge)
    {
        lock (_lock)
        {
            edge = false;
            if (_rows.Count == 0) return null;
            int was = _row;
            _row = Math.Clamp(_row + delta, 0, _rows.Count - 1);
            edge = was == _row && !_quiet;
            _item = -1;
            return _rows[_row].Text;
        }
    }

    /// <summary>J (-1) / L (+1): the previous / next item of the row; the edge item is read again. The first press on a row, either
    /// key, reads its FIRST item (Haru: J started the affinities at Curse; they start at Physical).</summary>
    internal string? Step(int delta, out bool edge)
    {
        lock (_lock)
        {
            edge = false;
            if (_rows.Count == 0 || _rowsOnly) return null;
            var items = _rows[_row].Items;
            if (items.Count == 0) return _rows[_row].Text;
            int was = _item;
            _item = _item < 0 ? 0 : Math.Clamp(_item + delta, 0, items.Count - 1);
            edge = was >= 0 && was == _item && !_quiet;
            return items[_item];
        }
    }
}
