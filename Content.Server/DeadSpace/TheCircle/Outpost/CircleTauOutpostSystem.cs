// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.DeadSpace.TheCircle.Shuttles;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server.DeadSpace.TheCircle.Outpost;

public sealed partial class CircleTauOutpostSystem : EntitySystem
{
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private LavalandSystem _lavaland = default!;
    [Dependency] private RuleGridsSystem _ruleGrids = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CircleTauOutpostComponent, RuleLoadedGridsEvent>(OnLoadedGrids);
        SubscribeLocalEvent<CircleTauOutpostComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnLoadedGrids(Entity<CircleTauOutpostComponent> ent, ref RuleLoadedGridsEvent args)
    {
        // Moved from Update: the rule's other systems still look for the grids on the map they were loaded on.
        ent.Comp.Waiting.AddRange(args.Grids);
    }

    private void OnShutdown(Entity<CircleTauOutpostComponent> ent, ref ComponentShutdown args)
    {
        // The game mode was changed before the round began: another mode's planet must not keep the outpost.
        if (_ticker.RunLevel != GameRunLevel.PreRoundLobby)
            return;

        foreach (var grid in ent.Comp.Moved)
        {
            if (!TerminatingOrDeleted(grid))
                QueueDel(grid);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CircleTauOutpostComponent>();
        while (query.MoveNext(out var uid, out var outpost))
        {
            if (outpost.Waiting.Count == 0 || !TryGetPlanet(out var planet))
                continue;

            var grids = new List<EntityUid>(outpost.Waiting);
            outpost.Waiting.Clear();
            MoveToPlanet((uid, outpost), planet, grids);
        }
    }

    private bool TryGetPlanet(out EntityUid planet)
    {
        var query = EntityQueryEnumerator<LavalandMapComponent>();
        while (query.MoveNext(out planet, out var map))
        {
            if (map.Generated)
                return true;
        }

        planet = default;
        return false;
    }

    private void MoveToPlanet(Entity<CircleTauOutpostComponent> ent, EntityUid planet, List<EntityUid> grids)
    {
        // A shuttle that has already flown away stays where it is.
        grids.RemoveAll(grid => TerminatingOrDeleted(grid) || HasComp<FTLComponent>(grid) || !HasComp<MapGridComponent>(grid));
        if (grids.Count == 0 || Transform(grids[0]).MapUid is not { } oldMap || oldMap == planet)
            return;

        grids.RemoveAll(grid => Transform(grid).MapUid != oldMap);

        var boxes = new List<Box2>();
        foreach (var grid in grids)
        {
            boxes.Add(_transform.GetWorldMatrix(grid).TransformBox(Comp<MapGridComponent>(grid).LocalAABB));
        }

        if (!_lavaland.TryPrepareEdgeSpot(planet, boxes, ent.Comp.EdgeGap, out var offset))
        {
            Log.Error($"No room for {ToPrettyString(ent)} at the edge of {ToPrettyString(planet)}, its outpost stays in space.");
            return;
        }

        var mapId = Transform(planet).MapID;
        var docks = Undock(grids);

        foreach (var grid in grids)
        {
            _transform.SetMapCoordinates(grid, new MapCoordinates(_transform.GetWorldPosition(grid) + offset, mapId));
        }

        foreach (var (dockA, dockB) in docks)
        {
            _docking.Dock(dockA, dockB);
            ReopenDock(dockA);
            ReopenDock(dockB);
        }

        foreach (var grid in grids)
        {
            // Same as after a landing: grids stand still on a planet until the next jump.
            _shuttle.Disable(grid);

            // The station's miners share the planet and should not see the outpost on their radars.
            // The shuttles are hidden by CircleShuttleRadarSystem, only while they stay here.
            if (!HasComp<CirclePrimaryShuttleComponent>(grid) && !HasComp<CircleSecondaryShuttleComponent>(grid))
                _shuttle.AddIFFFlag(grid, IFFFlags.Hide);
        }

        MoveLeftovers(oldMap, planet, offset);
        QueueDel(oldMap);

        ent.Comp.Moved.AddRange(grids);
        if (TryComp<RuleGridsComponent>(ent, out var ruleGrids))
            _ruleGrids.SetMap((ent, ruleGrids), mapId);

        Log.Info($"The outpost of {ToPrettyString(ent)} moved to {ToPrettyString(planet)} by {offset}.");
    }

    /// <summary>Joints do not survive a change of map, so the grids are undocked first and docked again after it.</summary>
    private List<(Entity<DockingComponent>, Entity<DockingComponent>)> Undock(List<EntityUid> grids)
    {
        var pairs = new List<(Entity<DockingComponent>, Entity<DockingComponent>)>();
        foreach (var grid in grids)
        {
            foreach (var dock in _docking.GetDocks(grid))
            {
                if (dock.Comp.DockedWith is not { } otherUid ||
                    !TryComp<DockingComponent>(otherUid, out var other) ||
                    Transform(otherUid).GridUid is not { } otherGrid ||
                    !grids.Contains(otherGrid))
                {
                    continue;
                }

                pairs.Add(((dock.Owner, dock.Comp), (otherUid, other)));
                _docking.Undock((dock.Owner, dock.Comp));
            }
        }

        return pairs;
    }

    /// <summary>A door still closing after the undocking refuses to open, and the crew would be locked in.</summary>
    private void ReopenDock(EntityUid dock)
    {
        if (!TryComp<DoorComponent>(dock, out var door) || door.State is DoorState.Open or DoorState.Opening)
            return;

        _door.StartOpening(dock, door);
        if (TryComp<DoorBoltComponent>(dock, out var bolts))
            _door.SetBoltsDown((dock, bolts), true);
    }

    /// <summary>Whatever floats around the outpost, observers included, goes with it.</summary>
    private void MoveLeftovers(EntityUid oldMap, EntityUid planet, Vector2 offset)
    {
        var left = new List<EntityUid>();
        var children = Transform(oldMap).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            left.Add(child);
        }

        foreach (var child in left)
        {
            _transform.SetCoordinates(child, new EntityCoordinates(planet, Transform(child).LocalPosition + offset));
        }
    }
}
