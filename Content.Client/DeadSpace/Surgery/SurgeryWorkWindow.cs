// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Client.DeadSpace.Body.Neurology;
using System.Numerics;
using Content.Shared.DeadSpace.Surgery;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Utility;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryOrganPicker : Control
{
    private readonly SurgeryField _field;
    private readonly Font _header = SurgeryHint.Type(12);
    private readonly Font _readout = SurgeryHint.Type(11);
    private static readonly Vector2 Inset = new(10, 34);
    private static readonly Vector2 BrainSize = new(280, 320);
    private static readonly Vector2 Rim = new(35);
    private static readonly UIBox2 BrainArea = UIBox2.FromDimensions(Rim, BrainSize);
    private static readonly UIBox2 BrainCanvas = UIBox2.FromDimensions(Vector2.Zero, BrainSize + 2 * Rim);
    private BrainView? _brain;
    private string _brainFrame = "skull";
    private string _brainTool = "";
    public bool Switchable { get; set; }
    public event Action? SwitchTool;
    public event Action<BrainPoint>? Touched;
    public event Action<BrainPoint, SolderStep>? Solder;
    private bool _iron;
    private BrainPoint? _joint;
    private float _elapsed;
    private bool _feeding;
    private const float HeaderHeight = 32f;
    private Vector2? _dragOffset;
    private Vector2? _manualPosition;
    public bool Dragging => _dragOffset != null;
    public string ForeignName = "";

    public SurgeryOrganPicker(SurgeryField field)
    {
        _field = field;
        MouseFilter = MouseFilterMode.Stop;
        MinSize = new Vector2(260, 268);
        SetSize = MinSize;
    }

    public void SetBrain(BrainView? brain, string tool, bool solder = false, string? frame = null)
    {
        if (brain == null)
            SetInstrument(null, null, default);
        _iron = solder && brain?.Shape == BrainShape.Processor;
        if (!_iron || _brain?.Shape != brain?.Shape)
            _joint = null;
        if ((_brain == null) != (brain == null))
        {
            _dragOffset = null;
            MinSize = SetSize = brain == null ? new Vector2(260, 268) : BrainCanvas.Size + new Vector2(20, 68);
        }

        _brain = brain;
        _brainFrame = frame ?? (brain?.Shape switch
        {
            BrainShape.Processor => "socket",
            BrainShape.Reptile => "crest",
            _ => "skull",
        });
        _brainTool = tool;
    }

    internal static BrainPoint? ContactAt(Vector2 position, BrainShape shape)
    {
        var local = position - Inset;
        if (!BrainArea.Contains(local))
            return null;

        var point = (local - Rim) * 255f / BrainSize;
        var contact = new BrainPoint((byte) MathF.Round(point.X), (byte) MathF.Round(point.Y));
        return BrainMap.Locate(contact, shape) >= 0 ? contact : null;
    }

    public void Place(Vector2 preferred, Vector2 view)
    {
        var position = Vector2.Clamp(_manualPosition ?? preferred, Vector2.Zero, Vector2.Max(Vector2.Zero, view - MinSize));
        if (position != Position)
            LayoutContainer.SetPosition(this, position);
    }

    public void ResetPlacement()
    {
        _dragOffset = null;
        _manualPosition = null;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (_joint is { } joint && args.Function == EngineKeyFunctions.UIRightClick)
        {
            args.Handle();
            if (!_feeding)
            {
                _elapsed = 0;
                _feeding = true;
                Solder?.Invoke(joint, SolderStep.Feed);
            }
            return;
        }
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        if (Switchable && _brain != null && args.RelativePosition.Y >= Height - 32)
        {
            args.Handle();
            SwitchTool?.Invoke();
            return;
        }

        if (args.RelativePosition.Y >= HeaderHeight)
        {
            if (_brain != null && ContactAt(args.RelativePosition, _brain.Shape) is { } point)
            {
                var i = BrainMap.Locate(point, _brain.Shape);
                if (_iron && _brain.Damage[i] is 1 or 2 && ((_brain.Shorts | _brain.Hot) & BrainMap.Bit(i)) == 0)
                {
                    _joint = point;
                    _elapsed = 0;
                    _feeding = false;
                    Solder?.Invoke(point, SolderStep.Heat);
                }
                else if (_mode is { } mode && NeuroStroke.Required(mode, (_brain.Shorts & BrainMap.Bit(i)) != 0))
                    BeginStroke(mode, point, args.RelativePosition);
                else
                    Touched?.Invoke(point);
                args.Handle();
            }
            return;
        }

        _dragOffset = args.RelativePosition;
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        DefaultCursorShape = Dragging || args.RelativePosition.Y < HeaderHeight ? CursorShape.Move
            : Switchable && _brain != null && args.RelativePosition.Y >= Height - 32 ? CursorShape.Hand : CursorShape.Arrow;
        DragTo(args.GlobalPosition);
        MoveStroke(args.RelativePosition);
    }

    internal void DragTo(Vector2 pointer)
    {
        if (_dragOffset is not { } offset || Parent == null)
            return;

        _manualPosition = pointer - Parent.GlobalPosition - offset;
        Place(_manualPosition.Value, Parent.Size);
        _manualPosition = Position;
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _dragOffset = null;
        if (_stroke != null)
        {
            MoveStroke(args.RelativePosition);
            ReleaseStroke(args.RelativePosition);
            args.Handle();
            return;
        }
        if (_joint is not { } point)
            return;
        _joint = null;
        Solder?.Invoke(point, SolderStep.Lift);
        args.Handle();
    }

    protected override void ControlFocusExited()
    {
        base.ControlFocusExited();
        _stroke = null;
        _dragOffset = null;
        _joint = null;
    }

    public Vector2? Local(Vector2 screen)
    {
        return Local(screen - GlobalPixelPosition, Size, UIScale);
    }

    internal static Vector2? Local(Vector2 pixels, Vector2 size, float scale)
    {
        var position = pixels / scale;
        return UIBox2.FromDimensions(Vector2.Zero, size).Contains(position) ? position - Inset : null;
    }

    internal static Matrix3x2 PanelTransform(float scale, Matrix3x2 parent) => Matrix3x2.CreateScale(scale) * parent;

    protected override void Draw(DrawingHandleScreen handle)
    {
        var previous = handle.GetTransform();
        handle.SetTransform(PanelTransform(UIScale, previous));
        try
        {
            DrawPanel(handle);
        }
        finally
        {
            handle.SetTransform(previous);
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_joint != null || _stroke != null)
            _elapsed += args.DeltaSeconds;
        if (_stroke is { } stroke && _elapsed > (stroke.Steps == 0 ? stroke.Window.Max + 0.25f : NeuroStroke.Timeout))
            ReleaseStroke(_origin + new Vector2(100));
    }

    private void DrawSolderGauge(DrawingHandleScreen handle)
    {
        var label = Loc.GetString(_feeding ? "gizmo-solder-feed" : "gizmo-solder-heat");
        var scale = Math.Min(1f, 190f / Math.Max(1f, handle.GetDimensions(_readout, label, 1f).X));
        handle.DrawString(_readout, new Vector2(14, Height - 27), label, scale, Color.White);
        var rate = 140f / (_feeding ? 0.8f : 1.6f);
        var x = Width - 155;
        var y = Height - 22;
        handle.DrawRect(new UIBox2(x, y, x + 140, y + 12), Color.FromHex("#763746"));
        var start = x + (_feeding ? 0.22f : 0.48f) * rate;
        var end = x + (_feeding ? 0.54f : 0.85f) * rate;
        handle.DrawRect(new UIBox2(start, y, end, y + 12), Color.FromHex("#259771"));
        var at = x + Math.Min(140, _elapsed * rate);
        handle.DrawRect(new UIBox2(at - 2, y - 3, at + 2, y + 15), Color.White);
    }

    private void DrawBrain(DrawingHandleScreen brush, BrainView brain)
    {
        brush.DrawTextureRect(BrainTextures.Frame(_brainFrame), BrainCanvas);
        brush.DrawTextureRect(BrainTextures.Plate(brain.Shape, brain.Palette), BrainArea);
        for (var i = 0; i < BrainMap.Count; i++)
        {
            var center = BrainMap.Center(i, brain.Shape);
            var position = Rim + new Vector2(center.X, center.Y) * BrainSize / 255f;
            void Spot(Texture texture, float diameter)
            {
                var size = new Vector2(diameter);
                brush.DrawTextureRect(texture, UIBox2.FromDimensions(position - size / 2, size));
            }

            if (brain.Shape == BrainShape.Processor)
            {
                var bit = BrainMap.Bit(i);
                if ((brain.EmptySockets & bit) != 0)
                    Spot(BrainTextures.Mark("socket-empty"), 40);
                else if (brain.Damage[i] == BrainMap.Destroyed)
                    Spot(BrainTextures.Mark("scorch"), 48);
                else if ((brain.Shorts & bit) != 0)
                {
                    var size = BrainTextures.FaultRegion.Size * (brain.Damage[i] == 1 ? 1f : 1.5f);
                    brush.DrawTextureRectRegion(BrainTextures.Fault, UIBox2.FromDimensions(position - size / 2, size),
                        BrainTextures.FaultRegion);
                }
                else if (brain.Damage[i] > 0)
                    Spot(BrainTextures.Mark("joint"), brain.Damage[i] == 1 ? 32 : 48);
                if ((brain.Hot & bit) != 0)
                    Spot(BrainTextures.Mark("heat"), 48);
                continue;
            }

            if (brain.Swelling[i] > 0)
                Spot(BrainTextures.Mark("edema"), 48);
            if (brain.Blood[i] > 0)
                Spot(BrainTextures.Mark("clot"), brain.Blood[i] >= 45 ? 64 : 48);
            if (brain.Damage[i] > 0)
                Spot(BrainTextures.Mark(brain.Damage[i] == BrainMap.Destroyed ? "necrosis" : "bruise"),
                    brain.Damage[i] == 1 ? 32 : 48);
            if ((brain.Bleeding & BrainMap.Bit(i)) != 0)
                Spot(BrainTextures.Mark("vessel"), 48);
        }

        foreach (var p in brain.Contacts)
        {
            var at = Rim + new Vector2(p.X, p.Y) * BrainSize / 255f;
            var edge = p.X < 128 ? 0f : BrainCanvas.Width;
            var start = Math.Min(edge, at.X);
            var end = Math.Max(edge, at.X);
            brush.DrawRect(new UIBox2(start, at.Y - 3, end, at.Y + 3), Color.FromHex("#172034"));
            brush.DrawRect(new UIBox2(start, at.Y - 2, end, at.Y), Color.FromHex("#9EACB9"));
            brush.DrawTextureRect(BrainTextures.Mark(brain.Shape == BrainShape.Processor ? "clamp" : "lead"), UIBox2.FromDimensions(at - new Vector2(12), new Vector2(24)));
        }
    }

    private void DrawPanel(DrawingHandleScreen handle)
    {
        var accent = _field.Stanching ? Color.FromHex("#EF958A") : Color.FromHex("#7FDAC6");
        SurgeryHint.Plate(handle, Vector2.Zero, Size, accent);
        handle.DrawRect(new UIBox2(14, 14, 28, 20), accent);
        handle.DrawRect(new UIBox2(18, 10, 24, 24), accent);
        var title = _brain == null ? _field.Title : Loc.GetString(_brain.Shape == BrainShape.Processor ? "neuro-field-cpu" : "neuro-field");
        handle.DrawString(_header, new Vector2(36, 7), title, Color.White);
        handle.DrawRect(new UIBox2(Width - 24, 13, Width - 16, 21), _field.Alive ? accent : Color.Gray);
        handle.DrawRect(new UIBox2(8, 32, Width - 8, Height - 32), Color.FromHex("#354259"));
        handle.DrawRect(new UIBox2(Inset, Size - Inset), Color.FromHex("#110E18"));
        var transform = handle.GetTransform();
        handle.SetTransform(Matrix3x2.CreateTranslation(Inset) * transform);
        try
        {
            if (_brain != null)
            {
                DrawBrain(handle, _brain);
                if (_field.Stanching)
                {
                    handle.SetTransform(Matrix3x2.CreateTranslation(VesselInset) * handle.GetTransform());
                    _field.DrawBleeds(handle);
                }
            }
            else
                _field.DrawPicker(handle);
        }
        finally
        {
            handle.SetTransform(transform);
        }

        if (_joint != null)
        {
            DrawSolderGauge(handle);
            return;
        }

        if (_stroke is { } stroke)
        {
            DrawStroke(handle, stroke);
            return;
        }
        var label = _brain == null ? _field.Readout(ForeignName) : _brainTool;
        if (_mode is { } mode && NeuroStroke.Required(mode) && mode != NeuroTool.Iron)
            label += " · " + Loc.GetString(mode is NeuroTool.Pulse or NeuroTool.Seal ? "neuro-hold" : "neuro-trace");
        var scale = Math.Min(1f, (Width - 38f) / Math.Max(1f, handle.GetDimensions(_readout, label, 1f).X));
        handle.DrawRect(new UIBox2(14, Height - 23, 18, Height - 11), accent);
        handle.DrawString(_readout, new Vector2(25, Height - 27), label, scale, accent);
    }
}

