// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Genetics;

public abstract class GeneticsInstrumentDisplay : GenomePixelDisplay
{
    protected static readonly Color Screen = Color.FromHex("#192339");
    protected static readonly Color Grid = Color.FromHex("#233554");
    protected static readonly Color Rim = Color.FromHex("#324A77");

    protected GeneticsInstrumentDisplay()
    {
        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
    }

    internal static void DrawScreen(DrawingHandleScreen handle, Vector2 size, float unit)
    {
        var (width, height) = size;
        handle.DrawRect(UIBox2.FromDimensions(Vector2.Zero, size), Screen);
        for (var y = 20 * unit; y < height; y += 20 * unit)
            handle.DrawRect(new UIBox2(0, y, width, y + 2 * unit), Grid);

        var border = new UIBox2(unit, unit, width - unit, height - unit);
        handle.DrawRect(border, Rim, false);
        for (var x = 14 * unit; x < width - 8 * unit; x += 26 * unit)
        {
            handle.DrawRect(new UIBox2(x, 6 * unit, x + 2 * unit, 10 * unit), Rim);
            handle.DrawRect(new UIBox2(x, height - 10 * unit, x + 2 * unit, height - 6 * unit), Rim);
        }
    }
}

public sealed class GeneticsIdleDisplay : GeneticsInstrumentDisplay
{
    private float _time;
    internal bool Online;

    protected override void FrameUpdate(FrameEventArgs args)
    {
        _time = (_time + args.DeltaSeconds) % 4f;
    }

    protected override void Paint(DrawingHandleScreen handle)
    {
        var (width, height) = PixelSize;
        var unit = UIScale;
        if (width < 88 * unit || height < 90 * unit)
            return;

        DrawScreen(handle, PixelSize, unit);
        var x = 14 * unit + (width - 30 * unit) * (_time / 4f);
        handle.DrawRect(new UIBox2(x, 12 * unit, x + 2 * unit, height - 12 * unit), Rim);
        handle.DrawRect(new UIBox2(16 * unit, height * 0.62f, width - 16 * unit, height * 0.62f + 2 * unit), Grid);

        var channelStart = 16 * unit;
        var channelEnd = width - 16 * unit;
        var baseline = height * 0.76f;
        var previous = new Vector2(channelStart, baseline);
        for (var step = 1; step <= 42; step++)
        {
            var xPosition = MathHelper.Lerp(channelStart, channelEnd, step / 42f);
            var phase = step * 0.65f - _time * MathF.Tau;
            var signal = Online ? (MathF.Sin(phase) + 0.4f * MathF.Sin(phase * 2f)) * 8 * unit : 0f;
            var point = new Vector2(xPosition, baseline + signal);
            handle.DrawLine(previous, point, Online ? Color.InterpolateBetween(Rim, GenomeConsoleSkin.MonitorBlue, 0.65f) : Rim);
            previous = point;
        }

        for (var index = 0; index < 5; index++)
        {
            var left = (17 + index * 9) * unit;
            var color = Online && index <= MathF.Floor(_time) ? GenomeConsoleSkin.MonitorBlue : Rim;
            handle.DrawRect(new UIBox2(left, 17 * unit, left + 6 * unit, 21 * unit), color);
        }
    }
}

public sealed class GeneticsPatientDisplay : Control
{
    private static readonly ProtoId<ShaderPrototype> ScanShader = "GeneticsSpecimenScan";
    private readonly IEntityManager _entities = IoCManager.Resolve<IEntityManager>();
    private IRenderTexture? _portrait;
    private ShaderInstance? _filter;

    internal NetEntity? Specimen;
    internal bool HasPatient;
    internal Color Signal = GenomeConsoleSkin.MonitorBlue;

    public GeneticsPatientDisplay()
    {
        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (PixelSize.X >= 68 * UIScale && PixelSize.Y >= 75 * UIScale)
            GeneticsInstrumentDisplay.DrawScreen(handle, PixelSize, UIScale);
    }

