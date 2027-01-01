// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private List<GizmoBurst>? _bursts;
    private float _vertical;
    private int _grace;
    private int _buffer;
    private int _drop;
    private int _immune;
    private bool _jumpHeld;
    private bool _standing;
    private const float Feet = 28;
    private const float HalfWidth = 16;

    internal void Effect(string kind, double x, double y)
    {
        if (!Level.SideView || !double.IsFinite(x) || !double.IsFinite(y) ||
            x < 1 || y < 1 || x > Level.Cells[0].Length || y > Level.Cells.Length)
            return;
        byte code = kind switch { "blast" => 1, "sparks" => 2, "dust" => 3, "smoke" => 4, _ => 5 };
        Burst(code, new Vector2((float) x * 64 - 32, 32 - (float) y * 64));
    }

    private void Burst(byte kind, Vector2 p)
    {
        if (!Level.SideView)
            return;
        _bursts ??= new List<GizmoBurst>(8);
        if (_bursts.Count == 8)
            _bursts.RemoveAt(0);
        _bursts.Add(new GizmoBurst((short) p.X, (short) p.Y, kind, _time));
    }

    private char Cell(float x, float y)
    {
        var row = (int) MathF.Floor(-y / 64);
        var col = (int) MathF.Floor(x / 64);
        return (uint) row < Level.Cells.Length && (uint) col < Level.Cells[row].Length ? Level.Cells[row][col] : '#';
    }

    private bool Solid(float x, float y)
    {
        var sector = Level.Locate(new Vector2(x, y));
        return sector == null || sector.Door >= 0 && (_doors & (1u << sector.Door)) == 0;
    }

    private bool Across(float x, float y) => Solid(x - HalfWidth, y) || Solid(x + HalfWidth, y);

    private float _surface;

    private bool Support(float x, float y, float previous, bool drop, out bool spring)
    {
        var left = Cell(x - HalfWidth, y);
        var right = Cell(x + HalfWidth, y);
        _surface = MathF.Floor(y / 64) * 64 + 64;
        if (!drop && Level.Scenario is { Bodies.Count: > 0 })
        {
            foreach (var t in _enemies)
            {
                if (t.Role != "platform" || Removed(t.Id) || Math.Abs(x - t.Position.X) > 32 * t.Scale / 100f + 12)
                    continue;
                var top = t.Position.Y + 8;
                if (y <= top && previous >= top - 0.01f)
                {
                    spring = false;
                    _surface = top;
                    return true;
                }
            }
        }
        var crossing = previous >= _surface - 0.01f;
        spring = crossing && (left == '^' || right == '^');
        return spring || Across(x, y) || !drop && crossing && (left == '=' || right == '=');
    }

    private void PlatformTick(IReadOnlySet<string> keys)
    {
        var axis = (keys.Contains("right") || keys.Contains("sr") ? 1 : 0) -
                   (keys.Contains("left") || keys.Contains("sl") ? 1 : 0);
        if (axis != 0)
        {
            _direction = new Vector2(axis, 0);
            _angle = axis == 1 ? 0 : MathF.PI;
        }
        if (keys.Contains("use"))
            Use();
        if (Ended)
            return;
        UpdateStrikes();
        if (Ended)
            return;
        if (Ride(keys, axis))
        {
            AfterMove();
            if (!Ended)
                Combat(keys);
            return;
        }
        var jump = keys.Contains("up");
        if (jump && !_jumpHeld)
            _buffer = 2;
        _jumpHeld = jump;
        if (keys.Contains("down"))
            _drop = 2;
        var wasStanding = _standing;
        var feet = _position.Y - Feet;
        _standing = _vertical <= 0 && Support(_position.X, feet - 0.1f, feet, _drop > 0, out _);
        if (_standing)
            _grace = 2;
        if (_buffer > 0 && _grace > 0 && _drop == 0)
        {
            _vertical = 52;
            _buffer = _grace = 0;
            Burst(3, new Vector2(_position.X, feet));
        }
        if (_grace > 0)
            _grace--;
        if (_buffer > 0)
            _buffer--;
        var dx = axis * (keys.Contains("run") ? 6f : 4.5f);
        _standing = false;
        for (var i = 0; i < 4; i++)
        {
            var edge = _position.X + dx + axis * HalfWidth;
            if (axis != 0 && !Solid(edge, _position.Y - Feet + 0.1f) && !Solid(edge, _position.Y + Feet - 0.1f))
                _position.X += dx;
            _vertical = Math.Max(-48, _vertical - 2);
            var y = _position.Y + _vertical / 4;
            if (_vertical < 0 && Support(_position.X, y - Feet, _position.Y - Feet, _drop > 0, out var spring))
            {
                _position.Y = _surface + Feet;
                if (spring)
                {
                    _vertical = 72;
                    _grace = 0;
                    Burst(2, new Vector2(_position.X, _position.Y - Feet));
                }
                else
                {
                    if (!wasStanding && _vertical < -20)
                        Burst(3, new Vector2(_position.X, _position.Y - Feet));
                    _standing = true;
                    _vertical = 0;
                }
            }
            else if (_vertical > 0 && Across(_position.X, y + Feet))
            {
                _position.Y = MathF.Floor((y + Feet) / 64) * 64 - Feet;
                _vertical = 0;
            }
            else
                _position.Y = y;
        }
        if (_drop > 0)
            _drop--;
        _sector = Level.Locate(_position) ?? _sector;
        if (Level.Scenario != null)
            AfterMove();
        if (Ended)
            return;
        if (_sector.Special == 5 && _time >= _immune)
        {
            Hurt(15);
            _immune = _time + 6;
            Burst(4, _position);
        }
        if (!Ended)
            Combat(keys);
        if (Ended || Level.Scenario?.CustomGoal == true)
            return;
        foreach (var e in _buttons)
        {
            if (e.Action != 11 || Vector2.DistanceSquared(_position, e.Nearest(_position)) > 34 * 34 ||
                !Visible(_position, e.Nearest(_position), e))
                continue;
            Score += 500;
            _state = 1;
            return;
        }
    }

    private void Patrol()
    {
        foreach (var t in _enemies)
        {
            if (Removed(t.Id) || t.Health <= 0)
                continue;
            if (t.Hit > 0)
                t.Hit--;
            var distance = Vector2.Distance(t.Position, _position);
            var sees = (t.Rule != null || t.Think.Length != 0) && distance < 900 && Visible(t.Position, _position, shot: true);
            ActorEvent(t, t.Think, distance, sees);
            if (Ended)
                return;
            if (Removed(t.Id))
                continue;
            var handled = UpdateBody(t);
            if (Ended)
                return;
            if (handled)
                continue;
            var rule = t.Rule;
            var delta = (t.Destination ?? _position).X - t.Position.X;
            var speed = rule?.Speed ?? 5;
            if (t.Destination != null && MathF.Abs(delta) <= speed)
                t.Destination = null;
            if (t.Destination != null || sees && rule?.Mode is "hunt" or "flee")
                t.Step = Math.Sign(delta) * (t.Destination == null && rule?.Mode == "flee" ? -1 : 1);
            if (t.Step == 0)
                t.Step = 1;
            var next = t.Position.X + t.Step * speed;
            var floor = t.Position.Y - Feet;
            if (!Support(t.Position.X, floor - 6, floor, false, out _))
                t.Position.Y -= 6;
            else if (t.Destination != null || rule?.Mode is not ("guard" or "passive"))
            {
                t.Alert = true;
                if (Solid(next + t.Step * HalfWidth, t.Position.Y) ||
                    !Support(next, floor - 6, floor, false, out _))
                    t.Step *= -1;
                else
                    t.Position.X = next;
            }
            t.Sector = Level.Locate(t.Position) ?? t.Sector;
            var diff = _position - t.Position;
            var touch = MathF.Abs(diff.X) <= 31 && MathF.Abs(diff.Y) <= 52;
            Touch(t, touch);
            if (Ended)
                return;
            if (Removed(t.Id))
                continue;
            if (touch && t.Role != "boss" && _vertical < 0 && diff.Y > 24)
            {
                Damage(t, 500);
                _vertical = 32;
                continue;
            }
            if (t.Attack > 0)
                t.Attack--;
            if (t.Cooldown > 0)
                t.Cooldown--;
            if (_time < _immune || rule?.Mode is "passive" or "flee" ||
                (rule == null ? !touch : t.Cooldown > 0 || !sees || distance > rule.Range))
                continue;
            t.Attack = 2;
            t.Cooldown = rule?.Delay ?? 0;
            _immune = _time + (rule == null ? 9 : 1);
            Hurt(rule?.Damage ?? 15);
            Burst(2, _position);
            if (Ended)
                return;
        }
    }
}
