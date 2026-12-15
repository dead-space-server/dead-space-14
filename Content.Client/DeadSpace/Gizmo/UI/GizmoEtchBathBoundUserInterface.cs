// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoEtchBathBoundUserInterface : BoundUserInterface
{
    private GizmoEtchBathWindow? _window;

    public GizmoEtchBathBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GizmoEtchBathWindow>();
        _window.OnStart += () => SendMessage(new GizmoEtchStartMessage());
        _window.OnPull += () => SendMessage(new GizmoEtchPullMessage());
        _window.OnEject += () => SendMessage(new GizmoEtchEjectMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoEtchBathBoundUserInterfaceState st)
            _window?.UpdateState(st);
    }
}

public sealed class GizmoEtchBathWindow : DefaultWindow
{
    private const float MeterAreaHeight = 38f;

    [Dependency] private readonly IGameTiming _timing = default!;

    public event Action? OnStart;
    public event Action? OnPull;
    public event Action? OnEject;

    private readonly PcbBoardControl _board;
    private readonly EtchMeter _meter;
    private readonly Label _status;
    private readonly BoxContainer _unlinked;
    private readonly Button _start;
    private readonly Button _pull;
    private readonly Button _eject;
    private GizmoEtchBathBoundUserInterfaceState? _state;

    public GizmoEtchBathWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("gizmo-etch-title");
        MinSize = SetSize = new Vector2(640, 560);

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6, VerticalExpand = true };
        _status = new Label();
        root.AddChild(GizmoChrome.Card(GizmoChrome.Gold, _status));
        _unlinked = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        root.AddChild(_unlinked);

        var bath = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(Color.FromHex("#1c2a18")),
            VerticalExpand = true,
            HorizontalExpand = true,
        };
        var layers = new LayoutContainer { VerticalExpand = true, HorizontalExpand = true };
        _board = new PcbBoardControl { Editable = false };
        _meter = new EtchMeter();
        layers.AddChild(_board);
        layers.AddChild(_meter);
        LayoutContainer.SetAnchorPreset(_board, LayoutContainer.LayoutPreset.Wide);
        LayoutContainer.SetMarginBottom(_board, -MeterAreaHeight);
        LayoutContainer.SetAnchorPreset(_meter, LayoutContainer.LayoutPreset.Wide);
        bath.AddChild(layers);
        root.AddChild(bath);

        var buttons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        _start = new Button { Text = Loc.GetString("gizmo-etch-start") };
        _start.OnPressed += _ => OnStart?.Invoke();
        _pull = new Button { Text = Loc.GetString("gizmo-etch-pull") };
        _pull.OnPressed += _ => OnPull?.Invoke();
        _eject = new Button { Text = Loc.GetString("gizmo-etch-eject") };
        _eject.OnPressed += _ => OnEject?.Invoke();
        buttons.AddChild(_start);
        buttons.AddChild(_pull);
        buttons.AddChild(_eject);
        root.AddChild(buttons);
        Contents.AddChild(root);
    }

    public void UpdateState(GizmoEtchBathBoundUserInterfaceState state)
    {
        _state = state;
        _status.Text = !state.HasBoard
            ? Loc.GetString("gizmo-etch-no-board", ("acid", (int) state.Acid), ("need", (int) state.MinAcid))
            : Loc.GetString("gizmo-etch-status", ("stage", Loc.GetString("gizmo-stage-" + state.Stage.ToString().ToLowerInvariant())),
                ("acid", (int) state.Acid), ("need", (int) state.MinAcid));
        if (state.LastQuality >= 0 && !state.Running)
            _status.Text += " " + Loc.GetString("gizmo-etch-last", ("quality", (int) (state.LastQuality * 100)));

        _board.Visible = state.HasBoard && state.Layout != null;
        if (state.Layout != null)
            _board.SetLayout(state.Layout, state.Width, state.Height, int.MaxValue, int.MaxValue);
        ShowUnlinked(state.Stage);
        _board.EtchLow = state.IdealLow;
        _board.EtchHigh = state.IdealHigh;
        _board.EtchProgress = state.Stage == GizmoBoardStage.Drawn || state.Running ? 0f : -1f;

        _meter.Low = state.IdealLow;
        _meter.High = state.IdealHigh;
        _meter.Running = state.Running;
        _start.Disabled = !state.HasBoard || state.Running || state.Stage != GizmoBoardStage.Drawn || state.Acid < state.MinAcid;
        _pull.Disabled = !state.Running;
        _eject.Disabled = !state.HasBoard || state.Running;
    }

    private void ShowUnlinked(GizmoBoardStage stage)
    {
        _unlinked.RemoveAllChildren();
        if (stage != GizmoBoardStage.Drawn || _board.Net is not { } net)
            return;

        var names = new List<string>();
        for (var i = 0; i < net.Layout.Parts.Count; i++)
        {
            if (net.Protos[i] is not { } proto || proto.Role is GizmoPartRole.Battery or GizmoPartRole.Processor)
                continue;
            if (!proto.Pins.Any(p => p.Kind == GizmoPinKind.Signal) || net.LinkedToProcessor(i))
                continue;
            names.Add(net.Layout.Parts[i].Name);
        }

        if (names.Count == 0)
            return;

        _unlinked.AddChild(GizmoChrome.Header(Loc.GetString("gizmo-etch-unlinked-header")));
        foreach (var name in names)
        {
            _unlinked.AddChild(GizmoChrome.Card(Color.FromHex("#ffd23c"), new Label
            {
                Text = Loc.GetString("gizmo-warn-will-not-link", ("part", name)),
            }));
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_state is not { Running: true } state)
            return;

        var progress = (float) (_timing.CurTime - state.StartTime).TotalSeconds * state.Rate;
        _meter.Progress = progress;
        _board.EtchProgress = progress;
    }

    private sealed class EtchMeter : Control
    {
        public float Progress;
        public float Low = 0.8f;
        public float High = 0.94f;
        public bool Running;
        private readonly Random _random = new();
        private readonly List<Vector3> _bubbles = new();

        public EtchMeter()
        {
            MouseFilter = MouseFilterMode.Ignore;
        }

        protected override void FrameUpdate(FrameEventArgs args)
        {
            base.FrameUpdate(args);
            if (Running && _bubbles.Count < 60 && _random.NextDouble() < 0.6)
                _bubbles.Add(new Vector3((float) _random.NextDouble(), 1f, 0.3f + (float) _random.NextDouble() * 0.7f));

            for (var i = _bubbles.Count - 1; i >= 0; i--)
            {
                var bubble = _bubbles[i];
                bubble.Y -= args.DeltaSeconds * 0.25f * bubble.Z;
                if (bubble.Y < 0)
                    _bubbles.RemoveAt(i);
                else
                    _bubbles[i] = bubble;
            }
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);
            var size = PixelSize;
            var bathBottom = MathF.Round(size.Y - MeterAreaHeight * UIScale);
            if (Running)
                handle.DrawRect(new UIBox2(0, 0, size.X, bathBottom), Color.FromHex("#9cff5a").WithAlpha(0.08f));

            foreach (var bubble in _bubbles)
            {
                var radius = 2f + bubble.Z * 4f;
                var position = new Vector2(bubble.X * size.X, bubble.Y * bathBottom);
                if (position.Y + radius <= bathBottom)
                    handle.DrawCircle(position, radius, Color.FromHex("#d8ffb8").WithAlpha(0.35f), false);
            }

            var margin = MathF.Round(12f * UIScale);
            var height = MathF.Round(18f * UIScale);
            var top = MathF.Round((bathBottom + size.Y - height) / 2f);
            var border = MathF.Max(1f, MathF.Round(UIScale));
            var bar = new UIBox2(margin, top, size.X - margin, top + height);
            handle.DrawRect(bar, Color.FromHex("#858a81"));
            bar = new UIBox2(bar.TopLeft + new Vector2(border), bar.BottomRight - new Vector2(border));
            handle.DrawRect(bar, Color.FromHex("#101410"));
            const float scale = 1.3f;
            float X(float t) => bar.Left + MathF.Round(bar.Width * Math.Clamp(t / scale, 0f, 1f));
            handle.DrawRect(new UIBox2(X(Low), bar.Top, X(High), bar.Bottom), Color.FromHex("#3cff6a").WithAlpha(0.6f));
            handle.DrawRect(new UIBox2(X(High), bar.Top, X(scale), bar.Bottom), Color.FromHex("#ff3c3c").WithAlpha(0.25f));
            if (Running)
            {
                var fill = Progress >= Low && Progress <= High ? Color.FromHex("#9cff9c") : Color.FromHex("#e8c35a");
                var inset = MathF.Round(bar.Height / 4f);
                handle.DrawRect(new UIBox2(bar.Left, bar.Top + inset, X(Progress), bar.Bottom - inset), fill);
            }
        }
    }
}
