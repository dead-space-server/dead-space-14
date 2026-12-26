// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.UI;
using Content.Client.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Client.DeadSpace.Psychiatry;

public sealed class EncephalographBoundUserInterface : BoundUserInterface
{
    private EncephalographWindow? _window;

    public EncephalographBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window ??= this.CreateWindow<EncephalographWindow>();
        _window.Transmit = () => SendMessage(new StartSignalMessage());
        _window.Print = target => SendMessage(new PrintEncephalographMessage(target));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is not EncephalographBoundUserInterfaceState st)
            return;
        _window?.Update(st);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _window = null;
    }
}

public sealed class EncephalographWindow : GizmoLabWindow
{
    internal Action? Transmit;
    internal Action<NetEntity>? Print;
    private readonly GizmoLabButton _print = new()
    {
        Text = Loc.GetString("neuro-print"),
        ToolTip = Loc.GetString("neuro-print-help"),
        Disabled = true,
    };
    private readonly GizmoLabButton _transmit = new()
    {
        Text = Loc.GetString("neuro-signal-send"),
        ToolTip = Loc.GetString("neuro-signal-help"),
        Visible = false,
    };
    private readonly SignalTrace _signal = new() { Visible = false };
    private readonly EegMonitor _monitor = new() { HorizontalExpand = true, VerticalExpand = true };
    private readonly Label _source = new() { FontColorOverride = GizmoChrome.Mint };
    private readonly Label _coverage = new() { FontColorOverride = GizmoChrome.Text };
    private readonly Label _reading = new();
    private readonly BoxContainer _meter = new() { SeparationOverride = 10 };
    private readonly PressureMeter _pressureBar = new()
    {
        HorizontalExpand = true,
        VerticalAlignment = VAlignment.Center,
        MinSize = new Vector2(90, 10),
    };
    private EncephalographBoundUserInterfaceState? _previous;

    public EncephalographWindow()
    {
        Title = Loc.GetString("psychiatry-enceph-title");
        MinSize = new Vector2(780, 478);
        SetSize = new Vector2(910, 550);
        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            VerticalExpand = true,
        };
        var top = new BoxContainer { SeparationOverride = 6 };
        top.AddChild(GizmoChrome.Card(GizmoChrome.Mint, _source));
        top.AddChild(GizmoChrome.Card(GizmoChrome.Mint, _coverage));
        _meter.AddChild(_reading);
        _meter.AddChild(_pressureBar);
        top.AddChild(GizmoChrome.Card(GizmoChrome.Gold, _meter));
        _transmit.OnPressed += _ => Transmit?.Invoke();
        top.AddChild(_transmit);
        _print.OnPressed += _ =>
        {
            if (_previous != null)
                Print?.Invoke(_previous.Target);
        };
        top.AddChild(_print);
        root.AddChild(top);
        var screen = new PanelContainer
        {
            PanelOverride = GizmoChrome.Frame(GizmoChrome.Inset, GizmoChrome.Edge),
            VerticalExpand = true,
        };
        screen.AddChild(_monitor);
        root.AddChild(screen);
        root.AddChild(_signal);
        Contents.AddChild(root);
    }

    public void Update(EncephalographBoundUserInterfaceState state)
    {
        var previous = _previous;
        _previous = state;
        var changed = previous?.Positronic != state.Positronic;
        if (changed)
        {
            Title = Loc.GetString(state.Positronic ? "neuro-cpu" : "psychiatry-enceph-title");
            _pressureBar.Visible = !state.Positronic;
            _meter.ToolTip = state.Positronic ? null : Loc.GetString("neuro-pressure");
        }

        if (changed || previous?.Direct != state.Direct || previous?.Mesh != state.Mesh ||
            previous?.Contacts.Length != state.Contacts.Length)
        {
            _source.Text = state.Direct ? Loc.GetString("neuro-port") :
                state.Mesh ? Loc.GetString("neuro-mode-mesh") :
                Loc.GetString(state.Positronic ? "neuro-clips" : "neuro-leads", ("count", state.Contacts.Length));
        }

        if (previous?.Coverage != state.Coverage)
        {
            var count = BitOperations.PopCount((uint) state.Coverage);
            _coverage.Text = $"{Loc.GetString("neuro-coverage")}   {count} / {BrainMap.Count}";
        }

        if (changed || previous?.Pressure != state.Pressure || previous?.Heat != state.Heat || previous?.Direct != state.Direct)
        {
            var key = state.Positronic ? state.Direct ? "neuro-digital" : "neuro-heat-clips" : "neuro-pressure-short";
            var value = state.Positronic ? state.Heat : state.Pressure;
            var critical = state.Positronic ? BrainMap.Overheated : 80;
            _reading.Text = $"{Loc.GetString(key)}   {value} / 100";
            var color = value >= critical ? Color.Salmon : value >= 40 ? GizmoChrome.Gold : GizmoChrome.Mint;
            _reading.FontColorOverride = value >= 40 ? color : GizmoChrome.Text;
            _pressureBar.Pressure = state.Pressure;
            _pressureBar.Fill = color;
        }

        _print.Disabled = state.Coverage == 0;
        _transmit.Visible = state.Direct;
        _transmit.Disabled = !state.CanTransmit;
        var showSignal = state.Signal != null;
        if (_signal.Visible != showSignal)
        {
            _signal.Visible = showSignal;
            SetHeight += showSignal ? 90 : -90;
        }
        _signal.Read(state.Signal);
        _monitor.Read(state);
    }

    private sealed class PressureMeter : Control
    {
        public int Pressure;
        public Color Fill;

        protected override void Draw(DrawingHandleScreen handle)
        {
            const int segments = 20;
            var step = PixelSize.X / (float) segments;
            for (var i = 0; i < segments; i++)
            {
                var left = MathF.Round(i * step);
                var right = MathF.Round((i + 1) * step) - UIScale;
                handle.DrawRect(new UIBox2(left, 0, right, PixelSize.Y),
                    i * 100 < Pressure * segments ? Fill : GizmoChrome.Shell);
            }
        }
    }
}