public sealed class SurgeryHint : Control
{
    private const float Icon = 32f;

    internal static Vector2 PositionNear(Vector2 preferred, Vector2 size, Vector2 view, UIBox2? picker)
    {
        const float gap = 8f;
        var min = new Vector2(gap);
        var max = Vector2.Max(min, view - size - min);
        var at = Vector2.Clamp(preferred, min, max);
        if (picker is not { } box || !box.Intersects(UIBox2.FromDimensions(at - min, size + 2f * min)))
            return at;

        var best = at;
        var distance = float.PositiveInfinity;
        void TryPosition(Vector2 candidate)
        {
            if (candidate.X < min.X || candidate.Y < min.Y || candidate.X > max.X || candidate.Y > max.Y)
                return;

            var delta = Vector2.DistanceSquared(candidate, at);
            if (delta >= distance)
                return;

            best = candidate;
            distance = delta;
        }

        TryPosition(new Vector2(at.X, box.Top - size.Y - gap));
        TryPosition(new Vector2(box.Left - size.X - gap, at.Y));
        TryPosition(new Vector2(box.Right + gap, at.Y));
        TryPosition(new Vector2(at.X, box.Bottom + gap));
        return best;
    }

    internal static Font Type(int size) =>
        new VectorFont(IoCManager.Resolve<IResourceCache>().GetResource<FontResource>("/Fonts/Bedstead/Bedstead.otf"), size);

