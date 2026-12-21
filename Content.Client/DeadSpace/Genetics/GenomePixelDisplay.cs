// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Graphics;

namespace Content.Client.DeadSpace.Genetics;

public abstract class GenomePixelDisplay : Control
{
    private IRenderTexture? _raster;

    protected abstract void Paint(DrawingHandleScreen handle);

    protected override void PreRenderChildren(ref ControlRenderArguments args)
    {
        var (width, height) = PixelSize;
        if (width <= 0 || height <= 0)
            return;

        var dot = Math.Max(1, (int) MathF.Round(2 * UIScale));
        var rasterSize = new Vector2i((width + dot - 1) / dot, (height + dot - 1) / dot);
        if (_raster == null || _raster.Size != rasterSize)
        {
            _raster?.Dispose();
            _raster = IoCManager.Resolve<IClyde>().CreateRenderTarget(rasterSize,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                new TextureSampleParameters { Filter = false }, name: GetType().Name);
        }

        var render = args.Handle;
        var handle = render.DrawingHandleScreen;
        var transform = handle.GetTransform();
        var modulate = handle.Modulate;
        render.SetScissor(null);
        render.RenderInRenderTarget(_raster, () =>
        {
            handle.Modulate = Color.White;
            handle.SetTransform(Matrix3x2.CreateScale((float) rasterSize.X / width, (float) rasterSize.Y / height));
            Paint(handle);
        }, Color.Transparent);
        render.SetScissor(args.ScissorBox);
        handle.SetTransform(transform);
        handle.Modulate = modulate;
        handle.DrawTextureRect(_raster.Texture, UIBox2.FromDimensions(GlobalPixelPosition, PixelSize), args.Modulate);
    }

    protected override void ExitedTree()
    {
        _raster?.Dispose();
        _raster = null;
        base.ExitedTree();
    }
}