    protected override void PreRenderChildren(ref ControlRenderArguments args)
    {
        var (width, height) = PixelSize;
        var unit = UIScale;
        if (width < 68 * unit || height < 75 * unit)
            return;

        if (!HasPatient || !_entities.TryGetEntity(Specimen, out var entity) ||
            _entities.Deleted(entity.Value) || !_entities.TryGetComponent(entity.Value, out SpriteComponent? sprite))
            return;

        var sprites = _entities.System<SpriteSystem>();
        sprites.ForceUpdate(entity.Value);
        var bounds = sprites.GetLocalBounds((entity.Value, sprite));
        var pixels = bounds.Size * EyeManager.PixelsPerMeter;
        if (pixels.X <= 0f || pixels.Y <= 0f)
            return;

        var zoom = MathF.Min(12f, MathF.Min(width * 0.84f / (pixels.X * unit), height * 0.82f / (pixels.Y * unit)));
        var scale = (zoom >= 1f ? MathF.Floor(zoom) : zoom) * unit;
        var targetSize = new Vector2i((int) MathF.Ceiling(pixels.X * scale) + 12,
            (int) MathF.Ceiling(pixels.Y * scale) + 12);
        if (_portrait == null || _portrait.Size != targetSize)
        {
            _portrait?.Dispose();
            _portrait = IoCManager.Resolve<IClyde>().CreateRenderTarget(targetSize,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                new TextureSampleParameters { Filter = false }, name: "Genetics specimen portrait");
        }

        var spriteCenter = (bounds.Center + sprite.Offset) * new Vector2(1f, -1f) * (EyeManager.PixelsPerMeter * scale);
        var position = targetSize * 0.5f - spriteCenter;
        var render = args.Handle;
        var handle = render.DrawingHandleScreen;
        var world = render.DrawingHandleWorld;
        var transform = handle.GetTransform();
        var worldModulate = world.Modulate;
        render.SetScissor(null);
        render.RenderInRenderTarget(_portrait, () =>
        {
            handle.SetTransform(Matrix3x2.Identity);
            world.Modulate = Color.White;
            handle.DrawEntity(entity.Value, position, new Vector2(scale), Angle.Zero, overrideDirection: Direction.South,
                sprite: sprite);
        }, Color.Transparent);
        render.SetScissor(args.ScissorBox);
        handle.SetTransform(transform);
        world.Modulate = worldModulate;

        var viewCenter = GlobalPixelPosition + PixelSize * 0.5f;
        var half = (Vector2) targetSize * 0.5f;
        var filter = _filter ??= IoCManager.Resolve<IPrototypeManager>().Index(ScanShader).InstanceUnique();
        filter.SetParameter("tint", Signal);
        var previous = handle.GetShader();
        handle.UseShader(filter);
        handle.DrawTextureRect(_portrait.Texture, UIBox2.FromDimensions(viewCenter - half, targetSize), args.Modulate);
        handle.UseShader(previous);
        DrawBrackets(handle, viewCenter, half + new Vector2(6 * unit), unit);
    }

    private void DrawBrackets(DrawingHandleScreen handle, Vector2 center, Vector2 half, float unit)
    {
        var color = Signal.WithAlpha(0.65f);
        for (var side = -1; side <= 1; side += 2)
        {
            var top = center - half;
            var bottom = center + half;
            var x = center.X + half.X * side;
            var inset = x - side * 10 * unit;
            handle.DrawLine(new Vector2(x, top.Y), new Vector2(inset, top.Y), color);
            handle.DrawLine(new Vector2(x, top.Y), new Vector2(x, top.Y + 12 * unit), color);
            handle.DrawLine(new Vector2(x, bottom.Y), new Vector2(inset, bottom.Y), color);
            handle.DrawLine(new Vector2(x, bottom.Y), new Vector2(x, bottom.Y - 12 * unit), color);
        }
    }

    protected override void ExitedTree()
    {
        _filter?.Dispose();
        _filter = null;
        _portrait?.Dispose();
        _portrait = null;
        base.ExitedTree();
    }
}

public sealed class GeneticsEditorReveal : Container
{
    private readonly EditorViewport _viewport = new();
    private float _progress;

    internal bool Expanded { get; set; }

    internal void ShowImmediately(bool show)
    {
        Expanded = show;
        _progress = show ? 1f : 0f;
        InvalidateArrange();
    }