    internal static void Plate(DrawingHandleScreen handle, Vector2 at, Vector2 size, Color accent)
    {
        void Bevel(Vector2 p, Vector2 span, Color color)
        {
            handle.DrawRect(UIBox2.FromDimensions(p + new Vector2(4, 0), span - new Vector2(8, 0)), color);
            handle.DrawRect(UIBox2.FromDimensions(p + new Vector2(0, 4), span - new Vector2(0, 8)), color);
            handle.DrawRect(UIBox2.FromDimensions(p + new Vector2(2), span - new Vector2(4)), color);
        }

        Bevel(at, size, Color.FromHex("#718092"));
        Bevel(at + new Vector2(2), size - new Vector2(4), Back);
        handle.DrawRect(UIBox2.FromDimensions(at + new Vector2(2, 6), new Vector2(3, size.Y - 12)), accent);
    }
    private const float Disc = 17f;
    private const float Pad = 7f;
    private const float Gap = 8f;
    private const float HintHeight = Pad * 2f + Disc * 2f;

    public static readonly Color Back = Color.FromHex("#161D2C").WithAlpha(0.97f);

    private readonly List<(Texture? Icon, string Text, Color Color)> _shown = new();
    private readonly Font _font;
    private readonly Font _small;

    public SurgeryHint()
    {
        _font = Type(12);
        _small = Type(10);
        MinSize = new Vector2(Pad * 2f + Disc * 2f, HintHeight);
        MouseFilter = MouseFilterMode.Ignore;
    }

