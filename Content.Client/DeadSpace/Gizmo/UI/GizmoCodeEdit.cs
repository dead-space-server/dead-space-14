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

    private readonly GizmoVimBuffer _buffer = new();
    private readonly List<string> _errors = new();
    private readonly IInputManager _keys;
    private int _top;
    private int _left;
    private int _watch = -1;
    private int _pageRows = 1;
    private bool _suppressChar;
    private char _prompt;
    private string _cmdline = "";
    private bool _help;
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

    public bool Game { get; set; }
    public string? WatchPrompt { get; set; }

    public GizmoTerminalView Capture(bool empty)
    {
        var prompt = _prompt == '\0' ? "" : $"{_prompt}{_cmdline}";
        return new GizmoTerminalView(1, Text, prompt, _row, _col, Game, File, empty);
    }

    public void Mirror(GizmoTerminalView view)
    {
        if (Text != view.Text && !SetText(view.Text))
            return;

        File = view.File;
        Game = view.Game;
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
        var text = await IoCManager.Resolve<IClipboardManager>().GetText();
        if (Disposed || !HasKeyboardFocus() || text == null || original != _buffer.Lines || _prompt != '\0')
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
        _errors.Clear();
        if (prompt != ':')
            _buffer.Find(line, prompt == '?');
        else if (line.Trim() is "h" or "help")
            _help = true;
        else if (line.Length > 0 && !_buffer.Ex(line))
            Command?.Invoke(line.Trim());
    }

    private void OnRawKey(KeyEventArgs args, KeyEventType type)
    {
        if (type == KeyEventType.Up || !Visible || !HasKeyboardFocus())
            return;
        _suppressChar = false;
        var key = args.Key;
        // Consume arrows while the editor has focus, including key repeats.
        if (key is Keyboard.Key.Left or Keyboard.Key.Right or Keyboard.Key.Up or Keyboard.Key.Down)
        {
            args.Handle();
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
            _buffer.Type("  ");
        else if (!_insert && key is >= Keyboard.Key.A and <= Keyboard.Key.Z)
        {
            // Normal commands use physical keys even with a Russian input layout.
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
        if (args.Function == EngineKeyFunctions.UIClick)
        {
            args.Handle();
            if (_help || _prompt != '\0')
                return;
            var font = PdaArcadeArt.Font(14);
            var height = Math.Max(1f, font.GetLineHeight(1f));
            var pos = args.RelativePixelPosition;
            _buffer.Place(_top + (int) ((pos.Y - 4) / height), _left + (int) (Math.Max(0, pos.X - Gutter(font)) / (height * 0.62f)));
        }
        else if (args.Function == EngineKeyFunctions.TextReleaseFocus)
        {
            LeaveMode();
            args.Handle();
        }
    }

    private static readonly string[] Help =
    {
        "VIM                         Esc / q",
        "i a I A   insert / append",
        "o O       open below / above",
        "h j k l   left down up right",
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
        ":w name   :w  :wq  :e name  :q",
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
            var small = PdaArcadeArt.Font(11);
            var height = Math.Min(small.GetLineHeight(1f), PixelSize.Y / (float) Help.Length);
            for (var i = 0; i < Help.Length; i++)
                handle.DrawString(small, new Vector2(6, i * height), Help[i], i == 0 ? GizmoTermTheme.Accent : GizmoTermTheme.Text);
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

        for (var i = 0; i < rows && _top + i < _lines.Length; i++)
        {
            var index = _top + i;
            var y = 4 + i * lineHeight;
            if (index == _watch)
                handle.DrawRect(new UIBox2(0, y, PixelSize.X, y + lineHeight), GizmoTermTheme.Wash);
            var span = Math.Max(_lines[index].Length, 1);
            for (var col = _left; col < Math.Min(span, _left + columns); col++)
            {
                if (_buffer.Selected(index, col))
                    handle.DrawRect(new UIBox2(origin + col * advance, y, origin + (col + 1) * advance, y + lineHeight - 1), GizmoTermTheme.Selection);
            }

            DrawLine(handle, font, _lines[index], origin, y, advance);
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
        if (WatchPrompt != null)
            status = WatchPrompt.Length > 0 ? WatchPrompt : kind + "VIEW  " + File;
        else if (!HasKeyboardFocus())
            status = "click here, then i to type";
        handle.DrawRect(new UIBox2(0, PixelSize.Y - lineHeight * 2 - 4, PixelSize.X, PixelSize.Y), GizmoTermTheme.Wash);
        handle.DrawString(font, new Vector2(6, PixelSize.Y - lineHeight * 2), status, GizmoTermTheme.Accent);
        if (_errors.Count > 0)
            handle.DrawString(font, new Vector2(6, PixelSize.Y - lineHeight), _errors[0], GizmoTermTheme.Get(GizmoInk.Errors));
    }

    internal static void DrawLine(DrawingHandleScreen handle, Font font, string line, float x, float y, float advance)
    {
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '#')
            {
                handle.DrawString(font, new Vector2(x + i * advance, y), line[i..], GizmoTermTheme.Get(GizmoInk.Comments));
                return;
            }

            if (line[i] == '"')
            {
                var end = line.IndexOf('"', i + 1);
                if (end < 0)
                    end = line.Length - 1;
                var chunk = line[i..(end + 1)];
                handle.DrawString(font, new Vector2(x + i * advance, y), chunk, GizmoTermTheme.Get(GizmoInk.Strings));
                i += chunk.Length;
                continue;
            }

            if (char.IsDigit(line[i]))
            {
                var start = i;
                while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.'))
                    i++;
                handle.DrawString(font, new Vector2(x + start * advance, y), line[start..i], GizmoTermTheme.Get(GizmoInk.Numbers));
                continue;
            }

            if (char.IsLetter(line[i]) || line[i] == '_')
            {
                var start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;
                var word = line[start..i];
                var color = GizmoTermTheme.Get(GizmoParser.IsKeyword(word.ToLowerInvariant()) ? GizmoInk.Keyword : GizmoInk.Code);
                handle.DrawString(font, new Vector2(x + start * advance, y), word, color);
                continue;
            }

            handle.DrawString(font, new Vector2(x + i * advance, y), line[i].ToString(), GizmoTermTheme.Get(GizmoInk.Code));
            i++;
        }
    }
}
