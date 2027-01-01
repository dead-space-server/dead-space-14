// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeRenderer
{
    private sealed class LampField(GizmoScenario.Lamp lamp)
    {
        private const int Steps = 128;
        private static readonly Vector2[] Directions = Rays();
        private readonly float[] _reach = new float[Steps];
        private readonly Vector3 _color = lamp.Color switch
        {
            "mint" => new(0.35f, 1, 0.79f),
            "amber" => new(1, 0.58f, 0.20f),
            "blue" => new(0.3f, 0.55f, 1),
            "red" => new(1, 0.22f, 0.12f),
            _ => Vector3.One,
        };

        private readonly float _radius = lamp.Radius * lamp.Radius;
        private (uint Doors, short Lift, short Trap)? _cache;
        private Vector3 _output;
        private float _z;

        private static Vector2[] Rays()
        {
            var result = new Vector2[Steps];
            for (var i = 0; i < Steps; i++)
            {
                var k = i / (Steps / 4f);
                var t = k - (int) k;
                var dir = (int) k switch
                {
                    0 => new Vector2(1 - t, t),
                    1 => new Vector2(-t, 1 - t),
                    2 => new Vector2(t - 1, -t),
                    _ => new Vector2(t, t - 1),
                };
                result[i] = Vector2.Normalize(dir);
            }
            return result;
        }

        public void Set(GizmoArcadeLevel level, GizmoArcadeFrame frame, byte power)
        {
            _output = _color * (power * 0.015f);
            var key = (frame.Doors, frame.Lift, frame.Trap);
            if (_cache == key)
                return;
            _cache = key;
            _z = level.Sectors[lamp.Sector].Floor + 38;
            Array.Fill(_reach, _radius);
            foreach (var edge in level.Edges)
            {
                if (edge.B is { } back && (edge.Flags & 1) == 0 &&
                    MathF.Min(edge.A.Ceiling, back.Ceiling) > MathF.Max(edge.A.Floor, back.Floor))
                    continue;
                if (Vector2.DistanceSquared(lamp.Point, edge.Nearest(lamp.Point)) > _radius)
                    continue;
                var offset = edge.Start - lamp.Point;
                var det = Cross(offset, edge.Delta);
                for (var i = 0; i < Steps; i++)
                {
                    var dir = Directions[i];
                    var divisor = Cross(dir, edge.Delta);
                    if (MathF.Abs(divisor) < 0.0001f)
                        continue;
                    var d = det / divisor;
                    var u = Cross(offset, dir) / divisor;
                    if (d > 0 && u is >= 0 and <= 1)
                        _reach[i] = MathF.Min(_reach[i], (d + 5) * (d + 5));
                }
            }
        }

        public Vector3 Sample(Vector2 p, float z, bool flat)
        {
            var d = p - lamp.Point;
            var dist = d.LengthSquared();
            var dz = flat ? 0 : z - _z;
            var r = dist + dz * dz;
            if (r >= _radius)
                return default;
            var sum = MathF.Abs(d.X) + MathF.Abs(d.Y);
            if (sum > 0.01f)
            {
                var fraction = MathF.Abs(d.Y) / sum;
                var k = d.X >= 0 ? fraction : 2 - fraction;
                if (d.Y < 0)
                    k = 4 - k;
                if (dist > _reach[(int) (k * (Steps / 4) + 0.5f) & (Steps - 1)])
                    return default;
            }
            var falloff = 1 - r / _radius;
            return _output * (falloff * falloff);
        }
    }

    private LampField[]? _lamps;
    private Vector2 _sideOrigin;

    private void Illuminate(GizmoScenario scene, GizmoScenarioView view, float ambient)
    {
        var powers = view.Lamps!;
        if (_lamps == null)
        {
            _lamps = new LampField[scene.Lamps.Count];
            for (var i = 0; i < _lamps.Length; i++)
                _lamps[i] = new LampField(scene.Lamps[i]);
        }
        for (var i = 0; i < _lamps.Length; i++)
        {
            if (powers[i] > 0)
                _lamps[i].Set(Level, _frame, powers[i]);
        }
        var flat = _side != null;
        var right = new Vector2(_forward.Y, -_forward.X);
        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var index = y * Width + x;
            var dx = x + 0.5f - Width * 0.5f;
            var dy = y + 0.5f - Height * 0.5f;
            var value = ambient;
            if (view.Torch)
                value = MathF.Max(value, 1.1f - 5 * (dx * dx + dy * dy) / (Height * Height));
            var color = new Vector3(value);
            if (flat || _z[index] < 20000)
            {
                Vector2 p;
                var z = 0f;
                if (_side != null)
                    p = (_sideOrigin + new Vector2(x * 320f / Width, y * 180f / Height)) * new Vector2(3.2f, -3.2f);
                else
                {
                    var depth = _z[index];
                    p = _player + depth * (_forward + right * (dx / _focus));
                    z = _eye - (y + 0.5f - _mid) * depth / _focus;
                }
                for (var i = 0; i < _lamps.Length; i++)
                {
                    if (powers[i] > 0)
                        color += _lamps[i].Sample(p, z, flat);
                }
            }
            var pixel = _pixels[index];
            _pixels[index] = new Rgba32((byte) MathF.Min(255, pixel.R * color.X),
                (byte) MathF.Min(255, pixel.G * color.Y), (byte) MathF.Min(255, pixel.B * color.Z), 255);
        }
    }
}
