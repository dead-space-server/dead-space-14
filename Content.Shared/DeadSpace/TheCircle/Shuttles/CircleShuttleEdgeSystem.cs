// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Shared.DeadSpace.TheCircle.Shuttles;

/// <summary>
/// Lets the Circle's shuttles be built on while they stand on a planet: a click right beside one otherwise always
/// lands on the planet's own ground.
/// </summary>
public sealed partial class CircleShuttleEdgeSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly Vector2i[] Sides = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly List<Entity<MapGridComponent>> _grids = new();

    /// <summary>Finds the empty tile of a shuttle under a click on the planet next to its hull.</summary>
    public bool TryGetEdge(EntityCoordinates click, out EntityCoordinates edge)
    {
        edge = default;

        // In space the closest grid is found without this.
        if (_transform.GetGrid(click) is not { } ground || !HasComp<MapComponent>(ground))
            return false;

        var position = _transform.ToMapCoordinates(click);
        _grids.Clear();
        var grids = _grids;
        _map.FindGridsIntersecting(
            position.MapId,
            Box2.CenteredAround(position.Position, new(2f, 2f)),
            ref grids,
            approx: false,
            includeMap: false);

        // Two grids this close would grow into each other.
        if (grids.Count != 1)
            return false;

        var shuttle = grids[0];
        if (!HasComp<CirclePrimaryShuttleComponent>(shuttle) && !HasComp<CircleSecondaryShuttleComponent>(shuttle))
            return false;

        var tile = _map.CoordinatesToTile(shuttle, shuttle.Comp, position);
        if (!_map.GetTileRef(shuttle, shuttle.Comp, tile).Tile.IsEmpty)
            return false;

        foreach (var side in Sides)
        {
            if (_map.GetTileRef(shuttle, shuttle.Comp, tile + side).Tile.IsEmpty)
                continue;

            edge = _map.GridTileToLocal(shuttle, shuttle.Comp, tile);
            return true;
        }

        return false;
    }
}
