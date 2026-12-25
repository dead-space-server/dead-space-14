// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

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

public sealed class SurgeryOrganPicker : Control
{
    private readonly SurgeryField _field;
    private readonly Font _header = SurgeryHint.Type(12);
    private readonly Font _readout = SurgeryHint.Type(11);
    private static readonly Vector2 Inset = new(10, 34);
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
        if (args.Function != EngineKeyFunctions.UIClick || args.RelativePosition.Y >= HeaderHeight)
            return;

        _dragOffset = args.RelativePosition;
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        DefaultCursorShape = Dragging || args.RelativePosition.Y < HeaderHeight ? CursorShape.Move : CursorShape.Arrow;
        DragTo(args.GlobalPosition);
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
        if (args.Function == EngineKeyFunctions.UIClick)
            _dragOffset = null;
    }

    protected override void ControlFocusExited()
    {
        base.ControlFocusExited();
        _dragOffset = null;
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

    private void DrawPanel(DrawingHandleScreen handle)
    {
        var accent = _field.Stanching ? Color.FromHex("#EF958A") : Color.FromHex("#7FDAC6");
        SurgeryHint.Plate(handle, Vector2.Zero, Size, accent);
        handle.DrawRect(new UIBox2(14, 14, 28, 20), accent);
        handle.DrawRect(new UIBox2(18, 10, 24, 24), accent);
        handle.DrawString(_header, new Vector2(36, 7), _field.Title, Color.White);
        handle.DrawRect(new UIBox2(236, 13, 244, 21), _field.Alive ? accent : Color.Gray);
        handle.DrawRect(new UIBox2(8, 32, 252, 236), Color.FromHex("#354259"));
        handle.DrawRect(new UIBox2(10, 34, 250, 234), Color.FromHex("#110E18"));
        var transform = handle.GetTransform();
        handle.SetTransform(Matrix3x2.CreateTranslation(Inset) * transform);
        try
        {
            _field.DrawPicker(handle);
        }
        finally
        {
            handle.SetTransform(transform);
        }

        var label = _field.Readout(ForeignName);
        var scale = Math.Min(1f, 222f / Math.Max(1f, handle.GetDimensions(_readout, label, 1f).X));
        handle.DrawRect(new UIBox2(14, 245, 18, 257), accent);
        handle.DrawString(_readout, new Vector2(25, 241), label, scale, accent);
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