internal sealed class EegMonitor : Control
{
    private const int Seconds = EncephalographBoundUserInterfaceState.WindowSeconds;
    private const int Rate = 24;
    private const int Samples = Seconds * Rate;
    private static readonly PsychiatryBrainRegion[] Regions = Enum.GetValues<PsychiatryBrainRegion>();
    private readonly string[] _channelIds = new string[Regions.Length];
    private readonly int[] _phase = new int[Regions.Length];
    private readonly float[] _lastSignal = new float[Regions.Length];
    private static readonly Color Muted = Color.FromHex("#97afc2");
    private static readonly Color Stroke = Color.FromHex("#394856");
    private static readonly Color Danger = Color.FromHex("#ff806f");
    private readonly Font _label;
    private readonly Font _small;
    private static readonly Vector2 ScopeSize = new(882, 453);
    private static readonly Vector2 ScopeOrigin = new(27, 141);
    private static readonly Color Phosphor = Color.FromHex("#85f1c3");
    private static readonly Color Baseline = Color.FromHex("#428a7f");
    private static readonly Color Grid = Color.FromHex("#223b43");
    private static readonly Color GridPaper = Color.FromHex("#09181f");
    private static readonly Color Standby = Color.FromHex("#69818b");
    private static readonly Color OperatorMark = Color.FromHex("#92bdff");
    private static readonly Color[] ActivityScale = [Color.FromHex("#204851"), Color.FromHex("#209393"),
        Color.FromHex("#41e3b2"), Color.FromHex("#bdffbf"), Color.FromHex("#fff9d1")];
    private static readonly Color Amber = GizmoChrome.Gold;
    private readonly string _sweep = Loc.GetString("neuro-sweep");
    private readonly string _traces = Loc.GetString("neuro-traces");
    private readonly string _circuit = Loc.GetString("neuro-circuit");
    private readonly float[] _channelsNow = new float[Regions.Length];
    private readonly string[] _percent = new string[101];
    private readonly string _level = Loc.GetString("neuro-level");
    private int _seconds = -1;
    private string _clock = "";
    private readonly float[,] _history = new float[Regions.Length, Samples];
    private readonly float[] _levels = new float[BrainMap.Count];
    private readonly byte[] _markers = new byte[Samples];
    private readonly string[] _names = new string[Regions.Length];
    private readonly string _recording = Loc.GetString("neuro-recording");
    private readonly string _channels = Loc.GetString("neuro-channels");
    private readonly string _map = Loc.GetString("neuro-map");
    private readonly string _operator = Loc.GetString("neuro-operator");
    private readonly string _patient = Loc.GetString("neuro-patient");
    private readonly string _now = Loc.GetString("neuro-now");
    private readonly string _start = Loc.GetString("neuro-ago", ("time", Seconds));
    private readonly string _mid = Loc.GetString("neuro-ago", ("time", Seconds / 2));
    private EncephalographBoundUserInterfaceState? _state;
    private int _next;
    private int _length;
    private int _tick;
    private float _elapsed;
    private byte _pending;

