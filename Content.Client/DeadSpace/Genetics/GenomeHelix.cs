// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Runtime.InteropServices;
using Robust.Client.Graphics;

namespace Content.Client.DeadSpace.Genetics;

internal sealed class GenomeHelix
{
    private const int Subdivisions = 4;
    private static readonly Color Empty = Color.FromHex("#12161D");
    private static readonly Color Outline = Color.FromHex("#141E2B");
    private static readonly Color MintFront = Color.FromHex("#95CBB9");
    private static readonly Color MintRear = Color.FromHex("#4B796D");
    private static readonly Color BlueFront = Color.FromHex("#73B0CC");
    private static readonly Color BlueRear = Color.FromHex("#354D6D");
    private static readonly Color Bond = Color.FromHex("#52666D");
    private static readonly Color[] Bases =
    [
        Color.FromHex("#84BBBA"),
        Color.FromHex("#BF9C73"),
        Color.FromHex("#79ACC1"),
        Color.FromHex("#AA92C6"),
    ];

    private readonly List<DrawVertexUV2DColor> _pixels = new(8000);
    private PathSegment[] _rails = [];
    private float _pixelSize;
    private float _opacity;

    private readonly record struct PathSegment(Vector2i Start, Vector2i End, bool Front, bool FirstStrand);

    public void DrawDna(DrawingHandleScreen handle, Vector2 origin, Vector2 axis, float span, float radius, int pairs,
        float turns, float phase, float unit, float opacity, int seed, int firstHighlight = -1, int lastHighlight = -1,
        bool compact = false)
    {
        Begin(unit, opacity);
        var crossAxis = new Vector2(axis.Y, -axis.X);
        var angleStep = turns * MathF.Tau / pairs;
        var width = compact ? 2 : 3;
        var points = pairs * Subdivisions;
        if (_rails.Length < points * 2)
            Array.Resize(ref _rails, points * 2);

        var rails = _rails.AsSpan(0, points * 2);
        var previousA = Position(0f, 1);
        var previousB = Position(0f, -1);

        for (var index = 0; index < points; index++)
        {
            var station = (index + 1f) / Subdivisions;
            var a = Position(station, 1);
            var b = Position(station, -1);
            var aInFront = MathF.Cos(phase + (station - 0.5f / Subdivisions) * angleStep) >= 0f;
            rails[2 * index] = new PathSegment(previousA, a, aInFront, true);
            rails[2 * index + 1] = new PathSegment(previousB, b, !aInFront, false);
            previousA = a;
            previousB = b;
        }

        PaintDnaRails(rails, width, front: false);
        for (var pair = 0; pair <= pairs; pair++)
        {
            var a = Position(pair, 1);
            var b = Position(pair, -1);
            var selected = pair >= firstHighlight && pair <= lastHighlight;
            var tint = selected ? GenomeSpliceControl.Amber : Bases[((seed >> (pair % 12)) + pair) & 3];
            Line(a, b, 1, Ink(selected ? GenomeSpliceControl.Copper : Bond));
            if (Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) < 8)
                continue;

            var baseInk = Ink(tint);
            var darkBase = Ink(Color.InterpolateBetween(tint, Outline, 0.35f));
            Line(Between(a, b, 0.18f), Between(a, b, 0.43f), compact ? 1 : 2, baseInk);
            Line(Between(a, b, 0.57f), Between(a, b, 0.82f), compact ? 1 : 2, baseInk);
            Block(Between(a, b, 0.40f), 1, 1, darkBase);
            Block(Between(a, b, 0.60f), 1, 1, darkBase);
        }

