// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Station.Systems;
using Content.Server.Cargo.Components;
using Content.Server.Station.Components;
using Content.Shared.Humanoid;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Content.Shared.Mobs.Systems;
using Content.Server.Antag;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.StationEvents.Events;
using Content.Server.Revolutionary.Components;
using Content.Server.Roles.Jobs;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.GameTicking.Components;
using Content.Shared.Ghost;
using Content.Shared.Maps;
using Content.Shared.Objectives.Components;
using Content.Shared.Station.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.SubFloor;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireRuleSystem : StationEventSystem<VampireRuleComponent>
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedEntityStorageSystem _storage = default!;
    [Dependency] private VampireSystem _vampire = default!;

    [Dependency] private StationSystem _station = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private StationSpawningSystem _spawning = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    private static readonly ProtoId<StartingGearPrototype> VampireMaleGear = "VampireStartingGear";
    private static readonly ProtoId<StartingGearPrototype> VampireFemaleGear = "VampireStartingGearFemale";
    private static readonly ProtoId<StartingGearPrototype> VampireClanWarGear = "VampireStartingGearClanWar";
    private static readonly string[] MaleNames = ["Аларик Вейн", "Кассиан Морвель", "Люциан Дюваль", "Северин Корвин"];
    private static readonly string[] FemaleNames = ["Лилит Вейн", "Серафина Морвель", "Элеонора Дюваль", "Изольда Корвин"];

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

        if (TryPrepareCoffinLocation(uid, component) || GameTicker.RunLevel == GameRunLevel.PreRoundLobby)
            return;

        Log.Warning("VampireSpawn could not find a free maintenance tile on an eligible crew station.");
        ForceEndSelf(uid, gameRule);
    }

    private bool TryPrepareCoffinLocation(EntityUid rule, VampireRuleComponent component)
    {
        if (!component.Station.IsValid() || TerminatingOrDeleted(component.Station))
        {
            if (!TryGetRandomStation(out var station, IsCrewStation, rule) &&
                !TryGetRandomStation(out station, IsCrewStation))
                return false;

            component.Station = station.Value;
        }

        if (!TryPickEmptyTile(component.Station, out var location))
            return false;

        component.Location = location;
        return true;
    }

    private bool IsCrewStation(EntityUid station) =>
        HasComp<StationEventEligibleComponent>(station) && !HasComp<TradeStationComponent>(station);

    private bool TryPickEmptyTile(EntityUid station, out EntityCoordinates location)
    {
        location = default;
        if (_station.GetLargestGrid(station) is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid) || grid.ChunkCount == 0)
            return false;

        var candidates = new List<TileRef>();
        foreach (var tile in _map.GetAllTilesEnumerator(gridUid, grid))
        {
            if (IsMaintenanceTile(tile))
                candidates.Add(tile);
        }

        RobustRandom.Shuffle(candidates);
        foreach (var tile in candidates)
        {
            if (!IsEmptyMaintenanceTile(gridUid, tile))
                continue;

            location = _map.GridTileToLocal(gridUid, grid, tile.GridIndices);
            return true;
        }

        return false;
    }

    private bool IsMaintenanceTile(TileRef tile) =>
        !tile.Tile.IsEmpty && _tiles[tile.Tile.TypeId].ID.StartsWith("FloorTechMaint", StringComparison.Ordinal);

    private bool IsEmptyMaintenanceTile(EntityUid grid, TileRef tile, EntityUid? ignore = null)
    {
        if (!IsMaintenanceTile(tile) ||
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

        if ((rule.Comp.Location is not { } location || !LocationIsStillEmpty(location)) &&
            !TryPrepareCoffinLocation(rule, rule.Comp))
        {
            Log.Warning("VampireSpawn could not place the coffin on a free maintenance tile.");
            QueueDel(args.Entity);
            if (TryComp<GameRuleComponent>(rule, out var gameRule))
                ForceEndSelf(rule, gameRule);
            return;
        }

        location = rule.Comp.Location.GetValueOrDefault();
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
            _spawning.EquipStartingGear(args.EntityUid, VampireClanWarGear, raiseEvent: false);
            if (_station.GetOwningStation(args.EntityUid) is { } station && TryPickEmptyTile(station, out var tile))
                vampire.Coffin = SpawnAtPosition("VampirePersonalCoffin", tile);
        }
        else if (rule.Comp.Coffin is { } spawner && Exists(spawner))
        {
            vampire.Coffin = SpawnAtPosition("VampirePersonalCoffin", Transform(spawner).Coordinates);
            var female = TryComp<HumanoidAppearanceComponent>(args.EntityUid, out var humanoid) && humanoid.Sex == Sex.Female;
            var name = RobustRandom.Pick(female ? FemaleNames : MaleNames);
            _metadata.SetEntityName(args.EntityUid, name);
            if (TryComp<MindContainerComponent>(args.EntityUid, out var mindContainer) && mindContainer.Mind is { } mind)
                _metadata.SetEntityName(mind, name);
            _spawning.EquipStartingGear(args.EntityUid, female ? VampireFemaleGear : VampireMaleGear, raiseEvent: false);
            rule.Comp.Coffin = vampire.Coffin;
            QueueDel(spawner);
        }

        if (vampire.Coffin is { } coffin && TryComp<EntityStorageComponent>(coffin, out var storage))
        {
            Comp<VampireHavenComponent>(coffin).Master = args.EntityUid;
            _storage.CloseStorage(coffin, storage);
            if (Transform(args.EntityUid).ParentUid == coffin || _storage.Insert(args.EntityUid, coffin, storage))
            {
                storage.OpenOnMove = false;
                Dirty(coffin, storage);
            }

            _vampire.RefreshHavenPressure(args.EntityUid);
        }

        _vampire.OpenCodex((args.EntityUid, vampire));
    }

    private void OnCoffinProgress(Entity<VampireCoffinObjectiveComponent> objective, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 0;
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
        args.Progress = TryComp<VampireComponent>(args.Mind.OwnedEntity, out var vampire) &&
            _vampire.CountMasqueradeWitnesses(vampire) < VampireSystem.MasqueradeWitnessLimit ? 1f : 0f;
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
