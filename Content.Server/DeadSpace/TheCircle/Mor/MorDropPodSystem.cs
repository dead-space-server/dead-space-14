// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.DeadSpace.Necromorphs.Unitology;
using Content.Server.Explosion.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Shared.Actions;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Announcements;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.DeadSpace.TheCircle.Mor;
using Content.Shared.Examine;
using Content.Shared.Eye;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Station.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.TheCircle.Mor;

public sealed partial class MorDropPodSystem : EntitySystem
{
    private static readonly EntProtoId PodPrototype = "StructureMorDropPod";

    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TurfSystem _turf = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MorDropPodComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<MorDropPodComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MorDropPodComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MorDropPodComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<MorDropPodComponent, ContainerIsInsertingAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<MorDropPodComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<MorDropPodComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<MorDropPodComponent, MorDropPodLandActionEvent>(OnLand);
        SubscribeLocalEvent<MorDropPodComponent, MorDropPodLeaveActionEvent>(OnLeave);

        SubscribeLocalEvent<MorDropPodEyeComponent, MoveEvent>(OnEyeMoved);
        SubscribeLocalEvent<MorComponent, GetVisMaskEvent>(OnGetVisMask);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MorDropPodComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.StateEnds)
                continue;

            switch (comp.State)
            {
                case MorDropPodState.Flying:
                    StartFall((uid, comp));
                    break;
                case MorDropPodState.Falling:
                    Land((uid, comp));
                    break;
                case MorDropPodState.Landed:
                    SetState((uid, comp), MorDropPodState.Empty);
                    _container.EmptyContainer(GetContainer(uid), true);
                    break;
            }
        }
    }

    private void OnInit(Entity<MorDropPodComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<ContainerSlot>(ent, MorDropPodComponent.ContainerId);
    }

    private void OnShutdown(Entity<MorDropPodComponent> ent, ref ComponentShutdown args)
    {
        if (_container.TryGetContainer(ent, MorDropPodComponent.ContainerId, out var container) &&
            container.ContainedEntities.Count > 0)
        {
            StopAiming(ent, container.ContainedEntities[0]);
        }
    }

    #region Getting in and out

    private void OnExamined(Entity<MorDropPodComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.State != MorDropPodState.Open)
            return;

        var left = TimeLeft(ent);
        args.PushMarkup(left > TimeSpan.Zero
            ? Loc.GetString("mor-drop-pod-examine-waiting", ("time", left.ToString(@"mm\:ss")))
            : Loc.GetString("mor-drop-pod-examine-ready"));
    }

    private void OnActivate(Entity<MorDropPodComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || ent.Comp.State is not (MorDropPodState.Open or MorDropPodState.Empty))
            return;

        args.Handled = true;

        string? refusal = null;
        if (ent.Comp.State == MorDropPodState.Empty)
            refusal = Loc.GetString("mor-drop-pod-used");
        else if (!HasComp<MorComponent>(args.User))
            refusal = Loc.GetString("mor-drop-pod-too-small");
        else if (TimeLeft(ent) is var left && left > TimeSpan.Zero)
            refusal = Loc.GetString("mor-drop-pod-too-early", ("time", left.ToString(@"mm\:ss")));
        else if (!TryGetTarget(out _, out _))
            refusal = Loc.GetString("mor-drop-pod-no-station");

        if (refusal != null)
        {
            _popup.PopupEntity(refusal, ent, args.User);
            return;
        }

        _container.Insert(args.User, GetContainer(ent));
    }

    private void OnInsertAttempt(Entity<MorDropPodComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID == MorDropPodComponent.ContainerId &&
            (ent.Comp.State != MorDropPodState.Open || !HasComp<MorComponent>(args.EntityUid) || TimeLeft(ent) > TimeSpan.Zero))
        {
            args.Cancel();
        }
    }

    private void OnInserted(Entity<MorDropPodComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != MorDropPodComponent.ContainerId)
            return;

        SetState(ent, MorDropPodState.Closed);

        var mor = args.Entity;
        _actions.AddAction(mor, ref ent.Comp.LandActionEntity, ent.Comp.LandAction, ent);
        _actions.AddAction(mor, ref ent.Comp.LeaveActionEntity, ent.Comp.LeaveAction, ent);

        if (!TryGetTarget(out _, out var grid))
            return;

        var eye = Spawn(ent.Comp.Eye, new EntityCoordinates(grid.Value, grid.Value.Comp.LocalAABB.Center));
        var eyeComp = EnsureComp<MorDropPodEyeComponent>(eye);
        eyeComp.Grid = grid.Value;
        eyeComp.Margin = ent.Comp.EyeMargin;
        ent.Comp.EyeEntity = eye;

        _eye.SetTarget(mor, eye);
        _eye.SetDrawFov(mor, false);
        _eye.RefreshVisibilityMask(mor);
        _mover.SetRelay(mor, eye);
    }

    private void OnRemoved(Entity<MorDropPodComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != MorDropPodComponent.ContainerId)
            return;

        StopAiming(ent, args.Entity);

        if (ent.Comp.State == MorDropPodState.Closed)
            SetState(ent, MorDropPodState.Open);
    }

    private void OnLeave(Entity<MorDropPodComponent> ent, ref MorDropPodLeaveActionEvent args)
    {
        if (args.Handled || !IsAiming(ent, args.Performer))
            return;

        args.Handled = true;
        _container.EmptyContainer(GetContainer(ent), true);
    }

    /// <summary>Gives the Mor its own eyes back. Safe to call twice.</summary>
    private void StopAiming(Entity<MorDropPodComponent> ent, EntityUid mor)
    {
        _actions.RemoveAction(ent.Comp.LandActionEntity);
        _actions.RemoveAction(ent.Comp.LeaveActionEntity);

        if (ent.Comp.EyeEntity != null && !TerminatingOrDeleted(mor))
        {
            RemComp<RelayInputMoverComponent>(mor);
            _eye.SetTarget(mor, null);
            _eye.SetDrawFov(mor, true);
            _eye.RefreshVisibilityMask(mor);
        }

        QueueDel(ent.Comp.EyeEntity);
        ent.Comp.EyeEntity = null;
    }

    #endregion

    #region Choosing the spot

    private void OnGetVisMask(Entity<MorComponent> ent, ref GetVisMaskEvent args)
    {
        if (TryComp<EyeComponent>(ent, out var eye) && HasComp<MorDropPodEyeComponent>(eye.Target))
            args.VisibilityMask |= (int) VisibilityFlags.MorDropPod;
    }

    private void OnEyeMoved(Entity<MorDropPodEyeComponent> ent, ref MoveEvent args)
    {
        if (ent.Comp.Reverting || TerminatingOrDeleted(ent) || !TryComp<MapGridComponent>(ent.Comp.Grid, out var grid))
            return;

        var position = _transform.ToMapCoordinates(args.NewPosition);
        if (position.MapId == Transform(ent.Comp.Grid).MapID &&
            grid.LocalAABB.Enlarged(ent.Comp.Margin)
                .Contains(Vector2.Transform(position.Position, _transform.GetInvWorldMatrix(ent.Comp.Grid))))
        {
            return;
        }

        ent.Comp.Reverting = true;
        _transform.SetCoordinates(ent.Owner, args.OldPosition);
        ent.Comp.Reverting = false;
    }

    private void OnLand(Entity<MorDropPodComponent> ent, ref MorDropPodLandActionEvent args)
    {
        if (args.Handled || !IsAiming(ent, args.Performer))
            return;

        args.Handled = true;

        if (!TryGetTarget(out var station, out _) ||
            ent.Comp.EyeEntity is not { } eye ||
            !TryGetLandingTile(station.Value, eye, out var tile))
        {
            _popup.PopupEntity(Loc.GetString("mor-drop-pod-bad-spot"), args.Performer, args.Performer, PopupType.MediumCaution);
            return;
        }

        Launch(ent, args.Performer, station.Value, tile.Value);
    }

    private bool TryGetLandingTile(EntityUid station, EntityUid eye, [NotNullWhen(true)] out TileRef? tile)
    {
        return _turf.TryGetTileRef(Transform(eye).Coordinates, out tile) &&
               !tile.Value.Tile.IsEmpty &&
               !_turf.IsSpace(tile.Value) &&
               _station.GetOwningStation(tile.Value.GridUid) == station &&
               !_turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask);
    }

    #endregion

    #region Flight

    private void Launch(Entity<MorDropPodComponent> ent, EntityUid mor, EntityUid station, TileRef tile)
    {
        var comp = ent.Comp;
        StopAiming(ent, mor);

        SetState(ent, MorDropPodState.Flying);
        comp.StateEnds = _timing.CurTime + comp.FlightTime - comp.FallTime;

        var spot = _turf.GetTileCenter(tile);
        _physics.SetCanCollide(ent, false);
        _transform.SetCoordinates(ent.Owner, spot);
        Spawn(comp.Mark, spot);

        Announce(comp, station);
        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(mor):player} launched {ToPrettyString(ent)} at {spot} on {ToPrettyString(station)}");
    }

    private void Announce(MorDropPodComponent comp, EntityUid station)
    {
        if (TryComp<StationDataComponent>(station, out var data))
            Announce(comp, _station.GetInStation(data));
    }

    /// <summary>The announcement of a falling pod without the pod, for the admin command.</summary>
    /// <param name="only">Who gets it. Everyone on the target station, if null.</param>
    /// <returns>False if there is no station to announce to.</returns>
    public bool TestAnnouncement(ICommonSession? only)
    {
        if (!_prototypes.Index(PodPrototype).TryComp<MorDropPodComponent>(out var comp, EntityManager.ComponentFactory))
            return false;

        if (only != null)
        {
            Announce(comp, Filter.SinglePlayer(only));
            return true;
        }

        if (!TryGetTarget(out var station, out _))
            return false;

        Announce(comp, station.Value);
        return true;
    }

    private void Announce(MorDropPodComponent comp, Filter filter)
    {
        var sender = Loc.GetString("chat-manager-sender-announcement");
        var text = Loc.GetString(comp.FalseAnnouncement);

        _chat.DispatchFilteredAnnouncement(filter, text, sender: sender, announcementSound: comp.AnnouncementSound, colorOverride: Color.Red);
        RaiseNetworkEvent(
            new GlitchedAnnouncementEvent(sender, text, Loc.GetString(comp.Announcement), comp.GlitchDelay, comp.GlitchDuration),
            filter);
    }

    private void StartFall(Entity<MorDropPodComponent> ent)
    {
        SetState(ent, MorDropPodState.Falling);
        ent.Comp.StateEnds = _timing.CurTime + ent.Comp.FallTime;

        var drop = EnsureComp<LavalandSkyDropComponent>(ent);
        drop.Start = _timing.CurTime;
        drop.Duration = (float) ent.Comp.FallTime.TotalSeconds;
        drop.Height = ent.Comp.FallHeight;
        drop.Slant = ent.Comp.FallSlant;
        Dirty(ent, drop);
    }

    private void Land(Entity<MorDropPodComponent> ent)
    {
        var comp = ent.Comp;
        SetState(ent, MorDropPodState.Landed);
        comp.StateEnds = _timing.CurTime + comp.ExitDelay;

        RemComp<LavalandSkyDropComponent>(ent);
        _transform.AnchorEntity(ent.Owner);
        _physics.SetCanCollide(ent, true);

        // The floor stays whole: it does not break tiles.
        _explosion.QueueExplosion(_transform.GetMapCoordinates(ent.Owner), comp.Explosion, comp.ExplosionTotal, comp.ExplosionSlope,
            comp.ExplosionMax, ent.Owner, tileBreakScale: 0f, maxTileBreak: 0, canCreateVacuum: false);
    }

    #endregion

    private void SetState(Entity<MorDropPodComponent> ent, MorDropPodState state)
    {
        ent.Comp.State = state;
        _appearance.SetData(ent, MorDropPodVisuals.State, state);
    }

    private BaseContainer GetContainer(EntityUid pod)
    {
        return _container.GetContainer(pod, MorDropPodComponent.ContainerId);
    }

    private bool IsAiming(Entity<MorDropPodComponent> ent, EntityUid user)
    {
        return ent.Comp.State == MorDropPodState.Closed && GetContainer(ent).Contains(user);
    }

    private TimeSpan TimeLeft(Entity<MorDropPodComponent> ent)
    {
        return ent.Comp.Delay - _ticker.RoundDuration();
    }

    /// <summary>The station the Circle came for, or any main station if there is no such rule.</summary>
    private bool TryGetTarget([NotNullWhen(true)] out EntityUid? station, [NotNullWhen(true)] out Entity<MapGridComponent>? grid)
    {
        station = null;
        grid = null;

        var rules = EntityQueryEnumerator<CircleOpsRuleComponent>();
        while (rules.MoveNext(out var rule))
        {
            if (rule.TargetStation is { } target && !TerminatingOrDeleted(target))
                station = target;
        }

        if (station == null)
        {
            var stations = EntityQueryEnumerator<StationEventEligibleComponent>();
            if (stations.MoveNext(out var uid, out _))
                station = uid;
        }

        if (station == null ||
            _station.GetLargestGrid(station.Value) is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var gridComp))
        {
            return false;
        }

        grid = (gridUid, gridComp);
        return true;
    }
}
