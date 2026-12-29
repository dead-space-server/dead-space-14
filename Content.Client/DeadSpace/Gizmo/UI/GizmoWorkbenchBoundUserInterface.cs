// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoWorkbenchBoundUserInterface : BoundUserInterface
{
    private GizmoWorkbenchWindow? _window;

    public GizmoWorkbenchBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GizmoWorkbenchWindow>();
        _window.OnSave += layout => SendMessage(new GizmoWorkbenchSaveLayoutMessage(layout));
        _window.OnBench += message => SendMessage(message);
        _window.OnWipe += () => SendMessage(new GizmoWorkbenchWipeMessage());
        _window.OnSolder += (step, key) => SendMessage(new GizmoWorkbenchSolderMessage(step, key));
        _window.OnEject += what => SendMessage(new GizmoWorkbenchEjectMessage(what));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is GizmoSchematicsMessage schematics)
            _window?.SetSchematics(schematics.Names);
        if (message is GizmoPreviewMessage preview)
            _window?.Inspect(preview.Layout, true);
        if (message is GizmoJointResultMessage result)
            _window?.SetJoint(result);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoWorkbenchBoundUserInterfaceState st)
            _window?.UpdateState(st);
    }
}

public sealed partial class GizmoWorkbenchWindow : GizmoLabWindow
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IInputManager _input = default!;

    public event Action<GizmoBoardLayout>? OnSave;
    public event Action? OnWipe;
    public event Action<SolderStep, string>? OnSolder;
    private readonly SolderGaugeControl _gauge = new();
    public event Action<GizmoWorkbenchEject>? OnEject;

    private readonly PcbBoardControl _board;
    private readonly Label _status;
    private readonly Label _copper;
    private readonly Label _zoomHint;
    private readonly BoxContainer _palette;
    private readonly LineEdit _search = new() { PlaceHolder = Loc.GetString("gizmo-parts-filter") };
    private readonly PanelContainer _inventory;
    private readonly BoxContainer _checks;
    private readonly PanelContainer _side;
    private readonly Label _empty;
    private readonly Label _stockEmpty;
    private readonly BoxContainer _warnings;
    private bool _connections;
    private string _contact = "";
    private readonly LineEdit _pinLabel = new() { PlaceHolder = Loc.GetString("gizmo-contact-label") };
    private readonly BoxContainer _tools;
    public event Action<GizmoBenchMessage>? OnBench;
    private readonly LineEdit _file = new() { MinWidth = 140, HorizontalExpand = true };
    private readonly OptionButton _library = new() { MinWidth = 156, MaxWidth = 300, RectClipContent = true };
    private readonly OptionButton _parts = new() { MinWidth = 105 };
    private readonly OptionButton _scrap = new() { MinWidth = 135 };
    private readonly BoxContainer _service = new() { SeparationOverride = 5 };
    private readonly Button _edit;
    private readonly Button _load;
    private readonly Button _repair;
    private readonly Button _remove;
    private readonly Button _strip;
    private readonly Button _recycle;
    private string[] _names = Array.Empty<string>();
    private string[] _installed = Array.Empty<string>();
    private string[] _stored = Array.Empty<string>();
    private readonly BoxContainer _drawButtons;
    private readonly BoxContainer _solderPanel;
    private readonly Label _solderInfo;
    private readonly Button _solderFinish;
    private readonly Button _layerButton;
    private readonly Dictionary<PcbTool, Button> _toolButtons = new();
    private readonly Button _flip;
    private readonly Dictionary<string, float> _joints = new();

    private GizmoWorkbenchBoundUserInterfaceState? _state;
    private bool _dirty;

    public GizmoWorkbenchWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("gizmo-workbench-title");
        MinSize = SetSize = new Vector2(1040, 660);

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8, VerticalExpand = true };

        var top = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        _status = new Label { HorizontalExpand = true, FontColorOverride = GizmoChrome.Text };
        top.AddChild(_status);
        top.AddChild(Btn("gizmo-workbench-eject-board", () => OnEject?.Invoke(GizmoWorkbenchEject.Board)));
        top.AddChild(Btn("gizmo-workbench-eject-iron", () => OnEject?.Invoke(GizmoWorkbenchEject.Iron)));
        top.AddChild(Btn("gizmo-workbench-eject-parts", () => OnEject?.Invoke(GizmoWorkbenchEject.Parts)));
        root.AddChild(GizmoChrome.Card(GizmoChrome.Mint, top));

        var library = new BoxContainer { SeparationOverride = 5 };
        _file.PlaceHolder = Loc.GetString("gizmo-schematic-name");
        library.AddChild(_library);
        library.AddChild(_file);
        library.AddChild(Btn("gizmo-schematic-save", () => Send(GizmoBenchAction.Save, _file.Text)));
        _load = Btn("gizmo-schematic-load", () => Send(GizmoBenchAction.Load, _file.Text));
        library.AddChild(_load);
        library.AddChild(Btn("gizmo-bench-export", () => Send(GizmoBenchAction.Export)));
        library.AddChild(Btn("gizmo-bench-import", () => Send(GizmoBenchAction.Import)));
        _recycle = Btn("gizmo-bench-recycle", () =>
        {
            if (_scrap.SelectedId >= 0 && _scrap.SelectedId < _stored.Length)
                Send(GizmoBenchAction.Recycle, _stored[_scrap.SelectedId]);
        });
        root.AddChild(library);
        var inspection = new BoxContainer { SeparationOverride = 6 };
        inspection.AddChild(Btn("gizmo-preview-scheme", () => Send(GizmoBenchAction.Preview, _file.Text.Trim())));
        inspection.AddChild(Btn("gizmo-preview-cost", () =>
        {
            if (_state is { HasBoard: true })
                Inspect(_board!.Layout.Clone(), false);
        }));
        inspection.AddChild(new Control { HorizontalExpand = true });
        inspection.AddChild(_scrap);
        inspection.AddChild(_recycle);
        root.AddChild(inspection);
        _library.OnItemSelected += args => SelectSchematic(args.Id);
        _parts.OnItemSelected += args => _parts.SelectId(args.Id);
        _scrap.OnItemSelected += args => _scrap.SelectId(args.Id);

        _tools = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 4 };
        var group = new ButtonGroup();
        foreach (var tool in Enum.GetValues<PcbTool>())
        {
            var button = new GizmoLabButton()
            {
                Text = Loc.GetString("gizmo-tool-" + tool.ToString().ToLowerInvariant()),
                ToggleMode = true,
                Group = group,
                Pressed = tool == PcbTool.Trace,
            };
            var captured = tool;
            button.OnPressed += _ => SetTool(captured);
            _toolButtons[tool] = button;
            _tools.AddChild(button);
        }

        _layerButton = Btn("gizmo-layer-top", ToggleLayer);
        _tools.AddChild(new Control { HorizontalExpand = true });
        _tools.AddChild(_layerButton);
        _tools.AddChild(Btn("gizmo-tool-undo", () => _board!.Undo()));
        _tools.AddChild(Btn("gizmo-tool-redo", () => _board!.Redo()));
        _tools.AddChild(Btn("gizmo-tool-clear", () => _board!.Clear()));
        root.AddChild(_tools);

        var middle = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8, VerticalExpand = true };

        var boardPanel = new PanelContainer
        {
            PanelOverride = GizmoChrome.Frame(Color.FromHex("#0b171b"), GizmoChrome.Edge),
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        _board = new PcbBoardControl { ZoomEnabled = true };
        _board.LayoutChanged += () =>
        {
            _dirty = true;
            RefreshInfo();
            if (_state != null)
                RebuildPalette(_state);
        };
        _board.JointPicked += OnJointPicked;
        _board.Feed += _gauge.Feed;
        _board.Lift += _gauge.Lift;
        _gauge.Step += (step, key) =>
        {
            _board.HighlightJoint = step == SolderStep.Lift ? null : key;
            _board.Feeding = step == SolderStep.Feed;
            OnSolder?.Invoke(step, key);
        };
        boardPanel.AddChild(_board);
        _empty = new Label
        {
            Text = Loc.GetString("gizmo-workbench-no-board"),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            FontColorOverride = GizmoChrome.Dim,
        };
        boardPanel.AddChild(_empty);
        var boardColumn = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true, SeparationOverride = 4 };
        boardColumn.AddChild(boardPanel);
        _zoomHint = new Label { Text = Loc.GetString("gizmo-board-zoom-hint"), FontColorOverride = GizmoChrome.Dim, Visible = false };
        var readout = new BoxContainer { SeparationOverride = 8 };
        _zoomHint.HorizontalExpand = true;
        readout.AddChild(_zoomHint);
        _copper = new Label { FontColorOverride = GizmoChrome.Dim };
        readout.AddChild(_copper);
        boardColumn.AddChild(readout);
        _inventory = SidePanel(282);
        var parts = SideColumn("gizmo-palette");
        var inventoryScroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        _palette = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 3 };
        _stockEmpty = new Label { Text = Loc.GetString("gizmo-palette-empty"), FontColorOverride = GizmoChrome.Dim };
        inventoryScroll.AddChild(_palette);
        _search.OnTextChanged += _ =>
        {
            if (_state != null)
                RebuildPalette(_state);
        };
        parts.AddChild(_search);
        _search.OnTextChanged += _ => RefreshInfo();
        var hold = new Button { Text = Loc.GetString("gizmo-tool-lock"), ToggleMode = true };
        hold.OnToggled += args => _board.LockParts = args.Pressed;
        _board.LayoutChanged += () => hold.Pressed = _board.LockParts;
        parts.AddChild(hold);
        parts.AddChild(inventoryScroll);
        _inventory.AddChild(parts);
        middle.AddChild(_inventory);
        middle.AddChild(boardColumn);

        _side = SidePanel(210);
        _checks = SideColumn("gizmo-warnings");
        var warnScroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        _warnings = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        warnScroll.AddChild(_warnings);
        _checks.AddChild(Btn("gizmo-net-map", () =>
        {
            _connections = !_connections;
            _board.FocusNet = -1;
            _contact = "";
            _pinLabel.Text = "";
            RefreshInfo();
        }));
        _pinLabel.OnTextEntered += args =>
        {
            if (_contact != "")
                _board.LabelContact(_contact, args.Text.Trim());
        };
        _checks.AddChild(_pinLabel);
        _checks.AddChild(warnScroll);
        _side.AddChild(_checks);

        _solderPanel = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 12, Margin = new Thickness(10), Visible = false };
        _solderInfo = new Label { HorizontalExpand = true };
        _solderFinish = Btn("gizmo-solder-finish", FinishSolder, true);
        _solderFinish.Disabled = true;
        _solderPanel.AddChild(GizmoChrome.Header(Loc.GetString("gizmo-solder-station")));
        _flip = Btn("gizmo-solder-flip", () =>
        {
            _board.SetSolderSide((byte) (1 - _board.SolderSide));
            AdvanceInfo();
        });
        _solderPanel.AddChild(_solderInfo);
        _solderPanel.AddChild(_flip);
        _solderPanel.AddChild(GizmoChrome.Card(GizmoChrome.Mint, _gauge));
        _solderPanel.AddChild(new Label { Text = Loc.GetString("gizmo-solder-guide"), FontColorOverride = Color.FromHex("#b9c9d0") });
        _solderPanel.AddChild(new Control { VerticalExpand = true });
        _solderPanel.AddChild(_solderFinish);
        _side.AddChild(_solderPanel);
        middle.AddChild(_side);
        root.AddChild(middle);

        _drawButtons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        var save = Btn("gizmo-workbench-save", () =>
        {
            _dirty = false;
            OnSave?.Invoke(_board.Layout.Clone());
        }, true);
        var rotateKey = _input.GetKeyFunctionButtonString(ContentKeyFunctions.RotateObjectClockwise);
        _drawButtons.AddChild(new Label
        {
            Text = Loc.GetString("gizmo-tool-hint", ("rotate", rotateKey)),
            FontColorOverride = GizmoChrome.Dim,
            HorizontalExpand = true,
        });
        _drawButtons.AddChild(Btn("gizmo-workbench-wipe", () => OnWipe?.Invoke()));
        _drawButtons.AddChild(save);
        _drawButtons.AddChild(Btn("gizmo-bench-begin", () => Send(GizmoBenchAction.Begin), true));
        root.AddChild(_drawButtons);
        _edit = Btn("gizmo-bench-edit", () => Send(GizmoBenchAction.Edit));
        _repair = Btn("gizmo-bench-repair", () => Send(GizmoBenchAction.Repair), true);
        _remove = Btn("gizmo-bench-remove", () =>
        {
            if (_parts.SelectedId >= 0 && _parts.SelectedId < _installed.Length)
                Send(GizmoBenchAction.Remove, _installed[_parts.SelectedId]);
        });
        _strip = Btn("gizmo-bench-strip", () => Send(GizmoBenchAction.Remove));
        _service.AddChild(_edit);
        _service.AddChild(_repair);
        _service.AddChild(_parts);
        _service.AddChild(_remove);
        _service.AddChild(_strip);
        root.AddChild(_service);

        Contents.AddChild(root);
    }

    private GizmoInspectionWindow? _inspection;

    public void Inspect(GizmoBoardLayout layout, bool compare)
    {
        _inspection?.Close();
        var basis = compare && _state is { HasBoard: true } ? _board.Layout : null;
        _inspection = new GizmoInspectionWindow(layout, basis, _proto);
        _inspection.OpenCentered();
    }

    private void Send(GizmoBenchAction action, string key = "")
    {
        var sendDraft = action == GizmoBenchAction.Remove && _board.Editable && _dirty;
        if (sendDraft || action is GizmoBenchAction.Load or GizmoBenchAction.Import)
            _dirty = false;
        OnBench?.Invoke(new GizmoBenchMessage(action, key,
            sendDraft || action is GizmoBenchAction.Save or GizmoBenchAction.Begin or GizmoBenchAction.Export ? _board.Layout.Clone() : null));
    }

    public void SetSchematics(string[] names)
    {
        _names = names;
        _library.Clear();
        _library.AddItem(Loc.GetString("gizmo-schematic-library"), 0);
        for (var i = 0; i < names.Length; i++)
            _library.AddItem(names[i], i + 1);
        SelectSchematic(Array.IndexOf(names, _file.Text.Trim()) + 1);
    }

    internal void SelectSchematic(int index)
    {
        if (index < 0 || index > _names.Length)
            return;
        _library.SelectId(index);
        if (index > 0)
            _file.Text = _names[index - 1];
    }

    private static PanelContainer SidePanel(int width) => new()
    {
        PanelOverride = GizmoChrome.Frame(GizmoChrome.Inset, GizmoChrome.Edge),
        SetWidth = width,
        VerticalExpand = true,
    };

    private static BoxContainer SideColumn(string title)
    {
        var column = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            Margin = new Thickness(10),
        };
        column.AddChild(GizmoChrome.Header(Loc.GetString(title)));
        return column;
    }

    private static Button Btn(string loc, Action act, bool primary = false)
    {
        var button = new GizmoLabButton(primary) { Text = Loc.GetString(loc) };
        button.OnPressed += _ => act();
        return button;
    }

    private void SetTool(PcbTool tool)
    {
        _board.Tool = tool;
        _toolButtons[tool].Pressed = true;
    }

    private void ToggleLayer()
    {
        _board.ActiveLayer = _board.ActiveLayer == 0 ? (byte) 1 : (byte) 0;
        _layerButton.Text = Loc.GetString(_board.ActiveLayer == 0 ? "gizmo-layer-top" : "gizmo-layer-bottom");
    }

    public void UpdateState(GizmoWorkbenchBoundUserInterfaceState state)
    {
        var previous = _state;
        _state = state;
        _board.Installed = state.Installed.ToHashSet();
        _board.Stock = new Dictionary<string, int>(state.Stored);
        foreach (var part in state.Layout.Parts)
        {
            if (_board.Installed.Contains(part.Name))
                _board.Stock[part.Part] = _board.Stock.GetValueOrDefault(part.Part) + 1;
        }
        var editable = state.HasBoard && state.Stage is GizmoBoardStage.Blank or GizmoBoardStage.Drawn;
        var soldering = state.HasBoard && state.Stage == GizmoBoardStage.Soldering;

        _status.Text = !state.HasBoard
            ? Loc.GetString("gizmo-workbench-no-board")
            : Loc.GetString("gizmo-workbench-status", ("stage", Loc.GetString("gizmo-stage-" + state.Stage.ToString().ToLowerInvariant())),
                ("iron", Loc.GetString(state.HasIron ? "gizmo-yes" : "gizmo-no")), ("solder", state.Solder));

        var reset = previous == null || previous.Stage != state.Stage || previous.HasBoard != state.HasBoard ||
                    !_board.Installed.SetEquals(previous.Installed);
        var reload = reset || !_dirty || !editable;
        if (reload && !soldering)
        {
            _board.Joints = state.Stage == GizmoBoardStage.Soldered ? state.Joints : null;
            _board.SetLayout(state.Layout, state.Width, state.Height, state.Copper, state.MaxParts, reset);
            _dirty = false;
        }

        _board.Editable = editable;
        _board.Soldering = soldering;
        _board.Visible = state.HasBoard;
        _zoomHint.Visible = state.HasBoard;
        _copper.Visible = state.HasBoard;
        _empty.Visible = !state.HasBoard;
        _inventory.Visible = editable;
        _checks.Visible = editable;
        _side.SetWidth = soldering ? 266 : 210;
        _side.Visible = editable || soldering;
        _tools.Visible = editable;
        _drawButtons.Visible = editable;
        _service.Visible = state.HasBoard && (soldering || state.Stage == GizmoBoardStage.Soldered || state.Installed.Length > 0);
        _load.Disabled = !editable;
        var selected = _installed.Length > 0 ? _installed.ElementAtOrDefault(_parts.SelectedId) : null;
        var scrap = _stored.Length > 0 ? _stored.ElementAtOrDefault(_scrap.SelectedId) : null;
        _installed = state.Stage == GizmoBoardStage.Soldered ? state.Layout.Parts.Select(p => p.Name).ToArray() : state.Installed;
        _edit.Visible = !editable;
        _repair.Visible = state.Stage == GizmoBoardStage.Soldered;
        _parts.Visible = _remove.Visible = _strip.Visible = _installed.Length > 0;
        _parts.Clear();
        for (var i = 0; i < _installed.Length; i++)
            _parts.AddItem(_installed[i], i);
        if (_installed.Length > 0)
            _parts.SelectId(Math.Max(0, Array.IndexOf(_installed, selected)));
        _stored = state.Stored.Keys.Order().ToArray();
        _scrap.Clear();
        for (var i = 0; i < _stored.Length; i++)
        {
            var id = _stored[i];
            var label = _proto.TryIndex<GizmoPartPrototype>(id, out var part) ? Loc.GetString(part.Name) : id;
            _scrap.AddItem($"{label} ({state.Stored[id]})", i);
        }
        _recycle.Disabled = _stored.Length == 0;
        if (_stored.Length > 0)
            _scrap.SelectId(Math.Max(0, Array.IndexOf(_stored, scrap)));
        _solderPanel.Visible = soldering;
        if (soldering && (previous == null || previous.Stage != state.Stage))
        {
            _board.SetLayout(state.Layout, state.Width, state.Height, state.Copper, state.MaxParts);
            BeginSolder(state);
        }
        else if (!soldering)
        {
            _gauge.Lift();
            _board.SetSolderSide(0);
            _board.Plan = null;
            _board.Joints = state.Stage == GizmoBoardStage.Soldered ? state.Joints : null;
        }
        if (soldering)
        {
            _joints.Clear();
            foreach (var (key, quality) in state.Joints)
                _joints[key] = quality;
            _board.Rebuild();
            AdvanceInfo();
        }

        if (editable)
            RebuildPalette(state);
        RefreshInfo();
    }

    private void RebuildPalette(GizmoWorkbenchBoundUserInterfaceState state)
    {
        _palette.RemoveAllChildren();
        if (_board.PlacePart != null && Remaining(_board.PlacePart) <= 0)
            _board.PlacePart = null;

        foreach (var proto in _proto.EnumeratePrototypes<GizmoPartPrototype>().OrderBy(p => p.Harmful).ThenBy(p => p.Role))
        {
            var left = Remaining(proto.ID);
            if (left <= 0)
                continue;

            var used = _board.Layout.Parts.Count(p => p.Part == proto.ID);
            var name = Loc.GetString(proto.Name);
            var query = _search.Text.Trim();
            if (query.Length > 0 && !name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !proto.Prefix.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !proto.ID.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            var button = new GizmoLabButton
            {
                ToggleMode = true,
                Pressed = _board.PlacePart == proto.ID,
                ToolTip = Loc.GetString("gizmo-palette-tip", ("name", name), ("used", used)),
                HorizontalExpand = true,
            };
            button.Label.Visible = false;
            var entry = new BoxContainer
            {
                HorizontalExpand = true,
                MouseFilter = MouseFilterMode.Ignore,
                Margin = new Thickness(6, 4),
                SeparationOverride = 6,
            };
            var title = new RichTextLabel { HorizontalExpand = true, MouseFilter = MouseFilterMode.Ignore };
            title.SetMessage(name, proto.Harmful ? Color.FromHex("#ff8a6a") : GizmoChrome.Text);
            entry.AddChild(title);
            entry.AddChild(new Label
            {
                Text = left.ToString(),
                FontColorOverride = GizmoChrome.Mint,
                VerticalAlignment = VAlignment.Top,
                MouseFilter = MouseFilterMode.Ignore,
            });
            button.AddChild(entry);
            var id = proto.ID;
            button.OnPressed += _ =>
            {
                _board.PlacePart = id;
                SetTool(PcbTool.Place);
                if (_state != null)
                    RebuildPalette(_state);
            };
            _palette.AddChild(button);
        }

        if (_palette.ChildCount == 0)
            _palette.AddChild(_stockEmpty);
    }

    private void RefreshInfo()
    {
        _copper.Text = Loc.GetString("gizmo-copper", ("used", _board.CopperUsed), ("max", _board.Copper),
            ("parts", _board.Layout.Parts.Count), ("maxParts", _board.MaxParts));
        _copper.FontColorOverride = _board.CopperUsed > _board.Copper * 0.9f ? Color.FromHex("#ffb36a") : Color.White;

        _warnings.RemoveAllChildren();
        _pinLabel.Visible = _connections;
        if (!_board.Editable || _board.Net is not { } net)
            return;

        if (_search.Text.Trim() is { Length: > 0 } query)
        {
            foreach (var part in _board.Layout.Parts)
            {
                if (part.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || part.Part.Contains(query, StringComparison.OrdinalIgnoreCase))
                    Warn($"{part.Name}   [{part.X}, {part.Y}]", "#64cfb9");
            }
        }
        if (_connections)
        {
            foreach (var group in net.PinNet.GroupBy(p => p.Value).OrderByDescending(g => net.ShortNets.Contains(g.Key)))
            {
                var number = group.Key;
                Warn(Loc.GetString("gizmo-net-line", ("id", number)), net.ShortNets.Contains(number) ? "#ff675e" : "#62d7c6");
                foreach (var (pin, _) in group)
                {
                    if (net.Protos[pin.Part] is not { } proto)
                        continue;
                    var contact = _board.Layout.Parts[pin.Part].Name + "." + proto.Pins[pin.Pin].Name;
                    var label = _board.Layout.Contacts.GetValueOrDefault(contact, "");
                    var button = new Button { Text = contact, ToolTip = label, ClipText = true };
                    button.OnPressed += _ =>
                    {
                        _board.FocusNet = number;
                        _contact = contact;
                        _pinLabel.Text = label;
                    };
                    _warnings.AddChild(button);
                    if (label != "")
                        _warnings.AddChild(new Label { Text = label, ClipText = true });
                }
            }
            return;
        }
        if (_dirty)
            Warn(Loc.GetString("gizmo-warn-unsaved"), "#64cfb9");
        if (net.HasShort)
            Warn(Loc.GetString("gizmo-terminal-short"), "#ff675e");
        if (_board.RotatedWiredPart is { } rotated)
            Warn(Loc.GetString("gizmo-warn-rotated-wired-part", ("part", rotated)), "#64cfb9");

        foreach (var group in _board.Layout.Parts.GroupBy(p => p.Part))
        {
            if (Remaining(group.Key) < 0 && _proto.TryIndex<GizmoPartPrototype>(group.Key, out var missing))
                Warn(Loc.GetString("gizmo-workbench-missing-part", ("part", Loc.GetString(missing.Name))) +
                    " × " + -Remaining(group.Key), "#ff9966");
        }
        var hasBattery = false;
        var hasProcessor = false;
        for (var i = 0; i < _board.Layout.Parts.Count; i++)
        {
            if (net.Protos[i] is not { } proto)
                continue;
            var name = _board.Layout.Parts[i].Name;
            hasBattery |= proto.Role == GizmoPartRole.Battery;
            hasProcessor |= proto.Role == GizmoPartRole.Processor;
            if (!net.Powered[i])
                Warn(Loc.GetString("gizmo-warn-unpowered", ("part", name)), "#ff9a6a");
            if (proto.Role is not (GizmoPartRole.Battery or GizmoPartRole.Processor) &&
                proto.Pins.Any(p => p.Kind == GizmoPinKind.Signal) && !net.LinkedToProcessor(i))
                Warn(Loc.GetString("gizmo-warn-will-not-link", ("part", name)), "#64cfb9");
        }

        if (!hasBattery && _board.Layout.Parts.Count > 0)
            Warn(Loc.GetString("gizmo-warn-no-battery"), "#ff9a6a");
        if (!hasProcessor && _board.Layout.Parts.Count > 0)
            Warn(Loc.GetString("gizmo-warn-no-processor"), "#c8c8c8");
        if (!net.HasShort && _warnings.ChildCount == 0 && _board.Layout.Parts.Count > 0)
            Warn(Loc.GetString("gizmo-warn-ok"), "#7dff8a");
    }

    private void Warn(string text, string color)
    {
        var label = new RichTextLabel { HorizontalExpand = true, MouseFilter = MouseFilterMode.Ignore };
        label.SetMessage(text);
        _warnings.AddChild(GizmoChrome.Card(Color.FromHex(color), label));
    }

    private int Remaining(string id)
    {
        var stored = _board.Stock.GetValueOrDefault(id);
        return stored - _board.Layout.Parts.Count(part => part.Part == id);
    }

    public void SetJoint(GizmoJointResultMessage result)
    {
        if (!_board.Soldering || _board.Plan?.Sides.ContainsKey(result.Joint) != true)
            return;
        _joints[result.Joint] = result.Quality;
        _board.Rebuild();
        AdvanceInfo();
    }

    private void BeginSolder(GizmoWorkbenchBoundUserInterfaceState state)
    {
        _joints.Clear();
        _board.Plan = new GizmoSolderPlan(state.Layout, _proto);
        _board.SetSolderSide(0);
        _board.Joints = _joints;
        _board.HighlightJoint = null;
    }

    private void AdvanceInfo()
    {
        if (_board.Plan is not { } plan)
            return;
        var front = 0;
        var back = 0;
        var frontDone = 0;
        var backDone = 0;
        foreach (var (key, side) in plan.Sides)
        {
            if (side == 0)
            {
                front++;
                if (_joints.ContainsKey(key))
                    frontDone++;
            }
            else
            {
                back++;
                if (_joints.ContainsKey(key))
                    backDone++;
            }
        }
        _flip.Text = Loc.GetString(_board.SolderSide == 0 ? "gizmo-solder-to-back" : "gizmo-solder-to-front");
        _solderInfo.Text = Loc.GetString("gizmo-solder-faces", ("front", frontDone), ("top", front),
            ("back", backDone), ("bottom", back));
        _solderFinish.Disabled = plan.Sides.Count == 0 || frontDone < front || backDone < back;
    }

    private void OnJointPicked(string key)
    {
        if (_state is not { Stage: GizmoBoardStage.Soldering } || _board.Plan?.Sides.GetValueOrDefault(key, byte.MaxValue) != _board.SolderSide)
            return;

        if (!_state.HasIron)
        {
            _solderInfo.Text = Loc.GetString("gizmo-workbench-no-iron");
            return;
        }

        _gauge.Begin(key);
    }

    private void FinishSolder()
    {
        if (_solderFinish.Disabled)
            return;

        OnSolder?.Invoke(SolderStep.Finish, "");
    }
}