    public Action? Switch;
    public bool Switchable;
    public Texture? InsertIcon;
    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (Switchable && args.Function == EngineKeyFunctions.UIClick)
        {
            Switch?.Invoke();
            args.Handle();
        }
    }

    public void Show(SurgeryVerbKind verb, SurgeryVerbKind undo = SurgeryVerbKind.Inspect, string hint = "", string suffix = "", string extra = "", bool machine = false, bool soft = false)
    {
        _shown.Clear();
        MouseFilter = Switchable ? MouseFilterMode.Stop : MouseFilterMode.Ignore;
        ToolTip = Switchable ? Loc.GetString("surgery-omni-next") : null;
        Add(hint.Length > 0 ? hint : verb.ToString(), suffix, machine, soft);
        if (extra.Length > 0)
            Add(extra, "", machine, soft);
        else if (undo != SurgeryVerbKind.Inspect && undo != verb)
            Add(undo == SurgeryVerbKind.Retract ? "RetractClose" : undo.ToString(), "", machine, soft);

        var width = Pad;
        for (var i = 0; i < _shown.Count; i++)
        {
            if (i > 0)
                width += Gap + Measure(_small, Loc.GetString("surgery-hint-or")) + Gap;
            width += Disc * 2f + 6f + Measure(_font, _shown[i].Text);
        }

        MinSize = new Vector2(MathF.Max(Pad * 2f + Disc * 2f, width + Pad), HintHeight);
    }

    private void Add(string id, string suffix, bool machine = false, bool soft = false)
    {
        if (soft && id == nameof(SurgeryVerbKind.MendBone))
            id = "SlimeStir";

        if (!IoCManager.Resolve<IPrototypeManager>().TryIndex<SurgeryHintPrototype>(id, out var hint))
            return;

        Texture? icon = id == nameof(SurgeryVerbKind.Insert) ? InsertIcon : null;
        var icons = machine && hint.MachineIcons.Count > 0 ? hint.MachineIcons : hint.Icons;
        if (icon == null && icons.Count > 0)
        {
            var rsi = IoCManager.Resolve<IResourceCache>().GetResource<RSIResource>(SurgeryClientSystem.TexturePath(icons[0].Sprite)).RSI;
            if (rsi.TryGetState(icons[0].State, out var state))
                icon = state.GetFrame(RsiDirection.South, 0);
        }

        var text = hint.Name.Length > 0 ? Loc.GetString(hint.Name) : id;
        _shown.Add((icon, text + suffix, hint.Color));
    }

    private static float Measure(Font font, string text)
    {
        var width = 0f;
        foreach (var rune in text.EnumerateRunes())
        {
            if (font.TryGetCharMetrics(rune, 1f, out var metrics))
                width += metrics.Advance;
        }

        return width;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (_shown.Count == 0)
            return;

        var size = Size.X > 2f ? Size : MinSize;
        var radius = size.Y / 2f;
        var accent = _shown[0].Color;
        Plate(handle, Vector2.Zero, size, accent);

        var x = Pad;
        for (var i = 0; i < _shown.Count; i++)
        {
            if (i > 0)
            {
                var or = Loc.GetString("surgery-hint-or");
                x += Gap;
                handle.DrawString(_small, new Vector2(x, radius - _small.GetLineHeight(1f) / 2f), or, new Color(0.6f, 0.64f, 0.68f));
                x += Measure(_small, or) + Gap;
            }

            var (icon, text, color) = _shown[i];
            var center = new Vector2(x + Disc, radius);
            if (Switchable && i == 0)
                handle.DrawLine(center + new Vector2(-Icon / 2f, Icon / 2f), center + new Vector2(Icon / 2f, Icon / 2f), color);
            color = Color.InterpolateBetween(color, Color.White, 0.48f);
            if (icon != null)
                handle.DrawTextureRect(icon, UIBox2.FromDimensions(center - new Vector2(Icon, Icon) / 2f, new Vector2(Icon, Icon)), Color.White);

            x += Disc * 2f + 6f;
            handle.DrawString(_font, new Vector2(x, radius - _font.GetLineHeight(1f) / 2f), text, color);
            x += Measure(_font, text);
        }
    }

}

