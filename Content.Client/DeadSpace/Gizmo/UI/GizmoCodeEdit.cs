// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Text;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoCodeEdit : Control
{
    public event Action<string>? Command;

    private readonly List<string> _lines = new() { "" };
    private readonly List<string> _errors = new();
    private int _row;
    private int _col;
    private int _top;
    private int _watch = -1;
    private bool _insert;
    private bool _visual;
    private bool _suppressChar;
    private readonly IInputManager _keys;
    private int _markRow;
    private int _markCol;
    private string _register = "";
    private bool _command;
    private string _cmdline = "";
    private string _file = "";
    private float _blink;

    public string File
    {
        get => _file;
        set => _file = value;
    }

    public bool Game { get; set; }

    public GizmoCodeEdit()
    {
        CanKeyboardFocus = true;
        KeyboardFocusOnClick = true;
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        VerticalExpand = true;
        HorizontalExpand = true;
        MinSize = new Vector2(320, 240);
        _keys = IoCManager.Resolve<IInputManager>();
        OnKeyBindDown += OnKey;
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        _keys.FirstChanceOnKeyEvent += OnRawKey;
    }

    protected override void ExitedTree()
    {
        _keys.FirstChanceOnKeyEvent -= OnRawKey;
        base.ExitedTree();
    }

    public string Text
    {
        get
        {
            var builder = new StringBuilder();
            for (var i = 0; i < _lines.Count; i++)
            {
                if (i > 0)
                    builder.Append('\n');
                builder.Append(_lines[i]);
            }

            return builder.ToString();
        }
    }

    public void SetText(string text)
    {
        _lines.Clear();
        if (text.Length > GizmoGameCartridgeComponent.MaxSource)
            text = text[..GizmoGameCartridgeComponent.MaxSource];
        var split = text.Replace("\r", "").Split('\n');
        var count = Math.Min(split.Length, 400);
        for (var i = 0; i < count; i++)
            _lines.Add(split[i].Length > 200 ? split[i][..200] : split[i]);
        if (_lines.Count == 0)
            _lines.Add("");
        _row = 0;
        _col = 0;
        _top = 0;
    }

    public void Mark(int line)
    {
        _watch = Math.Clamp(line - 1, 0, Math.Max(0, _lines.Count - 1));
        _row = _watch;
        _col = 0;
        _top = Math.Max(0, _watch - 2);
    }

    public void SetErrors(IEnumerable<string> errors)
    {
        _errors.Clear();
        foreach (var error in errors)
        {
            if (_errors.Count >= 12)
                break;
            _errors.Add(error.Length > 160 ? error[..160] : error);
        }
    }

    public void Insert(string text)
    {
        if (text.Length == 0)
            return;
        _insert = true;
        Put(text);
    }

    private void Put(string text)
    {
        foreach (var c in text)
        {
            if (c == '\n')
                BreakLine();
            else if (c == '\r')
                continue;
            else if (c >= ' ')
                Type(c.ToString());
        }
    }

    protected override void KeyboardFocusEntered()
    {
        base.KeyboardFocusEntered();
        _blink = 0;
        TryTextInput(true);
    }

    protected override void KeyboardFocusExited()
    {
        base.KeyboardFocusExited();
        TryTextInput(false);
        _insert = false;
        _visual = false;
        _command = false;
        _cmdline = "";
    }

    private void Yank()
    {
        if (!_visual)
            return;
        var text = Selected();
        _visual = false;
        if (text.Length == 0)
            return;
        _register = text;
        IoCManager.Resolve<IClipboardManager>().SetText(text);
    }

    private async void PasteRegister()
    {
        var text = _register;
        if (text.Length == 0)
            text = await IoCManager.Resolve<IClipboardManager>().GetText();
        if (Disposed || text == null || text.Length == 0)
            return;
        if (text.Length > GizmoGameCartridgeComponent.MaxSource)
            text = text[..GizmoGameCartridgeComponent.MaxSource];
        _visual = false;
        _insert = false;
        Put(text);
    }

    private void TryTextInput(bool on)
    {
        if (on)
            Root?.Window?.TextInputStart();
        else
            Root?.Window?.TextInputStop();
    }

    protected override void TextEntered(GUITextEnteredEventArgs args)
    {
        base.TextEntered(args);
        var text = args.Text;
        if (text.Length == 0)
            return;
        if (_suppressChar)
        {
            _suppressChar = false;
            return;
        }

        if (_command)
        {
            if (_cmdline.Length < 80)
                _cmdline += text;
            return;
        }

        if (!_insert)
        {
            if (!_visual && text == "i")
                _insert = true;
            else if (!_visual && text == ":")
            {
                _command = true;
                _cmdline = "";
            }

            return;
        }

        if (text.Length > 1)
        {
            Insert(text);
            return;
        }

        Type(text);
    }

    private void OnRawKey(KeyEventArgs args, KeyEventType type)
    {
        if (type != KeyEventType.Down || !Visible || !HasKeyboardFocus() || _command || _insert)
            return;
        switch (args.Key)
        {
            case Keyboard.Key.V:
                _visual = !_visual;
                if (_visual)
                {
                    _markRow = _row;
                    _markCol = _col;
                }

                _suppressChar = true;
                break;
            case Keyboard.Key.Y:
                if (!_visual)
                    return;
                Yank();
                _suppressChar = true;
                break;
            case Keyboard.Key.P:
                PasteRegister();
                _suppressChar = true;
                break;
            case Keyboard.Key.H:
                Move(0, -1);
                _suppressChar = true;
                break;
            case Keyboard.Key.J:
                Move(1, 0);
                _suppressChar = true;
                break;
            case Keyboard.Key.K:
                Move(-1, 0);
                _suppressChar = true;
                break;
            case Keyboard.Key.L:
                Move(0, 1);
                _suppressChar = true;
                break;
            case Keyboard.Key.I:
                _visual = false;
                _insert = true;
                _suppressChar = true;
                break;
            default:
                return;
        }

        args.Handle();
    }

    private void OnKey(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.UIClick)
        {
            args.Handle();
            Place(args.RelativePixelPosition);
            _visual = false;
            return;
        }

        if (args.Function == EngineKeyFunctions.TextReleaseFocus)
        {
            args.Handle();
            _insert = false;
            _visual = false;
            _command = false;
            _cmdline = "";
            return;
        }

        if (args.Function == EngineKeyFunctions.TextSubmit || args.Function == EngineKeyFunctions.TextNewline)
        {
            args.Handle();
            if (_command)
            {
                var line = _cmdline.Trim();
                _command = false;
                _cmdline = "";
                if (line.Length > 0)
                    Command?.Invoke(line);
                return;
            }

            if (_insert)
                BreakLine();
            return;
        }

        if (args.Function == EngineKeyFunctions.TextBackspace)
        {
            args.Handle();
            if (_command)
            {
                if (_cmdline.Length > 0)
                    _cmdline = _cmdline[..^1];
                return;
            }

            if (!_insert)
                return;
            var line = _lines[_row];
            if (_col > 0)
            {
                _lines[_row] = line.Remove(_col - 1, 1);
                _col--;
            }
            else if (_row > 0)
            {
                _col = _lines[_row - 1].Length;
                _lines[_row - 1] += line;
                _lines.RemoveAt(_row);
                _row--;
            }

            return;
        }

        if (args.Function == EngineKeyFunctions.TextCursorLeft
            || args.Function == EngineKeyFunctions.TextCursorRight
            || args.Function == EngineKeyFunctions.TextCursorUp
            || args.Function == EngineKeyFunctions.TextCursorDown)
            args.Handle();
    }

    private void Type(string text)
    {
        if (text.Length != 1 || text[0] < ' ')
            return;
        if (Text.Length >= GizmoGameCartridgeComponent.MaxSource || _lines[_row].Length >= 200)
            return;
        var line = _lines[_row];
        _lines[_row] = line.Insert(_col, text);
        _col++;
    }

    private void BreakLine()
    {
        if (_lines.Count >= 400)
            return;
        var line = _lines[_row];
        var rest = _col >= line.Length ? "" : line[_col..];
        _lines[_row] = _col <= 0 ? "" : line[.._col];
        _row++;
        _col = 0;
        _lines.Insert(_row, rest);
    }

    private void Move(int row, int col)
    {
        _row = Math.Clamp(_row + row, 0, _lines.Count - 1);
        _col = Math.Clamp(_col + col, 0, _lines[_row].Length);
    }

    private void Place(Vector2 point)
    {
        var font = PdaArcadeArt.Font(14);
        var lineHeight = Math.Max(1f, font.GetLineHeight(1f));
        var advance = Math.Max(1f, lineHeight * 0.62f);
        var row = _top + (int) ((point.Y - 4) / lineHeight);
        var col = (int) ((point.X - 36) / advance);
        _row = Math.Clamp(row, 0, _lines.Count - 1);
        _col = Math.Clamp(col, 0, _lines[_row].Length);
    }

    private void Ordered(out int r0, out int c0, out int r1, out int c1)
    {
        r0 = _markRow;
        c0 = _markCol;
        r1 = _row;
        c1 = _col;
        if (r0 < r1 || (r0 == r1 && c0 <= c1))
            return;
        (r0, r1) = (r1, r0);
        (c0, c1) = (c1, c0);
    }

    private bool Selected(int row, int col)
    {
        if (!_visual)
            return false;
        Ordered(out var r0, out var c0, out var r1, out var c1);
        if (row < r0 || row > r1)
            return false;
        var length = _lines[row].Length;
        if (length == 0)
            return true;
        if (r0 == r1)
            return col >= c0 && col <= c1 && col < length;
        if (row == r0)
            return col >= c0 && col < length;
        if (row == r1)
            return col <= c1 && col < length;
        return col < length;
    }

    private string Selected()
    {
        if (!_visual)
            return "";
        Ordered(out var r0, out var c0, out var r1, out var c1);
        if (r0 == r1)
        {
            var line = _lines[r0];
            var start = Math.Clamp(c0, 0, line.Length);
            var end = Math.Clamp(c1 + 1, start, line.Length);
            return line[start..end];
        }

        var builder = new StringBuilder();
        builder.Append(_lines[r0][Math.Clamp(c0, 0, _lines[r0].Length)..]);
        for (var row = r0 + 1; row < r1; row++)
        {
            builder.Append('\n');
            builder.Append(_lines[row]);
        }

        builder.Append('\n');
        var last = _lines[r1];
        builder.Append(last[..Math.Clamp(c1 + 1, 0, last.Length)]);
        return builder.ToString();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _blink += args.DeltaSeconds;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        handle.DrawRect(new UIBox2(0, 0, PixelSize.X, PixelSize.Y), GizmoTermTheme.Background);
        var font = PdaArcadeArt.Font(14);
        var lineHeight = font.GetLineHeight(1f);
        var advance = lineHeight * 0.62f;
        var rows = Math.Max(1, (int) ((PixelSize.Y - lineHeight * 4) / lineHeight));
        if (_row < _top)
            _top = _row;
        if (_row >= _top + rows)
            _top = _row - rows + 1;

        for (var i = 0; i < rows && _top + i < _lines.Count; i++)
        {
            var index = _top + i;
            var y = 4 + i * lineHeight;
            if (index == _watch)
                handle.DrawRect(new UIBox2(0, y, PixelSize.X, y + lineHeight), GizmoTermTheme.Accent.WithAlpha(0.18f));
            handle.DrawString(font, new Vector2(4, y), (index + 1).ToString().PadLeft(3), GizmoTermTheme.Muted);
            var span = Math.Max(_lines[index].Length, 1);
            for (var col = 0; col < span; col++)
            {
                if (!Selected(index, col) && !(_lines[index].Length == 0 && Selected(index, 0)))
                    continue;
                if (_lines[index].Length == 0 && col > 0)
                    continue;
                handle.DrawRect(new UIBox2(36 + col * advance, y, 36 + (col + 1) * advance, y + lineHeight - 1), GizmoTermTheme.Text.WithAlpha(0.28f));
            }

            DrawLine(handle, font, _lines[index], 36, y, advance);
            if (HasKeyboardFocus() && index == _row && _blink % 1f < 0.5f)
                handle.DrawRect(new UIBox2(36 + _col * advance, y, 36 + _col * advance + advance * 0.7f, y + lineHeight - 2), GizmoTermTheme.Text.WithAlpha(_insert ? 0.85f : 0.35f));
        }

        var kind = Game ? "GAME  " : "BOARD  ";
        var mode = _visual ? "-- VISUAL --  " : _insert ? "-- INSERT --  " : "-- NORMAL --  ";
        var status = _command
            ? ":" + _cmdline
            : kind + mode + (_file.Length == 0 ? "[no name]" : _file);
        if (!HasKeyboardFocus())
            status = "click here, then i to type";
        handle.DrawRect(new UIBox2(0, PixelSize.Y - lineHeight * 2 - 4, PixelSize.X, PixelSize.Y), GizmoTermTheme.Wash);
        handle.DrawString(font, new Vector2(6, PixelSize.Y - lineHeight * 2), status, GizmoTermTheme.Accent);
        if (_errors.Count > 0)
            handle.DrawString(font, new Vector2(6, PixelSize.Y - lineHeight), _errors[0], Color.FromHex("#ff8a8a"));
    }

    private static void DrawLine(DrawingHandleScreen handle, Font font, string line, float x, float y, float advance)
    {
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '#')
            {
                handle.DrawString(font, new Vector2(x + i * advance, y), line[i..], GizmoTermTheme.Muted);
                return;
            }

            if (line[i] == '"')
            {
                var end = line.IndexOf('"', i + 1);
                if (end < 0)
                    end = line.Length - 1;
                var chunk = line[i..(end + 1)];
                handle.DrawString(font, new Vector2(x + i * advance, y), chunk, GizmoTermTheme.Accent);
                i += chunk.Length;
                continue;
            }

            if (char.IsDigit(line[i]))
            {
                var start = i;
                while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.'))
                    i++;
                handle.DrawString(font, new Vector2(x + start * advance, y), line[start..i], GizmoTermTheme.Accent);
                continue;
            }

            if (char.IsLetter(line[i]) || line[i] == '_')
            {
                var start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;
                var word = line[start..i];
                var color = GizmoParser.IsKeyword(word.ToLowerInvariant()) ? GizmoTermTheme.Accent : GizmoTermTheme.Text;
                handle.DrawString(font, new Vector2(x + start * advance, y), word, color);
                continue;
            }

            handle.DrawString(font, new Vector2(x + i * advance, y), line[i].ToString(), GizmoTermTheme.Text);
            i++;
        }
    }
}
