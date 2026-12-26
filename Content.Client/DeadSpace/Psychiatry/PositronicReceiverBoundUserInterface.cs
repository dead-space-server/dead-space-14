// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Shared.DeadSpace.Psychiatry;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Psychiatry;

public sealed class PositronicReceiverBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private PositronicReceiverWindow? _window;
    internal SignalTrace? Trace => _window?.Trace;

    protected override void Open()
    {
        base.Open();
        _window ??= this.CreateWindow<PositronicReceiverWindow>();
        var psychiatry = EntMan.System<PsychiatryClientSystem>();
        _window.Trace.Perception = () => psychiatry.LocalVisualResponse(true);
        _window.Trace.Reaction = slot => SendMessage(new SignalReactionMessage(slot));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is PositronicSignal signal)
            _window?.Trace.Read(signal);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _window = null;
    }
}

public sealed class PositronicReceiverWindow : GizmoLabWindow
{
    internal readonly SignalTrace Trace = new();

    public PositronicReceiverWindow()
    {
        Title = Loc.GetString("neuro-signal-in");
        Resizable = false;
        MinSize = SetSize = new Vector2(586, 178);
        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
        };
        root.AddChild(Trace);
        root.AddChild(GizmoChrome.Card(GizmoChrome.Mint, new Label
        {
            Text = Loc.GetString("neuro-signal-report"),
            FontColorOverride = GizmoChrome.Text,
        }));
        Contents.AddChild(root);
    }
}

internal sealed class SignalTrace : Control
{
    private static readonly Color Screen = Color.FromHex("#09181f");
    private static readonly Color Grid = Color.FromHex("#223b43");
    private static readonly Color Phosphor = Color.FromHex("#85f1c3");
    private readonly IGameTiming _timing = IoCManager.Resolve<IGameTiming>();
    private readonly Font _font;
    private readonly SignalPulse[] _trace = new SignalPulse[PositronicSignal.Count];
    private readonly string[] _labels = ["01", "02", "03", "04", "05", "06"];
    private PositronicSignal? _signal;
    private int _next;
    private float _position;
    internal Func<VisualResponse>? Perception;
    internal Action<int>? Reaction;
    internal ArraySegment<SignalPulse> Pulses => new(_trace, 0, _next);

    public SignalTrace()
    {
        HorizontalExpand = true;
        MinSize = new Vector2(420, 82);
        MouseFilter = MouseFilterMode.Ignore;
        var font = IoCManager.Resolve<IResourceCache>().GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf");
        _font = new VectorFont(font, 10);
    }

    public void Read(PositronicSignal? signal)
    {
        if (_signal?.Start == signal?.Start && _signal?.Target == signal?.Target)
            return;

        _signal = signal;
        _next = 0;
        _position = 0;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_signal != null)
            Advance(_signal.Position(_timing.CurTime));
    }

    internal void Advance(float position)
    {
        if (_signal is not { } signal)
            return;

        _position = Math.Clamp(position, _position, PositronicSignal.Count);
        while (_next < PositronicSignal.Count && _position > _next)
        {
            var slot = _next++;
            _trace[slot] = signal.Read(slot, Perception?.Invoke() ?? VisualResponse.Still);
            if (_trace[slot] != signal.Pulses[slot])
                Reaction?.Invoke(slot);
        }
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        var step = PixelSize.X / (float) PositronicSignal.Count;
        var height = PixelSize.Y;
        var bottom = MathF.Round(height * 0.66f);
        var top = MathF.Round(height * 0.20f);
        var thickness = MathF.Max(2, MathF.Round(UIScale * 2));
        var cursor = MathF.Round(_position * step);
        h.DrawRect(new UIBox2(0, 0, PixelSize.X, height), Screen);
        for (var i = 0; i < PositronicSignal.Count; i++)
        {
            var left = MathF.Round(i * step);
            var right = MathF.Round((i + 1) * step);
            var live = i == (int) _position;
            Box(left, 0, left + 1, height, Grid);
            Box(left, bottom, right, bottom + 1, GizmoChrome.Edge);
            for (var j = 1; j < 8; j++)
            {
                var x = MathF.Round(left + step * j / 8);
                Box(x, top, x + 1, top + 2, Grid);
                Box(x, bottom - 2, x + 1, bottom + 3, Grid);
            }

            var label = _labels[i];
            var size = h.GetDimensions(_font, label, UIScale);
            var pos = new Vector2((left + right - size.X) / 2, (height + bottom - size.Y) / 2);
            h.DrawString(_font, pos, label, UIScale, live ? GizmoChrome.Gold : GizmoChrome.Dim);
            if (i >= _next)
                continue;

            var start = left;
            switch (_trace[i])
            {
                case SignalPulse.Short:
                    High(0.18f, 0.38f);
                    break;
                case SignalPulse.Long:
                    High(0.18f, 0.82f);
                    break;
                case SignalPulse.Double:
                    High(0.14f, 0.36f);
                    High(0.56f, 0.78f);
                    break;
                case SignalPulse.Triple:
                    High(0.10f, 0.26f);
                    High(0.42f, 0.58f);
                    High(0.74f, 0.90f);
                    break;
            }
            Line(start, right, bottom);

            void High(float rise, float fall)
            {
                var a = MathF.Round(left + step * rise);
                var b = MathF.Round(left + step * fall);
                Line(start, a, bottom);
                if (a < cursor)
                    Box(a, top, a + thickness, bottom + thickness, Phosphor);
                Line(a, b, top);
                if (b < cursor)
                    Box(b, top, b + thickness, bottom + thickness, Phosphor);
                start = b;
            }
        }

        if (_position < PositronicSignal.Count)
            Box(cursor, 1, cursor + thickness, bottom + 5, GizmoChrome.Gold);
        var progress = (float) ((_timing.CurTime - (_signal?.Start ?? TimeSpan.Zero)) / PositronicSignal.Duration);
        Box(0, height - thickness, PixelSize.X * Math.Clamp(1 - progress, 0, 1), height, GizmoChrome.Mint);

        void Line(float a, float b, float y)
        {
            if (a < cursor)
                Box(a, y, MathF.Min(b, cursor), y + thickness, Phosphor);
        }

        void Box(float x, float y, float x2, float y2, Color color) =>
            h.DrawRect(new UIBox2(x, y, x2, y2), color);
    }
}
