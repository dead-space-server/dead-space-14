// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Fluids.EntitySystems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingSpittleComponent : Component
{
    public EntityUid Source;
    public MapCoordinates Origin;
    public Vector2 Delta;
    public TimeSpan Start;
}

[RegisterComponent]
public sealed partial class ChangelingStickyPuddleComponent : Component
{
    public EntityUid Source;
    public TimeSpan End;
    public TimeSpan Next;
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private PuddleSystem _puddles = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    private const string Resin = "ChangelingResin";
    private const int SpitVolume = 18;

    private void Strike(ChangelingStrike kind, MapCoordinates at, Vector2 delta)
        => RaiseNetworkEvent(new ChangelingStrikeEvent(kind, at, delta), Filter.Pvs(at));

    private float ClearDistance(MapCoordinates from, Vector2 direction, float maximum)
    {
        for (var i = 1; i <= MathF.Ceiling(maximum * 4); i++)
        {
            var end = new MapCoordinates(from.Position + direction * Math.Min(maximum, i * 0.25f), from.MapId);
            if (!_interaction.InRangeUnobstructed(from, end, maximum + 0.01f))
                return (i - 1) * 0.25f;
        }
        return maximum;
    }

    private bool Spit(EntityUid body, EntityCoordinates point)
    {
        if (!GetDirection(body, point, out var from, out var direction))
            return false;
        var delta = _transform.ToMapCoordinates(point).Position - from.Position;
        var flight = SpawnAtPosition(null, Transform(body).Coordinates);
        var spit = AddComp<ChangelingSpittleComponent>(flight);
        spit.Source = body;
        spit.Origin = from;
        spit.Start = _timing.CurTime;
        spit.Delta = direction * Math.Min(5, delta.Length());
        AddComp<ChangelingResinComponent>(flight);
        return true;
    }

    private void UpdateSpit(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ChangelingSpittleComponent>();
        while (query.MoveNext(out var uid, out var spit))
        {
            if (now <= spit.Start)
                continue;
            var progress = Math.Min(1, (float) (now - spit.Start).TotalSeconds * 8 / spit.Delta.Length());
            var next = new MapCoordinates(spit.Origin.Position + spit.Delta * progress, spit.Origin.MapId);
            var old = _transform.GetMapCoordinates(uid);
            if (!_interaction.InRangeUnobstructed(old, next, 5.1f))
                next = old;
            else
                _transform.SetMapCoordinates(uid, next);

            var hit = false;
            foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(next, 0.4f))
            {
                if (mob.Owner == spit.Source || _mobs.IsDead(mob.Owner) ||
                    !_interaction.InRangeUnobstructed(uid, mob.Owner, 0.65f))
                    continue;
                Slow(mob.Owner, 3.5, 0.4f);
                hit = true;
                break;
            }
            if (!hit && progress < 1 && next != old)
                continue;
            QueueDel(uid);
            if (!_puddles.TrySpillAt(Transform(uid).Coordinates, new Solution(Resin, SpitVolume), out var puddle, sound: false))
                continue;
            var sticky = EnsureComp<ChangelingStickyPuddleComponent>(puddle);
            sticky.Source = spit.Source;
            sticky.End = now + TimeSpan.FromSeconds(6);
            sticky.Next = now;
        }

        var puddles = EntityQueryEnumerator<ChangelingStickyPuddleComponent>();
        while (puddles.MoveNext(out var uid, out var spit))
        {
            if (spit.Next > now)
                continue;
            if (!_solutions.TryGetSolution(uid, "puddle", out var solution, out var liquid) ||
                !liquid.ContainsReagent(Resin, null))
            {
                RemComp<ChangelingStickyPuddleComponent>(uid);
                continue;
            }
            if (now >= spit.End)
            {
                _solutions.RemoveReagent(solution.Value, Resin, SpitVolume);
                RemComp<ChangelingStickyPuddleComponent>(uid);
                continue;
            }
            spit.Next = now + TimeSpan.FromSeconds(0.2);
            foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(_transform.GetMapCoordinates(uid), 0.8f))
            {
                if (mob.Owner != spit.Source && !_mobs.IsDead(mob.Owner) &&
                    _interaction.InRangeUnobstructed(uid, mob.Owner, 0.8f))
                    Slow(mob.Owner, 1.2, 0.4f);
            }
        }
    }
}
