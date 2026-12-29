// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Shared.ContentPack;
using SixLabors.ImageSharp.PixelFormats;
using static Content.Shared.DeadSpace.Gizmo.Arcade.GizmoArcadeLevel;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed class GizmoArcadeArt
{
    internal sealed record Image(int Width, int Height, int X, int Y, Rgba32[] Pixels);
    internal Dictionary<string, Image> Images => _sprites.BuildArcade(_resources);

    private readonly IResourceManager _resources;
    private readonly GizmoStationSprites _sprites;
    internal Image Picture(string id) => _sprites.CatalogSprite(id);
    internal Image Facing(string id, int facing) => _sprites.CatalogSprite(id, facing);
    internal Dictionary<string, Image> CrewImages => _sprites.BuildCrew();

    public GizmoArcadeArt(IResourceManager resources, GizmoStationSprites sprites)
    {
        _sprites = sprites;
        _resources = resources;
    }
}

public sealed partial class GizmoArcadeRenderer
{
    private readonly record struct Clip(Edge Edge, Vector2 Offset, float Det, float Left, float Right);
    private readonly record struct Hit(Edge Edge, float Depth, float U, bool Front);

    public readonly int Width;
    public readonly int Height;
    public readonly GizmoArcadeLevel Level;
    private readonly Dictionary<string, GizmoArcadeArt.Image> _images;
    private readonly Dictionary<string, GizmoArcadeArt.Image> _custom = new();
    private readonly Clip[] _visible;
    private readonly Hit[] _hits;
    private readonly float[] _z;
    private readonly float _focus;
    private readonly float _mid;
    private readonly Rgba32[] _pixels;
    private Vector2 _player;
    private Vector2 _forward;
    private float _eye;
    private GizmoArcadeFrame _frame = default!;
    private bool Castle => Level.Map == GizmoArcadeMap.Castle;

    public GizmoArcadeRenderer(GizmoArcadeMap map, GizmoArcadeArt art, IResourceManager resources, bool small = false)
        : this(new GizmoArcadeLevel(map, resources), art, small)
    {
    }

