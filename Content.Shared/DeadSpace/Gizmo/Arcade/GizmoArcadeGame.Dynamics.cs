// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private sealed class Dynamics
    {
        public int Riding = -1;
        public List<GizmoStrike> Strikes = new();
        public Dynamics Copy() => new() { Riding = Riding, Strikes = new(Strikes) };
    }

    private Dynamics _dynamics = new();

    private void BodyCommand(int id, string command, int n)
    {
        if (_enemies.Find(t => t.Id == id) is not { } t)
            return;
        switch (command)
        {
            case "scale": t.Scale = (ushort) Math.Clamp(n, 25, 400); break;
            case "shield": t.ProtectedUntil = _time + Math.Min(n, 60) * 10; break;
            case "jump":
                if (t.PowerUp == 0 && Support(t.Position.X, t.Position.Y - Feet - 6, t.Position.Y - Feet, false, out _))
                    t.PowerUp = Math.Clamp(n, 1, 12) * 5;
                break;
            case "destroy":
                Remove(id);
                Burst(1, t.Position);
                break;
            case "summon":
                if (!Removed(id) && t.Health > 0)
                    return;
                _removed[id / 8] &= (byte) ~(1 << (id % 8));
                var prop = Level.Props[id];
                t.Position = prop.Point;
                t.Sector = Level.Sectors[prop.Sector];
                t.Health = t.Rule?.Health ?? (prop.Health > 0 ? prop.Health : 38);
                t.Destination = null;
                t.Touching = false;
                t.Dash = t.PowerUp = t.ProtectedUntil = 0;
                Burst(5, t.Position);
                break;
        }
    }

    internal void Special(string name, string kind, double range, double damage)
    {
        var index = Level.Scenario!.Objects[name];
        if (_enemies.Find(t => t.Id == index) is not { Health: > 0 } t || Removed(index))
            return;
        if (kind == "dash")
        {
            t.DashSpeed = Math.Sign(_position.X - t.Position.X) * (int) Math.Clamp(range, 1, 40);
            t.Dash = (int) Math.Clamp(damage, 1, 20);
            return;
        }
        Strike(t, kind, (int) Math.Clamp(range, 16, 900), (byte) Math.Clamp(damage, 0, 100));
    }

    private void Strike(Enemy t, string kind, int range, byte damage)
    {
        if (_time < t.NextAttack || _dynamics.Strikes.Count >= 16)
            return;
        var origin = t.Position;
        var diff = _position - origin;
        var dir = diff.LengthSquared() < 1 ? Vector2.UnitX : Vector2.Normalize(diff);
        byte code = kind switch { "beam" => 2, "blast" => 3, "shockwave" => 4, _ => 1 };
        if (code == 1)
            dir *= 24;
        else if (code == 2)
        {
            var end = 0;
            while (end + 8 <= range && Level.Locate(origin + dir * (end + 8)) is { } sector &&
                (sector.Door < 0 || (_doors & (1u << sector.Door)) != 0))
                end += 8;
            dir *= end;
        }
        else
            dir = Vector2.Zero;
        t.NextAttack = _time + 3;
        t.Attack = 3;
        _dynamics.Strikes.Add(new(code, (short) origin.X, (short) origin.Y, (short) MathF.Round(dir.X),
            (short) MathF.Round(dir.Y), (short) range, damage, _time));
    }

    private void UpdateStrikes()
    {
        var shots = _dynamics.Strikes;
        for (var i = shots.Count - 1; i >= 0; i--)
        {
            var shot = shots[i];
            var age = _time - shot.Born;
            var point = new Vector2(shot.X, shot.Y);
            var delta = new Vector2(shot.Dx, shot.Dy);
            var relative = _position - point;
            var hit = false;
            var expired = age >= 5;
            if (shot.Kind == 1)
            {
                var next = point + delta;
                expired = age * 24 >= shot.Range || Solid(next.X, next.Y) || !Visible(point, next, shot: true);
                hit = !Solid(next.X, next.Y) && Vector2.DistanceSquared(next, _position) < 26 * 26;
                shots[i] = shot with { X = (short) next.X, Y = (short) next.Y };
            }
            else if (shot.Kind == 2)
            {
                var f = Math.Clamp(Vector2.Dot(relative, delta) / Math.Max(1, delta.LengthSquared()), 0, 1);
                hit = age >= 4 && (relative - delta * f).LengthSquared() < 23 * 23;
            }
            else if (shot.Kind == 3)
                hit = age == 5 && relative.LengthSquared() <= shot.Range * shot.Range;
            else
            {
                expired = age * 24 >= shot.Range;
                hit = Math.Abs(relative.Y) < 33 && Math.Abs(Math.Abs(relative.X) - age * 24) < 25;
            }

            if (hit && _time >= _immune && Visible(point, _position, shot: true))
            {
                _immune = _time + 4;
                Hurt(shot.Damage);
                Burst(2, _position);
            }
            if (expired || hit && shot.Kind == 1)
                shots.RemoveAt(i);
            if (Ended)
                return;
        }
    }

    private bool UseBody()
    {
        if (_dynamics.Riding >= 0)
        {
            var id = _dynamics.Riding;
            _dynamics.Riding = -1;
            ObjectEvent("interact", id);
            return true;
        }
        foreach (var t in _enemies)
        {
            if (t.Health <= 0 || Removed(t.Id) || t.Role != "vehicle" && !Listens("interact", t.Id) ||
                Vector2.DistanceSquared(t.Position, _position) > 76 * 76 || !Visible(t.Position, _position))
                continue;
            if (t.Role == "vehicle")
                _dynamics.Riding = t.Id;
            ObjectEvent("interact", t.Id);
            return true;
        }
        return false;
    }

    private bool Ride(IReadOnlySet<string> keys, int axis)
    {
        if (_dynamics.Riding < 0)
            return false;
        var t = _enemies.Find(e => e.Id == _dynamics.Riding);
        if (t == null || Removed(t.Id) || t.Health <= 0)
        {
            _dynamics.Riding = -1;
            return false;
        }
        var vertical = (keys.Contains("up") ? 1 : 0) - (keys.Contains("down") ? 1 : 0);
        Shift(t, new Vector2(axis, vertical) * 28, true);
        _vertical = 0;
        _position = t.Position;
        _sector = t.Sector;
        return true;
    }

    private bool ClearBody(Vector2 p) => !Across(p.X, p.Y - Feet + 0.1f) && !Across(p.X, p.Y + Feet - 0.1f);

    private void Shift(Enemy t, Vector2 delta, bool carry = false)
    {
        var original = t.Position;
        var steps = (int) MathF.Ceiling(delta.Length() / 8);
        for (var i = 0; i < steps; i++)
        {
            var next = t.Position + delta / steps;
            if (!ClearBody(next) || carry && !ClearBody(_position + (next - original)))
                break;
            t.Position = next;
        }
        if (carry)
        {
            _position += t.Position - original;
            _sector = Level.Locate(_position) ?? _sector;
        }
        t.Sector = Level.Locate(t.Position) ?? t.Sector;
    }

    private void Touch(Enemy t, bool touching)
    {
        if (touching && !t.Touching)
            ObjectEvent("touch", t.Id);
        t.Touching = touching;
    }

    private bool UpdateBody(Enemy t)
    {
        if (t.Dash > 0)
        {
            t.Dash--;
            Shift(t, new Vector2(t.DashSpeed, 0));
        }
        if (t.PowerUp > 0)
        {
            Shift(t, new Vector2(0, t.PowerUp));
            t.PowerUp = Math.Max(0, t.PowerUp - 8);
        }
        if (t.Role is "" or "boss")
            return false;
        if (t.Attack > 0)
            t.Attack--;
        var rule = t.Rule;
        var diff = _position - t.Position;
        var contact = Math.Abs(diff.X) <= 16 + 0.16f * t.Scale && Math.Abs(diff.Y) <= 52;
        var passenger = t.Role == "platform" && Math.Abs(diff.Y - Feet - 8) < 0.1f &&
            Math.Abs(diff.X) <= 0.32f * t.Scale + 12 && _drop == 0 && _vertical <= 0;
        Touch(t, t.Role == "platform" ? passenger : contact);
        if (Removed(t.Id) || Ended || t.Id == _dynamics.Riding)
            return true;
        var goal = t.Destination;
        if (goal == null && (t.Role == "pet" && diff.LengthSquared() > 70 * 70 ||
                             t.Role == "flier" && rule?.Mode == "hunt"))
            goal = _position;
        if (goal is { } dest)
        {
            var delta = dest - t.Position;
            var speed = rule?.Speed ?? 8;
            if (delta.LengthSquared() <= speed * speed)
                t.Destination = null;
            else
                delta = Vector2.Normalize(delta) * speed;
            Shift(t, delta, passenger);
        }
        if (_time < t.NextAttack)
            return true;
        if (t.Role == "pet")
        {
            foreach (var target in _enemies)
            {
                if (target.Friendly || Removed(target.Id) || target.Health <= 0 ||
                    Vector2.DistanceSquared(t.Position, target.Position) > 112 * 112 || !Visible(t.Position, target.Position))
                    continue;
                t.NextAttack = _time + (rule?.Delay ?? 10);
                Damage(target, rule?.Damage ?? 8);
                break;
            }
        }
        if (t.Role == "turret" && rule?.Mode != "passive" &&
            diff.Length() < (rule?.Range ?? 480) && Visible(t.Position, _position, shot: true))
        {
            Strike(t, "projectile", rule?.Range ?? 480, (byte) (rule?.Damage ?? 10));
            t.NextAttack = _time + (rule?.Delay ?? 14);
        }
        if (contact && t.Role is "trap" or "flier" && rule?.Mode != "passive" && _time >= _immune)
        {
            t.NextAttack = _time + (rule?.Delay ?? 8);
            _immune = _time + 4;
            Hurt(rule?.Damage ?? 10);
            Burst(2, _position);
        }
        return true;
    }
}
