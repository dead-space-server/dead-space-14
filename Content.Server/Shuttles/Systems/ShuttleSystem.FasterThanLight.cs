using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.CentComm;
using Content.Server.DeadSpace.RoundEnd.Credits; //DS-14
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.DeadSpace.Prison.Components;
using Content.Server.DeadSpace.NoShuttleFTL;
using Content.Server.Salvage.Expeditions;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Station.Events;
using Content.Shared.Body.Components;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.DeadSpace.RoundEnd.Credits; //DS-14
using Content.Shared.Ghost;
using Content.Shared.Maps;
using Content.Shared.Parallax;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Systems;
using Content.Shared.StatusEffect;
using Content.Shared.Timing;
using Content.Shared.Whitelist;
using JetBrains.Annotations;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Collections;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Utility;
using FTLMapComponent = Content.Shared.Shuttles.Components.FTLMapComponent;
using Content.Server.DeadSpace.Taipan.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleSystem
{
    [Dependency] private RoundEndCreditsSystem _roundEndCredits = default!; //DS-14

    /*
     * This is a way to move a shuttle from one location to another, via an intermediate map for fanciness.
     */

    private readonly SoundSpecifier _startupSound = new SoundPathSpecifier("/Audio/Effects/Shuttle/hyperspace_begin.ogg")
    {
        Params = AudioParams.Default.WithVolume(-5f),
    };

    private readonly SoundSpecifier _arrivalSound = new SoundPathSpecifier("/Audio/Effects/Shuttle/hyperspace_end.ogg")
    {
        Params = AudioParams.Default.WithVolume(-5f),
    };

    public float DefaultStartupTime;
    public float DefaultTravelTime;
    public float DefaultArrivalTime;
    private TimeSpan FTLCooldown;
    private TimeSpan ArrivalsFTLCooldown;
    public float FTLMassLimit;
    private TimeSpan _hyperspaceKnockdownTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Left-side of the station we're allowed to use
    /// </summary>
    private float _index;

    /// <summary>
    /// Space between grids within hyperspace.
    /// </summary>
    private const float Buffer = 5f;

    // Lua-start
    private const float MaxCoord = 20000f;
    private const float CoordRollover = 40000f;
    // Lua-end

    // DS14-start
    private const int ExpeditionLandingRings = 8;
    private const int ExpeditionLandingSpokes = 16;

    private const float ExpeditionLandingMinOffset = 10f;
    private const float ExpeditionLandingMaxOffset = 72f;
    // DS14-end

    /// <summary>
    /// How many times we try to proximity warp close to something before falling back to map-wideAABB.
    /// </summary>
    private const int FTLProximityIterations = 5;
    private const int FTLProximityCandidateAttempts = 64; // DS14

    // DS14-start
    private const int FTLProximityFarRings = 4;
    private const float FTLProximityRingGrowth = 2f;
    private const int FTLProximityFarAttempts = 32;
    private const float FTLPlacementMargin = 0.5f;
    private const float FTLObstructionMinSize = 1f;
    private const int FTLEmptySpaceFallbackAttempts = 16;
    private const float FTLEmptySpaceFallbackMinDistance = 2000f;
    private const float FTLEmptySpaceFallbackMaxDistance = 4000f;
    // DS14-end

    private const float LavalandTendrilFTLExclusionRange = 8f;

    private readonly HashSet<EntityUid> _lookupEnts = new();
    private readonly HashSet<EntityUid> _immuneEnts = new();
    private readonly HashSet<Entity<NoFTLComponent>> _noFtls = new();
    private List<Entity<MapGridComponent>> _ftlCandidateGrids = new();
    private readonly HashSet<EntityUid> _ftlCandidateEnts = new(); // DS14

    private EntityQuery<BodyComponent> _bodyQuery;
    private EntityQuery<FTLSmashImmuneComponent> _immuneQuery;
    private EntityQuery<LavalandMapComponent> _lavalandMapQuery;
    private EntityQuery<PrisonMapComponent> _prisonMapQuery;
    private EntityQuery<StatusEffectsComponent> _statusQuery;

    private void InitializeFTL()
    {
        SubscribeLocalEvent<StationPostInitEvent>(OnStationPostInit);
        SubscribeLocalEvent<FTLComponent, ComponentShutdown>(OnFtlShutdown);

        _bodyQuery = GetEntityQuery<BodyComponent>();
        _immuneQuery = GetEntityQuery<FTLSmashImmuneComponent>();
        _lavalandMapQuery = GetEntityQuery<LavalandMapComponent>();
        _prisonMapQuery = GetEntityQuery<PrisonMapComponent>();
        _statusQuery = GetEntityQuery<StatusEffectsComponent>();

        _cfg.OnValueChanged(CCVars.FTLStartupTime, time => DefaultStartupTime = time, true);
        _cfg.OnValueChanged(CCVars.FTLTravelTime, time => DefaultTravelTime = time, true);
        _cfg.OnValueChanged(CCVars.FTLArrivalTime, time => DefaultArrivalTime = time, true);
        _cfg.OnValueChanged(CCVars.FTLCooldown, time => FTLCooldown = TimeSpan.FromSeconds(time), true);
        _cfg.OnValueChanged(CCVars.ArrivalsFTLCooldown, time => ArrivalsFTLCooldown = TimeSpan.FromSeconds(time), true);
        _cfg.OnValueChanged(CCVars.FTLMassLimit, time => FTLMassLimit = time, true);
        _cfg.OnValueChanged(CCVars.HyperspaceKnockdownTime, time => _hyperspaceKnockdownTime = TimeSpan.FromSeconds(time), true);
    }

    private void OnFtlShutdown(Entity<FTLComponent> ent, ref ComponentShutdown args)
    {
        QueueDel(ent.Comp.VisualizerEntity);
        ent.Comp.VisualizerEntity = null;
    }

    private void OnStationPostInit(ref StationPostInitEvent ev)
    {
        // DS14-prevent-ftl-to-taipan-station-start
        if (HasComp<StationTaipanComponent>(ev.Station))
        {
            return;
        }
        // DS14-prevent-ftl-to-taipan-station-end

        // DS14-start
        // EmergencyShuttleSystem registers CentComm separately with a coordinate disk requirement.
        if (HasComp<CentCommStationComponent>(ev.Station))
            return;
        // DS14-end

        // Add all grid maps as ftl destinations that anyone can FTL to.
        foreach (var gridUid in ev.Station.Comp.Grids)
        {
            var gridXform = _xformQuery.GetComponent(gridUid);

            if (gridXform.MapUid == null)
            {
                continue;
            }

            TryAddFTLDestination(gridXform.MapID, true, false, false, out _);
        }
    }

    /// <summary>
    /// Ensures the FTL map exists and returns it.
    /// </summary>
    private EntityUid EnsureFTLMap(bool roundEndCreditsFlight) //DS-14
    {
        var query = AllEntityQuery<FTLMapComponent>();

        while (query.MoveNext(out var uid, out _))
        {
            if (HasComp<RoundEndCreditsFlightMapComponent>(uid) == roundEndCreditsFlight) //DS-14
                return uid; //DS-14
        }

        var mapUid = _mapSystem.CreateMap(out var mapId);
        var ftlMap = AddComp<FTLMapComponent>(mapUid);

        //DS-14 start
        if (roundEndCreditsFlight)
            AddComp<RoundEndCreditsFlightMapComponent>(mapUid);
        //DS-14 end

        _metadata.SetEntityName(mapUid, "FTL");
        Log.Debug($"Setup hyperspace map at {mapUid}");
        DebugTools.Assert(!_mapSystem.IsPaused(mapId));
        var parallax = EnsureComp<ParallaxComponent>(mapUid);
        parallax.Parallax = ftlMap.Parallax;

        return mapUid;
    }

    public StartEndTime GetStateTime(FTLComponent component)
    {
        var state = component.State;

        switch (state)
        {
            case FTLState.Starting:
            case FTLState.Travelling:
            case FTLState.Arriving:
            case FTLState.Cooldown:
                return component.StateTime;
            case FTLState.Available:
                return default;
            default:
                throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Updates the whitelist for this FTL destination.
    /// </summary>
    /// <param name="entity"></param>
    /// <param name="whitelist"></param>
    public void SetFTLWhitelist(Entity<FTLDestinationComponent?> entity, EntityWhitelist? whitelist)
    {
        if (!Resolve(entity, ref entity.Comp))
            return;

        if (entity.Comp.Whitelist == whitelist)
            return;

        entity.Comp.Whitelist = whitelist;
        _console.RefreshShuttleConsoles();
        Dirty(entity);
    }

    /// <summary>
    /// Adds the target map as available for FTL.
    /// </summary>
    public bool TryAddFTLDestination(MapId mapId, bool enabled, [NotNullWhen(true)] out FTLDestinationComponent? component)
    {
        return TryAddFTLDestination(mapId, enabled, true, false, out component);
    }

    public bool TryAddFTLDestination(MapId mapId, bool enabled, bool requireDisk, bool beaconsOnly, [NotNullWhen(true)] out FTLDestinationComponent? component)
    {
        var mapUid = _mapSystem.GetMapOrInvalid(mapId);
        component = null;

        if (!Exists(mapUid))
            return false;

        component = EnsureComp<FTLDestinationComponent>(mapUid);

        if (component.Enabled == enabled && component.RequireCoordinateDisk == requireDisk && component.BeaconsOnly == beaconsOnly)
            return true;

        component.Enabled = enabled;
        component.RequireCoordinateDisk = requireDisk;
        component.BeaconsOnly = beaconsOnly;

        _console.RefreshShuttleConsoles();
        Dirty(mapUid, component);
        return true;
    }

    [PublicAPI]
    public void RemoveFTLDestination(EntityUid uid)
    {
        if (!RemComp<FTLDestinationComponent>(uid))
            return;

        _console.RefreshShuttleConsoles();
    }

    /// <summary>
    /// Returns true if the grid can FTL. Used to block protected shuttles like the emergency shuttle.
    /// </summary>
    public bool CanFTL(EntityUid shuttleUid, [NotNullWhen(false)] out string? reason)
    {
        // Currently in FTL already
        if (HasComp<FTLComponent>(shuttleUid))
        {
            reason = Loc.GetString("shuttle-console-in-ftl");
            return false;
        }

        if (TryComp<PhysicsComponent>(shuttleUid, out var shuttlePhysics))
        {

            // Too large to FTL
            if (FTLMassLimit > 0 &&  shuttlePhysics.Mass > FTLMassLimit)
            {
                reason = Loc.GetString("shuttle-console-mass");
                return false;
            }
        }

        if (HasComp<PreventPilotComponent>(shuttleUid) || HasComp<PreventFTLComponent>(shuttleUid))
        {
            reason = Loc.GetString("shuttle-console-prevent");
            return false;
        }

        // DS14-start
        if (HasComp<NoShuttleFTLComponent>(shuttleUid))
        {
            reason = Loc.GetString("shuttle-console-noftl");
            return false;
        }
        // DS14-end

        var ev = new ConsoleFTLAttemptEvent(shuttleUid, false, string.Empty);
        RaiseLocalEvent(shuttleUid, ref ev, true);

        if (ev.Cancelled)
        {
            reason = ev.Reason;
            return false;
        }

        reason = null;
        return true;
    }

    /// <summary>
    /// Moves a shuttle from its current position to the target one without any checks. Goes through the hyperspace map while the timer is running.
    /// </summary>
    public void FTLToCoordinates(
        EntityUid shuttleUid,
        ShuttleComponent component,
        EntityCoordinates coordinates,
        Angle angle,
        float? startupTime = null,
        float? hyperspaceTime = null,
        string? priorityTag = null,
        bool useProximity = false,
        float proximityMinOffset = 0f,
        float proximityMaxOffset = 64f, //DS-14
        bool roundEndCreditsFlight = false) //DS-14
    {
        startupTime ??= DefaultStartupTime;
        hyperspaceTime ??= DefaultTravelTime;

        if (useProximity &&
            TryGetFTLProximity(
                shuttleUid,
                coordinates,
                out var proximityCoordinates,
                out var proximityAngle,
                proximityMinOffset,
                proximityMaxOffset))
        {
            coordinates = proximityCoordinates;
            angle = proximityAngle;
        }
        else if (useProximity && !IsFTLTargetCoordinatesValid(shuttleUid, coordinates, angle))
        {
            return;
        }

        if (!TrySetupFTL(shuttleUid, component, roundEndCreditsFlight, out var hyperspace)) //DS-14
            return;

        hyperspace.StartupTime = startupTime.Value;
        hyperspace.TravelTime = hyperspaceTime.Value;
        hyperspace.StateTime = StartEndTime.FromStartDuration(
            _gameTiming.CurTime,
            TimeSpan.FromSeconds(hyperspace.StartupTime));
        hyperspace.TargetCoordinates = coordinates;
        hyperspace.TargetAngle = angle;
        hyperspace.PriorityTag = priorityTag;

        _console.RefreshShuttleConsoles(shuttleUid);

        var mapId = _transform.GetMapId(coordinates);
        var mapUid = _mapSystem.GetMap(mapId);
        var ev = new FTLRequestEvent(mapUid);
        RaiseLocalEvent(shuttleUid, ref ev, true);
    }

    /// <summary>
    /// Moves a shuttle from its current position to docked on the target one.
    /// If no docks are free when FTLing it will arrive in proximity
    /// </summary>
    public void FTLToDock(
        EntityUid shuttleUid,
        ShuttleComponent component,
        EntityUid target,
        float? startupTime = null,
        float? hyperspaceTime = null,
        string? priorityTag = null,
        EntityCoordinates? fallbackCoordinates = null,
        Angle? fallbackAngle = null,
        float fallbackMinOffset = 0f,
        float fallbackMaxOffset = 64f, //DS-14
        bool roundEndCreditsFlight = false) //DS-14
    {
        if (!TrySetupFTL(shuttleUid, component, roundEndCreditsFlight, out var hyperspace)) //DS-14
            return;

        startupTime ??= DefaultStartupTime;
        hyperspaceTime ??= DefaultTravelTime;

        var config = _dockSystem.GetDockingConfig(shuttleUid, target, priorityTag);
        hyperspace.StartupTime = startupTime.Value;
        hyperspace.TravelTime = hyperspaceTime.Value;
        hyperspace.StateTime = StartEndTime.FromStartDuration(
            _gameTiming.CurTime,
            TimeSpan.FromSeconds(hyperspace.StartupTime));
        hyperspace.PriorityTag = priorityTag;

        _console.RefreshShuttleConsoles(shuttleUid);

        // Valid dock for now time so just use that as the target.
        if (config != null)
        {
            hyperspace.TargetCoordinates = config.Coordinates;
            hyperspace.TargetAngle = config.Angle;
        }
        else if (fallbackCoordinates != null &&
                 TryGetFTLProximity(
                     shuttleUid,
                     fallbackCoordinates.Value,
                     out var fallbackProximityCoordinates,
                     out var fallbackProximityAngle,
                     fallbackMinOffset,
                     fallbackMaxOffset))
        {
            hyperspace.TargetCoordinates = fallbackProximityCoordinates;
            hyperspace.TargetAngle = fallbackProximityAngle;
        }
        else if (TryGetFTLProximity(shuttleUid, new EntityCoordinates(target, Vector2.Zero), out var coords, out var targAngle))
        {
            hyperspace.TargetCoordinates = coords;
            hyperspace.TargetAngle = targAngle;
        }
        else if (fallbackCoordinates != null &&
                 IsFTLTargetCoordinatesValid(shuttleUid, fallbackCoordinates.Value, fallbackAngle ?? Angle.Zero))
        {
            hyperspace.TargetCoordinates = fallbackCoordinates.Value;
            hyperspace.TargetAngle = fallbackAngle ?? Angle.Zero;
        }
        else
        {
            // FTL back to its own position.
            hyperspace.TargetCoordinates = Transform(shuttleUid).Coordinates;
            Log.Error($"Unable to FTL grid {ToPrettyString(shuttleUid)} to target properly?");
        }
    }

    private bool TrySetupFTL(EntityUid uid, ShuttleComponent shuttle, bool roundEndCreditsFlight, [NotNullWhen(true)] out FTLComponent? component) //DS-14
    {
        component = null;

        if (HasComp<FTLComponent>(uid))
        {
            Log.Warning($"Tried queuing {ToPrettyString(uid)} which already has {nameof(FTLComponent)}?");
            return false;
        }

        _thruster.DisableLinearThrusters(shuttle);
        _thruster.EnableLinearThrustDirection(shuttle, DirectionFlag.North);
        _thruster.SetAngularThrust(shuttle, false);
        _dockSystem.UndockDocks(uid);

        component = AddComp<FTLComponent>(uid);
        component.State = FTLState.Starting;
        component.RoundEndCreditsFlight = roundEndCreditsFlight; //DS-14
        var audio = _audio.PlayPvs(_startupSound, uid);
        _audio.SetGridAudio(audio);
        component.StartupStream = audio?.Entity;

        // Make sure the map is setup before we leave to avoid pop-in (e.g. parallax).
        EnsureFTLMap(roundEndCreditsFlight); //DS-14
        return true;
    }

    /// <summary>
    /// Transitions shuttle to FTL map.
    /// </summary>
    private void UpdateFTLStarting(Entity<FTLComponent, ShuttleComponent> entity)
    {
        var uid = entity.Owner;
        var comp = entity.Comp1;
        var xform = _xformQuery.GetComponent(entity);
        DoTheDinosaur(xform);

        comp.State = FTLState.Travelling;
        var fromMapUid = xform.MapUid;
        var fromMatrix = _transform.GetWorldMatrix(xform);
        var fromRotation = _transform.GetWorldRotation(xform);

        var grid = Comp<MapGridComponent>(uid);
        var width = grid.LocalAABB.Width;
        var ftlMap = EnsureFTLMap(comp.RoundEndCreditsFlight); //DS-14
        var body = _physicsQuery.GetComponent(entity);
        var shuttleCenter = grid.LocalAABB.Center;

        // Leave audio at the old spot
        // Just so we don't clip
        if (fromMapUid != null && TryComp(comp.StartupStream, out AudioComponent? startupAudio))
        {
            var clippedAudio = _audio.PlayStatic(_startupSound, Filter.Broadcast(),
                new EntityCoordinates(fromMapUid.Value, _mapSystem.GetGridPosition(entity.Owner)), true, startupAudio.Params);

            _audio.SetPlaybackPosition(clippedAudio, entity.Comp1.StartupTime);
            if (clippedAudio != null)
                clippedAudio.Value.Component.Flags |= AudioFlags.NoOcclusion;
        }

        // Offset the start by buffer range just to avoid overlap.
        var ftlStart = new EntityCoordinates(ftlMap, new Vector2(_index + width / 2f, 0f) - shuttleCenter);

        // Store the matrix for the grid prior to movement. This means any entities we need to leave behind we can make sure their positions are updated.
        // Setting the entity to map directly may run grid traversal (at least at time of writing this).
        var oldMapUid = xform.MapUid;
        var oldGridMatrix = _transform.GetWorldMatrix(xform);
        _transform.SetCoordinates(entity.Owner, ftlStart);
        LeaveNoFTLBehind((entity.Owner, xform), oldGridMatrix, oldMapUid);

        // Reset rotation so they always face the same direction.
        xform.LocalRotation = Angle.Zero;
        _index += width + Buffer;
        // Lua-start
        if (_index > MaxCoord) _index -= CoordRollover;
        // Lua-end
        comp.StateTime = StartEndTime.FromCurTime(_gameTiming, comp.TravelTime - DefaultArrivalTime);

        Enable(uid, component: body);
        _physics.SetLinearVelocity(uid, new Vector2(0f, 20f), body: body);
        _physics.SetAngularVelocity(uid, 0f, body: body);

        _dockSystem.SetDockBolts(uid, true);
        _console.RefreshShuttleConsoles(uid);

        var ev = new FTLStartedEvent(uid, comp.TargetCoordinates, fromMapUid, fromMatrix, fromRotation);
        RaiseLocalEvent(uid, ref ev, true);

        // Audio
        var wowdio = _audio.PlayPvs(comp.TravelSound, uid);
        comp.TravelStream = wowdio?.Entity;
        _audio.SetGridAudio(wowdio);
    }

    /// <summary>
    /// Shuttle arriving.
    /// </summary>
    private void UpdateFTLTravelling(Entity<FTLComponent, ShuttleComponent> entity)
    {
        var shuttle = entity.Comp2;
        var comp = entity.Comp1;
        comp.StateTime = StartEndTime.FromCurTime(_gameTiming, DefaultArrivalTime);
        comp.State = FTLState.Arriving;

        if (entity.Comp1.VisualizerProto != null)
        {
            comp.VisualizerEntity = SpawnAttachedTo(entity.Comp1.VisualizerProto, entity.Comp1.TargetCoordinates);
            DebugTools.Assert(Transform(comp.VisualizerEntity.Value).ParentUid == entity.Comp1.TargetCoordinates.EntityId);
            var visuals = Comp<FtlVisualizerComponent>(comp.VisualizerEntity.Value);
            visuals.Grid = entity.Owner;
            Dirty(comp.VisualizerEntity.Value, visuals);
            _transform.SetLocalRotation(comp.VisualizerEntity.Value, entity.Comp1.TargetAngle);
            _pvs.AddGlobalOverride(comp.VisualizerEntity.Value);
        }

        _thruster.DisableLinearThrusters(shuttle);
        _thruster.EnableLinearThrustDirection(shuttle, DirectionFlag.South);

        _console.RefreshShuttleConsoles(entity.Owner);
    }

    /// <summary>
    ///  Shuttle arrived.
    /// </summary>
    private void UpdateFTLArriving(Entity<FTLComponent, ShuttleComponent> entity)
    {
        var uid = entity.Owner;
        var xform = _xformQuery.GetComponent(uid);
        var body = _physicsQuery.GetComponent(uid);
        var comp = entity.Comp1;
        DoTheDinosaur(xform);
        _dockSystem.SetDockBolts(entity, false);

        _physics.SetLinearVelocity(uid, Vector2.Zero, body: body);
        _physics.SetAngularVelocity(uid, 0f, body: body);

        var target = entity.Comp1.TargetCoordinates;

        MapId mapId;

        QueueDel(entity.Comp1.VisualizerEntity);
        entity.Comp1.VisualizerEntity = null;

        // DS14-start
        if (!Exists(entity.Comp1.TargetCoordinates.EntityId))
        {
            // Uhh good luck
            // Pick earliest map?
            var maps = EntityQuery<MapComponent>().Select(o => o.MapId).ToList();
            var map = maps.Min(o => o.GetHashCode());

            mapId = new MapId(map);
            var mapUid = _mapSystem.GetMap(mapId);
            if (!TryFTLProximity(uid, mapUid) &&
                !FTLEmptySpaceFallback(uid, mapUid, Vector2.Zero))
            {
                Log.Error($"Unable to find empty space for arriving shuttle {ToPrettyString(uid)}; deleting it");
                QueueDel(uid);
                return;
            }
        }
        // Docking FTL
        else if (HasComp<MapGridComponent>(target.EntityId) &&
                 !HasComp<MapComponent>(target.EntityId))
        {
            var config = _dockSystem.GetDockingConfigAt(uid, target.EntityId, target, entity.Comp1.TargetAngle);
            var mapCoordinates = _transform.ToMapCoordinates(target);
            mapId = mapCoordinates.MapId;

            // Couldn't dock somehow so just fallback to regular position FTL.
            if (config == null)
            {
                if (!TryFTLProximity(uid, target.EntityId) &&
                    !FTLEmptySpaceFallback(uid, _mapSystem.GetMap(mapId), mapCoordinates.Position))
                {
                    Log.Error($"Unable to find empty space for arriving shuttle {ToPrettyString(uid)}; deleting it");
                    QueueDel(uid);
                    return;
                }
            }
            else
            {
                FTLDock((uid, xform), config);
            }
        }
        // Position ftl
        else
        {
            mapId = _transform.GetMapId(target);

            if (IsFTLTargetCoordinatesValid(uid, target, entity.Comp1.TargetAngle))
            {
                _transform.SetCoordinates(uid, xform, target, rotation: entity.Comp1.TargetAngle);
            }
            else if (!TryFTLProximity((uid, xform), target) &&
                     !FTLEmptySpaceFallback(uid, _mapSystem.GetMap(mapId), _transform.ToMapCoordinates(target).Position))
            {
                Log.Error($"Unable to find empty space for arriving shuttle {ToPrettyString(uid)}; deleting it");
                QueueDel(uid);
                return;
            }
        }
        // DS14-end

        if (_physicsQuery.TryGetComponent(uid, out body))
        {
            _physics.SetLinearVelocity(uid, Vector2.Zero, body: body);
            _physics.SetAngularVelocity(uid, 0f, body: body);

            // Disable shuttle if it's on a planet; unfortunately can't do this in parent change messages due
            // to event ordering and awake body shenanigans (at least for now).
            if (HasComp<MapGridComponent>(xform.MapUid))
            {
                Disable(uid, component: body);
            }
            else
            {
                Enable(uid, component: body, shuttle: entity.Comp2);
            }
        }

        _thruster.DisableLinearThrusters(entity.Comp2);

        comp.TravelStream = _audio.Stop(comp.TravelStream);
        var audio = _audio.PlayPvs(_arrivalSound, uid);
        _audio.SetGridAudio(audio);

        if (TryComp<FTLDestinationComponent>(uid, out var dest))
        {
            dest.Enabled = true;
        }

        comp.State = FTLState.Cooldown;
        var cooldown = entity.Comp2.FTLCooldownOverride ?? (HasComp<ArrivalsShuttleComponent>(uid)
                ? ArrivalsFTLCooldown
                : FTLCooldown);
        comp.StateTime = StartEndTime.FromCurTime(_gameTiming, cooldown);
        _console.RefreshShuttleConsoles(uid);
        _mapSystem.SetPaused(mapId, false);
        Smimsh(uid, xform: xform);

        var ftlEvent = new FTLCompletedEvent(uid, _mapSystem.GetMap(mapId));
        RaiseLocalEvent(uid, ref ftlEvent, true);
    }

    private void UpdateFTLCooldown(Entity<FTLComponent, ShuttleComponent> entity)
    {
        RemCompDeferred<FTLComponent>(entity);
        _console.RefreshShuttleConsoles(entity);
    }

    private void UpdateHyperspace()
    {
        var curTime = _gameTiming.CurTime;
        var query = EntityQueryEnumerator<FTLComponent, ShuttleComponent>();

        while (query.MoveNext(out var uid, out var comp, out var shuttle))
        {
            if (curTime < comp.StateTime.End)
                continue;

            var entity = (uid, comp, shuttle);

            switch (comp.State)
            {
                // Startup time has elapsed and in hyperspace.
                case FTLState.Starting:
                    UpdateFTLStarting(entity);
                    break;
                // Arriving, play effects
                case FTLState.Travelling:
                    //DS-14 start
                    if (comp.RoundEndCreditsFlight && _roundEndCredits.KeepEvacuationInFlight)
                        break;
                    //DS-14 end
                    UpdateFTLTravelling(entity);
                    break;
                // Arrived
                case FTLState.Arriving:
                    UpdateFTLArriving(entity);
                    break;
                case FTLState.Cooldown:
                    UpdateFTLCooldown(entity);
                    break;
                default:
                    Log.Error($"Found invalid FTL state {comp.State} for {uid}");
                    RemCompDeferred<FTLComponent>(uid);
                    break;
            }
        }
    }

    private float GetSoundRange(EntityUid uid)
    {
        if (!TryComp<MapGridComponent>(uid, out var grid))
            return 4f;

        return MathF.Max(grid.LocalAABB.Width, grid.LocalAABB.Height) + 12.5f;
    }

    /// <summary>
    /// Puts everyone unbuckled on the floor, paralyzed.
    /// </summary>
    private void DoTheDinosaur(TransformComponent xform)
    {
        // Get enumeration exceptions from people dropping things if we just paralyze as we go
        var toKnock = new ValueList<EntityUid>();
        KnockOverKids(xform, ref toKnock);
        TryComp<MapGridComponent>(xform.GridUid, out var grid);

        if (TryComp<PhysicsComponent>(xform.GridUid, out var shuttleBody))
        {
            foreach (var child in toKnock)
            {
                _stuns.TryUpdateParalyzeDuration(child, _hyperspaceKnockdownTime);

                // If the guy we knocked down is on a spaced tile, throw them too
                if (grid != null)
                    TossIfSpaced((xform.GridUid.Value, grid, shuttleBody), child);
            }
        }
    }

    private void LeaveNoFTLBehind(Entity<TransformComponent> grid, Matrix3x2 oldGridMatrix, EntityUid? oldMapUid)
    {
        if (oldMapUid == null)
            return;

        _noFtls.Clear();
        var oldGridRotation = oldGridMatrix.Rotation();
        _lookup.GetGridEntities(grid.Owner, _noFtls);

        foreach (var childUid in _noFtls)
        {
            if (!_xformQuery.TryComp(childUid, out var childXform))
                continue;

            // If we're not parented directly to the grid the matrix may be wrong.
            var relative = _physics.GetRelativePhysicsTransform(childUid.Owner, (grid.Owner, grid.Comp));

            _transform.SetCoordinates(
                childUid,
                childXform,
                new EntityCoordinates(oldMapUid.Value,
                Vector2.Transform(relative.Position, oldGridMatrix)), rotation: relative.Quaternion2D.Angle + oldGridRotation);
        }
    }

    private void KnockOverKids(TransformComponent xform, ref ValueList<EntityUid> toKnock)
    {
        // Not recursive because probably not necessary? If we need it to be that's why this method is separate.
        var childEnumerator = xform.ChildEnumerator;
        while (childEnumerator.MoveNext(out var child))
        {
            if (!_buckleQuery.TryGetComponent(child, out var buckle) || buckle.Buckled)
                continue;

            toKnock.Add(child);
        }
    }

    /// <summary>
    /// Throws people who are standing on a spaced tile, tries to throw them towards a neighbouring space tile
    /// </summary>
    private void TossIfSpaced(Entity<MapGridComponent, PhysicsComponent> shuttleEntity, EntityUid tossed)
    {
        var shuttleGrid = shuttleEntity.Comp1;
        var shuttleBody = shuttleEntity.Comp2;
        if (!_xformQuery.TryGetComponent(tossed, out var childXform))
            return;

        // only toss if its on lattice/space
        var tile = _mapSystem.GetTileRef(shuttleEntity, shuttleGrid, childXform.Coordinates);

        if (!_turf.IsSpace(tile))
            return;

        var throwDirection = childXform.LocalPosition - shuttleBody.LocalCenter;

        if (throwDirection == Vector2.Zero)
            return;

        _throwing.TryThrow(tossed, throwDirection.Normalized() * 10.0f, 50.0f);
    }

    /// <summary>
    /// Tries to dock with the target grid, otherwise falls back to proximity.
    /// This bypasses FTL travel time.
    /// </summary>
    public bool TryFTLDock(
        EntityUid shuttleUid,
        ShuttleComponent component,
        EntityUid targetUid,
        string? priorityTag = null)
    {
        return TryFTLDock(shuttleUid, component, targetUid, out _, priorityTag);
    }

    /// <summary>
    /// Tries to dock with the target grid, otherwise falls back to proximity.
    /// This bypasses FTL travel time.
    /// </summary>
    public bool TryFTLDock(
        EntityUid shuttleUid,
        ShuttleComponent component,
        EntityUid targetUid,
        [NotNullWhen(true)] out DockingConfig? config,
        string? priorityTag = null)
    {
        config = null;

        if (!_xformQuery.TryGetComponent(shuttleUid, out var shuttleXform) ||
            !_xformQuery.TryGetComponent(targetUid, out var targetXform) ||
            targetXform.MapUid == null ||
            !targetXform.MapUid.Value.IsValid())
        {
            return false;
        }

        config = _dockSystem.GetDockingConfig(shuttleUid, targetUid, priorityTag);

        if (config != null)
        {
            FTLDock((shuttleUid, shuttleXform), config);
            return true;
        }

        TryFTLProximity(shuttleUid, targetUid, shuttleXform, targetXform);
        return false;
    }

    /// <summary>
    /// Forces an FTL dock.
    /// </summary>
    public void FTLDock(Entity<TransformComponent> shuttle, DockingConfig config)
    {
        // Set position
        var mapCoordinates = _transform.ToMapCoordinates(config.Coordinates);
        var mapUid = _mapSystem.GetMap(mapCoordinates.MapId);
        _transform.SetCoordinates(shuttle.Owner, shuttle.Comp, new EntityCoordinates(mapUid, mapCoordinates.Position), rotation: config.Angle + _transform.GetWorldRotation(config.Coordinates.EntityId));

        // Connect everything
        foreach (var (dockAUid, dockBUid, dockA, dockB) in config.Docks)
        {
            _dockSystem.Dock((dockAUid, dockA), (dockBUid, dockB));
        }
    }

    /// <summary>
    /// Tries to get the target position to FTL near the target coordinates.
    /// If the target coordinates have a mapgrid then will try to offset the AABB.
    /// </summary>
    /// <param name="minOffset">Min offset for the final FTL.</param>
    /// <param name="maxOffset">Max offset for the final FTL from the box we spawn.</param>
    private bool TryGetFTLProximity(
        EntityUid shuttleUid,
        EntityCoordinates targetCoordinates,
        out EntityCoordinates coordinates, out Angle angle,
        float minOffset = 0f, float maxOffset = 64f,
        TransformComponent? xform = null, TransformComponent? targetXform = null)
    {
        DebugTools.Assert(minOffset < maxOffset);
        coordinates = EntityCoordinates.Invalid;
        angle = Angle.Zero;

        if (!Resolve(targetCoordinates.EntityId, ref targetXform) ||
            targetXform.MapUid == null ||
            !targetXform.MapUid.Value.IsValid() ||
            !Resolve(shuttleUid, ref xform))
        {
            return false;
        }

        // We essentially expand the Box2 of the target area until nothing else is added then we know it's valid.
        // Can't just get an AABB of every grid as we may spawn very far away.
        var nearbyGrids = new HashSet<EntityUid>();
        var shuttleGrid = Comp<MapGridComponent>(shuttleUid);
        var shuttleAABB = shuttleGrid.LocalAABB;

        // Start with small point.
        // If our target pos is offset we mot even intersect our target's AABB so we don't include it.
        var targetLocalAABB = Box2.CenteredAround(targetCoordinates.Position, Vector2.One);

        // How much we expand the target AABB be.
        // We half it because we only need the width / height in each direction if it's placed at a particular spot.
        var expansionAmount = MathF.Max(shuttleAABB.Width / 2f, shuttleAABB.Height / 2f);

        // Expand the starter AABB so we have something to query to start with.
        var targetAABB = _transform.GetWorldMatrix(targetXform)
            .TransformBox(targetLocalAABB)
            .Enlarged(expansionAmount);

        var iteration = 0;
        var lastCount = nearbyGrids.Count;
        var mapId = targetXform.MapID;
        var grids = new List<Entity<MapGridComponent>>();

        while (iteration < FTLProximityIterations)
        {
            grids.Clear();
            // We pass in an expanded offset here so we can safely do a random offset later.
            // We don't include this in the actual targetAABB because then we would be double-expanding it.
            // Once in this loop, then again when placing the shuttle later.
            // Note that targetAABB already has expansionAmount factored in already.
            _mapSystem.FindGridsIntersecting(mapId, targetAABB.Enlarged(maxOffset), ref grids);

            foreach (var grid in grids)
            {
                if (!nearbyGrids.Add(grid))
                    continue;

                // Include the other grid's AABB (expanded by ours) as well.
                targetAABB = targetAABB.Union(
                    _transform.GetWorldMatrix(grid)
                    .TransformBox(Comp<MapGridComponent>(grid).LocalAABB.Enlarged(expansionAmount)));
            }

            // Can do proximity
            if (nearbyGrids.Count == lastCount)
            {
                break;
            }

            iteration++;
            lastCount = nearbyGrids.Count;

            // Mishap moment, dense asteroid field or whatever
            if (iteration != FTLProximityIterations)
                continue;

            var query = AllEntityQuery<MapGridComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var grid, out var gridXform))
            {
                if (gridXform.MapID != mapId)
                    continue;

                // Don't add anymore as it is irrelevant, but that doesn't mean we need to re-do existing work.
                if (nearbyGrids.Contains(uid))
                    continue;

                targetAABB = targetAABB.Union(
                    _transform.GetWorldMatrix(uid)
                    .TransformBox(grid.LocalAABB.Enlarged(expansionAmount)));
            }

            break;
        }

        if (TryComp<PhysicsComponent>(shuttleUid, out var shuttleBody))
        {
            _physics.SetLinearVelocity(shuttleUid, Vector2.Zero, body: shuttleBody);
            _physics.SetAngularVelocity(shuttleUid, 0f, body: shuttleBody);
        }

        var offset = -shuttleAABB.Center;
        var randomizePosition = nearbyGrids.Count > 1 || !HasComp<MapComponent>(targetXform.GridUid);

        // DS14-start
        var halfSize = targetAABB.Size * 0.5f;
        for (var ring = 0; ring <= FTLProximityFarRings; ring++)
        {
            var ringMaxOffset = maxOffset * MathF.Pow(FTLProximityRingGrowth, ring);
            var candidateAttempts = ring == 0
                ? (randomizePosition ? FTLProximityCandidateAttempts : 1)
                : FTLProximityFarAttempts;
        // DS14-end

            for (var attempt = 0; attempt < candidateAttempts; attempt++)
            {
                // TODO: This should prefer the position's angle instead.
                // TODO: This is pretty crude for multiple landings.
                Vector2 spawnPos;
                // DS14-start
                if (ring == 0 && !randomizePosition)
                {
                    if (shuttleBody != null)
                        (spawnPos, _) = _transform.GetWorldPositionRotation(targetXform);
                    else
                        spawnPos = _transform.GetWorldPosition(targetXform);
                }
                else
                {
                    var offsetAngle = _random.NextAngle();

                    // Our valid spawn positions are <targetAABB surface +  offset> away.
                    var direction = offsetAngle.RotateVec(new Vector2(1f, 0f));
                    var surfaceDist = float.MaxValue;

                    if (direction.X != 0f)
                        surfaceDist = MathF.Min(surfaceDist, halfSize.X / MathF.Abs(direction.X));

                    if (direction.Y != 0f)
                        surfaceDist = MathF.Min(surfaceDist, halfSize.Y / MathF.Abs(direction.Y));

                    spawnPos = targetAABB.Center + offsetAngle.RotateVec(new Vector2(_random.NextFloat(surfaceDist + minOffset, surfaceDist + ringMaxOffset), 0f));
                }
                // DS14-end

                if (!HasComp<MapComponent>(targetXform.GridUid))
                    angle = _random.NextAngle();
                else
                    angle = Angle.Zero;

                // Rotate our localcenter around so we spawn exactly where we "think" we should (center of grid on the dot).
                var transform = new Transform(spawnPos, angle);
                spawnPos = Robust.Shared.Physics.Transform.Mul(transform, offset);

                var candidateCoordinates = new EntityCoordinates(targetXform.MapUid.Value, spawnPos - offset);
                if (!IsFTLTargetCoordinatesValid(shuttleUid, candidateCoordinates, angle, shuttleGrid))
                    continue;

                coordinates = candidateCoordinates;
                return true;
            }
        }

        if (IsFTLTargetCoordinatesValid(shuttleUid, targetCoordinates, Angle.Zero, shuttleGrid))
        {
            coordinates = targetCoordinates;
            angle = Angle.Zero;
            return true;
        }

        return false;
    }

    public bool IsFTLTargetCoordinatesValid( // DS14
        EntityUid shuttleUid,
        EntityCoordinates coordinates,
        Angle angle,
        MapGridComponent? shuttleGrid = null)
    {
        if (!_gridQuery.Resolve(shuttleUid, ref shuttleGrid, false))
            return false;

        var mapCoordinates = _transform.ToMapCoordinates(coordinates);
        if (mapCoordinates.MapId == MapId.Nullspace)
            return false;

        var mapUid = _mapSystem.GetMapOrInvalid(mapCoordinates.MapId);
        if (!mapUid.IsValid())
            return false;

        var shuttleBounds = new Box2Rotated(
            shuttleGrid.LocalAABB.Enlarged(FTLPlacementMargin).Translated(mapCoordinates.Position), // DS14
            angle,
            mapCoordinates.Position);

        if (!IsInsidePlanetPlayableArea(mapUid, shuttleBounds))
            return false;

        if (IntersectsFTLExclusion(mapCoordinates.MapId, shuttleBounds))
            return false;

        if (IntersectsLavalandFTLExclusion(mapCoordinates.MapId, shuttleBounds))
            return false;

        if (IntersectsLavalandTendril(mapCoordinates.MapId, shuttleBounds))
            return false;

        _ftlCandidateGrids.Clear();
        _mapSystem.FindGridsIntersecting(mapCoordinates.MapId, shuttleBounds, ref _ftlCandidateGrids, includeMap: false);

        foreach (var grid in _ftlCandidateGrids)
        {
            if (grid.Owner == shuttleUid)
                continue;

            return false;
        }

        // DS14-start
        _ftlCandidateEnts.Clear();
        _lookup.GetLocalEntitiesIntersecting(mapUid, shuttleBounds.CalcBoundingBox(), _ftlCandidateEnts, flags: LookupFlags.Uncontained);

        foreach (var ent in _ftlCandidateEnts)
        {
            if (ent == shuttleUid)
                continue;

            if (!_xformQuery.TryComp(ent, out var entXform) || entXform.GridUid is { Valid: true })
                continue;

            if (!_physicsQuery.TryComp(ent, out var entBody) || !entBody.CanCollide)
                continue;

            if (!TryComp(ent, out FixturesComponent? entFixtures))
                continue;

            var entTransform = _physics.GetRelativePhysicsTransform((ent, entXform), mapUid);
            Box2 entAabb = default;
            var anyFixture = false;

            foreach (var fixture in entFixtures.Fixtures.Values)
            {
                if (!fixture.Hard)
                    continue;

                var fixtureAabb = fixture.Shape.ComputeAABB(entTransform, 0);
                entAabb = anyFixture ? entAabb.Union(fixtureAabb) : fixtureAabb;
                anyFixture = true;
            }

            if (!anyFixture || MathF.Max(entAabb.Width, entAabb.Height) < FTLObstructionMinSize)
                continue;

            return false;
        }
        // DS14-end

        return true;
    }

    // DS14-Start
    public bool TryGetExpeditionLandingSpot(
        EntityUid shuttleUid,
        EntityCoordinates beacon,
        Angle angle,
        out EntityCoordinates coordinates)
    {
        coordinates = beacon;

        var mapUid = beacon.EntityId;
        var mapId = _transform.GetMapId(beacon);

        if (mapId == MapId.Nullspace ||
            mapUid != _mapSystem.GetMapOrInvalid(mapId) ||
            !HasComp<SalvageExpeditionComponent>(mapUid) ||
            !_gridQuery.TryGetComponent(mapUid, out var mapGrid) ||
            !_gridQuery.TryGetComponent(shuttleUid, out var shuttleGrid))
        {
            return false;
        }

        // DS14-start
        var center = _physicsQuery.TryComp(shuttleUid, out var shuttleBody)
            ? shuttleBody.LocalCenter
            : shuttleGrid.LocalAABB.Center;
        // DS14-end

        for (var ring = 0; ring < ExpeditionLandingRings; ring++)
        {
            var radius = ExpeditionLandingMinOffset +
                         (ExpeditionLandingMaxOffset - ExpeditionLandingMinOffset) *
                         ring / (ExpeditionLandingRings - 1);

            for (var spoke = 0; spoke < ExpeditionLandingSpokes; spoke++)
            {
                var direction = Angle.FromDegrees(spoke * 360f / ExpeditionLandingSpokes);
                var position = beacon.Position + direction.RotateVec(new Vector2(radius, 0f));

                // DS14-start
                var origin = position + angle.RotateVec(-center);
                // DS14-end

                if (!IsExpeditionLandingSpotClear(mapUid, mapGrid, shuttleGrid.LocalAABB, origin, angle))
                    continue;

                // DS14-start
                if (!IsFTLTargetCoordinatesValid(shuttleUid, new EntityCoordinates(mapUid, origin), angle))
                    continue;
                // DS14-end

                coordinates = new EntityCoordinates(mapUid, position);
                return true;
            }
        }

        return false;
    }

    private bool IsExpeditionLandingSpotClear(
        EntityUid mapUid,
        MapGridComponent mapGrid,
        Box2 shuttleAabb,
        Vector2 origin,
        Angle angle)
    {
        // The map entity is its own grid on expedition maps, so map coordinates are grid coordinates.
        var bounds = new Box2Rotated(shuttleAabb.Translated(origin), angle, origin).CalcBoundingBox();

        for (var x = (int) MathF.Floor(bounds.Left); x <= MathF.Ceiling(bounds.Right); x++)
        {
            for (var y = (int) MathF.Floor(bounds.Bottom); y <= MathF.Ceiling(bounds.Top); y++)
            {
                var indices = new Vector2i(x, y);

                if (_mapSystem.TryGetTile(mapGrid, indices, out var tile) && !tile.IsEmpty)
                    return false;

                if (_mapSystem.GetAnchoredEntitiesEnumerator(mapUid, mapGrid, indices).MoveNext(out _))
                    return false;
            }
        }

        return true;
    }
    // DS14-end

    private bool IsInsidePlanetPlayableArea(EntityUid mapUid, Box2Rotated shuttleBounds)
    {
        var limit = 0f;

        if (_lavalandMapQuery.TryComp(mapUid, out var lavalandMap) &&
            _protoManager.TryIndex(lavalandMap.Planet, out var lavalandPlanet) &&
            lavalandPlanet.MapHalfSize > 0)
        {
            var edgePadding = 0f;
            if (lavalandPlanet.BoundaryEnabled)
                edgePadding += Math.Max(0, lavalandPlanet.BoundaryLavaWidth) + Math.Max(1, lavalandPlanet.BoundaryWallWidth);

            limit = lavalandPlanet.MapHalfSize - edgePadding - FTLBufferRange;
        }
        else if (_prisonMapQuery.TryComp(mapUid, out var prisonMap) &&
                 _protoManager.TryIndex(prisonMap.Planet, out var prisonPlanet) &&
                 prisonPlanet.MapHalfSize > 0)
        {
            var edgePadding = prisonPlanet.BoundaryEnabled
                ? Math.Max(1, prisonPlanet.BoundaryWallWidth)
                : 0f;

            limit = prisonPlanet.MapHalfSize - edgePadding - FTLBufferRange;
        }
        else
        {
            return true;
        }

        if (limit <= 0f)
            return false;

        var bounds = shuttleBounds.CalcBoundingBox();
        return bounds.Left >= -limit &&
               bounds.Right <= limit &&
               bounds.Bottom >= -limit &&
               bounds.Top <= limit;
    }

    private bool IntersectsFTLExclusion(MapId mapId, Box2Rotated shuttleBounds)
    {
        var bounds = shuttleBounds.CalcBoundingBox();
        var center = bounds.Center;
        var shuttleRadius = bounds.Size.Length() * 0.5f;
        var query = EntityQueryEnumerator<FTLExclusionComponent, TransformComponent>();

        while (query.MoveNext(out _, out var exclusion, out var xform))
        {
            if (!exclusion.Enabled || xform.MapID != mapId)
                continue;

            var range = exclusion.Range + shuttleRadius;
            var exclusionPosition = _transform.GetWorldPosition(xform);
            if (Vector2.DistanceSquared(center, exclusionPosition) <= range * range)
                return true;
        }

        return false;
    }

    private bool IntersectsLavalandFTLExclusion(MapId mapId, Box2Rotated shuttleBounds)
    {
        var bounds = shuttleBounds.CalcBoundingBox();
        var center = bounds.Center;
        var shuttleRadius = bounds.Size.Length() * 0.5f;
        var query = EntityQueryEnumerator<LavalandFtlExclusionComponent, TransformComponent>();

        while (query.MoveNext(out _, out var exclusion, out var xform))
        {
            if (!exclusion.Enabled || xform.MapID != mapId)
                continue;

            var range = exclusion.Range + shuttleRadius;
            var exclusionPosition = _transform.GetWorldPosition(xform);
            if (Vector2.DistanceSquared(center, exclusionPosition) <= range * range)
                return true;
        }

        return false;
    }

    private bool IntersectsLavalandTendril(MapId mapId, Box2Rotated shuttleBounds)
    {
        var bounds = shuttleBounds.CalcBoundingBox();
        var center = bounds.Center;
        var shuttleRadius = bounds.Size.Length() * 0.5f;
        var query = EntityQueryEnumerator<LavalandNecropolisTendrilComponent, TransformComponent>();

        while (query.MoveNext(out _, out var tendril, out var xform))
        {
            if (tendril.Destroyed || xform.MapID != mapId)
                continue;

            var range = LavalandTendrilFTLExclusionRange + shuttleRadius;
            var tendrilPosition = _transform.GetWorldPosition(xform);
            if (Vector2.DistanceSquared(center, tendrilPosition) <= range * range)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Tries to arrive nearby without overlapping with other grids.
    /// </summary>
    public bool TryFTLProximity(EntityUid shuttleUid, EntityUid targetUid, TransformComponent? xform = null, TransformComponent? targetXform = null)
    {
        if (!Resolve(targetUid, ref targetXform) ||
            targetXform.MapUid == null ||
            !targetXform.MapUid.Value.IsValid() ||
            !Resolve(shuttleUid, ref xform))
        {
            return false;
        }

        if (!TryGetFTLProximity(shuttleUid, new EntityCoordinates(targetUid, Vector2.Zero), out var coords, out var angle, xform: xform, targetXform: targetXform))
            return false;

        _transform.SetCoordinates(shuttleUid, xform, coords, rotation: angle);
        return true;
    }

    /// <summary>
    /// Tries to FTL to the target coordinates; will move nearby if not possible.
    /// </summary>
    public bool TryFTLProximity(Entity<TransformComponent?> shuttle, EntityCoordinates targetCoordinates)
    {
        if (!Resolve(shuttle.Owner, ref shuttle.Comp) ||
            _transform.GetMap(targetCoordinates)?.IsValid() != true)
        {
            return false;
        }

        if (!TryGetFTLProximity(shuttle, targetCoordinates, out var coords, out var angle))
            return false;

        _transform.SetCoordinates(shuttle, shuttle.Comp, coords, rotation: angle);
        return true;
    }

    // DS14-start
    internal bool FTLEmptySpaceFallback(EntityUid shuttle, EntityUid targetUid)
    {
        if (!TryComp(targetUid, out TransformComponent? targetXform) ||
            targetXform.MapUid == null ||
            !targetXform.MapUid.Value.IsValid())
        {
            return false;
        }

        return FTLEmptySpaceFallback(shuttle, targetXform.MapUid.Value, _transform.GetWorldPosition(targetXform));
    }

    internal bool FTLEmptySpaceFallback(EntityUid shuttle, EntityUid mapUid, Vector2 origin)
    {
        if (!mapUid.IsValid())
            return false;

        Log.Warning($"Failed to place {ToPrettyString(shuttle)} near {ToPrettyString(mapUid)}; dumping it far out in empty space");

        var shuttleXform = _xformQuery.GetComponent(shuttle);

        for (var attempt = 0; attempt < FTLEmptySpaceFallbackAttempts; attempt++)
        {
            var extraDistance = attempt * 250f;
            var farCoords = new EntityCoordinates(
                mapUid,
                origin + _random.NextAngle().RotateVec(new Vector2(
                    _random.NextFloat(FTLEmptySpaceFallbackMinDistance + extraDistance,
                        FTLEmptySpaceFallbackMaxDistance + extraDistance), 0f)));

            if (TryFTLProximity((shuttle, shuttleXform), farCoords))
                return true;

            if (!IsFTLTargetCoordinatesValid(shuttle, farCoords, Angle.Zero))
                continue;

            _transform.SetCoordinates(shuttle, shuttleXform, farCoords, rotation: Angle.Zero);
            return true;
        }

        return false;
    }
    // DS14-end

    /// <summary>
    /// Flattens / deletes everything under the grid upon FTL.
    /// </summary>
    private void Smimsh(EntityUid uid, FixturesComponent? manager = null, MapGridComponent? grid = null, TransformComponent? xform = null)
    {
        if (!Resolve(uid, ref manager, ref grid, ref xform) || xform.MapUid == null)
            return;

        if (!TryComp(xform.MapUid, out BroadphaseComponent? lookup))
            return;

        // Flatten anything not parented to a grid.
        var transform = _physics.GetRelativePhysicsTransform((uid, xform), xform.MapUid.Value);
        var aabbs = new List<Box2>(manager.Fixtures.Count);
        var tileSet = new List<(Vector2i, Tile)>();
        // DS14-start
        var clearLandingArea = HasComp<SalvageExpeditionComponent>(xform.MapUid.Value);
        HashSet<EntityUid>? landingFootprint = clearLandingArea ? new() : null;
        // DS14-end

        foreach (var fixture in manager.Fixtures.Values)
        {
            if (!fixture.Hard)
                continue;

            var aabb = fixture.Shape.ComputeAABB(transform, 0);

            // Shift it slightly
            // Create a small border around it.
            // aabb = aabb.Enlarged(0.2f); // DS14: leave room to exit the expedition shuttle.
            aabb = aabb.Enlarged(clearLandingArea ? 1f : 0.2f); // DS14
            aabbs.Add(aabb);

            // Handle clearing biome stuff as relevant.
            tileSet.Clear();
            _biomes.ReserveTiles(xform.MapUid.Value, aabb, tileSet);
            _lookupEnts.Clear();
            _immuneEnts.Clear();
            // TODO: Ideally we'd query first BEFORE moving grid but needs adjustments above.
            // DS14-start
            if (landingFootprint != null)
            {
                landingFootprint.Clear();
                _lookup.GetLocalEntitiesIntersecting(xform.MapUid.Value, fixture.Shape, transform, landingFootprint, flags: LookupFlags.Uncontained, lookup: lookup);
                _lookup.GetLocalEntitiesIntersecting(xform.MapUid.Value, aabb, _lookupEnts, flags: LookupFlags.Uncontained);
            }
            else
            // DS14-end
                _lookup.GetLocalEntitiesIntersecting(xform.MapUid.Value, fixture.Shape, transform, _lookupEnts, flags: LookupFlags.Uncontained, lookup: lookup);

            foreach (var ent in _lookupEnts)
            {
                if (ent == uid || _immuneEnts.Contains(ent))
                {
                    continue;
                }

                // DS14-start
                // The map itself may be a planetary grid; only entities on separate grids are protected.
                if (!_xformQuery.TryComp(ent, out var childXform) ||
                    childXform.GridUid is { Valid: true } childGrid && childGrid != xform.MapUid.Value)
                {
                    continue;
                }
                // DS14-end

                // If it has the FTLSmashImmuneComponent ignore it.
                if (_immuneQuery.HasComponent(ent))
                {
                    continue;
                }

                if (_bodyQuery.TryGetComponent(ent, out var mob))
                {
                    // DS14-start: the exit clearance must not crush bystanders outside the shuttle.
                    if (landingFootprint != null && !landingFootprint.Contains(ent))
                        continue;
                    // DS14-end

                    _logger.Add(LogType.Gib, LogImpact.Extreme, $"{ToPrettyString(ent):player} got gibbed by the shuttle" +
                                                                $" {ToPrettyString(uid)} arriving from FTL at {xform.Coordinates:coordinates}");
                    var gibs = _gibbing.Gib(ent);
                    _immuneEnts.UnionWith(gibs);
                    continue;
                }

                QueueDel(ent);
            }
        }

        var ev = new ShuttleFlattenEvent(xform.MapUid.Value, aabbs);
        RaiseLocalEvent(ref ev);
    }
}