public enum SurgeryFanBadge : byte
{
    None,
    Take,
    Put,
}

/// <param name="Text">Short label drawn in the disc instead of <paramref name="Layers"/>.</param>
public sealed record SurgeryFanIcon(List<Texture> Layers, SurgeryFanBadge Badge, Color Color, string Name, string? Text = null);

public sealed class SurgeryFan : Control
{
    public event Action<int>? Picked;
    public event Action<int>? Hovered;

    private static readonly Color Ray = Color.FromHex("#A9C6FF").WithAlpha(0.55f);
    private static readonly Color Inner = Color.FromHex("#24314C");

    private readonly List<SurgeryFanIcon> _icons = new();
    private readonly Font _font;
    private readonly Font _small;
    private int _hover = -1;

    public SurgeryFan()
    {
        MouseFilter = MouseFilterMode.Stop;
        MinSize = new Vector2(220, 170);
        _font = SurgeryHint.Type(12);
        _small = SurgeryHint.Type(10);
    }

    private const int RingFrom = 4;
    private const float IconSize = 36f;
    private const float IconGap = 22f;
    private const float Disc = 21f;

    public bool Ring => _icons.Count >= RingFrom;

    public Vector2 Origin => Ring ? new Vector2(0.5f, (MinSize.Y - 32f) / (2f * MinSize.Y)) : new Vector2(0.5f, 0.92f);

