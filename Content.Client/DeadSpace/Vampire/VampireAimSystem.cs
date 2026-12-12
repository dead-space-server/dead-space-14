// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Actions;
using Content.Shared.Actions.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireAimSystem : EntitySystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public EntityUid? SelectTarget(EntityUid user, Entity<EntityTargetActionComponent> action, MapCoordinates cursor)
    {
        if (cursor.MapId == MapId.Nullspace)
            return null;

        var bounds = Box2.CenteredAround(cursor.Position, new Vector2(0.9f, 1.15f));
        EntityUid? target = null;
        var nearest = float.PositiveInfinity;
        foreach (var candidate in _lookup.GetEntitiesIntersecting(cursor.MapId, bounds,
                     LookupFlags.Approximate | LookupFlags.Dynamic | LookupFlags.Sundries))
        {
            if (!TryComp<SpriteComponent>(candidate, out var sprite) || !sprite.Visible ||
                !_actions.ValidateEntityTarget(user, candidate, action))
                continue;

            var distance = Vector2.DistanceSquared(cursor.Position, _transform.GetWorldPosition(candidate));
            if (distance < nearest)
            {
                nearest = distance;
                target = candidate;
            }
        }

        return target;
    }
}
