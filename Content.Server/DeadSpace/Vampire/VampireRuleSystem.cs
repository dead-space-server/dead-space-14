// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Station.Systems;
using Content.Shared.Mobs.Systems;
using Content.Server.Antag;
using Content.Server.Atmos.EntitySystems;
using Content.Server.StationEvents.Events;
using Content.Server.Revolutionary.Components;
using Content.Server.Roles.Jobs;
using Content.Shared.Mind;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.GameTicking.Components;
using Content.Shared.Ghost;
using Content.Shared.Maps;
using Content.Shared.Objectives.Components;
using Content.Shared.Station.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.SubFloor;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireRuleSystem : StationEventSystem<VampireRuleComponent>
{
    private const int MaxCoffinPlacementAttempts = 512;

    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedEntityStorageSystem _storage = default!;
    [Dependency] private VampireSystem _vampire = default!;

    [Dependency] private StationSystem _station = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private JobSystem _jobs = default!;

    private readonly HashSet<EntityUid> _tileOccupants = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<VampireRuleComponent, AntagSelectLocationEvent>(OnLocation);
        SubscribeLocalEvent<VampireRuleComponent, AfterAntagEntitySelectedEvent>(OnSelected);
        SubscribeLocalEvent<VampireCoffinObjectiveComponent, ObjectiveGetProgressEvent>(OnCoffinProgress);
        SubscribeLocalEvent<VampireClanWarObjectiveComponent, ObjectiveGetProgressEvent>(OnClanWarProgress);
        SubscribeLocalEvent<VampireMasqueradeObjectiveComponent, ObjectiveGetProgressEvent>(OnMasqueradeProgress);
        SubscribeLocalEvent<VampireTakeoverObjectiveComponent, ObjectiveGetProgressEvent>(OnTakeoverProgress);
    }

    protected override void Added(EntityUid uid, VampireRuleComponent component, GameRuleComponent gameRule, GameRuleAddedEvent args)
    {
        base.Added(uid, component, gameRule, args);
        if (component.ClanWar)
            return;

        if (GameTicker.IsGameRuleActive("VampireClanWar"))
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        if (!TryGetRandomStation(out var station, rule: uid))
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        component.Station = station.Value;
        if (!TryPickEmptyTile(station.Value, out var location))
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        component.Location = location;
    }

    private bool TryPickEmptyTile(EntityUid station, out EntityCoordinates location)
    {
        location = default;
        if (!TryComp<StationDataComponent>(station, out var stationData))
            return false;

        var grids = new List<(EntityUid Uid, MapGridComponent Grid, Vector2i Min, Vector2i Max)>();
        foreach (var gridUid in stationData.Grids)
        {
            if (!TryComp<MapGridComponent>(gridUid, out var grid) || grid.ChunkCount == 0)
                continue;

            var bounds = grid.LocalAABB;
            var min = new Vector2i((int) MathF.Floor(bounds.Left / grid.TileSize),
                (int) MathF.Floor(bounds.Bottom / grid.TileSize));
            var max = new Vector2i((int) MathF.Ceiling(bounds.Right / grid.TileSize),
                (int) MathF.Ceiling(bounds.Top / grid.TileSize));
            if (max.X > min.X && max.Y > min.Y)
                grids.Add((gridUid, grid, min, max));
        }

        if (grids.Count == 0)
            return false;

        for (var attempt = 0; attempt < MaxCoffinPlacementAttempts; attempt++)
        {
            var (gridUid, grid, min, max) = RobustRandom.Pick(grids);
            var index = new Vector2i(RobustRandom.Next(min.X, max.X), RobustRandom.Next(min.Y, max.Y));
            if (!_map.TryGetTileRef(gridUid, grid, index, out var tile) || !IsEmptyMaintenanceTile(gridUid, tile))
                continue;

            location = _map.GridTileToLocal(gridUid, grid, index);
            return true;
        }

        return false;
    }

    private bool IsEmptyMaintenanceTile(EntityUid grid, TileRef tile, EntityUid? ignore = null)
    {
        if (tile.Tile.IsEmpty || !_tiles[tile.Tile.TypeId].ID.StartsWith("FloorTechMaint", StringComparison.Ordinal) ||
            _atmos.IsTileAirBlockedCached(grid, tile.GridIndices))
            return false;

        _tileOccupants.Clear();
        _lookup.GetEntitiesInTile(tile, _tileOccupants, LookupFlags.Dynamic | LookupFlags.Static | LookupFlags.Sundries);
        foreach (var entity in _tileOccupants)
        {
            if (entity == ignore || TerminatingOrDeleted(entity) || HasComp<GhostComponent>(entity) ||
                TryComp<SubFloorHideComponent>(entity, out var subfloor) &&
                subfloor.IsUnderCover && subfloor.VisibleLayers.Count == 0)
                continue;

            return false;
        }

        return true;
    }

    private bool LocationIsStillEmpty(EntityCoordinates location, EntityUid? ignore = null) =>
        TryComp<MapGridComponent>(location.EntityId, out var grid) &&
        _map.TryGetTileRef(location.EntityId, grid, _map.TileIndicesFor(location.EntityId, grid, location), out var tile) &&
        IsEmptyMaintenanceTile(location.EntityId, tile, ignore);

    private void OnLocation(Entity<VampireRuleComponent> rule, ref AntagSelectLocationEvent args)
    {
        if (rule.Comp.ClanWar)
            return;

        if (args.Session != null)
        {
            if (rule.Comp.Coffin is not { } marker || !Exists(marker))
                return;

            var spawn = Transform(marker).Coordinates;
            if (!LocationIsStillEmpty(spawn, marker))
            {
                if (TryPickEmptyTile(rule.Comp.Station, out var replacement))
                {
                    spawn = replacement;
                    _transform.SetCoordinates(marker, spawn);
                    rule.Comp.Location = spawn;
                }
                else
                {
                    QueueDel(marker);
                    rule.Comp.Coffin = null;
                }
            }

            args.Coordinates.Add(_transform.ToMapCoordinates(spawn));
            return;
        }

        var location = rule.Comp.Location.GetValueOrDefault();
        if ((rule.Comp.Location == null || !LocationIsStillEmpty(location)) &&
            !TryPickEmptyTile(rule.Comp.Station, out location))
        {
            QueueDel(args.Entity);
            if (TryComp<GameRuleComponent>(rule, out var gameRule))
                ForceEndSelf(rule, gameRule);
            return;
        }

        rule.Comp.Location = location;
        rule.Comp.Coffin = args.Entity;
        args.Coordinates.Add(_transform.ToMapCoordinates(location));
    }

    private void OnSelected(Entity<VampireRuleComponent> rule, ref AfterAntagEntitySelectedEvent args)
    {
        var vampire = EnsureComp<VampireComponent>(args.EntityUid);
        if (!rule.Comp.ClanWar && !vampire.MidroundElder)
        {
            vampire.MidroundElder = true;
            vampire.Blood = vampire.ScaleWhole(vampire.Blood);
        }

        if (rule.Comp.ClanWar)
        {
            vampire.ClanWar = rule.Owner;
            rule.Comp.Participants.Add(args.EntityUid);
            if (_station.GetOwningStation(args.EntityUid) is { } station && TryPickEmptyTile(station, out var tile))
                vampire.Coffin = SpawnAtPosition("VampirePersonalCoffin", tile);
        }
        else if (rule.Comp.Coffin is { } spawner && Exists(spawner))
        {
            vampire.Coffin = SpawnAtPosition("VampirePersonalCoffin", Transform(spawner).Coordinates);
            rule.Comp.Coffin = vampire.Coffin;
            QueueDel(spawner);
        }

        if (vampire.Coffin is { } coffin && Exists(coffin))
        {
            Comp<VampireHavenComponent>(coffin).Master = args.EntityUid;
            _storage.CloseStorage(coffin);
            if (Transform(args.EntityUid).ParentUid != coffin)
                _storage.Insert(args.EntityUid, coffin);
            _vampire.RefreshHavenPressure(args.EntityUid);
        }

        _vampire.OpenCodex((args.EntityUid, vampire));
    }

    private void OnCoffinProgress(Entity<VampireCoffinObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        if (TryComp<VampireComponent>(args.Mind.OwnedEntity, out var vampire) &&
            vampire.Coffin is { } coffin && Exists(coffin) && !TerminatingOrDeleted(coffin))
            args.Progress = 1;
    }

    private void OnClanWarProgress(Entity<VampireClanWarObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        var memberBody = args.Mind.OwnedEntity;
        if (TryComp<VampireThrallComponent>(memberBody, out var thrall))
            memberBody = thrall.Sire;

        if (!TryComp<VampireComponent>(memberBody, out var vampire) || vampire.Profile == null ||
            !TryComp<VampireRuleComponent>(vampire.ClanWar, out var war) || war.Elders.Count != 3)
            return;

        var scores = new Dictionary<VampireClan, float>(war.BloodOfFallen);
        foreach (var member in war.Participants)
        {
            if (!TryComp<VampireComponent>(member, out var participant) || participant.Profile == null)
                continue;

            if (participant.Clan != vampire.Clan && !_mobs.IsDead(member))
                return;

            scores[participant.Clan] = scores.GetValueOrDefault(participant.Clan) + participant.HumanBloodDrunk.Float();
        }

        var ownBlood = scores.GetValueOrDefault(vampire.Clan);
        if (ownBlood <= 0)
            return;

        foreach (var (clan, blood) in scores)
        {
            if (clan != vampire.Clan && blood >= ownBlood)
                return;
        }

        args.Progress = 1;
    }

    private void OnMasqueradeProgress(Entity<VampireMasqueradeObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        if (TryComp<VampireComponent>(args.Mind.OwnedEntity, out var vampire) && vampire.Witnesses.Count < 3)
            args.Progress = 1;
    }

    private void OnTakeoverProgress(Entity<VampireTakeoverObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        if (args.Mind.OwnedEntity is not { } elder ||
            !TryComp<VampireComponent>(elder, out var vampire) || !vampire.MidroundElder)
            return;

        var controlled = 0;
        foreach (var mindId in vampire.BoundMinds)
        {
            if (!TryComp<MindComponent>(mindId, out var mind) || mind.OwnedEntity is not { } body ||
                _mobs.IsDead(body) || HasComp<CommandStaffComponent>(body) != objective.Comp.Command ||
                !objective.Comp.Command && !_jobs.MindTryGetJobId(mindId, out _))
                continue;

            if (TryComp<VampireThrallComponent>(body, out var thrall) && thrall.Sire == elder && thrall.Mind == mindId ||
                TryComp<VampireComponent>(body, out var follower) && follower.Fledgling && follower.Sire == elder)
                controlled++;
        }

        args.Progress = Math.Clamp((float) controlled / objective.Comp.Required, 0f, 1f);
    }
}
