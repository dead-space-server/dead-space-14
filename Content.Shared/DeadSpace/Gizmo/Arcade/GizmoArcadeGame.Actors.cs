// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private bool Listens(string action, int index) =>
        _vm != null && _ids.TryGetValue(index, out var id) && _vm.Has(GizmoEventKind.Event, action + "." + id);

    private void ActorEvent(Enemy actor, string name, float distance, bool sees)
    {
        if (_vm == null || name.Length == 0 || !_vm.Has(GizmoEventKind.Event, name))
            return;
        var grid = Level.Cells.Length != 0;
        var vars = _vm.Variables;
        vars["selfhp"] = new GizmoValue(Math.Max(0, actor.Health));
        vars["selfx"] = new GizmoValue(grid ? (int) (actor.Position.X / 64) + 1 : (int) actor.Position.X);
        vars["selfy"] = new GizmoValue(grid ? (int) (-actor.Position.Y / 64) + 1 : (int) actor.Position.Y);
        vars["playerx"] = new GizmoValue(grid ? (int) (_position.X / 64) + 1 : (int) _position.X);
        vars["playery"] = new GizmoValue(grid ? (int) (-_position.Y / 64) + 1 : (int) _position.Y);
        vars["distance"] = new GizmoValue((int) distance);
        vars["sees"] = sees ? GizmoValue.One : GizmoValue.Zero;
        Dispatch(name);
    }

    private void ConfigureEnemy(int id, string verb, GizmoValue value)
    {
        var actor = _enemies.Find(t => t.Id == id);
        if (actor == null)
            return;
        var old = actor.Rule ?? new GizmoScenario.Enemy(actor.Health, 4, Level.SideView ? 15 : 4, Level.SideView ? 31 : 470, 12, "hunt");
        var amount = (int) value.AsNumber();
        switch (verb)
        {
            case "behave":
                var mode = value.ToString();
                actor.Destination = null;
                if (old.Mode != mode || actor.Rule == null)
                    actor.Rule = old with { Mode = mode };
                break;
            case "speed":
                actor.Rule = old with { Speed = Math.Clamp(amount, 0, 12) };
                break;
            case "power":
                actor.Rule = old with { Damage = Math.Clamp(amount, 0, 100) };
                break;
            case "reach":
                actor.Rule = old with { Range = Math.Clamp(amount, 1, 900) };
                break;
            case "delay":
                actor.Rule = old with { Delay = Math.Clamp(amount, 1, 100) };
                break;
        }
    }

    internal void Steer(string name, double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || Math.Abs(x) > 8192 || Math.Abs(y) > 8192)
            return;
        var index = Level.Scenario!.Objects[name];
        if (_enemies.Find(t => t.Id == index) is not { } actor)
            return;
        var point = Level.Cells.Length == 0 ? new Vector2((float) x, (float) y) :
            new Vector2((int) x * 64 - 32, 32 - (int) y * 64);
        if (Level.Locate(point) != null)
            actor.Destination = point;
    }

    private bool Navigate(Enemy actor)
    {
        if (actor.Destination == null && actor.Rule?.Mode != "patrol")
            return false;
        var delta = actor.Destination is { } dest ? dest - actor.Position : new Vector2(actor.Step * 64, 0);
        var distance = delta.Length();
        if (distance < 1f)
        {
            actor.Destination = null;
            return true;
        }
        delta *= Math.Min(1, (actor.Rule?.Speed ?? 4) / distance);
        var start = actor.Position;
        Move(ref actor.Position, ref actor.Sector, new Vector2(delta.X, 0), false);
        Move(ref actor.Position, ref actor.Sector, new Vector2(0, delta.Y), false);
        if (actor.Position == start && actor.Destination == null)
            actor.Step *= -1;
        return true;
    }

    private void HitPanel(float range)
    {
        if (_vm == null || Level.Scenario is not { Walls.Count: > 0 } scene)
            return;
        string? hit = null;
        GizmoArcadeLevel.Edge? edge = null;
        foreach (var e in _buttons)
        {
            if (e.B is not { Door: >= 0 } b || !scene.Walls.TryGetValue(b.Door, out var id) ||
                (_doors & (1u << b.Door)) != 0)
                continue;
            var det = Cross(_direction, e.Delta);
            if (MathF.Abs(det) < 0.0001f)
                continue;
            var offset = e.Start - _position;
            var along = Cross(offset, _direction) / det;
            var depth = Cross(offset, e.Delta) / det;
            if (along is < 0 or > 1 || depth <= 0 || depth >= range)
                continue;
            range = depth;
            hit = id;
            edge = e;
        }
        if (hit != null && Visible(_position, _position + _direction * range, edge, true))
            Dispatch("hit." + hit);
    }
}
