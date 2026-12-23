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
        _window.OnSolder += (step, key) => SendMessage(new GizmoWorkbenchSolderMessage(step, key));
        _window.OnEject += what => SendMessage(new GizmoWorkbenchEjectMessage(what));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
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

public sealed class GizmoWorkbenchWindow : GizmoLabWindow
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IInputManager _input = default!;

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
    private readonly PanelContainer _inventory;
    private readonly BoxContainer _checks;
    private readonly PanelContainer _side;
    private readonly Label _empty;
    private readonly Label _stockEmpty;
    private readonly BoxContainer _warnings;
    private readonly BoxContainer _tools;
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
        parts.AddChild(inventoryScroll);
        _inventory.AddChild(parts);
        middle.AddChild(_inventory);
        middle.AddChild(boardColumn);

        _side = SidePanel(210);
        _checks = SideColumn("gizmo-warnings");
        var warnScroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        _warnings = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        warnScroll.AddChild(_warnings);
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
        root.AddChild(_drawButtons);

        Contents.AddChild(root);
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
        _copper.Visible = state.HasBoard;
        _empty.Visible = !state.HasBoard;
        _inventory.Visible = editable;
        _checks.Visible = editable;
        _side.SetWidth = soldering ? 266 : 210;
        _side.Visible = editable || soldering;
        _tools.Visible = editable;
        _drawButtons.Visible = editable;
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
        if (!_board.Editable || _board.Net is not { } net)
            return;

        if (_dirty)
            Warn(Loc.GetString("gizmo-warn-unsaved"), "#64cfb9");
        if (_board.RotatedWiredPart is { } rotated)
            Warn(Loc.GetString("gizmo-warn-rotated-wired-part", ("part", rotated)), "#64cfb9");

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
        var stored = _state?.Stored.GetValueOrDefault(id) ?? 0;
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
        if (_state is not { Stage: GizmoBoardStage.Etched } || _board.Plan?.Sides.GetValueOrDefault(key, byte.MaxValue) != _board.SolderSide)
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