    public EegMonitor()
    {
        MouseFilter = MouseFilterMode.Ignore;
        var cache = IoCManager.Resolve<IResourceCache>();
        var font = cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf");
        _label = new VectorFont(font, 11);
        _small = new VectorFont(font, 10);
        for (var i = 0; i < Regions.Length; i++)
            _channelIds[i] = $"CH{i + 1}";
        for (var i = 0; i < _percent.Length; i++)
            _percent[i] = $"{i}%";
    }

    public void Read(EncephalographBoundUserInterfaceState state)
    {
        var previous = _state;
        _state = state;
        var changed = previous == null || state.Target != previous.Target || state.Positronic != previous.Positronic || state.Shape != previous.Shape;
        if (previous == null || changed || previous.Coverage != state.Coverage || previous.Mesh != state.Mesh || previous.Direct != state.Direct)
        {
            _length = 0;
            _tick = 0;
            _elapsed = 0;
            Array.Clear(_channelsNow);
            Array.Clear(_phase);
            Array.Clear(_lastSignal);
            _pending = 0;
            Array.Clear(_levels);
        }
        else
        {
            if (state.OperatorSpeech != previous.OperatorSpeech)
                _pending |= 1;
            if (state.PatientSpeech != previous.PatientSpeech)
                _pending |= 2;
        }
        if (changed)
        {
            var key = state.Positronic ? "neuro-cpu-" : "psychiatry-brain-";
            for (var i = 0; i < Regions.Length; i++)
                _names[i] = Loc.GetString(key + Regions[i].ToString().ToLowerInvariant());
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_state == null)
            return;

        var blend = 1f - MathF.Exp(-9f * args.DeltaSeconds);
        for (var i = 0; i < BrainMap.Count; i++)
            _levels[i] += (_state.Signals[i] - _levels[i]) * blend;

        for (var i = 0; i < Regions.Length; i++)
            _channelsNow[i] = Math.Clamp(_state.Activity.GetValueOrDefault(Regions[i]), 0f, 1f);
        if (_seconds != _tick / Rate)
        {
            _seconds = _tick / Rate;
            _clock = $"{_seconds / 60:00}:{_seconds % 60:00}";
        }

        _elapsed += Math.Min(args.DeltaSeconds, 0.25f);
        while (_elapsed >= 1f / Rate)
        {
            _elapsed -= 1f / Rate;
            _markers[_next] = _pending;
            _pending = 0;
            for (var i = 0; i < Regions.Length; i++)
            {
                var value = _channelsNow[i];
                if (_state.Positronic)
                {
                    const int cycle = Rate / 2;
                    if (value > _lastSignal[i] + 0.02f)
                        _phase[i] = 0;
                    _history[i, _next] = value > 0.01f && _phase[i] < 2 + (int) (value * (cycle - 4)) ? 1f : 0f;
                    _lastSignal[i] = value;
                    _phase[i] = (_phase[i] + 1) % cycle;
                    continue;
                }

                var phase = (_tick % (Rate * 60)) * (MathF.Tau / Rate) + i * 2.3f;
                var wave = 0.67f * MathF.Sin(phase * (2f + i / 6f)) + 0.33f * MathF.Sin(phase * 5f);
                _history[i, _next] = wave * (0.075f + value * 0.92f);
            }
            _tick++;
            _next = (_next + 1) % Samples;
            _length = Math.Min(Samples, _length + 1);
        }
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        if (_state is not { } state)
            return;
        var transform = h.GetTransform();
        try
        {
            h.SetTransform(Matrix3x2.CreateTranslation(-ScopeOrigin * UIScale) *
                Matrix3x2.CreateScale(Size / ScopeSize) * transform);
            DrawSignals(h, state);
            DrawMap(h, state);
        }
        finally
        {
            h.SetTransform(transform);
        }
    }

    private void DrawPeak(DrawingHandleScreen h)
    {
        var strongest = 0f;
        foreach (var channel in _channelsNow)
            strongest = Math.Max(strongest, channel);
        Text(h, _small, 834, 164, _level, Muted, true);
        Text(h, _label, 894, 164, _percent[(int) MathF.Round(strongest * 100f)], strongest > 0.8f ? Amber : Phosphor, true);
    }