public sealed partial class GizmoInspectionWindow : GizmoLabWindow
{
    public GizmoInspectionWindow(GizmoBoardLayout layout, GizmoBoardLayout? basis, IPrototypeManager proto)
    {
        Title = Loc.GetString("gizmo-preview-scheme");
        MinSize = SetSize = new Vector2(870, 540);
        var root = new BoxContainer { SeparationOverride = 12 };
        var board = new PcbBoardControl { ZoomEnabled = true, HorizontalExpand = true, VerticalExpand = true, Editable = false };
        var scroll = new ScrollContainer { MinWidth = 266, HScrollEnabled = false };
        var rows = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 3 };
        scroll.AddChild(rows);
        root.AddChild(board);
        root.AddChild(scroll);
        Contents.AddChild(root);
        foreach (var (w, h, copper, max) in new[] { (16, 12, 120, 8), (24, 18, 280, 16), (32, 24, 560, 32) })
        {
            if (GizmoNetlist.Validate(layout, w, h, copper, max, proto) != GizmoLayoutError.None)
                continue;
            board.SetLayout(layout, w, h, copper, max);
            break;
        }

        void Line(string text) => rows.AddChild(new Label { Text = text });
        Line(Loc.GetString("gizmo-preview-cost"));
        var materials = new Dictionary<string, int>();
        var missing = 0;
        var pins = 0;
        foreach (var group in layout.Parts.GroupBy(p => p.Part))
        {
            if (!proto.TryIndex<GizmoPartPrototype>(group.Key, out var item))
                continue;
            var count = group.Count();
            pins += count * item.Pins.Count;
            Line($"{count} × {Loc.GetString(item.Name)}");
            if (!proto.TryIndex<LatheRecipePrototype>(item.Item.Id, out var recipe))
            {
                missing += count;
                continue;
            }
            foreach (var (id, amount) in recipe.Materials)
                materials[id.Id] = materials.GetValueOrDefault(id.Id) + amount * count;
        }
        Line(Loc.GetString("gizmo-preview-resources", ("pins", pins), ("copper", board.CopperUsed)));
        foreach (var (id, amount) in materials.OrderBy(p => p.Key))
            Line($"{id}   {amount}");
        if (missing > 0)
            Line(Loc.GetString("gizmo-preview-missing", ("n", missing)));
        if (basis == null)
            return;
        Line(Loc.GetString("gizmo-preview-diff"));
        foreach (var old in basis.Parts)
        {
            var next = layout.Parts.Find(p => p.Name == old.Name);
            if (next == null || next.Part != old.Part)
                Line("- " + old.Name);
            else if ((old.X, old.Y, old.QuarterTurns) != (next.X, next.Y, next.QuarterTurns))
                Line($"~ {old.Name} [{old.X},{old.Y}] → [{next.X},{next.Y}]  {next.QuarterTurns * 90}°");
        }
        foreach (var part in layout.Parts)
        {
            if (!basis.Parts.Exists(p => p.Name == part.Name && p.Part == part.Part))
                Line("+ " + part.Name);
        }
        Line(Loc.GetString("gizmo-preview-traces", ("add", layout.Traces.Except(basis.Traces).Count()),
            ("del", basis.Traces.Except(layout.Traces).Count())));
        Line(Loc.GetString("gizmo-preview-vias", ("add", layout.Vias.Except(basis.Vias).Count()),
            ("del", basis.Vias.Except(layout.Vias).Count())));
    }
}