    public GeneticsEditorReveal()
    {
        MouseFilter = MouseFilterMode.Ignore;
        AddChild(_viewport);
        XamlChildren = _viewport.Children;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        var speed = Expanded ? 1f / 0.52f : -1f / 0.36f;
        var progress = Math.Clamp(_progress + args.DeltaSeconds * speed, 0f, 1f);
        if (_progress == progress)
            return;

        _progress = progress;
        InvalidateArrange();
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var coverage = _progress * _progress * (3f - 2f * _progress);
        _viewport.SetEditorSize(finalSize);
        _viewport.Arrange(new UIBox2(0, 0, finalSize.X * coverage, finalSize.Y));
        return finalSize;
    }

    private sealed class EditorViewport : Container
    {
        private Vector2 _editorSize;

        public EditorViewport()
        {
            RectClipContent = true;
            MouseFilter = MouseFilterMode.Ignore;
        }

        internal void SetEditorSize(Vector2 size)
        {
            if (_editorSize == size)
                return;

            _editorSize = size;
            InvalidateArrange();
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize)
        {
            base.ArrangeOverride(_editorSize);
            return finalSize;
        }
    }
}

public sealed class GeneticsSelectionRoute : Control
{
    private GenomeSpliceControl? _source;
    private Control? _destination;
    private Control? _viewport;
    private int _address = -1;
    private float _progress;

    internal event Action? Arrived;

    public GeneticsSelectionRoute()
    {
        MouseFilter = MouseFilterMode.Ignore;
        Visible = false;
        RectClipContent = true;
    }

    internal void Connect(GenomeSpliceControl source, Control destination, Control viewport)
    {
        _source = source;
        _destination = destination;
        _viewport = viewport;
    }

    internal void Select(int address)
    {
        if (address != _address)
        {
            _address = address;
            _progress = 0f;
        }

        Visible = address >= 0;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var inFlight = _progress < 1f;
        _progress = MathF.Min(1.25f, _progress + args.DeltaSeconds * 2.8f);
        if (_address >= 0 && inFlight && _progress >= 1f)
            Arrived?.Invoke();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (_source?.BranchOrigin() is not { } source || _destination == null || _viewport == null)
            return;

        var unit = UIScale;
        var viewportTop = _viewport.GlobalPixelPosition.Y;
        var target = _destination.GlobalPixelPosition + new Vector2(5 * unit, 10 * unit);
        if (target.Y < viewportTop || target.Y >= viewportTop + _viewport.PixelSize.Y)
            return;

        var first = _source.GlobalPixelPosition + source - GlobalPixelPosition;
        var last = target - GlobalPixelPosition;
        var bendX = last.X - 12 * unit;
        var lower = new Vector2(bendX, first.Y);
        var upper = new Vector2(bendX, last.Y);
        var routeLength = MathF.Abs(lower.X - first.X) + MathF.Abs(upper.Y - lower.Y) + MathF.Abs(last.X - upper.X);
        var end = routeLength * _progress;
        var start = end - Math.Clamp(routeLength * 0.24f, 20 * unit, 52 * unit);
        var passed = 0f;
        var signal = GenomeConsoleSkin.MonitorBlue;
        Trace(first, lower);
        Trace(lower, upper);
        Trace(upper, last);

        var arrival = Math.Clamp((_progress - 0.9f) * 5f, 0f, 1f);
        if (arrival > 0f)
        {
            handle.DrawRect(UIBox2.FromDimensions(last.X - 2 * unit, last.Y - 2 * unit, 4 * unit, 4 * unit),
                signal.WithAlpha(0.85f - 0.40f * arrival));
        }

        void Trace(Vector2 from, Vector2 to)
        {
            var length = Vector2.Distance(from, to);
            var low = MathF.Max(0f, start - passed);
            var high = MathF.Min(length, end - passed);
            passed += length;
            if (low >= high)
                return;

            var a = Vector2.Lerp(from, to, low / length);
            var b = Vector2.Lerp(from, to, high / length);
            handle.DrawRect(new UIBox2(MathF.Min(a.X, b.X) - unit, MathF.Min(a.Y, b.Y) - unit,
                MathF.Max(a.X, b.X) + unit, MathF.Max(a.Y, b.Y) + unit), signal.WithAlpha(0.75f));
        }
    }
}
