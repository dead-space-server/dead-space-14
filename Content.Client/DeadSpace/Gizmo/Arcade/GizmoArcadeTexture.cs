// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Shared.ContentPack;
using Robust.Shared.Maths;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGraphics
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private GizmoStationSprites _sprites = default!;
    private GizmoArcadeArt? _art;

    public GizmoArcadeTexture? Create(EntityUid panel, GizmoArcadeFrame frame, bool small, GizmoArcadeLevel? level = null)
    {
        if (level == null && frame.Revision != 0)
        {
            if (!_entities.TryGetComponent<GizmoMapSourceComponent>(panel, out var map) || map.Revision != frame.Revision)
                return null;
            level = GizmoArcadeLevel.Compile(map.Source, _resources);
        }
        level ??= new GizmoArcadeLevel(frame.Map, _resources);
        if (level.At(frame.Stage) is not { } stage || stage.Map != frame.Map)
            return null;
        _art ??= new GizmoArcadeArt(_resources, _sprites);
        return new GizmoArcadeTexture(_clyde, new GizmoArcadeRenderer(stage, _art, small), frame.Revision);
    }
}

public sealed class GizmoArcadeTexture(IClyde clyde, GizmoArcadeRenderer renderer, int revision = 0) : IDisposable
{
    private static readonly byte[][] Glyphs =
    [
        [14, 17, 2, 4, 31],
        [30, 1, 14, 1, 30],
        [4, 12, 4, 4, 14],
        [31, 1, 2, 4, 4],
        [18, 18, 31, 2, 2],
        [14, 19, 21, 25, 14],
        [25, 26, 4, 11, 19],
        [10, 31, 10, 31, 10],
    ];

    private const int Columns = 112;
    private const int Rows = 63;
    private OwnedTexture? _texture;
    private Rgba32[]? _ascii;
    private GizmoArcadeFrame? _last;
    private bool _letters;
    public GizmoArcadeLevel Level => renderer.Level;
    public readonly int Revision = revision;

    public static void Letters(ReadOnlySpan<Rgba32> pixels, Span<Rgba32> output)
    {
        var small = pixels.Length == 96 * 54;
        var width = small ? 96 : 320;
        var height = small ? 54 : 180;
        var columns = small ? 32 : Columns;
        var rows = small ? 18 : Rows;
        if (pixels.Length != width * height || output.Length != columns * rows * 36)
            throw new ArgumentException();
        output.Fill(new Rgba32(3, 5, 6, 255));
        for (var y = 0; y < rows; y++)
        for (var x = 0; x < columns; x++)
        {
            var i = (y * height / rows) * width + x * width / columns;
            var a = pixels[i];
            var b = pixels[i + 1];
            var c = pixels[i + width];
            var d = pixels[i + width + 1];
            var r = (a.R + b.R + c.R + d.R) >> 2;
            var g = (a.G + b.G + c.G + d.G) >> 2;
            var blue = (a.B + b.B + c.B + d.B) >> 2;
            var glyph = Glyphs[(r + g + blue) switch
            {
                < 32 => 0, < 70 => 1, < 96 => 2, < 144 => 3,
                < 202 => 4, < 286 => 5, < 435 => 6, _ => 7,
            }];
            static byte Bright(int v) => (byte) Math.Min(255, 7 + MathF.Sqrt(v) * 15 + v * 0.19f);
            var col = new Rgba32(Bright(r), Bright(g), Bright(blue), 255);
            for (var row = 0; row < 5; row++)
            {
                var off = (6 * y + row) * columns * 6 + x * 6;
                for (var j = 0; j < 5; j++)
                {
                    if ((glyph[row] & (16 >> j)) != 0)
                        output[off + j] = col;
                }
            }
        }
    }

    public Texture Update(GizmoArcadeFrame state, bool letters)
    {
        if (_texture != null && _letters == letters && _last?.Tick == state.Tick && _last.Status == state.Status)
            return _texture;
        var size = new Vector2i(renderer.Width, renderer.Height);
        if (letters)
            size = renderer.Width == 96 ? new Vector2i(192, 108) : new Vector2i(Columns * 6, Rows * 6);
        if (_texture == null || _letters != letters)
        {
            _texture?.Dispose();
            _texture = clyde.CreateBlankTexture<Rgba32>(size, "gizmo-arcade");
        }
        var pixels = renderer.Render(state);
        if (letters)
        {
            _ascii ??= new Rgba32[size.X * size.Y];
            Letters(pixels, _ascii);
            pixels = _ascii;
        }
        _texture.SetSubImage<Rgba32>((0, 0), size, pixels);
        _last = state;
        _letters = letters;
        return _texture;
    }

    public void Dispose()
    {
        _texture?.Dispose();
        _texture = null;
    }
}
