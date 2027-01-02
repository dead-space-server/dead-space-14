// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.UserInterface;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Utility;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoPanelBoundUserInterface(EntityUid owner, Enum uiKey) : GizmoBoundUserInterface(owner, uiKey)
{
    private GizmoPanelWindow? _window;

    protected override void OpenWindow()
    {
        _window = CreateGizmoWindow<GizmoPanelWindow>();
        _window.SetDevice(Owner);
        _window.Send += msg => SendMessage(msg);
        SendMessage(new GizmoPanelReady());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is GizmoPanelReady && _window != null)
            SendMessage(new GizmoPanelReady());
        if (message is GizmoMatchView frame)
            _window?.Display(frame, Owner);
        if (message is GizmoPanelView view)
            _window?.Display(view);
    }
}

public sealed class GizmoPanelWindow : GizmoLabWindow
{
    private readonly GizmoWidgetPane _widgets = new();
    private GizmoPanelSkin? _currentSkin;
    public event Action<GizmoPanelInput>? Send;

    public void SetDevice(EntityUid owner) => _widgets.Device = owner;
    internal void SetPreviewIcon(string source, Texture icon) => _widgets.PreviewIcon = (source, icon);

    private (Vector2 Position, Vector2 Size)? _restore;

    private void ExpandWindow(Button button)
    {
        if (_restore is { } restore)
        {
            LayoutContainer.SetPosition(this, restore.Position);
            SetSize = restore.Size;
            _restore = null;
            button.Text = Loc.GetString("gizmo-ui-maximize");
        }
        else if (Parent != null)
        {
            _restore = (Position, Size);
            LayoutContainer.SetPosition(this, Vector2.Zero);
            SetSize = Parent.Size;
            button.Text = Loc.GetString("gizmo-ui-restore");
        }
    }

    private Control GamePad()
    {
        var row = new BoxContainer { HorizontalExpand = true };
        foreach (var (text, key) in new[] { ("◀", "left"), ("▲", "up"), ("▼", "down"), ("▶", "right"), ("A", "act") })
        {
            var button = new Button { Text = text, HorizontalExpand = true };
            button.OnKeyBindDown += ev =>
            {
                if (ev.Function == Robust.Shared.Input.EngineKeyFunctions.UIClick)
                    _game?.Controller?.Invoke(key, true);
            };
            button.OnKeyBindUp += ev =>
            {
                if (ev.Function == Robust.Shared.Input.EngineKeyFunctions.UIClick)
                {
                    _game?.Controller?.Invoke(key, false);
                    _game?.GrabKeyboardFocus();
                }
            };
            row.AddChild(button);
        }
        return row;
    }

    public GizmoPanelWindow()
    {
        Title = "GizmoUI";
        var expand = new Button { Text = Loc.GetString("gizmo-ui-maximize"), VerticalAlignment = VAlignment.Center };
        expand.OnPressed += _ => ExpandWindow(expand);
        if (TitleLabel.Parent is { } header)
        {
            header.AddChild(expand);
            expand.SetPositionInParent(header.ChildCount - 2);
        }
        MinSize = SetSize = new Vector2(680, 426);
        _widgets.Send += msg => Send?.Invoke(msg);
        _newGame.OnPressed += _ => Restart("!new");
        _resume.OnPressed += _ => Restart("!resume");
        Contents.AddChild(_widgets);
    }

    private GizmoGameBoard? _game;
    private Label? _record;
    private readonly Button _newGame = new() { Text = Loc.GetString("gizmo-work-newgame") };
    private readonly Button _resume = new();
    private int _gameSeat = -1;
    private int _gameRevision = -1;

    private void Restart(string action)
    {
        Send?.Invoke(new GizmoPanelInput(action, "", _gameRevision));
        _game?.GrabKeyboardFocus();
    }

    private void ClearGame()
    {
        _newGame.Orphan();
        _resume.Orphan();
        Contents.RemoveAllChildren();
        _game = null;
        _gameSeat = _gameRevision = -1;
        _record = null;
    }

