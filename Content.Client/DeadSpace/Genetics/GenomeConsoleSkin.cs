// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Genetics;

internal sealed class GenomeConsoleSkin
{
    internal static readonly Color Cavity = Color.FromHex("#161D2C");
    internal static readonly Color Case = Color.FromHex("#252A33");
    internal static readonly Color Panel = Color.FromHex("#2A2F38");
    internal static readonly Color Edge = Color.FromHex("#525669");
    internal static readonly Color Metal = Color.FromHex("#9093A1");
    internal static readonly Color BlueSteelShadow = Color.FromHex("#303E5C");
    internal static readonly Color BlueSteel = Color.FromHex("#35538B");
    internal static readonly Color BlueSteelLight = Color.FromHex("#718092");
    internal static readonly Color MonitorBlue = Color.FromHex("#A9C6FF");
    internal static readonly Color MintSteelShadow = Color.FromHex("#203239");
    internal static readonly Color MintSteel = Color.FromHex("#335F5A");
    internal static readonly Color PurpleSteelShadow = Color.FromHex("#26294D");
    internal static readonly Color PurpleSteel = Color.FromHex("#7864C6");
    internal static readonly Color ActionBlue = Color.FromHex("#295294");
    internal static readonly Color SelectedBlue = Color.FromHex("#315AB5");
    internal static readonly Color SteelFace = Color.FromHex("#394A69");
    internal static readonly Color SteelLip = Color.FromHex("#525669");
    internal static readonly Color DeepSeam = Color.FromHex("#1A2642");
    private static readonly Color FoldedSteel = Color.FromHex("#20212B");
    private readonly DrawVertexUV2DColor[] _vertices = new DrawVertexUV2DColor[8];

    internal static void PixelBezel(DrawingHandleScreen handle, UIBox2 box, float unit, Color face, Color upper, Color lower,
        bool inset = false)
    {
        var pixel = MathF.Max(1f, MathF.Round(2 * unit));
        if (box.Width < 4 * pixel || box.Height < 4 * pixel)
        {
            handle.DrawRect(box, face);
            return;
        }

        var (left, top, right, bottom) = (MathF.Round(box.Left), MathF.Round(box.Top), MathF.Round(box.Right),
            MathF.Round(box.Bottom));
        var step = inset ? 0f : pixel;
        handle.DrawRect(new UIBox2(left + step, top, right - step, bottom), face);
        handle.DrawRect(new UIBox2(left, top + step, right, bottom - step), face);
        handle.DrawRect(new UIBox2(left + step, top, right - step, top + pixel), upper);
        handle.DrawRect(new UIBox2(left, top + step, left + pixel, bottom - step), upper);
        handle.DrawRect(new UIBox2(right - pixel, top + step, right, bottom - step), lower);
        handle.DrawRect(new UIBox2(left + step, bottom - pixel, right - step, bottom), lower);
    }

    internal static void PaintPanel(DrawingHandleScreen handle, UIBox2 box, float unit, Color face, Color edge,
        bool inset)
    {
        handle.DrawRect(box, inset ? DeepSeam : face);
    }

    internal static void PaintKey(DrawingHandleScreen handle, UIBox2 box, float unit, Color face, Color edge,
        Color shadow, bool pressed)
    {
        handle.DrawRect(box, face);
        if (pressed)
            handle.DrawRect(new UIBox2(box.Left, box.Bottom - MathF.Max(1f, MathF.Round(2 * unit)), box.Right, box.Bottom), edge);
    }

    internal void Plate(DrawingHandleScreen handle, UIBox2 bounds, float bevel, Color fill, Color border, Color? faceLight = null)
    {
        bevel = MathF.Min(bevel, MathF.Min(bounds.Width, bounds.Height) * 0.5f);
        fill *= handle.Modulate;
        border *= handle.Modulate;
        _vertices[0] = Vertex(new(bounds.Left + bevel, bounds.Top), fill);
        _vertices[1] = Vertex(new(bounds.Right - bevel, bounds.Top), fill);
        _vertices[2] = Vertex(new(bounds.Right, bounds.Top + bevel), fill);
        _vertices[3] = Vertex(new(bounds.Right, bounds.Bottom - bevel), fill);
        _vertices[4] = Vertex(new(bounds.Right - bevel, bounds.Bottom), fill);
        _vertices[5] = Vertex(new(bounds.Left + bevel, bounds.Bottom), fill);
        _vertices[6] = Vertex(new(bounds.Left, bounds.Bottom - bevel), fill);
        _vertices[7] = Vertex(new(bounds.Left, bounds.Top + bevel), fill);
        if (faceLight is { } upper)
        {
            upper *= handle.Modulate;
            for (var index = 0; index < _vertices.Length; index++)
            {
                var vertical = (_vertices[index].Position.Y - bounds.Top) / bounds.Height;
                _vertices[index].Color = Color.InterpolateBetween(upper, fill, vertical);
            }
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, Texture.White, _vertices);
        for (var index = 0; index < _vertices.Length; index++)
            _vertices[index].Color = border;
        handle.DrawPrimitives(DrawPrimitiveTopology.LineLoop, Texture.White, _vertices);
    }

    internal void Stroke(DrawingHandleScreen handle, Vector2 start, Vector2 end, float width, Color color)
    {
        var delta = end - start;
        var length = delta.Length();
        if (length <= 0.01f || width <= 0f)
            return;

        var normal = new Vector2(-delta.Y, delta.X) * (width / (2f * length));
        color *= handle.Modulate;
        _vertices[0] = Vertex(start - normal, color);
        _vertices[1] = Vertex(start + normal, color);
        _vertices[2] = Vertex(end - normal, color);
        _vertices[3] = Vertex(end + normal, color);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, _vertices.AsSpan(0, 4));
    }

    private static DrawVertexUV2DColor Vertex(Vector2 position, Color color) =>
        new(position, new Vector2(0.5f), color);
}

