// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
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
        _window.OnWipe += () => SendMessage(new GizmoWorkbenchWipeMessage());
        _window.OnSolder += joints => SendMessage(new GizmoWorkbenchSolderMessage(joints));
        _window.OnEject += what => SendMessage(new GizmoWorkbenchEjectMessage(what));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoWorkbenchBoundUserInterfaceState st)
            _window?.UpdateState(st);
    }
}

public sealed class GizmoWorkbenchWindow : DefaultWindow
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IInputManager _input = default!;

    public event Action<GizmoBoardLayout>? OnSave;
    public event Action? OnWipe;
    public event Action<Dictionary<string, float>>? OnSolder;
    public event Action<GizmoWorkbenchEject>? OnEject;

    private readonly PcbBoardControl _board;
    private readonly Label _status;
    private readonly Label _copper;
    private readonly Label _zoomHint;
    private readonly BoxContainer _palette;
    private readonly BoxContainer _warnings;
    private readonly BoxContainer _tools;
    private readonly BoxContainer _drawButtons;
    private readonly BoxContainer _solderPanel;
    private readonly Label _solderInfo;
    private readonly Button _solderFinish;
    private readonly Button _layerButton;
    private readonly Dictionary<PcbTool, Button> _toolButtons = new();
    private readonly List<string> _jointOrder = new();
    private readonly Dictionary<string, float> _joints = new();

    private GizmoWorkbenchBoundUserInterfaceState? _state;
    private bool _dirty;

    public GizmoWorkbenchWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("gizmo-workbench-title");
        MinSize = SetSize = new Vector2(1040, 680);

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6, VerticalExpand = true };

        var top = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        _status = new Label { HorizontalExpand = true, FontColorOverride = Color.FromHex("#bfe3c4") };
        top.AddChild(_status);
        top.AddChild(Btn("gizmo-workbench-eject-board", () => OnEject?.Invoke(GizmoWorkbenchEject.Board)));
        top.AddChild(Btn("gizmo-workbench-eject-iron", () => OnEject?.Invoke(GizmoWorkbenchEject.Iron)));
        top.AddChild(Btn("gizmo-workbench-eject-parts", () => OnEject?.Invoke(GizmoWorkbenchEject.Parts)));
        root.AddChild(top);

        _tools = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 4 };
        var group = new ButtonGroup();
        foreach (var tool in Enum.GetValues<PcbTool>())
        {
            var button = new Button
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
        _tools.AddChild(_layerButton);
        _tools.AddChild(Btn("gizmo-tool-undo", () => _board!.Undo()));
        _tools.AddChild(Btn("gizmo-tool-clear", () => _board!.Clear()));
        root.AddChild(_tools);

        var middle = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8, VerticalExpand = true };

        var paletteScroll = new ScrollContainer { MinWidth = 200, VerticalExpand = true, HScrollEnabled = false };
        _palette = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 3 };
        paletteScroll.AddChild(_palette);
        middle.AddChild(paletteScroll);

        var boardPanel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(Color.FromHex("#0b1410")),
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
        boardPanel.AddChild(_board);
        var boardColumn = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true, SeparationOverride = 4 };
        boardColumn.AddChild(boardPanel);
        _zoomHint = new Label { Text = Loc.GetString("gizmo-board-zoom-hint"), FontColorOverride = Color.Gray, Visible = false };
        boardColumn.AddChild(_zoomHint);
        middle.AddChild(boardColumn);

        var side = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4, SetWidth = 240 };
        _copper = new Label();
        side.AddChild(_copper);
        side.AddChild(Legend("#ff5a3c", "gizmo-legend-plus"));
        side.AddChild(Legend("#3c9bff", "gizmo-legend-minus"));
        side.AddChild(Legend("#ffd23c", "gizmo-legend-signal"));
        side.AddChild(Legend("#ff3cf0", "gizmo-legend-short"));
        side.AddChild(GizmoChrome.Header(Loc.GetString("gizmo-warnings")));
        var warnScroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        _warnings = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        warnScroll.AddChild(_warnings);
        side.AddChild(warnScroll);

        _solderPanel = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4, Visible = false };
        _solderInfo = new Label { HorizontalExpand = true };
        _solderFinish = Btn("gizmo-solder-finish", FinishSolder);
        _solderFinish.Disabled = true;
        _solderPanel.AddChild(_solderInfo);
        _solderPanel.AddChild(_solderFinish);
        side.AddChild(_solderPanel);
        middle.AddChild(side);
        root.AddChild(middle);

        _drawButtons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        var save = Btn("gizmo-workbench-save", () =>
        {
            _dirty = false;
            OnSave?.Invoke(_board.Layout.Clone());
        });
        save.StyleClasses.Add("OpenRight");
        _drawButtons.AddChild(save);
        _drawButtons.AddChild(Btn("gizmo-workbench-wipe", () => OnWipe?.Invoke()));
        var rotateKey = _input.GetKeyFunctionButtonString(ContentKeyFunctions.RotateObjectClockwise);
        _drawButtons.AddChild(new Label
        {
            Text = Loc.GetString("gizmo-tool-hint", ("rotate", rotateKey)),
            FontColorOverride = Color.Gray,
            Margin = new Thickness(8, 0, 0, 0),
        });
        root.AddChild(_drawButtons);

        Contents.AddChild(root);
    }

    private static Button Btn(string loc, Action act)
    {
        var button = new Button { Text = Loc.GetString(loc) };
        button.OnPressed += _ => act();
        return button;
    }

    private static Control Legend(string color, string loc)
    {
        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        row.AddChild(new PanelContainer { PanelOverride = new StyleBoxFlat(Color.FromHex(color)), MinSize = new Vector2(14, 14), VerticalAlignment = VAlignment.Center });
        row.AddChild(new Label { Text = Loc.GetString(loc) });
        return row;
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
        _board.Stock = state.Stored;
        var editable = state.HasBoard && state.Stage is GizmoBoardStage.Blank or GizmoBoardStage.Drawn;
        var soldering = state.HasBoard && state.Stage == GizmoBoardStage.Etched;

        _status.Text = !state.HasBoard
            ? Loc.GetString("gizmo-workbench-no-board")
            : Loc.GetString("gizmo-workbench-status", ("stage", Loc.GetString("gizmo-stage-" + state.Stage.ToString().ToLowerInvariant())),
                ("iron", Loc.GetString(state.HasIron ? "gizmo-yes" : "gizmo-no")), ("solder", state.Solder));

        var reload = previous == null || !_dirty || previous.Stage != state.Stage || previous.HasBoard != state.HasBoard || !editable;
        if (reload && !soldering)
        {
            _board.Joints = state.Stage == GizmoBoardStage.Soldered ? state.Joints : null;
            _board.SetLayout(state.Layout, state.Width, state.Height, state.Copper, state.MaxParts, previous?.Stage != state.Stage);
            _dirty = false;
        }

        _board.Editable = editable;
        _board.Soldering = soldering;
        _board.Visible = state.HasBoard;
        _zoomHint.Visible = state.HasBoard;
        _tools.Visible = editable;
        _drawButtons.Visible = editable;
        _solderPanel.Visible = soldering;
        if (soldering && (previous == null || previous.Stage != state.Stage))
        {
            _board.SetLayout(state.Layout, state.Width, state.Height, state.Copper, state.MaxParts);
            BeginSolder(state);
        }
        else if (!soldering)
            _board.Joints = state.Stage == GizmoBoardStage.Soldered ? state.Joints : null;

        RebuildPalette(state);
        RefreshInfo();
    }

    private void RebuildPalette(GizmoWorkbenchBoundUserInterfaceState state)
    {
        _palette.RemoveAllChildren();
        _palette.AddChild(GizmoChrome.Header(Loc.GetString("gizmo-palette")));
        if (_board.PlacePart != null && Remaining(_board.PlacePart) <= 0)
            _board.PlacePart = null;

        foreach (var proto in _proto.EnumeratePrototypes<GizmoPartPrototype>().OrderBy(p => p.Harmful).ThenBy(p => p.Role))
        {
            var stored = state.Stored.GetValueOrDefault(proto.ID);
            var left = Remaining(proto.ID);
            if (left <= 0)
                continue;

            var used = _board.Layout.Parts.Count(p => p.Part == proto.ID);
            var button = new Button
            {
                Text = Loc.GetString("gizmo-palette-entry", ("name", Loc.GetString(proto.Name)), ("stored", left)),
                ToggleMode = true,
                Pressed = _board.PlacePart == proto.ID,
                ToolTip = Loc.GetString("gizmo-palette-tip", ("pins", string.Join(", ", proto.Pins.Select(p => p.Name))), ("used", used), ("stored", stored)),
                HorizontalExpand = true,
            };
            button.Label.FontColorOverride = proto.Harmful ? Color.FromHex("#ff8a6a") : Color.White;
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
    }

    private void RefreshInfo()
    {
        _copper.Text = Loc.GetString("gizmo-copper", ("used", _board.CopperUsed), ("max", _board.Copper),
            ("parts", _board.Layout.Parts.Count), ("maxParts", _board.MaxParts));
        _copper.FontColorOverride = _board.CopperUsed > _board.Copper * 0.9f ? Color.FromHex("#ffb36a") : Color.White;

        _warnings.RemoveAllChildren();
        if (_board.Net is not { } net)
            return;

        if (_dirty)
            Warn(Loc.GetString("gizmo-warn-unsaved"), "#ffd23c");
        if (_board.RotatedWiredPart is { } rotated)
            Warn(Loc.GetString("gizmo-warn-rotated-wired-part", ("part", rotated)), "#ffd23c");
        if (net.HasShort)
            Warn(Loc.GetString("gizmo-warn-short"), "#ff3cf0");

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
                Warn(Loc.GetString("gizmo-warn-will-not-link", ("part", name)), "#ffd23c");
        }

        if (!hasBattery && _board.Layout.Parts.Count > 0)
            Warn(Loc.GetString("gizmo-warn-no-battery"), "#ff9a6a");
        if (!hasProcessor && _board.Layout.Parts.Count > 0)
            Warn(Loc.GetString("gizmo-warn-no-processor"), "#c8c8c8");
        if (_warnings.ChildCount == 0 && _board.Layout.Parts.Count > 0)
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
        var stored = _state?.Stored.GetValueOrDefault(id) ?? 0;
        return stored - _board.Layout.Parts.Count(part => part.Part == id);
    }

    private void BeginSolder(GizmoWorkbenchBoundUserInterfaceState state)
    {
        _jointOrder.Clear();
        _joints.Clear();
        foreach (var part in state.Layout.Parts)
        {
            if (!_proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                continue;
            foreach (var pin in proto.Pins)
                _jointOrder.Add(GizmoNetlist.JointKey(part, pin));
        }

        _board.Joints = _joints;
        _board.HighlightJoint = null;
        _board.Rebuild();
        AdvanceInfo();
    }

    private void AdvanceInfo()
    {
        _solderInfo.Text = Loc.GetString("gizmo-solder-progress", ("done", _joints.Count), ("total", _jointOrder.Count));
        _solderFinish.Disabled = _jointOrder.Count == 0 || _joints.Count < _jointOrder.Count;
    }

    private void OnJointPicked(string key)
    {
        if (_state is not { Stage: GizmoBoardStage.Etched } || !_jointOrder.Contains(key) || _joints.ContainsKey(key))
            return;

        if (!_state.HasIron)
        {
            _solderInfo.Text = Loc.GetString("gizmo-workbench-no-iron");
            return;
        }

        _joints[key] = 1f;
        _board.HighlightJoint = key;
        AdvanceInfo();
    }

    private void FinishSolder()
    {
        if (_jointOrder.Count == 0 || _joints.Count < _jointOrder.Count)
            return;

        OnSolder?.Invoke(new Dictionary<string, float>(_joints));
    }
}