    public void SetIcons(List<SurgeryFanIcon> icons)
    {
        _icons.Clear();
        _icons.AddRange(icons);
        if (Ring)
        {
            var side = (RingRadius() + IconSize) * 2f + 12f;
            MinSize = new Vector2(side, side + 32f);
        }
        else
        {
            MinSize = new Vector2(220, 170);
        }
    }

    private float RingRadius()
    {
        return MathF.Max(88f, _icons.Count * (IconSize + IconGap) / (2f * MathF.PI));
    }

    private Vector2 At(int index, Vector2 size)
    {
        var count = Math.Max(1, _icons.Count);
        if (Ring)
        {
            var scale = size.X / MathF.Max(1f, MinSize.X);
            var ring = MathF.PI * 2f * index / count - MathF.PI / 2f;
            return size * Origin + new Vector2(MathF.Cos(ring), MathF.Sin(ring)) * RingRadius() * scale;
        }

        var along = count == 1 ? 0.5f : index / (float) (count - 1);
        var angle = MathF.PI * (FanFrom - (FanFrom - FanTo) * along);
        return new Vector2(size.X * 0.5f + MathF.Cos(angle) * size.X * 0.36f, size.Y * 0.86f - MathF.Sin(angle) * size.Y * 0.62f);
    }

    private const float FanFrom = 0.82f;
    private const float FanTo = 0.18f;

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (Ring)
        {
            DrawRing(handle);
            return;
        }

        var origin = PixelSize * Origin;
        handle.DrawCircle(origin, 4f * UIScale, SurgeryHint.Back);
        handle.DrawCircle(origin, 2.5f * UIScale, Ray.WithAlpha(0.9f));
        for (var i = 0; i < _icons.Count; i++)
            handle.DrawLine(origin, At(i, PixelSize), Ray);

        for (var i = 0; i < _icons.Count; i++)
            DrawIcon(handle, i, At(i, PixelSize));

