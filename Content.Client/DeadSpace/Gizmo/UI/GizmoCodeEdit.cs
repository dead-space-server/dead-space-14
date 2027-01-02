// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Linq;
using System.Text;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo;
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

    private readonly GizmoVimBuffer _buffer = new();
    private readonly List<string> _errors = new();
    private bool _saveConfirmed;
    private readonly IInputManager _keys;
    private int _top;
    private int _left;
    private int _watch = -1;
    private int _pageRows = 1;
    private bool _suppressChar;
    private char _prompt;
    private string _cmdline = "";
    private bool _help;
    private readonly List<string> _helpLines = new();
    private readonly List<string> _helpSource = new();
    private int _helpWidth;
    private int _helpTop;
    private int _helpRows = 1;
    private string _file = "";
    private float _blink;
    private int _row => _buffer.Row;
    private int _col => _buffer.Column;
    private bool _insert => _buffer.InsertMode;
    private string[] _lines => _buffer.Lines;

    public string File
    {
        get => _file;
        set => _file = value;
    }

    public bool Game { get => _buffer.Game; set => _buffer.Game = value; }
    public bool Panel { get => _buffer.Panel; set => _buffer.Panel = value; }
    public string? WatchPrompt { get; set; }

    public GizmoTerminalView Capture(bool empty)
    {
        var prompt = _prompt == '\0' ? "" : $"{_prompt}{_cmdline}";
        return new GizmoTerminalView(1, Text, prompt, _row, _col, Game, File, empty);
    }

    public (int Top, int Left) ScrollPosition
    {
        get => (_top, _left);
        set => (_top, _left) = value;
    }

    public void Mirror(GizmoTerminalView view)
    {
        if ((Text != view.Text || Game != view.Game) && !SetText(view.Text, view.Game))
            return;

        File = view.File;
        WatchPrompt = view.Prompt;
        _buffer.Place(view.Row, view.Column);
    }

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
        _buffer.Message += message => SetErrors(new[] { message });
        _buffer.ClipboardRequested += PasteFromClipboard;
        _buffer.Yanked += text => IoCManager.Resolve<IClipboardManager>().SetText(text);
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

    public bool CombatUnlocked
    {
        get => _buffer.CombatUnlocked;
        set => _buffer.CombatUnlocked = value;
    }

    public string Text => _buffer.Text;
    internal IReadOnlyList<string> Diagnostics => _errors;

    public bool SetText(string text, bool game)
    {
        var previous = Game;
        Game = game;
        if (SetText(text))
            return true;
        Game = previous;
        return false;
    }

    public bool SetText(string text)
    {
        if (!_buffer.Load(text))
            return false;
        LeaveMode();
        _top = _left = 0;
        _watch = -1;
        _errors.Clear();
        return true;
    }

    public void Mark(int line)
    {
        _watch = Math.Clamp(line - 1, 0, _lines.Length - 1);
        _buffer.Place(_watch, 0);
        _top = Math.Max(0, _watch - 2);
    }

    public void SetSaveResult(GizmoOsSaveResult result)
    {
        SetErrors(new[] { result.Message });
        _saveConfirmed = result.Success;
    }

    public void SetErrors(IEnumerable<string> errors)
    {
        _saveConfirmed = false;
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
        LeaveMode();
        _buffer.Type(text);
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
        LeaveMode();
    }

    private async void PasteFromClipboard(bool before, int count)
    {
        var original = _buffer.Lines;
        var inserting = _insert;
        var text = await IoCManager.Resolve<IClipboardManager>().GetText();
        if (Disposed || !HasKeyboardFocus() || text == null || original != _buffer.Lines ||
            _prompt != '\0' || _help || _insert != inserting)
            return;
        _buffer.PasteExternal(text, before, count);
    }

    private void TryTextInput(bool on)
    {
        if (on)
            Root?.Window?.TextInputStart();
        else
            Root?.Window?.TextInputStop();
    }

    private void LeaveMode()
    {
        _buffer.Escape();
        _prompt = '\0';
        _cmdline = "";
        _help = false;
        _suppressChar = false;
    }

    protected override void TextEntered(GUITextEnteredEventArgs args)
    {
        base.TextEntered(args);
        if (_suppressChar || _help)
        {
            _suppressChar = false;
            return;
        }
        foreach (var key in args.Text)
        {
            if (key < ' ')
                continue;
            if (_prompt != '\0')
            {
                if (_cmdline.Length < 100)
                    _cmdline += new string(key, 1);
            }
            else if (!_insert && key is ':' or '/' or '?' && _buffer.Pending != "r")
            {
                _buffer.Escape();
                _prompt = key;
            }
            else
                _buffer.Key(key);
        }
    }

    private void Submit()
    {
        if (_prompt == '\0')
        {
            if (_insert)
                _buffer.Type("\n");
            else
                _buffer.Move('j');
            return;
        }
        var prompt = _prompt;
        var line = _cmdline;
        LeaveMode();
        if (prompt == ':' && line.Trim() == "errors" && _errors.Count != 0)
        {
            ShowHelp(_errors.ToArray());
            return;
        }
        _errors.Clear();
        if (prompt != ':')
            _buffer.Find(line, prompt == '?');
        else if (line.Trim() is "h" or "help")
            ShowHelp(new[] { Loc.GetString("gizmo-guide-index") }.Concat(Help));
        else if (line.Length > 0 && !EditCommand(line) && !_buffer.Ex(line))
            Command?.Invoke(line.Trim());
    }

    public string[] PartNames = [];

    public readonly Dictionary<string, string[]> PartFields = new();
    public Func<string, string?>? ValueOf;
    private readonly Dictionary<int, int> _folds = new();
    private string? _foldSource;
    private string _hover = "";
    private string _hintSource = "";
    private int _hintColumn = -1;
    private string _hint = "";

    private int NextLine(int row) => _folds.GetValueOrDefault(row, row) + 1;

    private int ViewLine(int y)
    {
        var line = _top;
        for (var i = 0; i < y && line < _lines.Length; i++)
            line = NextLine(line);
        return line;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        _hover = "";
        if (_help || Panel || Game)
            return;
        var font = PdaArcadeArt.Font(14);
        var height = Math.Max(1f, font.GetLineHeight(1f));
        var pos = args.RelativePixelPosition;
        var row = ViewLine((int) ((pos.Y - 4) / height));
        if (row >= _lines.Length || pos.X < Gutter(font))
            return;
        var text = _lines[row];
        var start = _left + (int) ((pos.X - Gutter(font)) / (height * 0.62f));
        static bool Ident(char c) => char.IsLetterOrDigit(c) || c == '_';
        if (start >= text.Length || !Ident(text[start]))
            return;
        var end = start;
        while (start > 0 && Ident(text[start - 1]))
            start--;
        while (end < text.Length && Ident(text[end]))
            end++;
        var name = text[start..end].ToLowerInvariant();
        if (ValueOf?.Invoke(name) is { } value)
            _hover = name + " = " + value;
        else if (PartFields.TryGetValue(name, out var fields))
            _hover = name + "   " + string.Join(" ", fields);
        else if (GizmoParser.Functions.Contains(name) || GizmoParser.Extra.Contains(name))
            _hover = GizmoPartHelp.Signature(name);
    }

    private string Signature()
    {
        var text = _lines[_row];
        if (ReferenceEquals(text, _hintSource) && _hintColumn == _col)
            return _hint;
        _hintSource = text;
        _hintColumn = _col;
        var depth = 0;
        for (var i = Math.Min(text.Length, _col) - 1; i >= 0; i--)
        {
            if (text[i] == ')')
                depth++;
            if (text[i] != '(' || depth-- > 0)
                continue;
            var start = i;
            while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_'))
                start--;
            return _hint = GizmoPartHelp.Signature(text[start..i]);
        }
        return _hint = "";
    }

    private bool EditCommand(string line)
    {
        var args = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 0 || args[0] is not ("rename" or "format" or "unused" or "fold" or "unfold"))
            return false;
        try
        {
            if (args[0] == "unfold")
            {
                _folds.Clear();
                return true;
            }
            if (Panel || Game)
            {
                SetErrors([":board"]);
                return true;
            }
            if (args[0] == "unused")
            {
                ShowHelp([":unused", ..GizmoEditorTools.Unused(Text)]);
                return true;
            }
            if (args[0] == "fold")
            {
                _foldSource = Text;
                foreach (var (first, last) in GizmoEditorTools.Format(Text).Blocks)
                {
                    if (args.Length == 1 && (_row < first || _row > last))
                        continue;
                    _folds[first] = last;
                    if (_row > first && _row <= last)
                        GoTo(first + 1);
                }
                return true;
            }
            var changed = args[0] == "format" ? GizmoEditorTools.Format(Text).Text :
                args.Length == 3 ? GizmoEditorTools.Rename(Text, args[1].ToLowerInvariant(), args[2].ToLowerInvariant(), PartNames) : null;
            if (changed == null || !_buffer.Rewrite(changed))
                SetErrors([Loc.GetString("gizmo-editor-rewrite")]);
        }
        catch (GizmoScriptException e)
        {
            SetErrors([e.Message]);
        }
        return true;
    }


    public void GoTo(int line) => _buffer.Place(Math.Clamp(line, 1, _buffer.Lines.Length) - 1, 0);

    private void CompleteWord()
    {
        var line = _buffer.Lines[_buffer.Row];
        var end = Math.Min(line.Length, _buffer.Column);
        var start = end;
        while (start > 0 && (char.IsLetterOrDigit(line[start - 1]) || line[start - 1] == '_'))
            start--;
        string[]? fields = null;
        if (!Panel && !Game && start > 0)
        {
            var prefix = line[..start].TrimEnd().TrimEnd('"').TrimEnd();
            var at = prefix.LastIndexOf("read(", StringComparison.Ordinal);
            if (at >= 0 && prefix.EndsWith(','))
                PartFields.TryGetValue(prefix[(at + 5)..^1].Trim(), out fields);
            else if (prefix.EndsWith('.'))
            {
                var j = prefix.Length - 1;
                while (j > 0 && (char.IsLetterOrDigit(prefix[j - 1]) || prefix[j - 1] == '_'))
                    j--;
                PartFields.TryGetValue(prefix[j..^1], out fields);
            }
        }
        if (start == end && fields == null)
        {
            _buffer.Type("  ");
            return;
        }
        var word = line[start..end];
        IEnumerable<string> names = Panel
            ? new[] { "screen", "row", "column", "button", "text", "progress", "slider", "icon", "switch", "input",
                "select", "chart", "meter", "page", "style", "theme", "mode", "color", "value", "options" }
            : GizmoParser.Functions.Concat(GizmoParser.Extra).Concat(PartNames)
                .Concat(["function", "return", "continue", "switch", "case", "config", "state", "emit", "await",
                    "after", "const", "repeat", "then", "else", "end", "drive", "grab", "apply", "activate", "throw"]);
        var matches = (fields ?? names).Where(s => s.StartsWith(word, StringComparison.Ordinal)).Distinct().Order().Take(12).ToArray();
        if (matches.Length == 1)
            _buffer.Type(matches[0][word.Length..]);
        else if (matches.Length > 1)
            SetErrors([string.Join("  ", matches)]);
        else
            _buffer.Type("  ");
    }

    private void OnRawKey(KeyEventArgs args, KeyEventType type)
    {
        if (type == KeyEventType.Up || !Visible || !HasKeyboardFocus())
            return;
        _suppressChar = false;
        var key = args.Key;
        if (args.Control && !args.Alt && !args.System && key == Keyboard.Key.S && !_help)
        {
            args.Handle();
            Command?.Invoke("w");
            return;
        }
        if (args.Control || args.Alt || args.System)
            return;
        if (key == Keyboard.Key.Escape)
        {
            LeaveMode();
            args.Handle();
            return;
        }
        if (_help)
        {
            if (key is Keyboard.Key.Q or Keyboard.Key.Return)
                LeaveMode();
            else
                _helpTop = Math.Clamp(key switch
                {
                    Keyboard.Key.Up or Keyboard.Key.K => _helpTop - 1,
                    Keyboard.Key.Down or Keyboard.Key.J => _helpTop + 1,
                    Keyboard.Key.PageUp => _helpTop - _helpRows,
                    Keyboard.Key.PageDown => _helpTop + _helpRows,
                    Keyboard.Key.Home => 0,
                    Keyboard.Key.End => _helpLines.Count,
                    _ => _helpTop,
                }, 0, Math.Max(0, _helpLines.Count - _helpRows));
            _suppressChar = true;
            args.Handle();
            return;
        }
        if (key is Keyboard.Key.Return or Keyboard.Key.NumpadEnter)
        {
            Submit();
            args.Handle();
            return;
        }
        if (key == Keyboard.Key.BackSpace)
        {
            if (_prompt != '\0')
            {
                if (_cmdline.Length > 0)
                    _cmdline = _cmdline[..^1];
                else
                    LeaveMode();
            }
            else
                _buffer.Backspace();
            args.Handle();
            return;
        }
        if (_prompt != '\0')
            return;
        var movement = key switch
        {
            Keyboard.Key.Left => 'h',
            Keyboard.Key.Right => 'l',
            Keyboard.Key.Up => 'k',
            Keyboard.Key.Down => 'j',
            Keyboard.Key.PageUp => 'k',
            Keyboard.Key.PageDown => 'j',
            Keyboard.Key.Home => '0',
            Keyboard.Key.End => '$',
            _ => '\0',
        };
        if (movement != '\0')
        {
            if (key is Keyboard.Key.PageUp or Keyboard.Key.PageDown)
                _buffer.Move(movement, _pageRows);
            else if (_insert)
                _buffer.Move(movement);
            else
                _buffer.Key(movement);
        }
        else if (key == Keyboard.Key.Delete)
            _buffer.Delete();
        else if (_insert && key == Keyboard.Key.Tab)
            CompleteWord();
        else if (!_insert && key is >= Keyboard.Key.A and <= Keyboard.Key.Z)
        {
            var letter = (char) ((args.Shift ? 'A' : 'a') + (int) key - (int) Keyboard.Key.A);
            _buffer.Key(letter);
            _suppressChar = true;
        }
        else
            return;
        args.Handle();
    }

    private int NumberDigits => Math.Max(3, _lines.Length.ToString().Length);

    private float Gutter(Font font)
    {
        var digit = font.GetCharMetrics(new Rune('0'), 1f)?.Advance ?? 12;
        return 6 + NumberDigits * digit + 16;
    }

    private void OnKey(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.TextPaste && HasKeyboardFocus() && !_help && _prompt == '\0')
        {
            args.Handle();
            PasteFromClipboard(true, 1);
            return;
        }
        if (args.Function == EngineKeyFunctions.UIClick)
        {
            args.Handle();
            if (_help || _prompt != '\0')
                return;
            var font = PdaArcadeArt.Font(14);
            var height = Math.Max(1f, font.GetLineHeight(1f));
            var pos = args.RelativePixelPosition;
            _buffer.Place(ViewLine((int) ((pos.Y - 4) / height)), _left + (int) (Math.Max(0, pos.X - Gutter(font)) / (height * 0.62f)));
        }
        else if (args.Function == EngineKeyFunctions.TextReleaseFocus)
        {
            LeaveMode();
            args.Handle();
        }
    }

    public void HideHelp()
    {
        if (_help)
            LeaveMode();
        _helpLines.Clear();
        _helpSource.Clear();
    }

    public void ShowHelp(IEnumerable<string> lines)
    {
        _help = true;
        _helpTop = 0;
        _helpSource.Clear();
        _helpSource.AddRange(lines);
        _helpWidth = -1;
        WrapHelp();
    }

    private void WrapHelp()
    {
        if (_helpWidth == PixelSize.X)
            return;
        _helpWidth = PixelSize.X;
        _helpLines.Clear();
        var font = PdaArcadeArt.Font(12);
        var width = Math.Max(24, (PixelSize.X - 16) / Math.Max(1, font.GetCharMetrics(new Rune('0'), 1f)?.Advance ?? 8));
        _helpLines.AddRange(WrapLines(_helpSource, width));
    }

    internal static IEnumerable<string> WrapLines(IEnumerable<string> lines, int width)
    {
        width = Math.Max(2, width);
        foreach (var line in lines)
        {
            var rest = line;
            while (rest.Length > width)
            {
                var end = rest.LastIndexOf(' ', width);
                if (end < 1)
                    end = char.IsHighSurrogate(rest[width - 1]) ? width - 1 : width;
                yield return rest[..end];
                rest = rest[end..].TrimStart();
            }
            yield return rest;
        }
    }

    private static readonly string[] Help =
    {
        "VIM                         Esc / q",
        "i a I A   insert / append",
        "o O       open below / above",
        "arrows or h j k l   move cursor",
        "w b e     word   0 ^ $   line",
        "gg G 7G   top / end / line 7",
        "v V       select chars / lines",
        "y d c     copy / cut / change",
        "yy dd cc  whole line   3dd  dw",
        "p P       put after / before",
        "x r J     delete replace join",
        ">> <<     indent / unindent",
        "u :redo . undo / redo / repeat",
        "/ ? n N   search / repeat",
        ":%s/a/b/g replace literal text",
        ":wiki  :hub  :nuggets  :help git  :learn  :errors  :q",
        ":make  :step  :flash  :flashcart",
    };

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
        if (_help)
        {
            WrapHelp();
            var small = PdaArcadeArt.Font(12);
            var height = Math.Max(1, small.GetLineHeight(1f));
            _helpRows = Math.Max(1, (int) (PixelSize.Y / height) - 1);
            _helpTop = Math.Min(_helpTop, Math.Max(0, _helpLines.Count - _helpRows));
            for (var i = 0; i < _helpRows && i + _helpTop < _helpLines.Count; i++)
                handle.DrawString(small, new Vector2(6, i * height), _helpLines[_helpTop + i],
                    _helpTop + i == 0 ? GizmoTermTheme.Accent : GizmoTermTheme.Text);
            handle.DrawString(small, new Vector2(6, PixelSize.Y - height), Loc.GetString("gizmo-guide-keys"), GizmoTermTheme.Muted);
            return;
        }
        var rows = _pageRows = Math.Max(1, (int) ((PixelSize.Y - lineHeight * 4) / lineHeight));
        var gutter = Gutter(font);
        var digits = NumberDigits;
        var columns = Math.Max(1, (int) ((PixelSize.X - gutter) / advance));
        _left = Math.Clamp(_left, Math.Max(0, _col - columns + 1), _col);
        var origin = gutter - _left * advance;
        if (_row < _top)
            _top = _row;
        if (_row >= _top + rows)
            _top = _row - rows + 1;

        if (_folds.Count > 0 && (!ReferenceEquals(_foldSource, Text) ||
            _folds.Any(p => _row > p.Key && _row <= p.Value || _top > p.Key && _top <= p.Value)))
            _folds.Clear();
        for (int i = 0, index = _top; i < rows && index < _lines.Length; i++, index = NextLine(index))
        {
            var y = 4 + i * lineHeight;
            if (index == _watch)
                handle.DrawRect(new UIBox2(0, y, PixelSize.X, y + lineHeight), GizmoTermTheme.Wash);
            var span = Math.Max(_lines[index].Length, 1);
            for (var col = _left; col < Math.Min(span, _left + columns); col++)
            {
                if (_buffer.Selected(index, col))
                    handle.DrawRect(new UIBox2(origin + col * advance, y, origin + (col + 1) * advance, y + lineHeight - 1), GizmoTermTheme.Selection);
            }

            DrawLine(handle, font, _folds.ContainsKey(index) ? _lines[index] + "  [...]" : _lines[index], origin, y, advance);
            if (_left > 0)
                handle.DrawRect(new UIBox2(0, y, gutter, y + lineHeight), GizmoTermTheme.Background);
            handle.DrawString(font, new Vector2(6, y), (index + 1).ToString().PadLeft(digits), GizmoTermTheme.Muted);
            if ((WatchPrompt != null || HasKeyboardFocus()) && index == _row && _blink % 1f < 0.5f)
            {
                var x = origin + _col * advance;
                var bottom = y + lineHeight - 1;
                handle.DrawRect(_insert
                    ? new UIBox2(x, y, x + 2, bottom)
                    : new UIBox2(x, bottom - 2, x + advance, bottom), GizmoTermTheme.Get(GizmoInk.Code));
            }
        }

        var kind = Game ? "GAME  " : "BOARD  ";
        var mode = _buffer.LineMode ? "V-LINE" : _buffer.Visual ? "VISUAL" : _insert ? "INSERT" : "NORMAL";
        var status = _prompt != '\0'
            ? new string(_prompt, 1) + _cmdline
            : kind + mode + "  " + (_file.Length == 0 ? "[no name]" : _file) + "  " + _buffer.Pending + "  :help";
        if (_prompt == '\0' && !Panel && !Game)
        {
            if (_insert && Signature() is { Length: > 0 } signature)
                status = signature;
            else if (_hover.Length > 0)
                status = _hover;
        }
        if (WatchPrompt != null)
            status = WatchPrompt.Length > 0 ? WatchPrompt : kind + "VIEW  " + File;
        else if (!HasKeyboardFocus())
            status = "click here, then i to type";
        handle.DrawRect(new UIBox2(0, PixelSize.Y - lineHeight * 2 - 4, PixelSize.X, PixelSize.Y), GizmoTermTheme.Wash);
        handle.DrawString(font, new Vector2(6, PixelSize.Y - lineHeight * 2), status, GizmoTermTheme.Accent);
        if (_errors.Count > 0)
            handle.DrawString(font, new Vector2(6, PixelSize.Y - lineHeight),
                _errors.Count > 1 ? $"[{_errors.Count} :errors] " + _errors[0] : _errors[0],
                GizmoTermTheme.Get(_saveConfirmed ? GizmoInk.Code : GizmoInk.Errors));
    }

    internal static void DrawLine(DrawingHandleScreen handle, Font font, string line, float x, float y, float advance,
        Func<GizmoInk, Color>? palette = null, float scale = 1f)
    {
        Color Ink(GizmoInk ink) => palette?.Invoke(ink) ?? GizmoTermTheme.Get(ink);
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '#')
            {
                handle.DrawString(font, new Vector2(x + i * advance, y), line.AsSpan(i), scale, Ink(GizmoInk.Comments));
                return;
            }

            if (line[i] == '"')
            {
                var end = line.IndexOf('"', i + 1);
                if (end < 0)
                    end = line.Length - 1;
                var chunk = line[i..(end + 1)];
                handle.DrawString(font, new Vector2(x + i * advance, y), chunk, scale, Ink(GizmoInk.Strings));
                i += chunk.Length;
                continue;
            }

            if (char.IsDigit(line[i]))
            {
                var start = i;
                while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.'))
                    i++;
                handle.DrawString(font, new Vector2(x + start * advance, y), line.AsSpan(start, i - start), scale, Ink(GizmoInk.Numbers));
                continue;
            }

            if (char.IsLetter(line[i]) || line[i] == '_')
            {
                var start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;
                var word = line[start..i];
                var color = Ink(GizmoParser.IsKeyword(word.ToLowerInvariant()) ? GizmoInk.Keyword : GizmoInk.Code);
                handle.DrawString(font, new Vector2(x + start * advance, y), word, scale, color);
                continue;
            }

            handle.DrawString(font, new Vector2(x + i * advance, y), line[i].ToString(), scale, Ink(GizmoInk.Code));
            i++;
        }
    }
}