    private void DrawSignals(DrawingHandleScreen h, EncephalographBoundUserInterfaceState state)
    {
        Box(h, 27, 184, 909, 185, GizmoChrome.Edge);
        Box(h, 27, 558, 909, 559, GizmoChrome.Edge);
        Box(h, 539, 141, 540, 594, GizmoChrome.Edge);
        Text(h, _label, 39, 164, state.Positronic ? _traces : _channels, Amber);
        Text(h, _label, 564, 164, state.Positronic ? _circuit : _map, Amber);
        Box(h, 133, 160, 141, 168, _tick % Rate < Rate / 2 ? Danger : Stroke);
        Text(h, _small, 150, 164, _recording, GizmoChrome.Dim);
        Text(h, _label, 267, 164, _clock, Phosphor, true);
        DrawPeak(h);

        const float left = 159;
        const float end = 519;
        const float top = 186;
        const float bottom = 558;
        const float dx = (end - left) / (Samples - 1);
        Box(h, left, top, end + 1, bottom, GridPaper);
        for (var x = left; x <= end; x += 45)
        {
            Box(h, x, top, x + 1, bottom, Grid);
            for (var y = top + 9; y < bottom; y += 9)
                Box(h, x - 2, y, x + 3, y + 1, Grid);
        }
        for (var y = top; y < bottom; y += 45)
        {
            Box(h, left, y, end, y + 1, Grid);
            for (var x = left + 9; x < end; x += 9)
                Box(h, x, y - 2, x + 1, y + 3, Grid);
        }

        var row = (bottom - top) / Regions.Length;
        for (var i = 0; i < Regions.Length; i++)
        {
            var mid = MathF.Round(top + row * (i + 0.5f));
            var enabled = state.Activity.ContainsKey(Regions[i]);
            var value = _channelsNow[i];
            Text(h, _label, 39, mid - 10, _names[i], enabled ? GizmoChrome.Text : Standby);
            if (state.Positronic)
            {
                var dot = value > 0 ? Phosphor : Baseline;
                Box(h, 39, mid + 6, 45, mid + 15, enabled ? dot : Grid);
                Text(h, _small, 52, mid + 10, _channelIds[i], enabled ? Baseline : Standby);
            }
            else if (enabled)
            {
                for (var n = 0; n < 12; n++)
                {
                    var x = 39 + n * 5;
                    Box(h, x, mid + 6, x + 3, mid + 15, value * 12f > n ? Phosphor : Grid);
                }
            }

            if (!enabled)
                continue;

            Text(h, _small, 144, mid + 10, _percent[(int) MathF.Round(value * 100f)], value > 0 ? Phosphor : Muted, true);
            if (state.Positronic)
                DrawPulses(h, i, mid, end, dx, value);
            else
                DrawWave(h, i, mid, end, dx, row);
        }
        Text(h, _small, 36, 576, _sweep, Amber);
        DrawTimeline(h, left, end, top, bottom);
    }

    private void DrawWave(DrawingHandleScreen h, int channel, float mid, float end, float dx, float row)
    {
        var previous = mid;
        for (var k = _length - 1; k >= 0; k--)
        {
            var slot = (_next + Samples - k - 1) % Samples;
            var x = MathF.Round(end - k * dx);
            var current = mid - MathF.Round(_history[channel, slot] * row * 0.44f);
            if (k == _length - 1)
                previous = current;
            var active = Math.Max(Math.Abs(previous - mid), Math.Abs(current - mid)) > 2;
            Box(h, x, Math.Min(previous, current), x + 2, Math.Max(previous, current) + 2, active ? Phosphor : Baseline);
            previous = current;
        }

        if (_length > 0)
            Box(h, end - 2, previous - 2, end + 4, previous + 4, _channelsNow[channel] > 0 ? Phosphor : Baseline);
    }

    private void DrawPulses(DrawingHandleScreen h, int i, float mid, float end, float dx, float value)
    {
        var baseline = mid + 13;
        var y = baseline;
        var start = end - Math.Max(0, _length - 1) * dx;
        for (var k = _length - 1; k >= 0; k--)
        {
            var slot = (_next + Samples - k - 1) % Samples;
            var target = _history[i, slot] > 0 ? baseline - 26 : baseline;
            if (target == y)
                continue;
            var x = MathF.Round(end - k * dx);
            Box(h, start, y, x + 2, y + 2, y == baseline ? Baseline : Phosphor);
            Box(h, x, baseline - 26, x + 2, baseline + 2, Phosphor);
            start = x;
            y = target;
        }
        Box(h, start, y, end + 2, y + 2, y == baseline ? Baseline : Phosphor);
        Box(h, end - 3, y - 2, end + 3, y + 4, value > 0 ? Phosphor : Baseline);
    }