        Label(handle, new Vector2(PixelSize.X * 0.5f, 4f * UIScale), false);
    }

    private void DrawRing(DrawingHandleScreen handle)
    {
        var center = PixelSize * Origin;
        for (var i = 0; i < _icons.Count; i++)
        {
            var point = At(i, PixelSize);
            var axis = Vector2.Normalize(point - center);
            handle.DrawLine(point - axis * (37f * UIScale), point - axis * (22f * UIScale), i == _hover ? _icons[i].Color : Ray);
            DrawIcon(handle, i, point);
        }

        Label(handle, new Vector2(center.X, PixelSize.Y - 32f * UIScale), false);
    }

    private void Label(DrawingHandleScreen handle, Vector2 at, bool middle)
    {
        if ((uint) _hover >= (uint) _icons.Count || _icons[_hover].Name.Length == 0)
            return;

        var icon = _icons[_hover];
        var width = 0f;
        foreach (var rune in icon.Name.EnumerateRunes())
        {
            if (_font.TryGetCharMetrics(rune, 1f, out var metrics))
                width += metrics.Advance;
        }

        var line = _font.GetLineHeight(1f);
        var size = new Vector2(width + 22f, line + 10f);
        var top = middle ? at.Y - size.Y / 2f : at.Y;
        var left = at.X - size.X / 2f;
        SurgeryHint.Plate(handle, new Vector2(left, top), size, icon.Color);
        handle.DrawString(_font, new Vector2(left + 11f, top + 5f), icon.Name, Color.FromHex("#D3E5F8"));
    }

    private void DrawIcon(DrawingHandleScreen handle, int index, Vector2 at)
    {
        var icon = _icons[index];
        var scale = UIScale;
        var hovered = index == _hover;
        var disc = Disc * scale * (hovered ? 1.15f : 1f) * (icon.Text != null ? 1.25f : 1f);
        handle.DrawCircle(at, disc + 2f * scale, SurgeryHint.Back);
        handle.DrawCircle(at, disc, hovered ? icon.Color : Color.FromHex("#718092"));
        handle.DrawCircle(at, disc - (hovered ? 3.5f : 2.5f) * scale, Inner);
        if (icon.Text != null)
        {
            DrawLabel(handle, at, icon.Text, icon.Color);
            return;
        }
        var half = (hovered ? 18f : 16f) * scale;
        var box = UIBox2.FromDimensions(at - new Vector2(half, half), new Vector2(half * 2f, half * 2f));

        foreach (var layer in icon.Layers)
            handle.DrawTextureRect(layer, box, Color.White);

        if (icon.Badge == SurgeryFanBadge.None)
            return;

        var corner = new Vector2(box.Right - 6f, box.Top + 5f);
        var ink = icon.Badge == SurgeryFanBadge.Take ? Color.FromHex("#E5C27B") : Color.FromHex("#7FDAC6");
        handle.DrawCircle(corner, 7f, SurgeryHint.Back);
        handle.DrawRect(UIBox2.FromDimensions(corner - new Vector2(5f, 1.5f), new Vector2(10f, 3f)), ink);
        if (icon.Badge == SurgeryFanBadge.Put)
            handle.DrawRect(UIBox2.FromDimensions(corner - new Vector2(1.5f, 5f), new Vector2(3f, 10f)), ink);
    }

    private void DrawLabel(DrawingHandleScreen handle, Vector2 center, string text, Color color)
    {
        var lines = text.Split(' ', 2);
        var height = _small.GetLineHeight(UIScale);
        var top = center.Y - height * lines.Length / 2f;
        foreach (var line in lines)
        {
            var width = 0f;
            foreach (var rune in line.EnumerateRunes())
            {
                if (_small.TryGetCharMetrics(rune, UIScale, out var metrics))
                    width += metrics.Advance;
            }

            handle.DrawString(_small, new Vector2(center.X - width / 2f, top), line, UIScale, Color.InterpolateBetween(color, Color.White, 0.6f));
            top += height;
        }
    }

    private int Hit(Vector2 point)
    {
        for (var i = 0; i < _icons.Count; i++)
        {
            var reach = 26f * UIScale;
            if ((point - At(i, PixelSize)).LengthSquared() <= reach * reach)
                return i;
        }

        return -1;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        var hit = Hit(args.RelativePosition * UIScale);
        if (hit == _hover)
            return;

        _hover = hit;
        Hovered?.Invoke(hit);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        var hit = Hit(args.RelativePosition * UIScale);
        if (hit < 0)
            return;

        Picked?.Invoke(hit);
        args.Handle();
    }
}
