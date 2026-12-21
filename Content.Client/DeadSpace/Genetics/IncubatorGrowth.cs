// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Clickable;
using Content.Shared.DeadSpace.Surgery;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Genetics;

public sealed class IncubatorGrowth : Control
{
    private static readonly Color Beam = Color.FromHex("#92F4DB");
    private static readonly Color Rail = Color.FromHex("#47668E");
    private static readonly Color Frame = Color.FromHex("#2C466C");
    private static readonly Color Shadow = Color.FromHex("#101827");
    private readonly List<(IncubatorDiagram.Layer Sprite, Color Tint)> _layers = [];
    private readonly IClickMapManager _clicks = IoCManager.Resolve<IClickMapManager>();
    private UIBox2 _bounds;

    internal float Progress { get; set; } = -1;
    internal string? Product { get; private set; }
    internal bool HasSprite => _bounds.Width > 0 && _bounds.Height > 0;

    public IncubatorGrowth()
    {
        MinSize = new Vector2(220, 210);
        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
    }

    internal void SetProduct(EntityPrototype product, IPrototypeManager prototypes, IComponentFactory components)
    {
        if (Product == product.ID)
            return;

        Product = product.ID;
        _layers.Clear();
        _bounds = default;
        if (!product.TryComp<SpriteComponent>(out var sprite, components))
            return;

        if (product.TryComp<SurgeryAppendageComponent>(out var tail, components) && tail.Appendage == "Tail")
            _layers.AddRange(IncubatorDiagram.TailLayers(prototypes, tail, RsiDirection.North));
        else
        {
            foreach (var layer in sprite.LayerData)
            {
                if (layer.Visible && layer.State.IsValid && layer.ActualRsi != null &&
                    layer.ActualRsi.TryGetState(layer.State, out var state))
                    _layers.Add((new IncubatorDiagram.Layer(state, RsiDirection.South, 0), layer.Color));
            }

            if (_layers.Count == 0 &&
                IoCManager.Resolve<IEntityManager>().System<SpriteSystem>().GetPrototypeIcon(product) is RSI.State icon)
                _layers.Add((new IncubatorDiagram.Layer(icon, RsiDirection.South, 0), Color.White));
        }

        var left = 32;
        var top = 32;
        var right = 0;
        var bottom = 0;
        foreach (var (layer, _) in _layers)
        {
            for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                if (!layer.Contains(_clicks, (x, y)))
                    continue;
                left = Math.Min(x, left);
                top = Math.Min(y, top);
                right = Math.Max(x + 1, right);
                bottom = Math.Max(y + 1, bottom);
            }
        }
        if (right > left && bottom > top)
            _bounds = new UIBox2(left, top, right, bottom);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var unit = UIScale;
        var size = Size * unit;
        IncubatorDiagram.DrawGrid(handle, size, unit);
        if (!HasSprite || Progress < 0)
            return;

        var fit = MathF.Min(size.X * 0.62f / _bounds.Width, size.Y * 0.66f / _bounds.Height);
        var step = MathF.Max(1f, MathF.Floor(MathF.Min(28 * unit, fit)));
        var width = _bounds.Width * step;
        var height = _bounds.Height * step;
        var left = MathF.Floor((size.X - width) / 2);
        var bottom = MathF.Floor((size.Y + height) / 2);
        var area = new UIBox2(left, bottom - height, left + width, bottom);
        var center = MathF.Floor(size.X / 2);
        var pad = MathF.Floor(MathF.Max(size.X * 0.22f, width / 2 + 12 * unit));
        var baseY = bottom + 6 * unit;
        var depth = MathF.Round(Progress * height);
        var front = bottom - depth;

        handle.DrawRect(new UIBox2(center - pad, baseY, center + pad, baseY + 9 * unit), Shadow);
        handle.DrawRect(new UIBox2(center - pad, baseY, center + pad, baseY + 4 * unit), Rail);
        handle.DrawRect(new UIBox2(center - pad + 8 * unit, baseY, center + pad - 8 * unit, baseY + 2 * unit), Beam);

        foreach (var (layer, tint) in _layers)
        {
            var texture = layer.Texture;
            var scale = new Vector2(texture.Width, texture.Height) / 32;
            var source = new UIBox2(_bounds.TopLeft * scale, _bounds.BottomRight * scale);
            if (Progress < 1)
                handle.DrawTextureRectRegion(texture, area, source, Color.FromHex("#8AC5FF").WithAlpha(0.25f));
            if (depth <= 0)
                continue;
            var slice = new UIBox2(source.Left, source.Bottom - depth / step * scale.Y, source.Right, source.Bottom);
            handle.DrawTextureRectRegion(texture, new UIBox2(area.Left, front, area.Right, bottom), slice, tint);
        }

        var rail = MathF.Round(MathF.Min(34 * unit, size.X * 0.11f));
        for (var side = 0; side < 2; side++)
        {
            var x = side == 0 ? rail : size.X - rail;
            handle.DrawRect(new UIBox2(x - 2 * unit, area.Top - 12 * unit, x + 2 * unit, baseY + 8 * unit), Frame);
            for (var y = bottom; y >= area.Top; y -= 16 * unit)
                handle.DrawRect(new UIBox2(x - 4 * unit, y, x + 4 * unit, y + unit), Rail);
            handle.DrawRect(new UIBox2(x - 7 * unit, front - 8 * unit, x + 7 * unit, front + 8 * unit), Rail);
            handle.DrawRect(new UIBox2(x - 5 * unit, front - 5 * unit, x + 5 * unit, front + 5 * unit), Shadow);
            handle.DrawRect(new UIBox2(x - 3 * unit, front - 3 * unit, x + 3 * unit, front + 3 * unit), Beam);
        }

        if (Progress >= 1)
            return;
        handle.DrawRect(new UIBox2(rail, front - 4 * unit, size.X - rail, front + 4 * unit), Beam.WithAlpha(0.16f));
        handle.DrawRect(new UIBox2(rail, front - unit, size.X - rail, front + unit), Beam);
    }
}
