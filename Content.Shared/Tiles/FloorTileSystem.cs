using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DeadSpace.TheCircle.Shuttles; // DS14
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.Tiles;

public sealed partial class FloorTileSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stackSystem = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private CircleShuttleEdgeSystem _circleShuttle = default!; // DS14

    private static readonly Vector2 CheckRange = new(1f, 1f);

    /// <summary>
    ///     A recycled hashset used to check for walls when trying to place tiles on turfs.
    /// </summary>
    private readonly HashSet<EntityUid> _turfCheck = [];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FloorTileComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnAfterInteract(EntityUid uid, FloorTileComponent component, AfterInteractEvent args)
    {
        if (!args.CanReach || args.Handled)
            return;

        if (!TryComp<StackComponent>(uid, out var stack))
            return;

        if (component.Outputs == null)
            return;

        // this looks a bit sussy but it might be because it needs to be able to place off of grids and expand them
        var location = args.ClickLocation.AlignWithClosestGridTile();
        var locationMap = _transform.ToMapCoordinates(location);
        if (locationMap.MapId == MapId.Nullspace)
            return;

        // DS14-start: on a planet the Circle's shuttle is extended and not the ground beside it
        var extendsShuttle = _circleShuttle.TryGetEdge(args.ClickLocation, out var edge) &&
                             component.Outputs.Any(output => CanPlaceInSpace((ContentTileDefinition) _tileDefinitionManager[output]));
        if (extendsShuttle)
        {
            location = edge;
            locationMap = _transform.ToMapCoordinates(location);
        }
        // DS14-end

        var physicQuery = GetEntityQuery<PhysicsComponent>();
        var transformQuery = GetEntityQuery<TransformComponent>();

        TryComp<MapGridComponent>(location.EntityId, out var mapGrid);

        // Replacing an existing tile does not expand the grid into its neighbours.
        if (!extendsShuttle && // DS14
            (mapGrid == null || _map.GetTileRef(location.EntityId, mapGrid, location).Tile.IsEmpty))
        {
            var state = (InRange: true, Grid: location.EntityId);
            _map.FindGridsIntersecting(locationMap.MapId,
                new Box2(locationMap.Position - CheckRange, locationMap.Position + CheckRange), ref state,
                static (EntityUid entityUid, MapGridComponent grid, ref (bool InRange, EntityUid Grid) state) =>
                {
                    if (state.Grid == entityUid)
                        return true;

                    state.InRange = false;
                    return false;
                });

            if (!state.InRange)
            {
                if (_netManager.IsClient && _timing.IsFirstTimePredicted)
                    _popup.PopupEntity(Loc.GetString("invalid-floor-placement"), args.User);

                return;
            }
        }

        var userPos = _transform.ToMapCoordinates(transformQuery.GetComponent(args.User).Coordinates).Position;
        var dir = userPos - locationMap.Position;
        var canAccessCenter = false;
        if (dir.LengthSquared() > 0.01)
        {
            var ray = new CollisionRay(locationMap.Position, dir.Normalized(), (int) CollisionGroup.Impassable);
            var results = _physics.IntersectRay(locationMap.MapId, ray, dir.Length(), returnOnFirstHit: true);
            canAccessCenter = !results.Any();
        }

        // if user can access tile center then they can place floor
        // otherwise check it isn't blocked by a wall
        if (!canAccessCenter && _turf.TryGetTileRef(location, out var tileRef))
        {
            _turfCheck.Clear();
            _lookup.GetEntitiesInTile(tileRef.Value, _turfCheck);
            foreach (var ent in _turfCheck)
            {
                if (physicQuery.TryGetComponent(ent, out var phys) &&
                    phys.BodyType == BodyType.Static &&
                    phys.Hard &&
                    (phys.CollisionLayer & (int)CollisionGroup.Impassable) != 0)
                {
                    return;
                }
            }
        }
        foreach (var currentTile in component.Outputs)
        {
            var currentTileDefinition = (ContentTileDefinition) _tileDefinitionManager[currentTile];

            if (mapGrid != null)
            {
                var gridUid = location.EntityId;
                var tile = _map.GetTileRef(gridUid, mapGrid, location);

                if (!CanPlaceTile(gridUid, mapGrid, tile.GridIndices, out var reason))
                {
                    _popup.PopupClient(reason, args.User, args.User);
                    return;
                }

                var baseTurf = (ContentTileDefinition) _tileDefinitionManager[tile.Tile.TypeId];

                if (CanPlaceOn(currentTileDefinition, baseTurf.ID))
                {
                    if (!_stackSystem.TryUse((uid, stack), 1))
                        continue;

                    PlaceAt(args.User, gridUid, mapGrid, location, currentTileDefinition.TileId, component.PlaceTileSound);
                    args.Handled = true;
                    return;
                }
            }
            else if (HasBaseTurf(currentTileDefinition, new ProtoId<ContentTileDefinition>(ContentTileDefinition.SpaceID)))
            {
                if (!_stackSystem.TryUse((uid, stack), 1))
                    continue;

                args.Handled = true;
                if (_netManager.IsClient)
                    return;

                var grid = _map.CreateGridEntity(locationMap.MapId);
                var gridXform = Transform(grid);
                _transform.SetWorldPosition((grid, gridXform), locationMap.Position);
                location = new EntityCoordinates(grid, Vector2.Zero);
                PlaceAt(args.User, grid, grid.Comp, location, _tileDefinitionManager[component.Outputs[0]].TileId, component.PlaceTileSound, grid.Comp.TileSize / 2f);
                return;
            }
        }
    }

    public bool HasBaseTurf(ContentTileDefinition tileDef, ProtoId<ContentTileDefinition> baseTurf)
    {
        return tileDef.BaseTurf == baseTurf;
    }

    // DS14-start
    public bool CanPlaceInSpace(ContentTileDefinition tileDef)
    {
        return CanPlaceOn(tileDef, ContentTileDefinition.SpaceID);
    }
    // DS14-end

    private bool CanPlaceOn(ContentTileDefinition tileDef, ProtoId<ContentTileDefinition> currentTurfId)
    {
        //Check exact BaseTurf match
        if (tileDef.BaseTurf == currentTurfId)
            return true;

        // Check whitelist match
        if (tileDef.BaseWhitelist.Count > 0 && tileDef.BaseWhitelist.Contains(currentTurfId))
            return true;

        return false;
    }

    private void PlaceAt(EntityUid user, EntityUid gridUid, MapGridComponent mapGrid, EntityCoordinates location,
        ushort tileId, SoundSpecifier placeSound, float offset = 0)
    {
        _adminLogger.Add(LogType.Tile, LogImpact.Low, $"{ToPrettyString(user):actor} placed tile {_tileDefinitionManager[tileId].Name} at {ToPrettyString(gridUid)} {location}");

        var tileDef = (ContentTileDefinition) _tileDefinitionManager[tileId];
        var random = new System.Random((int)_timing.CurTick.Value);
        var variant = _tile.PickVariant(tileDef, random);

        var tileRef = _map.GetTileRef(gridUid, mapGrid, location.Offset(new Vector2(offset, offset)));
        _tile.ReplaceTile(tileRef, tileDef, gridUid, mapGrid, variant: variant);

        _audio.PlayPredicted(placeSound, location, user);
    }

    public bool CanPlaceTile(EntityUid gridUid, MapGridComponent component, Vector2i gridIndices, [NotNullWhen(false)] out string? reason)
    {
        var ev = new FloorTileAttemptEvent(gridIndices);
        RaiseLocalEvent(gridUid, ref ev);

        if (ev.Cancelled)
        {
            reason = Loc.GetString("invalid-floor-placement");
            return false;
        }

        reason = null;
        return true;
    }
}