    private void ApplySkin(GizmoPanelSkin? skin)
    {
        if (_currentSkin == skin)
            return;
        _currentSkin = skin;
        foreach (var panel in Children.OfType<PanelContainer>())
            panel.PanelOverride = GizmoChrome.Frame(skin?.Base ?? GizmoChrome.Shell, skin?.Edge ?? GizmoChrome.Edge);
        var accent = skin?.Accent ?? GizmoChrome.Mint;
        var solid = skin?.Name == "foundry";
        WindowHeader.PanelOverride = new StyleBoxFlat(solid ? accent : skin?.Surface ?? GizmoChrome.Inset)
        {
            BorderColor = accent,
            BorderThickness = new Thickness(4, 0, 0, 1),
        };
        TitleLabel.FontColorOverride = solid ? skin!.Contrast : accent;
    }

    public void Display(GizmoMatchView frame, EntityUid owner)
    {
        if (_game != null && _gameRevision != frame.Revision)
            ClearGame();
        if (_game == null)
        {
            ApplySkin(null);
            Contents.RemoveAllChildren();
            var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true };
            _record = new Label();
            _game = new GizmoGameBoard { Panel = owner };
            var header = new BoxContainer();
            _record.HorizontalExpand = true;
            _record.ClipText = true;
            header.AddChild(_record);
            header.AddChild(_newGame);
            header.AddChild(_resume);
            box.AddChild(header);
            box.AddChild(_game);
            if (IoCManager.Resolve<IEntityManager>().TryGetComponent<GizmoPanelComponent>(owner, out var panel) && panel.Portable)
                box.AddChild(GamePad());
            Contents.AddChild(box);
            if (frame.Arcade != null)
            {
                MinSize = new Vector2(520, 390);
                SetSize = new Vector2(900, 620);
            }
            else
                MinSize = SetSize = new Vector2(640, 680);
            _game.GrabKeyboardFocus();
        }
        if (_gameSeat != frame.Seat || _gameRevision != frame.Revision)
        {
            _gameSeat = frame.Seat;
            _gameRevision = frame.Revision;
            _game.HudController = (id, value) => Send?.Invoke(new GizmoPanelInput(id, value, _gameRevision));
            _game.Controller = frame.Seat == 0 ? null : (key, down) =>
                Send?.Invoke(new GizmoPanelInput(key, down ? "down" : "up", _gameRevision));
        }
        if (frame.Arcade is { } arcade)
            Title = Loc.GetString("gizmo-arcade-" + arcade.Map.ToString().ToLowerInvariant());
        else
            Title = Loc.GetString("gizmo-game-program-name");
        _record!.Text = Loc.GetString(frame.Seat == 0 ? "gizmo-match-watch" : "gizmo-match-player",
            ("seat", frame.Seat), ("best", frame.Best));
        _newGame.Visible = _resume.Visible = frame.Seat == 1 && frame.Checkpoint >= 0;
        _resume.Disabled = frame.Checkpoint <= 0;
        _resume.Text = Loc.GetString("gizmo-work-continue") + (frame.Checkpoint > 0 ? $"  {frame.Checkpoint}" : "");
        _game.Receive(frame);
    }

    public void Display(GizmoPanelView view)
    {
        if (_game != null)
        {
            ClearGame();
            Contents.AddChild(_widgets);
            MinSize = new Vector2(680, 426);
            if (_restore == null)
                SetSize = MinSize;
        }
        _widgets.Display(view);
        ApplySkin(_widgets.Skin);
        Title = _widgets.PanelTitle;
    }
}