internal sealed class GenomePanelStyleBox(Color face, Color edge, bool inset = false) : StyleBox
{
    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) =>
        GenomeConsoleSkin.PaintPanel(handle, box, uiScale, face, edge, inset);
}

internal sealed class GenomeKeyStyleBox(Color face, Color edge, bool pressed = false) : StyleBox
{
    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) =>
        GenomeConsoleSkin.PaintKey(handle, box, uiScale, face, edge, GenomeConsoleSkin.DeepSeam, pressed);
}

public sealed class GenomeConsolePlate : PanelContainer
{
    public Color Accent { get; set; } = GenomeConsoleSkin.Edge;
    public Color Surface { get; set; } = GenomeConsoleSkin.Case;
    public Color Trim { get; set; } = GenomeConsoleSkin.SteelLip;
    public bool Inset { get; set; }

    public GenomeConsolePlate()
    {
        PanelOverride = new StyleBoxEmpty();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var (width, height) = PixelSize;
        var unit = UIScale;
        if (width < 48 * unit || height < 16 * unit)
            return;

        var bounds = new UIBox2(unit, unit, width - unit, height - unit);
        GenomeConsoleSkin.PaintPanel(handle, bounds, unit, Surface, Trim, Inset);

    }
}

public sealed class GenomeDeckButton : Button
{
    private readonly Label? _contactLabel;
    private Color _resultColor;
    private float _result;

    public Color Accent { get; set; } = GenomeConsoleSkin.Metal;
    public bool Actuator { get; set; }
    public bool PrimaryAction { get; set; }
    internal bool TissueRow { get; init; }
    private float? _progress;
    internal float? Progress
    {
        get => _progress;
        set
        {
            var wasActive = _progress.HasValue;
            _progress = value;
            if (wasActive != value.HasValue)
                DrawModeChanged();
        }
    }

    public GenomeDeckButton() : this(GenomeConsoleSkin.Metal)
    {
    }

    internal GenomeDeckButton(Color accent, int? contact = null, Font? glyphFont = null, bool actuator = false)
    {
        Accent = accent;
        Actuator = actuator;
        StyleBoxOverride = new StyleBoxEmpty { ContentMarginLeftOverride = 6, ContentMarginRightOverride = 6 };
        TextAlign = Label.AlignMode.Center;
        Label.FontOverride = glyphFont;
        Label.Margin = new Thickness(0, contact.HasValue ? 8 : 0, 0, 1);
        if (contact is { } number)
        {
            _contactLabel = new Label
            {
                Text = number.ToString(),
                HorizontalAlignment = HAlignment.Left,
                VerticalAlignment = VAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0),
                StyleClasses = { StyleClass.LabelMonospaceText },
            };
            AddChild(_contactLabel);
        }

        DrawModeChanged();
    }

    internal void FlashResult(Color color)
    {
        _resultColor = color;
        _result = 1f;
    }

    internal void ClearResult()
    {
        _result = 0f;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _result = MathF.Max(0f, _result - 1.8f * args.DeltaSeconds);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var (width, height) = PixelSize;
        var unit = UIScale;
        if (width < 16 * unit || height < 16 * unit)
            return;

        var active = Pressed || DrawMode == DrawModeEnum.Pressed;
        var lit = !Disabled && (active || IsHovered);
        var fill = Disabled ? GenomeConsoleSkin.Case : active ? GenomeConsoleSkin.SelectedBlue :
            lit ? GenomeConsoleSkin.BlueSteel : Actuator ? GenomeConsoleSkin.ActionBlue : GenomeConsoleSkin.SteelFace;
        if (TissueRow && !lit)
            fill = Disabled ? GenomeConsoleSkin.DeepSeam : Color.FromHex("#253654");
        if (PrimaryAction && !Disabled)
            fill = active ? GenomeConsoleSkin.MintSteelShadow :
                lit ? Color.FromHex("#277F76") : Color.FromHex("#21665F");
        if (_result > 0f)
            fill = Color.InterpolateBetween(fill, _resultColor, _result * 0.55f);
        var bounds = new UIBox2(0, 0, width, height);
        GenomeConsoleSkin.PaintKey(handle, bounds, unit, fill, GenomeConsoleSkin.MonitorBlue,
            GenomeConsoleSkin.DeepSeam, active && !Disabled && !TissueRow);
        if (Progress is { } fraction)
        {
            var end = MathF.Round(width * fraction);
            if (end > 0)
            {
                handle.DrawRect(new UIBox2(0, 0, end, height), Color.FromHex("#21665F"));
                handle.DrawRect(new UIBox2(0, height - 3 * unit, end, height), Color.FromHex("#83E5CD"));
            }
        }
        if (TissueRow && active && !Disabled)
            handle.DrawRect(new UIBox2(0, 0, MathF.Round(3 * unit), height), Accent);
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        if (Label == null)
            return;

        Label.FontColorOverride = Disabled && Progress == null ? GenomeTraceControl.Ink.WithAlpha(0.65f) :
            Pressed ? Color.White : GenomeTraceControl.Ink;
        if (_contactLabel != null)
            _contactLabel.FontColorOverride = Pressed ? Accent : GenomeConsoleSkin.Metal;
    }
}