        PaintDnaRails(rails, width, front: true);
        for (var pair = Math.Max(firstHighlight, 0); pair <= Math.Min(lastHighlight, pairs); pair++)
        {
            var a = Position(pair, 1);
            var b = Position(pair, -1);
            if (Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) < 8)
                Block(Between(a, b, 0.5f), 3, 2, Ink(GenomeSpliceControl.Amber));
        }

        Flush(handle);

        Vector2i Position(float station, int strand)
        {
            var offset = station * span / pairs;
            var lateral = MathF.Sin(phase + station * angleStep) * radius * strand;
            return Grid(origin + axis * offset + crossAxis * lateral);
        }
    }

    public void DrawRna(DrawingHandleScreen handle, Vector2 origin, Vector2 axis, float span, float radius, int stations,
        float phase, float unit, float opacity, Color tint, ReadOnlySpan<Color> bands = default, int highlight = -1,
        bool compact = false)
    {
        Begin(unit, opacity);
        var crossAxis = new Vector2(axis.Y, -axis.X);
        var spacing = span / stations;
        var width = compact ? 2 : 3;
        var points = stations * Subdivisions;
        var outline = Ink(Outline);
        var baseWidth = compact ? 2 : 3;
        var jointInk = Ink(Color.InterpolateBetween(tint, Outline, 0.32f));

        var previous = Backbone(0);
        for (var step = 1; step <= points; step++)
        {
            var point = Backbone((float) step / Subdivisions);
            Line(previous, point, width + 2, outline);
            previous = point;
        }

        previous = Backbone(0);
        for (var step = 1; step <= points; step++)
        {
            var station = (float) step / Subdivisions;
            var point = Backbone(station);
            var activeTint = Band((step - 1) / (4 * Subdivisions), tint, bands);
            var ink = Ink(MathF.Cos(Angle(station)) < 0f
                ? Color.InterpolateBetween(activeTint, Outline, 0.30f)
                : activeTint);
            Line(previous, point, width, ink);
            previous = point;
        }

        for (var station = 0; station < stations; station++)
        {
            var angle = Angle(station);
            var offset = MathF.Sin(angle) * radius;
            var root = Backbone(station);
            var branch = MathF.Sin(angle + 0.62f) * (compact ? 2 : 3) * _pixelSize;
            var tip = Grid(origin + axis * (station * spacing + _pixelSize) + crossAxis * (offset + branch));
            var selected = station == highlight;
            var activeTint = Band(station / 4, tint, bands);
            var capInk = Ink(selected ? GenomeSpliceControl.Amber
                : Color.InterpolateBetween(activeTint, GenomeTraceControl.Ink, 0.26f));
            Line(root, tip, 2, selected ? capInk : jointInk);
            Block(tip, baseWidth, baseWidth, outline);
            Block(tip, baseWidth - 1, baseWidth - 1, capInk);
        }

        Flush(handle);

        float Angle(float station) => phase + station * 0.62f + MathF.Sin(station * 0.43f) * 0.24f;

        Vector2i Backbone(float station) =>
            Grid(origin + axis * (station * spacing) + crossAxis * (MathF.Sin(Angle(station)) * radius));
    }

    private void PaintDnaRails(ReadOnlySpan<PathSegment> rails, int width, bool front)
    {
        var outline = Ink(Outline);
        var mint = Ink(front ? MintFront : MintRear);
        var blue = Ink(front ? BlueFront : BlueRear);
        foreach (var rail in rails)
        {
            if (rail.Front == front)
                Line(rail.Start, rail.End, width + 2, outline);
        }

        foreach (var rail in rails)
        {
            if (rail.Front == front)
                Line(rail.Start, rail.End, width, rail.FirstStrand ? mint : blue);
        }
    }

    private static Color Band(int index, Color fallback, ReadOnlySpan<Color> bands) =>
        index < bands.Length ? bands[index] : fallback;

    private void Begin(float unit, float opacity)
    {
        _pixels.Clear();
        _pixelSize = MathF.Max(1f, MathF.Round(2 * unit));
        _opacity = opacity;
    }

    private void Flush(DrawingHandleScreen handle) =>
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, CollectionsMarshal.AsSpan(_pixels));

    private Color Ink(Color tint) => Color.FromSrgb(Color.InterpolateBetween(Empty, tint, _opacity));

    private Vector2i Grid(Vector2 point) =>
        new((int) MathF.Floor(point.X / _pixelSize), (int) MathF.Floor(point.Y / _pixelSize));

    private static Vector2i Between(Vector2i first, Vector2i last, float fraction) =>
        new((int) MathF.Round(MathHelper.Lerp(first.X, last.X, fraction)),
            (int) MathF.Round(MathHelper.Lerp(first.Y, last.Y, fraction)));

    private void Line(Vector2i start, Vector2i end, int width, Color ink)
    {
        var x = start.X;
        var y = start.Y;
        var dx = Math.Abs(end.X - x);
        var dy = -Math.Abs(end.Y - y);
        var sx = x < end.X ? 1 : -1;
        var sy = y < end.Y ? 1 : -1;
        var error = dx + dy;

        while (true)
        {
            Block(new Vector2i(x, y), width, width, ink);
            if (x == end.X && y == end.Y)
                break;

            var twice = 2 * error;
            if (twice >= dy)
            {
                error += dy;
                x += sx;
            }

            if (twice <= dx)
            {
                error += dx;
                y += sy;
            }
        }
    }

    private void Block(Vector2i center, int width, int height, Color ink)
    {
        var left = (center.X - width / 2) * _pixelSize;
        var top = (center.Y - height / 2) * _pixelSize;
        var right = left + width * _pixelSize;
        var bottom = top + height * _pixelSize;
        var uv = new Vector2(0.5f);
        var a = new DrawVertexUV2DColor(new Vector2(left, top), uv, ink);
        var b = new DrawVertexUV2DColor(new Vector2(right, top), uv, ink);
        var c = new DrawVertexUV2DColor(new Vector2(left, bottom), uv, ink);
        var d = new DrawVertexUV2DColor(new Vector2(right, bottom), uv, ink);
        _pixels.Add(a);
        _pixels.Add(b);
        _pixels.Add(c);
        _pixels.Add(b);
        _pixels.Add(d);
        _pixels.Add(c);
    }
}