    public GizmoArcadeRenderer(GizmoArcadeLevel level, GizmoArcadeArt art, bool small = false)
    {
        Level = level;
        Width = small ? 96 : 320;
        Height = small ? 54 : 180;
        _mid = Height * 0.5f;
        _focus = Width * 0.51f;
        _images = level.Top == null ? art.Images : new();
        if (level.Top is { } plan)
        {
            _custom["rockwall"] = art.Picture("rockwall");
            foreach (var part in plan.Parts)
            {
                _custom[part.Art] = art.Picture(part.Art);
                if (plan.Squad && part.Role == "actor" && !_directions.ContainsKey(part.Art))
                    _directions[part.Art] = [art.Facing(part.Art, 2), _custom[part.Art], art.Facing(part.Art, 3), art.Facing(part.Art, 1)];
            }
            foreach (var floor in plan.Floors)
                if (!string.IsNullOrEmpty(floor))
                    _custom[floor] = art.Picture(floor);
            foreach (var good in plan.Goods)
                _custom[good] = art.Picture(good);
        }
        if (level.SideView)
        {
            _side = art.CrewImages;
            if (level.PlayerArt != "")
                _custom[level.PlayerArt] = art.Picture(level.PlayerArt);
        }
        if (level.Scenario is { } scene)
        {
            foreach (var frames in scene.Animations.Values)
            foreach (var name in frames)
            {
                if (!_custom.ContainsKey(name))
                    _custom.Add(name, art.Picture(name));
            }
            foreach (var gun in scene.Weapons.Values)
            {
                if (gun.Picture != "" && !_custom.ContainsKey(gun.Picture))
                    _custom.Add(gun.Picture, art.Picture(gun.Picture));
            }
        }
        foreach (var prop in Level.Props)
        {
            if (prop.Art != "" && !_custom.ContainsKey(prop.Art))
                _custom.Add(prop.Art, art.Picture(prop.Art));
        }
        _visible = new Clip[Level.Edges.Length];
        _hits = new Hit[Level.Edges.Length];
        _pixels = new Rgba32[Width * Height];
        _z = new float[_pixels.Length];
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private float Light(Sector s, float d)
    {
        if (Castle)
            return 1f;
        return Math.Clamp(0.17f + s.Light / (204f + d * 0.19f), 0.15f, 1.36f);
    }

    private static Rgba32 Shade(Rgba32 c, float light)
    {
        return new Rgba32((byte) MathF.Min(255, c.R * light),
            (byte) MathF.Min(255, c.G * light), (byte) MathF.Min(255, c.B * light), 255);
    }

    private int Project()
    {
        var count = 0;
        foreach (var edge in Level.Edges)
        {
            var a = edge.Start - _player;
            var b = edge.End - _player;
            var z = Vector2.Dot(a, _forward);
            var z1 = Vector2.Dot(b, _forward);
            const float near = 0.001f;
            if (z < near && z1 < near)
                continue;
            var u = Cross(a, _forward);
            var v = Cross(b, _forward);
            if (z < near)
            {
                u += (v - u) * ((near - z) / (z1 - z));
                z = near;
            }
            else if (z1 < near)
            {
                v += (u - v) * ((near - z1) / (z - z1));
                z1 = near;
            }
            var x = _focus * u / z + Width * 0.5f;
            var x1 = _focus * v / z1 + Width * 0.5f;
            var lo = MathF.Min(x, x1);
            var hi = MathF.Max(x, x1);
            if (hi >= 0 && lo <= Width)
                _visible[count++] = new Clip(edge, a, Cross(a, edge.Delta), lo - 0.001f, hi + 0.001f);
        }
        return count;
    }

    private int Intersect(int visible, float col, Vector2 ray)
    {
        var count = 0;
        for (var j = 0; j < visible; j++)
        {
            ref readonly var v = ref _visible[j];
            if (col < v.Left || col > v.Right)
                continue;
            var det = Cross(ray, v.Edge.Delta);
            if (MathF.Abs(det) < 0.00001f)
                continue;
            var d = v.Det / det;
            if (d < 0.001f)
                continue;
            var u = Cross(v.Offset, ray) / det;
            if (u < -0.00001f || u > 1.00001f)
                continue;
            var n = count++;
            while (n > 0 && _hits[n - 1].Depth > d)
            {
                _hits[n] = _hits[n - 1];
                n--;
            }
            _hits[n] = new Hit(v.Edge, d, u, det < 0);
        }
        return count;
    }

    private void Plane(int x, int start, int end, float z, string name, Sector sec, Vector2 ray)
    {
        if (end <= start)
            return;
        var sky = name == "F_SKY1";
        if (name == "NUKAGE3")
            name = (_frame.Tick / 4 % 3) switch { 0 => "NUKAGE1", 1 => "NUKAGE2", _ => name };
        var img = _images[sky ? "SKY1" : name];
        var skyX = sky ? (int) MathF.Floor(-MathF.Atan2(ray.Y, ray.X) * 128 / MathF.PI) & 255 : 0;
        for (var y = start; y < end; y++)
        {
            var index = y * Width + x;
            if (sky)
            {
                var row = Math.Min(img.Height - 1, y * 2 * img.Height / Height);
                _pixels[index] = img.Pixels[row * img.Width + skyX % img.Width];
                continue;
            }
            var d = (_eye - z) * _focus / (y + 0.5f - _mid);
            _z[index] = d;
            var p = _player + ray * d;
            var u = (int) MathF.Floor(p.X) & 63;
            var v = (int) MathF.Floor(-p.Y) & 63;
            _pixels[index] = Shade(img.Pixels[v * 64 + u], Light(sec, d));
        }
    }

    private void Strip(int x, int start, int end, string name, float u, float width,
        float upper, float lower, Sector sec, float d, float shade, bool single = false)
    {
        if (end <= start || upper <= lower)
            return;
        if (!_images.TryGetValue(name, out var img))
            img = _images[Castle ? "W1" : "BROWN1"];
        var height = upper - lower;
        var rows = 1;
        var cols = 1;
        if (!single && !Castle)
        {
            var size = Math.Clamp(width, 24f, 64f);
            rows = Math.Max(1, (int) (height / size + 0.5f));
            cols = Math.Max(1, (int) (width / MathF.Max(24f, height / rows) + 0.5f));
        }

        var col = Math.Clamp((int) (u * (cols * img.Width)), 0, cols * img.Width - 1) % img.Width;
        var light = Castle ? (shade > 1f ? 0.68f : 1f) : Light(sec, d) * shade;
        var step = d / _focus;
        var ratio = rows * img.Height / height;
        var v = (upper - _eye + (start + 0.5f - _mid) * step) * ratio;
        step *= ratio;
        var last = rows * img.Height - 1;
        for (var y = start; y < end; y++, v += step)
        {
            var row = Math.Clamp((int) v, 0, last) % img.Height;
            var index = y * Width + x;
            _pixels[index] = Shade(img.Pixels[row * img.Width + col], light);
            _z[index] = d;
        }
    }

    private void Column(int x, int visible)
    {
        var k = (x + 0.5f - Width * 0.5f) / _focus;
        var ray = _forward + k * new Vector2(_forward.Y, -_forward.X);
        var count = Intersect(visible, x + 0.5f, ray);
        var top = 0;
        var bot = Height;
        var q = Level.Sectors[_frame.Sector];
        for (var n = 0; n < count && top < bot; n++)
        {
            ref readonly var h = ref _hits[n];
            var e = h.Edge;
            var a = h.Front ? e.A : e.B;
            var b = h.Front ? e.B : e.A;
            if (a == null || a != q)
                continue;
            var face = h.Front ? e.Front : e.Back;
            var scale = _focus / h.Depth;
            int Y(float z) => Math.Clamp((int) MathF.Round(_mid + (_eye - z) * scale), top, bot);
            var ceil = Y(a.Ceiling);
            var floor = Y(a.Floor);
            Plane(x, top, ceil, a.Ceiling, a.Roof, a, ray);
            Plane(x, floor, bot, a.Floor, a.Flat, a, ray);
            top = ceil;
            bot = floor;
            if (top >= bot)
                break;
            var u = h.Front ? h.U : 1 - h.U;
            if (e.Action == 48)
            {
                u += _frame.Tick * 2.4f / MathF.Max(1, e.Length);
                u -= MathF.Floor(u);
            }
            var shade = e.Delta.X == 0 ? 1.06f : e.Delta.Y == 0 ? 0.89f : 1f;
            if (b == null || b == a && face.Middle != "-")
            {
                var panel = face.Middle is "DOOR3" or "BIGDOOR2" or "BIGDOOR4" or "EXITDOOR" or "SW1STRTN";
                var cap = a.Ceiling;
                if (panel && a.Ceiling - a.Floor > e.Length * 1.4f)
                {
                    cap = a.Floor + e.Length;
                    var border = Y(cap);
                    Strip(x, top, border, "STARTAN3", u, e.Length, a.Ceiling, cap, a, h.Depth, shade);
                    top = border;
                }
                Strip(x, top, bot, face.Middle, u, e.Length, cap, a.Floor, a, h.Depth, shade, panel);
                break;
            }
            if (b.Ceiling < a.Ceiling && (a.Roof != "F_SKY1" || b.Roof != "F_SKY1"))
            {
                var y = Y(b.Ceiling);
                var door = b.Door >= 0 && !b.Hidden;
                var closed = door && b.Ceiling == b.Floor;
                var cap = a.Ceiling;
                if (closed)
                {
                    cap = MathF.Min(cap, b.Floor + MathF.Min(b.Top - b.Floor, e.Length));
                    var border = Y(cap);
                    Strip(x, top, border, "STARTAN3", u, e.Length, a.Ceiling, cap, a, h.Depth, shade);
                    top = border;
                }
                Strip(x, top, y, door && !closed ? "STARTAN3" : face.Upper, u, e.Length,
                    cap, MathF.Max(a.Floor, b.Ceiling), a, h.Depth, shade, closed);
                top = y;
            }
            if (b.Floor > a.Floor)
            {
                var y = Y(b.Floor);
                Strip(x, y, bot, face.Lower, u, e.Length, MathF.Min(b.Floor, a.Ceiling), a.Floor, a, h.Depth, shade);
                bot = y;
            }
            q = b;
        }
    }

    public Rgba32[] Render(GizmoArcadeFrame frame)
    {
        _frame = frame;
        if (Level.Top != null && frame.Top != null)
        {
            TopScene(frame.Top, Level.Top);
            return _pixels;
        }
        Level.Apply(frame);
        _player = new Vector2(frame.X, frame.Y);
        _forward = new Vector2(MathF.Cos(frame.Angle), MathF.Sin(frame.Angle));
        if (_side != null)
        {
            PlatformScene();
            ShadeScene();
            return _pixels;
        }
        var sector = Level.Sectors[frame.Sector];
        var headroom = MathF.Max(sector.Floor + 1, sector.Ceiling - 1);
        _eye = Math.Clamp(frame.Z + (Castle ? 32 : 41), sector.Floor + 1, headroom);
        Array.Fill(_pixels, new Rgba32(12, 14, 18, 255));
        Array.Fill(_z, float.MaxValue);
        var visible = Project();
        for (var x = 0; x < Width; x++)
            Column(x, visible);
        Sprites();
        ShadeScene();
        Weapon();
        return _pixels;
    }
}
