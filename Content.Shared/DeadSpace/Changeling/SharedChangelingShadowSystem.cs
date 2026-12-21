// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.PDA;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Changeling;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingShadowBoundComponent : Component
{
    [AutoNetworkedField] public EntityUid Anchor;
    [AutoNetworkedField] public HashSet<Vector2i> Tiles = [];
    public bool RevertingMove;
}

/// <summary>Predict the edge of the captured shadow on the same grid as the server.</summary>
public sealed partial class SharedChangelingShadowSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private TurfSystem _turf = default!;

    public const int RealmRadius = 4;
    private static readonly Vector2i[] Neighbors = [new(0, 1), new(1, 0), new(0, -1), new(-1, 0)];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ChangelingShadowBoundComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<ChangelingShadowBoundComponent, ContainerGettingInsertedAttemptEvent>(OnInsert);
    }

    public readonly record struct ShadowLight(EntityUid Uid, MapCoordinates Origin, float Radius, float Energy,
        Vector2? Forward, bool Pda, SharedInteractionSystem.Ignored IgnoreSource);

    public List<ShadowLight> Lights<T>(MapCoordinates center, int reach) where T : SharedPointLightComponent
    {
        var lights = new List<ShadowLight>();
        foreach (var (uid, light) in _lookup.GetEntitiesInRange<T>(center, reach + 9))
        {
            if (!light.Enabled || light.Radius < 1f)
                continue;

            var origin = _transform.GetMapCoordinates(uid);
            var range = reach + 1 + MathF.Min(8, light.Radius * 1.35f);
            if (Vector2.DistanceSquared(center.Position, origin.Position) > range * range)
                continue;
            Vector2? forward = light.LightMask == null ? null : (_transform.GetWorldRotation(uid) + light.Rotation).ToWorldVec();
            lights.Add(new ShadowLight(uid, origin, light.Radius, light.ContainerOccluded ? 0f : light.Energy,
                forward, HasComp<PdaComponent>(uid), entity => entity == uid));
        }
        return lights;
    }

    public (bool Shadow, float Intensity) RealmLight<T>(EntityCoordinates at) where T : SharedPointLightComponent
        => RealmLight(at, Lights<T>(_transform.ToMapCoordinates(at), 0));

    public (bool Shadow, float Intensity) RealmLight(EntityCoordinates at, List<ShadowLight> sources)
    {
        var point = _transform.ToMapCoordinates(at);
        var fringe = false;
        var bright = false;
        var intensity = 0f;
        foreach (var source in sources)
        {
            if (source.Energy <= 0)
                continue;
            var delta = point.Position - source.Origin.Position;
            var distance = delta.LengthSquared();
            if (distance > 64 || distance >= 1.35f * 1.35f * source.Radius * source.Radius)
                continue;
            if (source.Forward is { } forward && distance > 0.01f &&
                Vector2.Dot(forward, Vector2.Normalize(delta)) < 0.5f)
                continue;
            if (!Exists(source.Uid) || !_interaction.InRangeUnobstructed(source.Origin, point, 8, predicate: source.IgnoreSource))
                continue;
            var edge = MathF.Sqrt(distance) / source.Radius;
            fringe |= edge > 0.42f;
            bright |= edge < 0.33f;
            if (!source.Pda)
                intensity += source.Energy * MathF.Max(0, 1 - edge);
        }

        return (fringe && !bright, intensity);
    }

    public bool HasShadow<T>(EntityCoordinates at, List<ShadowLight>? sources = null) where T : SharedPointLightComponent
    {
        var point = _transform.ToMapCoordinates(at);
        var fringe = false;
        foreach (var source in sources ?? Lights<T>(point, 0))
        {
            var distance = Vector2.DistanceSquared(point.Position, source.Origin.Position);
            var radius = source.Radius * source.Radius;
            if (distance > 64 || distance >= 1.35f * 1.35f * radius)
                continue;

            var bright = distance < 0.33f * 0.33f * radius;
            if (!bright && (fringe || distance <= 0.42f * 0.42f * radius))
                continue;
            if (!Exists(source.Uid) || !_interaction.InRangeUnobstructed(source.Origin, point, 8, predicate: source.IgnoreSource))
                continue;
            if (bright)
                return false;
            fringe = true;
        }
        return fringe;
    }

    public bool CanReach<T>(EntityUid body, EntityCoordinates destination, int reach) where T : SharedPointLightComponent
    {
        var from = _transform.GetMapCoordinates(body);
        if (!_map.TryFindGridAt(from, out var grid, out var comp) ||
            !_map.TryGetTileRef(grid, comp, destination, out var end))
            return false;
        var lights = Lights<T>(from, reach);
        if (!HasShadow<T>(destination, lights))
            return false;
        foreach (var cell in ConnectedTiles<T>(body, (grid, comp), reach, lights))
            if (cell == end.GridIndices)
                return true;
        return false;
    }

    public IEnumerable<Vector2i> ConnectedTiles<T>(EntityUid body, Entity<MapGridComponent> grid, int reach, List<ShadowLight>? lights = null)
        where T : SharedPointLightComponent
    {
        if (!_map.TryGetTileRef(grid.Owner, grid.Comp, Transform(body).Coordinates, out var start))
            yield break;

        lights ??= Lights<T>(_transform.GetMapCoordinates(body), reach);
        var visited = new HashSet<Vector2i> { start.GridIndices };
        var frontier = new Queue<(Vector2i Index, int Range)>();
        frontier.Enqueue((start.GridIndices, 0));
        while (frontier.TryDequeue(out var tile))
        {
            yield return tile.Index;
            if (tile.Range >= reach)
                continue;
            foreach (var direction in Neighbors)
            {
                var index = tile.Index + direction;
                if (!visited.Add(index) || !_map.TryGetTileRef(grid.Owner, grid.Comp, index, out var next) || next.Tile.IsEmpty ||
                    _turf.IsTileBlocked(next, CollisionGroup.Impassable | CollisionGroup.InteractImpassable) ||
                    !HasShadow<T>(_map.GridTileToLocal(grid.Owner, grid.Comp, index), lights))
                    continue;
                frontier.Enqueue((index, tile.Range + 1));
            }
        }
    }

    private void OnInsert(EntityUid uid, ChangelingShadowBoundComponent component, ContainerGettingInsertedAttemptEvent args)
    {
        if (!TerminatingOrDeleted(uid))
            args.Cancel();
    }

    private void OnMove(Entity<ChangelingShadowBoundComponent> ent, ref MoveEvent args)
    {
        var bound = ent.Comp;
        if (bound.RevertingMove || bound.Tiles.Count == 0 || TerminatingOrDeleted(ent.Owner) ||
            !Exists(bound.Anchor) || !Exists(args.OldPosition.EntityId) || !Exists(args.NewPosition.EntityId) ||
            args.OldPosition == args.NewPosition)
            return;

        var from = _transform.WithEntityId(args.OldPosition, bound.Anchor).Position;
        if (!bound.Tiles.Contains(from.Floored()))
            return;

        var to = _transform.WithEntityId(args.NewPosition, bound.Anchor).Position;
        if (Transform(ent).MapID == Transform(bound.Anchor).MapID && Inside(bound.Tiles, from, to))
            return;

        bound.RevertingMove = true;
        try
        {
            _transform.SetCoordinates(ent.Owner, args.OldPosition);
        }
        finally
        {
            bound.RevertingMove = false;
        }
    }

    private static bool Inside(HashSet<Vector2i> tiles, Vector2 from, Vector2 to)
    {
        if (!tiles.Contains(to.Floored()))
            return false;

        // A shove or a dash must not skip a strip of light between two dark tiles.
        var steps = (int) MathF.Ceiling(Vector2.Distance(from, to) * 4);
        for (var i = 1; i < steps; i++)
        {
            if (!tiles.Contains(Vector2.Lerp(from, to, (float) i / steps).Floored()))
                return false;
        }

        return true;
    }
}
