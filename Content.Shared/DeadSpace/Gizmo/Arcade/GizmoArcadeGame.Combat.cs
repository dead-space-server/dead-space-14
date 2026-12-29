// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private void Hurt(int damage)
    {
        var absorbed = Math.Min(_armor, damage / 2);
        _armor -= absorbed;
        _health = Math.Max(0, _health - damage + absorbed);
        _effect |= 2;
        if (_health == 0)
            _state = 2;
    }

    private void Pickup(int id)
    {
        var t = Level.Props[id];
        var n = t.Type;
        if (Hangar)
        {
            switch (n)
            {
                case 0 when Level.SideView: Score += 25; break;
                case 2014: _health = Math.Min(200, _health + 1); break;
                case 2015: _armor = Math.Min(200, _armor + 1); break;
                case 2018: _armor = Math.Max(_armor, 100); break;
                case 2019: _armor = 200; break;
                case 2011 or 2012:
                    if (_health >= 100)
                        return;
                    _health = Math.Min(100, _health + (n == 2011 ? 10 : 25));
                    break;
                case 2007 or 2048: _ammo[1] += n == 2007 ? 10 : 50; break;
                case 2008 or 2049: _ammo[2] += n == 2008 ? 4 : 20; break;
                case 2046: _ammo[4] += 5; break;
                case 2001 or 2002 or 2003:
                    _weapon = n - 1999;
                    _owned[_weapon] = true;
                    _ammo[AmmoIndex] += n == 2001 ? 8 : n == 2002 ? 50 : 5;
                    break;
                default: return;
            }
        }
        else
        {
            switch (n)
            {
                case 47 or 48:
                    if (_health >= 100)
                        return;
                    _health = Math.Min(100, _health + (n == 47 ? 12 : 25));
                    break;
                case 49: _ammo[1] += 12; break;
                case 50 or 51: _weapon = 3; _owned[3] = true; _ammo[3] += 60; break;
                case 56: _health = 100; Score += 100; break;
                default: Score += 100; break;
            }
        }
        Burst(5, t.Point);
        _effect |= 4;
        Remove(id);
        Hint(2);
        ObjectEvent("pickup", id);
    }

    private void Damage(Enemy t, int amount)
    {
        if (t.Health <= 0 || t.Friendly || _time < t.ProtectedUntil)
            return;
        t.Health -= amount;
        Burst(t.Health <= 0 ? (byte) 4 : (byte) 2, t.Position);
        t.Hit = 2;
        _effect |= 16;
        if (_ids.TryGetValue(t.Id, out var name))
            ActorEvent(t, "hit." + name, Vector2.Distance(_position, t.Position), true);
        if (t.Health > 0)
            return;
        _kills++;
        ObjectEvent("death", t.Id);
        Score += 100;
        if (t.Name is not ("imp" or "dog"))
            _ammo[1] += 6;
    }

    private void Fire()
    {
        if (_cooldown > 0)
            return;
        if (_weapon > 0)
        {
            if (_ammo[AmmoIndex] == 0)
            {
                _weapon = _ammo[1] > 0 ? 1 : 0;
                Hint(3);
                return;
            }
            _ammo[AmmoIndex]--;
        }
        _effect |= 1;
        var weapon = Level.Scenario?.Weapons.GetValueOrDefault(_weapon);
        _cooldown = weapon?.Delay ?? _weapon switch { 0 => 4, 1 => 3, 2 => 7, 3 => 1, _ => 8 };
        var best = _weapon == 0 ? 76f : 1536f;
        bool InSight(Vector2 p, float margin = 0)
        {
            var diff = p - _position;
            var dot = Vector2.Dot(diff, _direction);
            if (dot <= 0 || dot >= best ||
                MathF.Abs(Cross(diff, _direction)) > margin + (_weapon == 2 ? 27 + dot * 0.09f : 18 + dot * 0.07f) ||
                !Visible(_position, p, shot: true))
                return false;
            best = dot;
            return true;
        }

        Enemy? target = null;
        foreach (var t in _enemies)
        {
            if (!Removed(t.Id) && t.Health > 0 && !t.Friendly && InSight(t.Position, Math.Max(0, t.Scale - 100) * 0.28f))
                target = t;
        }
        var barrel = -1;
        foreach (var id in _items)
        {
            var p = Level.Props[id];
            if (p.Kind == "barrel" && !Removed(id) && InSight(p.Point))
                barrel = id;
        }
        var hit = -1;
        if (Level.Scenario is { } scene && _vm != null)
        {
            foreach (var id in scene.Objects.Values)
            {
                var obj = Level.Props[id];
                if (obj.Kind is "decor" or "button" or "npc" or "item" && !Removed(id) &&
                    Listens("hit", id) && InSight(obj.Point))
                    hit = id;
            }
        }
        if (hit >= 0)
        {
            ObjectEvent("hit", hit);
            return;
        }
        if (barrel < 0 && target == null)
        {
            HitPanel(best);
            return;
        }
        if (barrel < 0 && _weapon != 4)
        {
            Damage(target!, weapon?.Damage ?? _weapon switch { 0 => 18, 1 => 22, 2 => 85, _ => 17 });
            return;
        }
        var point = barrel >= 0 ? Level.Props[barrel].Point : target!.Position;
        Burst(1, point);
        if (barrel >= 0)
        {
            Remove(barrel);
            ObjectEvent("hit", barrel);
        }
        foreach (var t in _enemies)
        {
            if (!Removed(t.Id) && Vector2.DistanceSquared(point, t.Position) < 11664 && Visible(point, t.Position, shot: true))
                Damage(t, weapon?.Damage ?? 125);
        }
        if (Vector2.DistanceSquared(point, _position) < 6724 && Visible(point, _position, shot: true))
            Hurt(20);
    }

    private void Combat(IReadOnlySet<string> keys)
    {
        foreach (var key in keys)
        {
            if (key.Length == 4 && key.StartsWith("gun", StringComparison.Ordinal) &&
                key[3] is >= '1' and <= '5' && _owned[key[3] - '1'])
                _weapon = key[3] - '1';
        }
        if (keys.Contains("act"))
            Fire();
        if (Ended)
            return;
        foreach (var id in _items)
        {
            var p = Level.Props[id];
            if (!Removed(id) && p.Kind == "pick" && Vector2.DistanceSquared(p.Point, _position) < 1521 &&
                MathF.Abs(_sector.Floor - Level.Sectors[p.Sector].Floor) < 40 && Visible(_position, p.Point))
                Pickup(id);
        }
        if (Level.SideView)
        {
            Patrol();
            return;
        }
        foreach (var t in _enemies)
        {
            if (t.Health <= 0 || Removed(t.Id))
                continue;
            t.Hit--;
            t.Attack--;
            var d = _position - t.Position;
            var range = d.Length();
            t.Alert = range < 900 && Visible(_position, t.Position, shot: true);
            ActorEvent(t, t.Think, range, t.Alert);
            if (Ended)
                return;
            if (Removed(t.Id))
                continue;
            var navigating = Navigate(t);
            if (!t.Alert)
                continue;
            t.Cooldown--;
            var rule = t.Rule;
            if (rule?.Mode == "passive")
                continue;
            var dog = t.Name == "dog";
            if (!navigating && rule?.Mode != "guard" && range > 0.01f && (range > (dog ? 32 : 102) || rule?.Mode == "flee"))
            {
                var speed = rule == null ? dog ? 7f : 3.2f : rule.Speed;
                var delta = d * (speed / range) * (rule?.Mode == "flee" ? -1 : 1);
                Move(ref t.Position, ref t.Sector, new Vector2(delta.X, 0), false);
                Move(ref t.Position, ref t.Sector, new Vector2(0, delta.Y), false);
            }
            if (t.Cooldown > 0 || t.Hit > 0 || range > (rule?.Range ?? (dog ? 54 : 470)) || rule?.Mode == "flee")
                continue;
            t.Attack = 2;
            t.Cooldown = rule?.Delay ?? t.Name switch { "dog" => 10, "imp" => 23, _ => 18 };
            Hurt(rule?.Damage ?? t.Name switch { "dog" => 5, "elite" => 8, "imp" => 9, _ => 4 });
            if (Ended)
                return;
        }
    }
}
