// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.Map.Components;

namespace Content.Server.DeadSpace.Lavaland;

public sealed partial class LavalandSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;

    /// <summary>How far along the edge the next spot is tried.</summary>
    private const int EdgeSpotStep = 8;

    /// <summary>Kept free between the grids placed at the edge and any other grid of the planet.</summary>
    private const float EdgeSpotGridClearance = 12f;

    private readonly HashSet<Entity<MobStateComponent>> _edgeMobs = new();

    /// <summary>
    /// Finds room for a group of grids right at the planet's edge and clears the terrain under them. The whole group,
    /// <paramref name="gap"/> included, stays inside the planet's boundary.
    /// </summary>
    /// <param name="boxes">World bounds of the grids where they are now.</param>
    /// <param name="offset">How far to move every one of them, in whole tiles.</param>
    public bool TryPrepareEdgeSpot(EntityUid mapUid, IReadOnlyList<Box2> boxes, float gap, out Vector2 offset)
    {
        offset = default;

        if (boxes.Count == 0 ||
            !TryComp<LavalandMapComponent>(mapUid, out var lavaland) ||
            !TryComp<MapGridComponent>(mapUid, out var grid) ||
            !TryComp<BiomeComponent>(mapUid, out var biome) ||
            !_prototype.TryIndex(lavaland.Planet, out var planet) ||
            planet.MapHalfSize <= 0)
        {
            return false;
        }

        var limit = planet.MapHalfSize - gap;
        if (planet.BoundaryEnabled)
            limit -= Math.Max(0, planet.BoundaryLavaWidth) + Math.Max(1, planet.BoundaryWallWidth);

        var group = boxes[0];
        foreach (var box in boxes)
        {
            group = group.Union(box);
        }

        // Every offset that keeps the group inside, in whole tiles.
        var min = new Vector2i((int) MathF.Ceiling(-limit - group.Left), (int) MathF.Ceiling(-limit - group.Bottom));
        var max = new Vector2i((int) MathF.Floor(limit - group.Right), (int) MathF.Floor(limit - group.Top));
        if (min.X > max.X || min.Y > max.Y)
            return false;

        var candidates = new List<Vector2i>();
        for (var x = min.X; x <= max.X; x += EdgeSpotStep)
        {
            candidates.Add(new Vector2i(x, min.Y));
            candidates.Add(new Vector2i(x, max.Y));
        }

        for (var y = min.Y; y <= max.Y; y += EdgeSpotStep)
        {
            candidates.Add(new Vector2i(min.X, y));
            candidates.Add(new Vector2i(max.X, y));
        }

        _random.Shuffle(candidates);

        foreach (var candidate in candidates)
        {
            if (!IsEdgeSpotFree(mapUid, grid, boxes, candidate))
                continue;

            offset = candidate;
            foreach (var box in boxes)
            {
                ClearEdgeSpot(mapUid, grid, biome, GetEdgeTiles(box, candidate));
            }

            return true;
        }

        return false;
    }

    private bool IsEdgeSpotFree(EntityUid mapUid, MapGridComponent grid, IReadOnlyList<Box2> boxes, Vector2i offset)
    {
        var mapId = Transform(mapUid).MapID;
        foreach (var box in boxes)
        {
            _nearbyGrids.Clear();
            _map.FindGridsIntersecting(mapId, box.Translated(offset).Enlarged(EdgeSpotGridClearance), ref _nearbyGrids);
            foreach (var other in _nearbyGrids)
            {
                if (other.Owner != mapUid)
                    return false;
            }

            if (HasPersistentAnchoredEntity(mapUid, grid, GetEdgeTiles(box, offset)))
                return false;
        }

        return true;
    }

    private void ClearEdgeSpot(EntityUid mapUid, MapGridComponent grid, BiomeComponent biome, Box2i tiles)
    {
        var bounds = ToBox2(tiles);

        // Slightly smaller, so that the neighbouring row of tiles is not reserved as well.
        _reservedTiles.Clear();
        _biome.ReserveTiles(mapUid, bounds.Enlarged(-0.1f), _reservedTiles, biome, grid);
        _reservedTiles.Clear();
        ClearClearableTerrainEntities(mapUid, grid, tiles);

        // The planet's own creatures would end up inside the walls.
        _edgeMobs.Clear();
        _lookup.GetEntitiesIntersecting(Transform(mapUid).MapID, bounds, _edgeMobs);
        foreach (var mob in _edgeMobs)
        {
            if (!TryComp<MindContainerComponent>(mob, out var mind) || !mind.HasMind)
                QueueDel(mob);
        }
    }

    private static Box2i GetEdgeTiles(Box2 box, Vector2i offset)
    {
        return new Box2i(
            (int) MathF.Floor(box.Left) + offset.X - CustomGridTerrainMargin,
            (int) MathF.Floor(box.Bottom) + offset.Y - CustomGridTerrainMargin,
            (int) MathF.Ceiling(box.Right) + offset.X + CustomGridTerrainMargin,
            (int) MathF.Ceiling(box.Top) + offset.Y + CustomGridTerrainMargin);
    }
}