    private void DrawTimeline(DrawingHandleScreen h, float left, float end, float top, float bottom)
    {
        var dx = (end - left) / (Samples - 1);
        var key = end - h.GetDimensions(_small, _patient, UIScale).X / UIScale;
        Text(h, _small, key, 164, _patient, Amber);
        Box(h, key - 15, 159, key - 9, 171, Amber);
        key -= 36 + h.GetDimensions(_small, _operator, UIScale).X / UIScale;
        Text(h, _small, key, 164, _operator, OperatorMark);
        Box(h, key - 15, 159, key - 9, 171, OperatorMark);
        for (var k = 0; k < _length; k++)
        {
            var marker = _markers[(_next + Samples - k - 1) % Samples];
            if (marker == 0)
                continue;
            var x = MathF.Round(end - k * dx);
            if ((marker & 1) != 0)
                DrawMarker(h, x, top, bottom, OperatorMark);
            if ((marker & 2) != 0)
                DrawMarker(h, marker == 3 ? x + 4 : x, top, bottom, Amber);
        }
        Text(h, _small, left, 576, _start, Muted);
        Text(h, _small, (left + end) / 2 - 12, 576, _mid, Muted);
        Text(h, _small, end, 576, _now, Muted, true);
    }

    private void DrawMarker(DrawingHandleScreen h, float x, float top, float bottom, Color ink)
    {
        Box(h, x - 3, top, x + 3, top + 6, ink);
        for (var y = top + 9; y < bottom - 3; y += 9)
            Box(h, x - 1, y, x + 1, y + 4, ink.WithAlpha(0.65f));
    }

    private void DrawMap(DrawingHandleScreen h, EncephalographBoundUserInterfaceState state)
    {
        var box = UIBox2.FromDimensions(new Vector2(589, 212) * UIScale, new Vector2(280, 320) * UIScale);
        h.DrawTextureRect(BrainTextures.Plate(state.Shape, state.Palette), box);
        for (var i = 0; i < BrainMap.Count; i++)
        {
            var level = _levels[i];
            if ((state.Coverage & BrainMap.Bit(i)) == 0)
                h.DrawTextureRect(BrainTextures.Zone(state.Shape, i), box, new Color(0.06f, 0.09f, 0.14f, 0.65f));
            else if (level > 0.004f)
                h.DrawTextureRect(BrainTextures.Zone(state.Shape, i), box, ActivityColor(level).WithAlpha(Math.Min(1f, level * 10f) * (0.16f + level * 0.52f)));
        }

        foreach (var p in state.Contacts)
        {
            var at = box.TopLeft + new Vector2(p.X, p.Y) * box.Size / 255f;
            h.DrawTextureRect(BrainTextures.Mark(state.Positronic ? "clamp" : "lead"), UIBox2.FromDimensions(at - new Vector2(12) * UIScale, new Vector2(24) * UIScale));
        }
        Text(h, _small, 564, 576, _percent[0], Muted);
        Text(h, _small, 894, 576, _percent[100], Muted, true);
        for (var i = 0; i < 20; i++)
        {
            var x = 603 + i * 12;
            Box(h, x, 570, x + 9, 582, ActivityColor(i / 19f));
        }
    }

    private static Color ActivityColor(float level)
    {
        var step = Math.Clamp(level, 0f, 1f) * (ActivityScale.Length - 1);
        var index = Math.Min((int) step, ActivityScale.Length - 2);
        return Color.InterpolateBetween(ActivityScale[index], ActivityScale[index + 1], step - index);
    }

    private void Text(DrawingHandleScreen h, Font font, float x, float y, string text, Color color, bool alignRight = false)
    {
        var pos = new Vector2(x, y) * UIScale;
        if (alignRight)
            pos.X -= h.GetDimensions(font, text, UIScale).X;
        pos.Y -= font.GetHeight(UIScale) * 0.5f;
        h.DrawString(font, pos, text, UIScale, color);
    }

    private void Box(DrawingHandleScreen h, float x, float y, float x2, float y2, Color color) =>
        h.DrawRect(new UIBox2(x * UIScale, y * UIScale, x2 * UIScale, y2 * UIScale), color);
}