internal sealed partial class GizmoWidgetPane : ScrollContainer
{
    private readonly BoxContainer _root = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8, HorizontalExpand = true };
    private GizmoCells? Board;

    internal void FitBoard(float height)
    {
        if (Board is not { } board || board.DesiredSize.Y <= 0)
            return;
        var controls = MathF.Max(0, _root.DesiredSize.Y - board.DesiredSize.Y);
        board.Fit(height - controls - 3);
    }

    public string PanelTitle = "GizmoUI";
    public GizmoWidgetPane()
    {
        VerticalExpand = HorizontalExpand = true;
        AddChild(_root);
    }

    private readonly List<Action<Dictionary<string, string>>> _refresh = new();
    internal (string Source, Texture Icon)? PreviewIcon;
    public event Action<GizmoPanelInput>? Send;
    private GizmoPanelView? _view;
    private string _source = "";
    private Color _accent;
    internal GizmoPanelSkin? Skin { get; private set; }
    private readonly Dictionary<(int Size, string Face), VectorFont> _fonts = new();

    private VectorFont GetFont(int size, bool bold = false)
    {
        var face = Skin?.Name == "phosphor" ? "/Fonts/RobotoMono/RobotoMono-Bold.ttf" :
            bold ? "/Fonts/NotoSans/NotoSans-Bold.ttf" : "/EngineFonts/NotoSans/NotoSans-Regular.ttf";
        if (!_fonts.TryGetValue((size, face), out var font))
        {
            var cache = IoCManager.Resolve<IResourceCache>();
            font = new VectorFont(cache.GetResource<FontResource>(face), size);
            _fonts.Add((size, face), font);
        }
        return font;
    }

    public void Display(GizmoPanelView view, GizmoLayout? parsed = null)
    {
        if (view.Layout != "" || _view?.Page != view.Page || _view.Locked != view.Locked || _view.Revision != view.Revision)
        {
            if (view.Layout != "")
                _source = view.Layout;
            var layout = parsed;
            if (layout == null && !GizmoLayout.TryParse(_source, out layout, out _, true))
                return;
            CloseDialog();
            _refresh.Clear();
            _animations.Clear();
            _drops.Clear();
            _drag = null;
            _root.RemoveAllChildren();
            _view = view;
            _accent = layout.Theme switch
            {
                "engineering" or "industrial" => GizmoChrome.Gold,
                "medical" => Color.LightSkyBlue,
                "mono" => Color.White,
                _ => GizmoChrome.Mint,
            };
            if (GizmoLayout.Hex(layout.Accent))
                _accent = Color.FromHex(layout.Accent);
            Skin = GizmoPanelSkin.Create(layout.Skin, layout.Accent);
            if (Skin != null)
                _accent = Skin.Accent;
            PanelTitle = (layout.Title != "" ? layout.Title : $"GizmoUI   {layout.Width * 640} × {layout.Height * 360}   {view.Page}") +
                (view.Locked ? "   [RO]" : "");
            foreach (var node in layout.Root.Children)
                Add(_root, node, view);
        }
        foreach (var refresh in _refresh)
            refresh(view.Values);
    }

    private PanelContainer Group(string background, BoxContainer body)
    {
        if (Skin != null && background == "black")
            return Skin.Group(body);
        var (surface, stripe) = background switch
        {
            _ when GizmoLayout.Hex(background) => (background, GizmoChrome.Edge),
            "green" => ("#103937", GizmoChrome.Mint),
            "blue" => ("#163755", Color.LightSkyBlue),
            "gold" => ("#40301f", GizmoChrome.Gold),
            "red" => ("#492735", Color.Salmon),
            _ => ("#0d161f", GizmoChrome.Edge),
        };
        return GizmoChrome.Card(stripe, body, Color.FromHex(surface));
    }

    private static BoxContainer Column(int gap) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = gap, HorizontalExpand = true,
    };

    private GizmoLabButton Key(string caption, bool locked, Action press)
    {
        var key = new GizmoLabButton(false, Skin) { Text = caption, Disabled = locked, HorizontalExpand = true };
        key.OnPressed += _ => press();
        return key;
    }

    private void Add(Control parent, GizmoWidget widget, GizmoPanelView view)
    {
        if (widget.Access != "" && view.Values.GetValueOrDefault("@" + widget.Access) != "1" ||
            widget.Page != "" && widget.Page != view.Page)
            return;
        var color = widget.Color switch
        {
            _ when GizmoLayout.Hex(widget.Color) => Color.FromHex(widget.Color),
            "red" => Color.Salmon, "green" => Color.LightGreen, "gold" => GizmoChrome.Gold,
            "blue" => Color.LightSkyBlue, "white" => Color.White,
            _ when Skin != null && widget.Kind is "heading" or "readout" => Skin.Ink,
            _ when Skin != null && widget.Kind == "text" => Skin.Dim,
            _ => _accent,
        };
        var start = parent.ChildCount;
        void Submit(string value)
        {
            if (!view.Locked)
                Send?.Invoke(new GizmoPanelInput(widget.Id, value, view.Revision));
        }
        string Read(Dictionary<string, string> data) => data.GetValueOrDefault(widget.Binding, widget.Caption);
        switch (widget.Kind)
        {
            case "pilot" or "camera":
                var enabled = widget.Kind == "pilot" && !view.Locked;
                var pilot = new GizmoPilot(enabled ? Submit : null, widget.Kind == "camera" || widget.Direct, GetFont(12, true));
                parent.AddChild(pilot);
                if (enabled)
                    parent.AddChild(new Label { Text = Loc.GetString("gizmo-pilot-help"), FontColorOverride = _accent });
                _refresh.Add(data => pilot.Camera(data.GetValueOrDefault("$camera"), !widget.Direct || data.GetValueOrDefault("$pilot") == "1"));
                break;
            case "table" when widget.Children.Count > 0 && widget.Children[0].Children.Count is > 0 and <= 8 &&
                widget.Children.All(row => row.Kind == "row" && row.Background == "" && row.Weights.Length == 0 &&
                    row.Children.Count == widget.Children[0].Children.Count):
            case "grid":
                var grid = new GridContainer
                {
                    Columns = widget.Kind == "grid" ? widget.Columns : widget.Children[0].Children.Count,
                    HSeparationOverride = widget.Gap, VSeparationOverride = widget.Gap, HorizontalExpand = true,
                };
                parent.AddChild(grid);
                var cells = widget.Kind == "grid" ? widget.Children : widget.Children.SelectMany(row => row.Children);
                foreach (var cell in cells)
                {
                    var slot = Column(0);
                    grid.AddChild(slot);
                    Add(slot, cell, view);
                }
                break;
            case "row" or "column" or "screen" or "page" or "table" or "scroll" or "when":
                var box = Column(widget.Gap);
                if (widget.Kind == "row")
                    box.Orientation = BoxContainer.LayoutOrientation.Horizontal;
                if (widget.Kind == "scroll")
                {
                    var scroll = new ScrollContainer { HorizontalExpand = true, SetHeight = widget.Height };
                    scroll.AddChild(box);
                    parent.AddChild(scroll);
                }
                else
                    parent.AddChild(widget.Background == "" ? box : Group(widget.Background, box));
                if (widget.Kind == "when")
                    _refresh.Add(data => box.Visible = Read(data) == widget.Match);
                for (var i = 0; i < widget.Children.Count; i++)
                {
                    var slot = box;
                    if (widget.Weights.Length != 0)
                    {
                        slot = Column(0);
                        slot.SizeFlagsStretchRatio = widget.Weights[i];
                        box.AddChild(slot);
                    }
                    Add(slot, widget.Children[i], view);
                }
                break;
            case "cells":
                var board = Board = new GizmoCells(widget, view.Locked, Submit);
                parent.AddChild(board);
                _refresh.Add(data => board.Update(Read(data), data.GetValueOrDefault(widget.Fixed, ""),
                    data.GetValueOrDefault(widget.Selection, "")));
                break;
            case "number":
                var number = new LineEdit
                {
                    HorizontalExpand = true, Editable = !view.Locked,
                    PlaceHolder = $"{widget.Min} ... {widget.Max}",
                    IsValid = s => s.Length <= 8 && (s == "" || s == "-" && widget.Min < 0 ||
                        int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)),
                };
                number.OnTextEntered += args =>
                {
                    if (int.TryParse(args.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) &&
                        value >= widget.Min && value <= widget.Max)
                        Submit(args.Text);
                };
                parent.AddChild(number);
                break;
            case "stepper":
                var stepper = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, HorizontalExpand = true, SeparationOverride = widget.Gap };
                var current = widget.Min;
                var amount = new Label { HorizontalExpand = true, Align = Label.AlignMode.Center, FontColorOverride = color };
                var less = new GizmoLabButton { Text = "-", HorizontalExpand = true };
                var more = new GizmoLabButton { Text = "+", HorizontalExpand = true };
                less.OnPressed += _ => Change(-widget.Step);
                more.OnPressed += _ => Change(widget.Step);
                stepper.AddChild(less);
                stepper.AddChild(amount);
                stepper.AddChild(more);
                parent.AddChild(stepper);
                void UpdateAmount(int n)
                {
                    current = Math.Clamp(n, widget.Min, widget.Max);
                    current -= (current - widget.Min) % widget.Step;
                    amount.Text = current.ToString(CultureInfo.InvariantCulture);
                    less.Disabled = view.Locked || current == widget.Min;
                    more.Disabled = view.Locked || current + widget.Step > widget.Max;
                }
                void Change(int delta)
                {
                    UpdateAmount(current + delta);
                    Submit(current.ToString(CultureInfo.InvariantCulture));
                }
                UpdateAmount(current);
                if (widget.Binding != "")
                    _refresh.Add(data =>
                    {
                        if (int.TryParse(Read(data), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                            UpdateAmount(n);
                    });
                break;
            case "keypad" or "dpad":
                var pad = new GridContainer
                {
                    Columns = widget.InlinePad ? 5 : 3, HorizontalExpand = true,
                    HSeparationOverride = widget.Gap, VSeparationOverride = widget.Gap,
                };
                parent.AddChild(pad);
                foreach (var key in widget.Kind == "keypad"
                             ? new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "clear", "0", "enter" }
                             : widget.InlinePad ? new[] { "left", "up", "stop", "down", "right" }
                             : new[] { "", "up", "", "left", "stop", "right", "", "down", "" })
                {
                    if (key == "")
                    {
                        pad.AddChild(Column(0));
                        continue;
                    }
                    var caption = key switch
                    {
                        "up" => "↑", "left" => "←", "down" => "↓", "right" => "→",
                        "stop" => "STOP", "enter" => "OK", "clear" => "C", _ => key,
                    };
                    caption = widget.Captions?.GetValueOrDefault(key, caption) ?? caption;
                    pad.AddChild(Key(caption, view.Locked, () => Submit(key)));
                }
                break;
            case "tabs" or "list":
                var list = Column(widget.Gap);
                var tabs = widget.Kind == "tabs";
                if (tabs)
                    list.Orientation = BoxContainer.LayoutOrientation.Horizontal;
                parent.AddChild(list);
                var keys = new List<GizmoLabButton>();
                for (var i = 0; i < (tabs ? widget.Choices.Length : 8); i++)
                {
                    var index = i;
                    var item = Key(tabs ? widget.Choices[i] : "", view.Locked, () => Submit(keys[index].Text ?? ""));
                    keys.Add(item);
                    list.AddChild(item);
                }
                string? previous = null;
                _refresh.Add(data =>
                {
                    var raw = Read(data);
                    if (raw == previous)
                        return;
                    previous = raw;
                    if (tabs)
                    {
                        foreach (var key in keys)
                            key.Disabled = view.Locked || key.Text == raw;
                        return;
                    }
                    var entries = GizmoWidget.Items(raw);
                    for (var i = 0; i < keys.Count; i++)
                    {
                        keys[i].Visible = i < entries.Length;
                        keys[i].Text = i < entries.Length ? entries[i] : "";
                    }
                });
                break;
            case "log":
                var records = new Queue<string>();
                string? last = null;
                var log = new Label { HorizontalExpand = true, FontColorOverride = color, FontOverride = GetFont(widget.Size) };
                parent.AddChild(log);
                _refresh.Add(data =>
                {
                    var entry = Read(data);
                    if (entry == last)
                        return;
                    last = entry;
                    if (entry == "")
                        return;
                    if (records.Count == widget.Lines)
                        records.Dequeue();
                    records.Enqueue(entry);
                    log.Text = string.Join("\n", records);
                });
                break;
            case "dialog":
                var prompt = new Button { Disabled = view.Locked, Text = widget.Caption, HorizontalExpand = true };
                prompt.OnPressed += _ => ShowDialog(widget, view);
                parent.AddChild(prompt);
                break;
            case "ledger":
                var loans = new Label { FontColorOverride = color, HorizontalExpand = true, ClipText = true };
                var journal = new ScrollContainer { MaxHeight = 210, HorizontalExpand = true };
                journal.AddChild(loans);
                parent.AddChild(journal);
                _refresh.Add(data => loans.Text = data.GetValueOrDefault("$ledger", ""));
                break;
            case "verb" or "inspect":
                break;
            case "map":
                var map = new GizmoStationMap { Owner = Device, MinSize = new Vector2(280, 300),
                    HorizontalExpand = true, VerticalExpand = true };
                if (!view.Locked)
                    map.Pick = Submit;
                parent.AddChild(map);
                _refresh.Add(data => map.Mark(Read(data)));
                break;
            case "slot":
                var slotRow = new BoxContainer { HorizontalExpand = true };
                Visual(slotRow, widget);
                var slotKey = ConfirmKey(widget, view.Locked);
                string expected = "";
                if (widget.Confirm == "")
                {
                    var direct = new Button { Text = widget.Caption, HorizontalExpand = true, Disabled = view.Locked };
                    direct.OnPressed += _ => Submit(expected);
                    slotRow.AddChild(direct);
                }
                else
                {
                    slotKey.OnPressed += _ => Submit(expected);
                    slotRow.AddChild(slotKey);
                }
                _refresh.Add(data => expected = data.GetValueOrDefault("$" + widget.Source, ""));
                parent.AddChild(slotRow);
                break;
            case "sprite" or "portrait":
                Visual(parent, widget);
                break;
            case "drag" or "drop":
                Transfer(parent, widget, view);
                break;
            case "notice":
                var notice = new Label { FontColorOverride = color, ClipText = true, HorizontalExpand = true, Visible = false };
                var priorNotice = "";
                var until = 0f;
                _refresh.Add(data =>
                {
                    var text = Read(data);
                    if (text == priorNotice)
                        return;
                    priorNotice = text;
                    notice.Text = text;
                    until = _elapsed + 4f;
                    notice.Visible = text != "";
                });
                _animations.Add(_ => { if (_elapsed >= until) notice.Visible = false; });
                parent.AddChild(notice);
                break;
            case "palette":
                Palette(parent, widget, view, Submit);
                break;
            case "button" when widget.Confirm != "":
                var confirm = ConfirmKey(widget, view.Locked);
                confirm.OnPressed += _ => Submit("1");
                parent.AddChild(confirm);
                break;
            case "action":
            case "button" or "switch":
                var toggle = widget.Kind == "switch";
                var button = new GizmoLabButton(widget.Color == "green", Skin)
                {
                    Disabled = view.Locked, Text = widget.Caption, ToggleMode = toggle, HorizontalExpand = true,
                };
                parent.AddChild(button);
                button.OnPressed += _ => Submit(!toggle || button.Pressed ? "1" : "0");
                if (widget.Binding != "")
                    _refresh.Add(data => { if (toggle) button.Pressed = Read(data) == "1"; else button.Text = Read(data); });
                break;
            case "input":
                var input = new LineEdit { Editable = !view.Locked, HorizontalExpand = true, PlaceHolder = widget.Id,
                    IsValid = s => s.Length <= 80 && GizmoLayout.PlainText(s) };
                input.OnTextEntered += args => Submit(args.Text);
                parent.AddChild(input);
                break;
            case "select":
                var options = new OptionButton { Disabled = view.Locked };
                for (var i = 0; i < widget.Choices.Length; i++)
                    options.AddItem(widget.Choices[i], i);
                options.OnItemSelected += e => { options.SelectId(e.Id); Submit(widget.Choices[e.Id]); };
                if (widget.Binding != "")
                    _refresh.Add(data =>
                    {
                        var index = Array.IndexOf(widget.Choices, Read(data));
                        if (index >= 0)
                            options.SelectId(index);
                    });
                parent.AddChild(options);
                break;
            case "slider":
                var slider = new Slider { MinValue = 0, MaxValue = widget.Max, HorizontalExpand = true, MouseFilter = view.Locked ? MouseFilterMode.Ignore : MouseFilterMode.Stop };
                var changing = false;
                slider.OnValueChanged += _ => { if (!changing) Submit(Math.Round(slider.Value).ToString(CultureInfo.InvariantCulture)); };
                if (widget.Binding != "")
                    _refresh.Add(data =>
                    {
                        if (!int.TryParse(Read(data), out var value))
                            return;
                        changing = true;
                        slider.Value = Math.Clamp(value, 0, widget.Max);
                        changing = false;
                    });
                parent.AddChild(slider);
                break;
            case "progress" or "meter" or "chart":
                ProgressBar bar = Skin != null && widget.Kind == "meter"
                    ? new GizmoPanelMeter(Skin, color, Math.Min(24, widget.Max))
                    : new ProgressBar();
                bar.MinValue = 0;
                bar.MaxValue = widget.Max;
                bar.HorizontalExpand = true;
                bar.MinHeight = Skin == null ? 18 : 12;
                if (widget.Color != "" || Skin != null)
                {
                    bar.BackgroundStyleBoxOverride = new StyleBoxFlat(Skin?.Edge ?? GizmoChrome.Inset);
                    bar.ForegroundStyleBoxOverride = new StyleBoxFlat(color);
                }
                var history = new Queue<char>();
                var plot = new Label { FontColorOverride = color };
                if (widget.Kind == "chart")
                    parent.AddChild(plot);
                parent.AddChild(bar);
                float target = 0;
                if (widget.Effect == "smooth")
                    _animations.Add(dt => bar.Value += (target - bar.Value) * Math.Min(1, dt * 10));
                _refresh.Add(data =>
                {
                    if (!float.TryParse(Read(data), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !float.IsFinite(n))
                        n = 0;
                    target = Math.Clamp(n, 0, widget.Max);
                    if (widget.Effect != "smooth")
                        bar.Value = target;
                    if (widget.Kind != "chart")
                        return;
                    if (history.Count >= 48)
                        history.Dequeue();
                    history.Enqueue("▁▂▃▄▅▆▇█"[(int) (bar.Value / widget.Max * 7)]);
                    plot.Text = new string(history.ToArray());
                });
                break;
            default:
                var label = new Label
                {
                    FontColorOverride = color,
                    FontOverride = widget.Kind == "icon" ? null :
                        GetFont(widget.Size, Skin != null && widget.Kind is "heading" or "readout" or "lamp"),
                    MinHeight = widget.Size + 6,
                    Align = widget.Align switch
                    {
                        "center" => Label.AlignMode.Center,
                        "right" => Label.AlignMode.Right,
                        _ => Label.AlignMode.Left,
                    },
                    HorizontalExpand = true,
                };
                parent.AddChild(label);
                if (widget.Kind == "lamp")
                {
                    _refresh.Add(data =>
                    {
                        var active = Read(data) == widget.Match;
                        label.Text = (active ? "● " : "○ ") + widget.Caption;
                        label.FontColorOverride = active ? color : Color.Gray;
                    });
                    break;
                }
                _refresh.Add(data => label.Text = widget.Kind == "icon" ? widget.Caption switch
                {
                    "ok" => "✓", "alert" => "⚠", "power" => "⚡", "robot" => "[o_o]",
                    "heart" => "♥", "arrow" => "➜", "lock" => "[x]", _ => "",
                } : widget.Reading(Read(data)));
                break;
        }
        for (var i = start; i < parent.ChildCount; i++)
            Decorate(parent.GetChild(i), widget);
    }
}
