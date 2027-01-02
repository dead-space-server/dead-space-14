// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoVimBuffer
{
    public bool Panel;
    public bool Game;
    private int MaxText => Panel ? GizmoLayout.Limit : Game ? GizmoProject.MaxSource : GizmoTerminalComponent.BoardLimit;
    private int MaxCount => Game && !Panel ? GizmoProject.MaxLines : GizmoTerminalComponent.BoardLines;
    private const int HistoryLimit = 64;
    private readonly record struct Snapshot(string Text, int Cursor);

    private readonly List<Snapshot> _undo = new();
    private readonly List<Snapshot> _redo = new();
    private Snapshot? _beforeInsert;
    private (string Keys, string Typed) _lastChange = ("", "");
    private string _insertKeys = "";
    private int _insertStart;
    private string _register = "";
    private bool _wholeLines;
    private int _anchor = -1;
    private bool _lineMode;
    private int _cursor;
    private int[] _starts = { 0 };
    private string _pending = "";
    private int _count;
    private int _multiplier = 1;
    private string _pattern = "";
    private bool _backward;
    private int _columnGoal = -1;

    public bool CombatUnlocked;
    public string Text { get; private set; } = "";
    public string[] Lines { get; private set; } = new[] { "" };
    public bool InsertMode => _beforeInsert != null;
    public bool Visual => _anchor >= 0;
    public bool LineMode => Visual && _lineMode;
    public int Row => RowOf(_cursor);
    public int Column => _cursor - _starts[Row];
    public string Pending => (_multiplier > 1 ? _multiplier.ToString() : "") + _pending + (_count > 0 ? _count.ToString() : "");
    public event Action<string>? Message;
    public event Action<string>? Yanked;

    private int RowOf(int index)
    {
        var low = 0;
        var high = _starts.Length;
        while (low + 1 < high)
        {
            var mid = low + (high - low) / 2;
            if (_starts[mid] <= index)
                low = mid;
            else
                high = mid;
        }

        return low;
    }

    private int End(int row) => _starts[row] + Lines[row].Length;
    private int Last(int row) => Math.Max(_starts[row], End(row) - 1);
    private int First(int row) => _starts[row] + Lines[row].Length - Lines[row].TrimStart().Length;

    private bool Valid(string source)
    {
        var rows = 1;
        var width = 0;
        foreach (var c in source)
        {
            if (c == '\n')
            {
                rows++;
                width = 0;
            }
            else if (++width > 200)
                break;
        }
        if (source.Length > MaxText || rows > MaxCount || width > 200)
        {
            Message?.Invoke($"Limit: {MaxText} chars, {MaxCount} lines, 200 chars per line");
            return false;
        }
        if (!CombatUnlocked && GizmoSafety.Restricted(source))
        {
            Message?.Invoke("Safety interlock.");
            return false;
        }
        return true;
    }

    private void Restore(Snapshot state)
    {
        Text = state.Text;
        Lines = Text.Split('\n');
        _starts = new int[Lines.Length];
        for (var i = 1; i < Lines.Length; i++)
            _starts[i] = End(i - 1) + 1;
        _columnGoal = -1;
        _cursor = Math.Clamp(state.Cursor, 0, Text.Length);
        if (!InsertMode)
            _cursor = Math.Min(Last(Row), _cursor);
    }

    public bool Load(string text)
    {
        text = text.Replace("\r", "");
        if (!Valid(text))
            return false;
        Escape();
        _lastChange = ("", "");
        _undo.Clear();
        _redo.Clear();
        Restore(new Snapshot(text, 0));
        return true;
    }

    private void Remember(Snapshot snapshot)
    {
        if (snapshot.Text == Text)
            return;
        _redo.Clear();
        if (_undo.Count >= HistoryLimit)
            _undo.RemoveAt(0);
        _undo.Add(snapshot);
    }

    private void Undo(bool redo)
    {
        var from = redo ? _redo : _undo;
        if (from.Count == 0 || !Valid(from[^1].Text))
            return;
        (redo ? _undo : _redo).Add(new Snapshot(Text, _cursor));
        Restore(from[^1]);
        from.RemoveAt(from.Count - 1);
    }

    private bool Replace(int start, int end, string value, int cursor, bool insert = false)
    {
        if (value.Length > MaxText)
            return false;
        var result = Text[..start] + value + Text[end..];
        if (!Valid(result))
            return false;
        var before = new Snapshot(Text, _cursor);
        if (insert)
            _beforeInsert ??= before;
        Restore(new Snapshot(result, cursor));
        if (!InsertMode)
            Remember(before);
        return true;
    }

    public bool Rewrite(string text)
    {
        var row = Row;
        var col = Column;
        if (!Replace(0, Text.Length, text, 0))
            return false;
        Place(Math.Min(row, Lines.Length - 1), col);
        return true;
    }

    private void ResetKeys()
    {
        _pending = "";
        _count = 0;
        _multiplier = 1;
    }

    public void Escape()
    {
        ResetKeys();
        _anchor = -1;
        if (_beforeInsert is not { } before)
            return;
        _beforeInsert = null;
        if (_insertKeys.Length > 0 && _cursor >= _insertStart && Text != before.Text)
            _lastChange = (_insertKeys, Text[_insertStart.._cursor]);
        _insertKeys = "";
        Remember(before);
        _cursor = Math.Max(_starts[Row], _cursor - 1);
    }

    public void Type(string text)
    {
        text = text.Replace("\r", "").Replace("\t", "  ");
        if (text.Length != 0 && !text.Any(c => c < ' ' && c != '\n'))
            Replace(_cursor, _cursor, text, _cursor + text.Length, true);
    }

    public void Backspace()
    {
        if (InsertMode && _cursor > 0)
        {
            if (_cursor <= _insertStart)
                _insertKeys = "";
            Replace(_cursor - 1, _cursor, "", _cursor - 1);
        }
    }

    public void Delete()
    {
        if (!InsertMode)
            Key('x');
        else if (_cursor < Text.Length)
        {
            _insertKeys = "";
            Replace(_cursor, _cursor + 1, "", _cursor);
        }
    }

    public void Place(int row, int column)
    {
        ResetKeys();
        _insertKeys = "";
        _anchor = -1;
        _columnGoal = -1;
        row = Math.Clamp(row, 0, Lines.Length - 1);
        _cursor = Math.Clamp(_starts[row] + column, _starts[row], InsertMode ? End(row) : Last(row));
    }

    public bool Selected(int row, int col)
    {
        if (!Visual)
            return false;
        var start = Math.Min(_cursor, _anchor);
        var end = Math.Max(_cursor, _anchor);
        return LineMode ? row >= RowOf(start) && row <= RowOf(end)
            : _starts[row] + col >= start && _starts[row] + col <= end;
    }

    private static int Kind(char c) => char.IsWhiteSpace(c) ? 0 : char.IsLetterOrDigit(c) || c == '_' ? 1 : 2;

    private int Word(int pos, char key)
    {
        int Group(int i) => char.IsUpper(key) ? char.IsWhiteSpace(Text[i]) ? 0 : 1 : Kind(Text[i]);
        if (key is 'b' or 'B')
        {
            pos = Math.Max(0, pos - 1);
            while (pos > 0 && Group(pos) == 0)
                pos--;
            while (pos > 0 && Group(pos) == Group(pos - 1))
                pos--;
            return pos;
        }
        if (key is 'w' or 'W')
        {
            if (pos < Text.Length)
            {
                var group = Group(pos);
                while (pos < Text.Length && Group(pos) == group)
                    pos++;
            }
            while (pos < Text.Length && Group(pos) == 0)
                pos++;
            return pos;
        }
        while (pos + 1 < Text.Length && Group(pos + 1) == 0)
            pos++;
        if (pos + 1 < Text.Length)
            pos++;
        while (pos + 1 < Text.Length && Group(pos + 1) == Group(pos))
            pos++;
        return pos;
    }

    public void Move(char key, int count = 1)
    {
        _insertKeys = "";
        var row = Row;
        if (key is 'j' or 'k')
        {
            if (_columnGoal < 0)
                _columnGoal = Column;
            row = Math.Clamp(row + (key == 'k' ? -count : count), 0, Lines.Length - 1);
            _cursor = Math.Min(_starts[row] + _columnGoal, InsertMode ? End(row) : Last(row));
            return;
        }
        _columnGoal = -1;
        _cursor = key switch
        {
            'h' => Math.Max(_starts[row], _cursor - count),
            'l' => Math.Min(End(row), _cursor + count),
            '0' => _starts[row],
            '^' => First(row),
            '$' => End(Math.Min(row + count - 1, Lines.Length - 1)),
            _ => _cursor,
        };
        if (!InsertMode)
            _cursor = Math.Min(_cursor, Last(Row));
    }

    private void Operate(char op, int start, int end, bool lines)
    {
        var first = RowOf(start);
        var last = RowOf(end);
        if (lines)
        {
            start = _starts[first];
            end = End(last);
        }
        if (op is '>' or '<')
        {
            var block = Lines[first..(last + 1)];
            for (var i = 0; i < block.Length; i++)
                block[i] = op == '>' ? "  " + block[i] : block[i][Math.Min(2, block[i].Length - block[i].TrimStart().Length)..];
            if (Replace(_starts[first], End(last), string.Join('\n', block), _starts[first]))
                Move('^');
            return;
        }
        var copy = Text[start..end];
        if (op == 'y')
        {
            _cursor = Math.Min(start, Last(first));
            Yanked?.Invoke(lines ? copy + "\n" : copy);
        }
        else
        {
            var at = start;
            if (lines && op == 'd')
            {
                if (end < Text.Length)
                    end++;
                else if (start > 0)
                {
                    start--;
                    at = _starts[first - 1];
                }
            }
            if (!Replace(start, end, "", at, op == 'c'))
                return;
        }
        _register = copy;
        _wholeLines = lines;
    }

    public event Action<bool, int>? ClipboardRequested;

    public void PasteExternal(string text, bool before, int count)
    {
        if (text.Length == 0 || text.Length > MaxText)
            return;
        if (InsertMode)
        {
            Type(text);
            return;
        }
        text = text.Replace("\r", "").Replace("\t", "  ");
        if (text.Any(c => c < ' ' && c != '\n'))
            return;
        _wholeLines = text.EndsWith('\n');
        _register = _wholeLines ? text[..^1] : text;
        if (_wholeLines || _register.Length > 0)
            Paste(before, count);
    }

    private void Paste(bool before, int count)
    {
        if (_register.Length == 0 && !_wholeLines)
        {
            ClipboardRequested?.Invoke(before, count);
            return;
        }
        if ((_register.Length + (_wholeLines ? 1 : 0)) * count > MaxText)
            return;
        var value = string.Join(_wholeLines ? "\n" : "", Enumerable.Repeat(_register, count));
        if (Visual)
        {
            var a = Math.Min(_anchor, _cursor);
            var b = Math.Max(_anchor, _cursor);
            if (LineMode)
            {
                a = _starts[RowOf(a)];
                b = End(RowOf(b));
            }
            else
                b = Math.Min(b + 1, Text.Length);
            _anchor = -1;
            Replace(a, b, value, a);
        }
        else if (_wholeLines)
        {
            var pos = before ? _starts[Row] : End(Row);
            Replace(pos, pos, before ? value + "\n" : "\n" + value, before ? pos : pos + 1);
        }
        else
        {
            var pos = Math.Min(End(Row), _cursor + (before ? 0 : 1));
            Replace(pos, pos, value, pos + value.Length - 1);
        }
    }

    public void Key(char key)
    {
        if (InsertMode)
        {
            Type(key.ToString());
            return;
        }
        if (key == '.' && !Visual && _pending.Length == 0)
        {
            var change = _lastChange;
            ResetKeys();
            foreach (var command in change.Keys)
                Normal(command);
            if (InsertMode)
            {
                Type(change.Typed);
                Escape();
            }
            return;
        }
        var keys = Pending + new string(key, 1);
        var before = Text;
        var visual = Visual;
        Normal(key);
        if (visual)
            return;
        if (InsertMode)
        {
            _insertKeys = keys;
            _insertStart = _cursor;
        }
        else if (key != 'u' && Text != before)
            _lastChange = (keys, "");
    }

    private void Normal(char key)
    {
        if (_pending != "r" && key is >= '0' and <= '9' && (_count != 0 || key != '0'))
        {
            _count = Math.Min(MaxCount, _count * 10 + key - '0');
            return;
        }
        if (_pending == "r")
        {
            var n = Math.Min(Math.Max(1, _multiplier), End(Row) - _cursor);
            ResetKeys();
            if (n > 0)
                Replace(_cursor, _cursor + n, new string(key, n), _cursor + n - 1);
            return;
        }
        if (_pending.Length == 0 && !Visual && key is 'd' or 'y' or 'c' or '>' or '<' or 'r')
        {
            _pending += new string(key, 1);
            _multiplier = Math.Max(1, _count);
            _count = 0;
            return;
        }
        if (key == 'g' && !_pending.EndsWith('g') ||
            _pending.Length == 1 && _pending != "g" && key is 'a' or 'i')
        {
            _pending += new string(key, 1);
            return;
        }

        var pending = _pending;
        var numbered = _count > 0 || _multiplier > 1;
        var count = Math.Min(MaxCount, _multiplier * Math.Max(_count, 1));
        ResetKeys();
        var row = Row;
        var start = _cursor;
        var end = End(row);
        var op = pending.Length == 0 || pending[0] == 'g' ? '\0' : pending[0];
        if (key is not ('j' or 'k'))
            _columnGoal = -1;
        if (Visual && key is 'd' or 'x' or 'c' or 'y' or '>' or '<')
        {
            var a = Math.Min(_cursor, _anchor);
            var b = Math.Max(_cursor, _anchor);
            var lines = LineMode;
            _anchor = -1;
            Operate(key == 'x' ? 'd' : key, a, lines ? b : Math.Min(Text.Length, b + 1), lines);
            return;
        }
        if (op != '\0' && key == op && pending.Length == 1)
        {
            Operate(op, start, End(Math.Min(row + count - 1, Lines.Length - 1)), true);
            return;
        }
        if (pending.EndsWith('i') || pending.EndsWith('a'))
        {
            if (key != 'w' || start == end)
                return;
            var a = start;
            while (a > _starts[row] && Kind(Text[a - 1]) == Kind(Text[start]))
                a--;
            var b = start;
            while (b < end && Kind(Text[b]) == Kind(Text[start]))
                b++;
            if (pending.EndsWith('a'))
            {
                while (b < end && char.IsWhiteSpace(Text[b]))
                    b++;
            }
            Operate(op, a, b, false);
            return;
        }
        if (pending.EndsWith('g') && key != 'g')
            return;
        if (key is 'G' or 'g')
        {
            var target = key == 'G' && !numbered ? Lines.Length - 1 : Math.Min(count, Lines.Length) - 1;
            if (op != '\0')
                Operate(op, Math.Min(start, _starts[target]), Math.Max(start, _starts[target]), true);
            else
                _cursor = Math.Min(First(target), Last(target));
            return;
        }
        if ("hjkl0^$wWbBeE".Contains(key))
        {
            var word = "wWbBeE".Contains(key);
            var target = start;
            if (word)
            {
                for (var i = 0; i < count; i++)
                    target = Word(target, key);
                if (op == '\0')
                    _cursor = Math.Min(Last(RowOf(target)), target);
            }
            else
            {
                Move(key, count);
                target = _cursor;
            }
            if (op == '\0')
                return;
            _cursor = start;
            if (key == 'l')
                target = Math.Min(end, start + count);
            if (key is '$' or 'e' or 'E')
                target = Math.Min(End(RowOf(target)), target + 1);
            if (key is 'w' or 'W' && target > end && target == First(RowOf(target)))
                target = End(RowOf(target) - 1);
            if (key is 'w' or 'W' && op == 'c' && start < end && !char.IsWhiteSpace(Text[start]))
            {
                while (target > start && char.IsWhiteSpace(Text[target - 1]))
                    target--;
            }
            Operate(op, Math.Min(start, target), Math.Max(start, target), key is 'j' or 'k');
            return;
        }
        if (op != '\0')
            return;

        if (key is 'v' or 'V')
        {
            if (Visual && LineMode == (key == 'V'))
                _anchor = -1;
            else
            {
                if (!Visual)
                    _anchor = start;
                _lineMode = key == 'V';
            }
            return;
        }
        if (key is 'p' or 'P')
        {
            Paste(key == 'P', count);
            return;
        }
        if (key is 'n' or 'N')
        {
            Find(_pattern, _backward ^ (key == 'N'), false);
            return;
        }
        if (Visual)
        {
            if (key == 'o')
                (_anchor, _cursor) = (_cursor, _anchor);
            return;
        }
        switch (key)
        {
            case 'i':
            case 'I':
            case 'a':
            case 'A':
                _beforeInsert = new Snapshot(Text, start);
                _cursor = key switch
                {
                    'I' => First(row),
                    'a' => Math.Min(start + 1, end),
                    'A' => end,
                    _ => start,
                };
                break;
            case 'o':
            case 'O':
                var indent = Text[_starts[row]..First(row)];
                var above = key == 'O';
                var pos = above ? _starts[row] : end;
                Replace(pos, pos, above ? indent + "\n" : "\n" + indent, pos + indent.Length + (above ? 0 : 1), true);
                break;
            case 'x':
            case 's':
                Operate(key == 's' ? 'c' : 'd', start, Math.Min(end, start + count), false);
                break;
            case 'X':
                Operate('d', Math.Max(_starts[row], start - count), start, false);
                break;
            case 'D':
            case 'C':
                Operate(key == 'D' ? 'd' : 'c', start, End(Math.Min(Lines.Length - 1, row + count - 1)), false);
                break;
            case 'S':
            case 'Y':
                Operate(key == 'S' ? 'c' : 'y', start, End(Math.Min(Lines.Length - 1, row + count - 1)), true);
                break;
            case 'J' when row + 1 < Lines.Length:
                var last = Math.Min(Lines.Length - 1, row + Math.Max(2, count) - 1);
                var joined = string.Join(' ', Lines[(row + 1)..(last + 1)].Select(line => line.TrimStart()));
                Replace(end, End(last), (end == _starts[row] || Text[end - 1] == ' ' ? "" : " ") + joined, end);
                break;
            case 'u':
                for (var i = 0; i < count; i++)
                    Undo(false);
                break;
            case '*':
            case '#':
                if (start >= end || Kind(Text[start]) != 1)
                    break;
                var left = start;
                var right = start;
                while (left > 0 && Kind(Text[left - 1]) == 1)
                    left--;
                while (right < Text.Length && Kind(Text[right]) == 1)
                    right++;
                Find(Text[left..right], key == '#');
                break;
        }
    }

    public void Find(string pattern, bool backward, bool remember = true)
    {
        if (pattern.Length == 0)
            pattern = _pattern;
        if (pattern.Length == 0 || Text.Length == 0)
            return;
        if (remember)
        {
            _pattern = pattern;
            _backward = backward;
        }
        var target = backward
            ? Text.LastIndexOf(pattern, _cursor == 0 ? Text.Length - 1 : _cursor - 1, StringComparison.Ordinal)
            : Text.IndexOf(pattern, Math.Min(_cursor + 1, Text.Length), StringComparison.Ordinal);
        if (target < 0)
            target = backward ? Text.LastIndexOf(pattern, StringComparison.Ordinal) : Text.IndexOf(pattern, StringComparison.Ordinal);
        if (target < 0)
            Message?.Invoke("Pattern not found");
        else
        {
            _columnGoal = -1;
            _cursor = target;
        }
    }

    public bool Ex(string command)
    {
        if (int.TryParse(command, out var line) && line > 0)
        {
            Place(line - 1, 0);
            Move('^');
            return true;
        }
        if (command is "undo" or "u" or "redo" or "red")
        {
            Undo(command.StartsWith('r'));
            return true;
        }
        if (command == "clear")
            return Replace(0, Text.Length, "", 0);
        var all = command.StartsWith("%s/");
        if (!all && !command.StartsWith("s/"))
            return false;
        var args = command.Split('/');
        if (args.Length is not (3 or 4) || args[1].Length == 0 || args.Length == 4 && args[3] is not ("" or "g"))
        {
            Message?.Invoke("Use :s/old/new/ or :%s/old/new/g");
            return true;
        }
        var first = all ? 0 : Row;
        var last = all ? Lines.Length - 1 : Row;
        var block = Lines[first..(last + 1)];
        var match = -1;
        for (var i = 0; i < block.Length; i++)
        {
            var at = block[i].IndexOf(args[1], StringComparison.Ordinal);
            if (at < 0)
                continue;
            match = first + i;
            block[i] = args.Length == 4 && args[3] == "g"
                ? block[i].Replace(args[1], args[2])
                : block[i].Remove(at, args[1].Length).Insert(at, args[2]);
        }
        if (match < 0)
            Message?.Invoke("Pattern not found");
        else if (Replace(_starts[first], End(last), string.Join('\n', block), _starts[first]))
            Place(match, 0);
        return true;
    }
}
