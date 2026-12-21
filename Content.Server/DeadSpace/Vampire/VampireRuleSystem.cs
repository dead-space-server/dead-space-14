// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Station.Systems;
using Content.Server.Cargo.Components;
using Content.Server.Station.Components;
using Content.Shared.Humanoid;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Content.Shared.Mobs.Systems;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Events;
using Content.Server.StationEvents.Events;
using Content.Server.Revolutionary.Components;
using Content.Server.Roles.Jobs;
using Content.Server.StationRecords.Systems;
using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.GameTicking.Components;
using Content.Shared.Ghost;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Objectives.Components;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.SubFloor;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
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
    [Dependency] private AntagSelectionSystem _antags = default!;
    [Dependency] private GhostRoleSystem _ghostRoles = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [Dependency] private StationSystem _station = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private StationSpawningSystem _spawning = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private InventorySystem _inventory = default!;
    private static readonly ProtoId<StartingGearPrototype> VampireMaleGear = "VampireStartingGear";
    private static readonly ProtoId<StartingGearPrototype> VampireFemaleGear = "VampireStartingGearFemale";
    private static readonly ProtoId<StartingGearPrototype> VampireAssistantGear = "VampireStartingGearAssistant";
    private static readonly ProtoId<StartingGearPrototype> VampireClanWarGear = "VampireStartingGearClanWar";
    private static readonly ProtoId<StartingGearPrototype> VampireIdentificationGear = "VampireIdentificationGear";
    private static readonly ProtoId<JobPrototype> AssistantJob = "Passenger";
    private static readonly ProtoId<AccessLevelPrototype> MaintenanceAccess = "Maintenance";
    private const int SpawnPointCount = 3;
    private static readonly string[] MaleNames = ["Аларик Вейн", "Кассиан Морвель", "Люциан Дюваль", "Северин Корвин"];
    private static readonly string[] FemaleNames = ["Лилит Вейн", "Серафина Морвель", "Элеонора Дюваль", "Изольда Корвин"];

    [Dependency] private JobSystem _jobs = default!;

    private readonly HashSet<EntityUid> _tileOccupants = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RulePlayerJobsAssignedEvent>(OnJobsAssigned);
        SubscribeLocalEvent<VampireRuleComponent, AntagSelectLocationEvent>(OnLocation);
        SubscribeLocalEvent<VampireRuleComponent, AfterAntagEntitySelectedEvent>(OnSelected);
        SubscribeLocalEvent<VampireSpawnPointComponent, GhostRoleAvailabilityEvent>(OnSpawnPointAvailability);
        SubscribeLocalEvent<VampireSpawnPointComponent, TakeGhostRoleEvent>(OnTakeSpawnPoint);
        SubscribeLocalEvent<VampireCoffinObjectiveComponent, ObjectiveGetProgressEvent>(OnCoffinProgress);
        SubscribeLocalEvent<VampireClanWarObjectiveComponent, ObjectiveGetProgressEvent>(OnClanWarProgress);
        SubscribeLocalEvent<VampireMasqueradeObjectiveComponent, ObjectiveGetProgressEvent>(OnMasqueradeProgress);
        SubscribeLocalEvent<VampireTakeoverObjectiveComponent, ObjectiveGetProgressEvent>(OnTakeoverProgress);
    }

    protected override void Added(EntityUid uid, VampireRuleComponent component, GameRuleComponent gameRule, GameRuleAddedEvent args)
    {
        base.Added(uid, component, gameRule, args);
        if (component.ClanWar || component.ManualAssignment)
            return;

        if (GameTicker.IsGameRuleActive("VampireClanWar"))
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        if (GameTicker.RunLevel == GameRunLevel.PreRoundLobby ||
            TryFindCoffinStation(uid, component) && TryPickEmptyTile(component.Station, out _))
            return;

        Log.Warning("VampireSpawn could not find a free maintenance tile on an eligible crew station.");
        ForceEndSelf(uid, gameRule);
    }

    protected override void Started(EntityUid uid, VampireRuleComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);
        if (GameTicker.RunLevel != GameRunLevel.PreRoundLobby && !component.ClanWar && !component.ManualAssignment)
            OfferSpawnPoints((uid, component));
    }

    protected override void Ended(EntityUid uid, VampireRuleComponent component, GameRuleComponent gameRule, GameRuleEndedEvent args)
    {
        base.Ended(uid, component, gameRule, args);
        _ghostRoles.CancelRaffle(uid);
        RemoveSpawnPoints(component);
    }

    private void OnJobsAssigned(RulePlayerJobsAssignedEvent args)
    {
        var rules = QueryActiveRules();
        while (rules.MoveNext(out var uid, out _, out var rule, out _))
        {
            if (!rule.ClanWar && !rule.ManualAssignment && rule.Coffin == null && rule.SpawnPoints.Count == 0)
                OfferSpawnPoints((uid, rule));
        }
    }

    private bool TryFindCoffinStation(EntityUid rule, VampireRuleComponent component)
    {
        if (component.Station.IsValid() && !TerminatingOrDeleted(component.Station))
            return true;

        if (!TryGetRandomStation(out var station, IsCrewStation, rule) &&
            !TryGetRandomStation(out station, IsCrewStation))
            return false;

        component.Station = station.Value;
        return true;
    }

    private bool IsCrewStation(EntityUid station) =>
        HasComp<StationEventEligibleComponent>(station) && !HasComp<TradeStationComponent>(station);

    private bool TryPickEmptyTile(EntityUid station, out EntityCoordinates location)
    {
        var locations = PickEmptyTiles(station, 1);
        location = locations.FirstOrDefault();
        return locations.Count > 0;
    }

    private List<EntityCoordinates> PickEmptyTiles(EntityUid station, int count, HashSet<EntityCoordinates>? excluded = null)
    {
        var locations = new List<EntityCoordinates>(count);
        if (_station.GetLargestGrid(station) is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid) || grid.ChunkCount == 0)
            return locations;

        var candidates = new List<TileRef>();
        foreach (var tile in _map.GetAllTiles(gridUid, grid))
        {
            if (IsMaintenanceTile(tile))
                candidates.Add(tile);
        }

        RobustRandom.Shuffle(candidates);
        foreach (var tile in candidates)
        {
            var location = _map.GridTileToLocal(gridUid, grid, tile.GridIndices);
            if (excluded?.Contains(location) == true)
                continue;

            if (!IsEmptyMaintenanceTile(gridUid, tile))
                continue;

            locations.Add(location);
            if (locations.Count == count)
                break;
        }

        return locations;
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

    private void OfferSpawnPoints(Entity<VampireRuleComponent> rule)
    {
        var points = rule.Comp.SpawnPoints;
        foreach (var (number, point) in points.ToArray())
        {
            if (TerminatingOrDeleted(point) || EntityManager.IsQueuedForDeletion(point))
                points.Remove(number);
        }

        if (points.Count >= SpawnPointCount)
            return;

        if (TryFindCoffinStation(rule, rule.Comp))
        {
            var excluded = points.Values.Select(uid => Transform(uid).Coordinates).ToHashSet();
            var locations = PickEmptyTiles(rule.Comp.Station, SpawnPointCount - points.Count, excluded);
            var locationIndex = 0;
            for (var number = 1; number <= SpawnPointCount && locationIndex < locations.Count; number++)
            {
                if (points.ContainsKey(number))
                    continue;

                var marker = SpawnAtPosition("VampireCoffin", locations[locationIndex++]);
                var point = Comp<VampireSpawnPointComponent>(marker);
                point.Rule = rule;
                point.Number = number;
                points.Add(number, marker);
                Comp<GhostRoleComponent>(marker).RoleName = Loc.GetString("vampire-spawn-point-name", ("number", number));
            }
        }

        if (points.Count == 0)
        {
            Log.Warning("VampireSpawn could not place the coffin on a free maintenance tile.");
            ForceEndSelf(rule);
        }
    }

    private void RemoveSpawnPoints(VampireRuleComponent rule)
    {
        foreach (var point in rule.SpawnPoints.Values)
            QueueDel(point);
        rule.SpawnPoints.Clear();
        _ghostRoles.UpdateAllEui();
    }

    private bool TryGetSpawnRule(Entity<VampireSpawnPointComponent> point,
        out Entity<VampireRuleComponent, AntagSelectionComponent> rule)
    {
        rule = default;
        var uid = point.Comp.Rule;
        if (!TryComp<VampireRuleComponent>(uid, out var vampire) ||
            !TryComp<AntagSelectionComponent>(uid, out var selection) ||
            !GameTicker.IsGameRuleActive(uid) ||
            vampire.Coffin != null || vampire.SelectedSpawnPoint != null ||
            !vampire.SpawnPoints.TryGetValue(point.Comp.Number, out var marker) || marker != point.Owner)
            return false;

        rule = (uid, vampire, selection);
        return true;
    }

    private void OnSpawnPointAvailability(Entity<VampireSpawnPointComponent> point, ref GhostRoleAvailabilityEvent args)
    {
        if (!TryGetSpawnRule(point, out _))
            args.Cancel();
    }

    private void OnTakeSpawnPoint(Entity<VampireSpawnPointComponent> point, ref TakeGhostRoleEvent args)
    {
        if (args.TookRole || !HasComp<GhostComponent>(args.Player.AttachedEntity) ||
            !TryGetSpawnRule(point, out var rule))
            return;

        if (!LocationIsStillEmpty(Transform(point).Coordinates, point))
        {
            rule.Comp1.SpawnPoints.Remove(point.Comp.Number);
            QueueDel(point);
            _popup.PopupCursor(Loc.GetString("vampire-spawn-point-occupied"), args.Player);
            OfferSpawnPoints((rule.Owner, rule.Comp1));
            _ghostRoles.UpdateAllEui();
            return;
        }

        rule.Comp1.SelectedSpawnPoint = point;
        _antags.MakeAntag((rule.Owner, rule.Comp2), args.Player, rule.Comp2.Definitions[0]);
        rule.Comp1.SelectedSpawnPoint = null;
        if (rule.Comp1.Coffin == null)
            return;

        args.TookRole = true;
        RemoveSpawnPoints(rule.Comp1);
    }

    private void OnLocation(Entity<VampireRuleComponent> rule, ref AntagSelectLocationEvent args)
    {
        if (rule.Comp.SelectedSpawnPoint is { } marker)
            args.Coordinates.Add(_transform.GetMapCoordinates(marker));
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
        else if (rule.Comp.ManualAssignment)
        {
            vampire.Coffin = _station.GetOwningStation(args.EntityUid) is { } station && TryPickEmptyTile(station, out var tile)
                ? SpawnAtPosition("VampirePersonalCoffin", tile)
                : Spawn("VampirePersonalCoffin", _transform.GetMapCoordinates(args.EntityUid));
        }
        else if (rule.Comp.SelectedSpawnPoint is { } spawner)
        {
            vampire.Coffin = SpawnAtPosition("VampirePersonalCoffin", Transform(spawner).Coordinates);
            var female = TryComp<HumanoidAppearanceComponent>(args.EntityUid, out var humanoid) && humanoid.Sex == Sex.Female;
            var coverName = RobustRandom.Pick(female ? FemaleNames : MaleNames);
            var name = coverName;
            for (var suffix = 2; _records.GetRecordByName(rule.Comp.Station, name) != null; suffix++)
                name = $"{coverName} {suffix}";
            _metadata.SetEntityName(args.EntityUid, name);
            if (TryComp<MindContainerComponent>(args.EntityUid, out var mindContainer) && mindContainer.Mind is { } mind)
                _metadata.SetEntityName(mind, name);
            var outfit = female ? VampireFemaleGear : VampireMaleGear;
            if (RobustRandom.Prob(0.5f))
                outfit = VampireAssistantGear;
            _spawning.EquipStartingGear(args.EntityUid, outfit, raiseEvent: false);
            rule.Comp.Coffin = vampire.Coffin;
        }

        if (_inventory.TryGetSlotContainer(args.EntityUid, "id", out var idSlot, out _) && idSlot.ContainedEntity == null)
        {
            _spawning.EquipStartingGear(args.EntityUid, VampireIdentificationGear, raiseEvent: false);
            _spawning.SetPdaAndIdCardData(args.EntityUid, Name(args.EntityUid), PrototypeManager.Index(AssistantJob), station: null);
            if (rule.Comp.SelectedSpawnPoint != null && idSlot.ContainedEntity is { } card && _access.TryGetTags(card) is { } tags)
                _access.TrySetTags(card, [.. tags, MaintenanceAccess]);
        }

        if (rule.Comp.SelectedSpawnPoint != null &&
            TryComp<StationRecordsComponent>(rule.Comp.Station, out var records) &&
            TryComp<HumanoidAppearanceComponent>(args.EntityUid, out var appearance))
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(appearance.Species.Id)
                .WithName(Name(args.EntityUid))
                .WithAge(appearance.Age)
                .WithSex(appearance.Sex)
                .WithGender(appearance.Gender);
            _records.CreateGeneralRecord(rule.Comp.Station, args.EntityUid, profile, AssistantJob.Id, records);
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

    public bool CanAssignAdminVampire(EntityUid target) =>
        !TerminatingOrDeleted(target) &&
        TryComp<HumanoidAppearanceComponent>(target, out var appearance) && appearance.Species.Id != "IPC" &&
        _mobs.IsAlive(target) &&
        Transform(target).MapID != MapId.Nullspace &&
        !HasComp<VampireComponent>(target) &&
        !HasComp<VampireThrallComponent>(target);

    public void AssignAdminVampire(EntityUid target, ICommonSession session)
    {
        if (session.AttachedEntity == target && CanAssignAdminVampire(target))
            _antags.ForceMakeAntag<VampireRuleComponent>(session, "VampireAdminSpawn", forceNewRule: true);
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
