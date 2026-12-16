using System.Linq;
using Robust.Server.GameObjects;
using Content.Shared.Database;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.Medical.SuitSensor;
using Content.Shared.Pinpointer;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.PowerCell;
using Content.Shared.Verbs;
using Content.Shared.DeadSpace.Tracker;
using Content.Shared.DeviceNetwork.Components;
using Robust.Shared.Map;
using Robust.Shared.Timing;
namespace Content.Server.DeadSpace.Tracker.TrackerMonitoring;

public sealed partial class TrackerMonitoringSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private PowerCellSystem _cell = default!;
    [Dependency] private UserInterfaceSystem _uiSystem = default!;
    [Dependency] private IGameTiming _gameTiming = default!;

    private const float UpdateRate = 3f;

    private float _updateDiff;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TrackerMonitoringComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<TrackerMonitoringComponent, DeviceNetworkPacketEvent>(OnPacketReceived);
        SubscribeLocalEvent<TrackerMonitoringComponent, BoundUIOpenedEvent>(OnUIOpened);
        SubscribeLocalEvent<TrackerMonitoringComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<TrackerMonitoringComponent, GetVerbsEvent<InteractionVerb>>(AddInteractionVerbsVerbs);
    }

    private void AddInteractionVerbsVerbs(Entity<TrackerMonitoringComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (args.Using == null || args.Hands == null || !args.CanAccess || !args.CanInteract)
            return;

        if (!HasComp<TrackerComponent>(args.Using))
            return;

        if (!HasComp<DeviceNetworkComponent>(ent))
            return;

        var user = args.User;
        var item = args.Using;
        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("trackermonitor-verb-link"),
            Impact = LogImpact.Low,
            DoContactInteraction = false,
            CloseMenu = true,
            Act = () =>
            {
                LinkTracker(ent, item.Value, user);
            }
        });
    }

    public void OnInteractUsing(Entity<TrackerMonitoringComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<TrackerComponent>(args.Used))
            return;

        LinkTracker(ent, args.Used, args.User);
        args.Handled = true;
    }
    private void LinkTracker(EntityUid ent, EntityUid item, EntityUid user)
    {
        if (!TryComp<TrackerComponent>(item, out var trackerComponent))
            return;

        if (!TryComp<DeviceNetworkComponent>(ent, out var comp))
            return;

        _popup.PopupEntity(Loc.GetString("tracker-linked"), ent, user);
        trackerComponent.ConnectedServer = comp.Address;
    }

    private void OnRemove(EntityUid uid, TrackerMonitoringComponent component, ComponentRemove args)
    {
        component.ConnectedTrackers.Clear();
    }


    private void OnPacketReceived(EntityUid uid, TrackerMonitoringComponent component, DeviceNetworkPacketEvent args)
    {

        var payload = args.Data;

        if (!payload.TryGetValue(DeviceNetworkConstants.Command, out string? command))
            return;

        if (command != DeviceNetworkConstants.CmdUpdatedState)
            return;

        if (!payload.TryGetValue(SuitSensorConstants.NET_NAME, out string? trackerName))
            return;

        if (!payload.TryGetValue(SuitSensorConstants.NET_SUIT_SENSOR_UID, out NetEntity entity))
            return;


        var trackerStatus = new TrackerStatus(entity, trackerName);

        if (payload.TryGetValue(SuitSensorConstants.NET_COORDINATES, out NetCoordinates? coordinates))
        {
            trackerStatus.Coordinates = coordinates;
        }

        trackerStatus.Timestamp = _gameTiming.CurTime;
        component.ConnectedTrackers[args.SenderAddress] = trackerStatus;
        trackerStatus.NeedPing = true;
        UpdateUserInterface(uid, component);
    }

    private void OnUIOpened(EntityUid uid, TrackerMonitoringComponent component, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(TrackerMonitoringUIKey.Key))
            return;

        if (!_cell.TryUseActivatableCharge(uid))
            return;

        UpdateUserInterface(uid, component);
    }

    private void UpdateUserInterface(EntityUid uid, TrackerMonitoringComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (!_uiSystem.IsUiOpen(uid, TrackerMonitoringUIKey.Key))
            return;

        var xform = Transform(uid);

        if (xform.GridUid != null)
            EnsureComp<NavMapComponent>(xform.GridUid.Value);

        List<TrackerStatus> allSensors = component.ConnectedTrackers.Values.ToList();
        _uiSystem.SetUiState(uid, TrackerMonitoringUIKey.Key,
            new TrackerMonitoringState(allSensors));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _updateDiff += frameTime;
        if (_updateDiff < UpdateRate)
            return;
        _updateDiff -= UpdateRate;

        var servers = EntityQueryEnumerator<TrackerMonitoringComponent>();

        while (servers.MoveNext(out var id, out var monitor))
        {
            UpdateTimeout(id);
        }
    }

    private void UpdateTimeout(EntityUid uid, TrackerMonitoringComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        foreach (var (address, tracker) in component.ConnectedTrackers)
        {
            var dif = _gameTiming.CurTime - tracker.Timestamp;
            if (dif.Seconds > component.TrackerTimeout)
                component.ConnectedTrackers.Remove(address);
        }
    }

}
