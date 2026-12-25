// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Robust.Shared.Containers;
using Robust.Shared.Map;

namespace Content.Shared.DeadSpace.Vampire;

public sealed partial class VampireBarrierSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;

    public bool TryFindTile(EntityCoordinates target, out TileRef tile, out EntityCoordinates center)
    {
        center = EntityCoordinates.Invalid;
        tile = default;
        if (_turf.GetTileRef(target) is not { } found || found.Tile.IsEmpty || _turf.IsSpace(found))
            return false;

        tile = found;
        center = _turf.GetTileCenter(tile);
        return true;
    }

    public bool CanPlace(EntityUid caster, TileRef tile, EntityCoordinates center, float range) =>
        !_containers.IsEntityInContainer(caster) &&
        _interaction.InRangeUnobstructed(caster, center, range: range) &&
        !_turf.IsTileBlocked(tile, CollisionGroup.Impassable | CollisionGroup.MidImpassable |
            CollisionGroup.HighImpassable | CollisionGroup.InteractImpassable) &&
        !_lookup.GetEntitiesInTile(tile, LookupFlags.Uncontained).Any(HasComp<MobStateComponent>);
}
