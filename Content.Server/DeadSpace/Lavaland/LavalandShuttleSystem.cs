// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles;
using Content.Server.Shuttles.Systems;
using Content.Server.Spawners.Components;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared.CCVar;
using Content.Shared.DeadSpace.Lavaland.Components;
using Content.Shared.Roles;
using Content.Shared.Tag;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>
/// Spawns the station's small mining planet shuttle at its dock and keeps it on its route.
/// </summary>
public sealed partial class LavalandShuttleSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private StationSystem _station = default!;

    /// <summary>
    /// Docks with this priority tag are reserved for the route shuttle.
    /// </summary>
    public static readonly ProtoId<TagPrototype> DockTag = "DockLavaland";

    private static readonly ProtoId<JobPrototype> SalvageJob = "SalvageSpecialist";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationLavalandShuttleComponent, StationPostInitEvent>(OnStationPostInit);
    }

    private void OnStationPostInit(Entity<StationLavalandShuttleComponent> ent, ref StationPostInitEvent args)
    {
        if (!_cfg.GetCVar(CCVars.GridFill) || ent.Comp.Shuttle != null)
            return;

        if (_station.GetLargestGrid(ent.Owner) is not { } stationGrid)
            return;

        _map.CreateMap(out var mapId);

        if (_loader.TryLoadGrid(mapId, ent.Comp.Path, out var grid))
        {
            var shuttle = grid.Value.Owner;
            EnsureComp<LavalandShuttleComponent>(shuttle);
            EnsureComp<LavalandShuttleRouteComponent>(shuttle).Station = ent.Owner;
            ent.Comp.Shuttle = shuttle;

            if (TryGetStationDock(ent, shuttle, stationGrid, out var config))
            {
                _shuttle.FTLDock((shuttle, Transform(shuttle)), config);

                foreach (var (_, stationDock, _, _) in config.Docks)
                {
                    EnsureComp<PriorityDockComponent>(stationDock).Tag = DockTag;
                }
            }
            else
            {
                Log.Warning($"No free dock for the mining planet shuttle on {ToPrettyString(stationGrid)}");
                _shuttle.TryFTLProximity(shuttle, stationGrid);
            }

            _station.AddGridToStation(ent.Owner, shuttle);
        }

        _map.DeleteMap(mapId);
    }

    /// <summary>
    /// Picks the dock the mapper tagged for this shuttle, or the ordinary free dock nearest to the salvage department.
    /// </summary>
    private bool TryGetStationDock(
        Entity<StationLavalandShuttleComponent> station,
        EntityUid shuttle,
        EntityUid stationGrid,
        [NotNullWhen(true)] out DockingConfig? config)
    {
        var tagged = new List<Entity<DockingComponent>>();
        var ordinary = new List<(Entity<DockingComponent> Dock, Vector2 Position)>();
        var reserved = new List<Vector2>();

        foreach (var dock in _docking.GetDocks(stationGrid))
        {
            var position = _transform.GetWorldPosition(dock.Owner);

            if (TryComp<PriorityDockComponent>(dock, out var priority))
            {
                if (priority.Tag == DockTag.Id)
                    tagged.Add(dock);
                else
                    reserved.Add(position);

                continue;
            }

            if (!dock.Comp.Docked && !HasComp<GridFillComponent>(dock))
                ordinary.Add((dock, position));
        }

        var shuttleDocks = _docking.GetDocks(shuttle);
        config = _docking.GetDockingConfig(shuttle, stationGrid, shuttleDocks, tagged, DockTag);
        if (config != null)
            return true;

        var target = GetSalvagePosition(stationGrid);
        var clearance = station.Comp.ReservedDockClearance;

        foreach (var (dock, _) in ordinary
                     .OrderBy(x => reserved.Any(r => Vector2.Distance(r, x.Position) < clearance))
                     .ThenBy(x => Vector2.DistanceSquared(x.Position, target)))
        {
            config = _docking.GetDockingConfig(shuttle, stationGrid, shuttleDocks, [dock], DockTag);
            if (config != null)
                return true;
        }

        return false;
    }

    private Vector2 GetSalvagePosition(EntityUid stationGrid)
    {
        var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var spawn, out var xform))
        {
            if (spawn.Job == SalvageJob && xform.GridUid == stationGrid)
                return _transform.GetWorldPosition(uid);
        }

        return _transform.GetWorldPosition(stationGrid);
    }

    /// <summary>
    /// Whether the shuttle's route includes the map. Shuttles without a route go wherever they like.
    /// </summary>
    public bool IsOnRoute(EntityUid shuttle, MapId map)
    {
        if (!HasComp<LavalandShuttleRouteComponent>(shuttle))
            return true;

        return HasComp<LavalandMapComponent>(_map.GetMapOrInvalid(map)) || IsHomeMap(shuttle, map);
    }

    /// <summary>
    /// Whether this is the map of the station a route shuttle returns to.
    /// </summary>
    public bool IsHomeMap(EntityUid shuttle, MapId map)
    {
        return TryGetHomeGrid(shuttle, out var home) && Transform(home).MapID == map;
    }

    public bool TryGetHomeGrid(EntityUid shuttle, out EntityUid grid)
    {
        grid = default;

        if (!TryComp<LavalandShuttleRouteComponent>(shuttle, out var route) ||
            !Exists(route.Station) ||
            _station.GetLargestGrid(route.Station) is not { } largest)
        {
            return false;
        }

        grid = largest;
        return true;
    }
}
