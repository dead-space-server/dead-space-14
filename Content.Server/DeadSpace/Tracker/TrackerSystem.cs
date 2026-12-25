using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.DeviceNetwork.Systems;
using Robust.Server.GameObjects;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork;
using Content.Shared.Medical.SuitSensor;
using Content.Shared.Verbs;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Tracker;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Clothing.Components;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Timing;
namespace Content.Server.DeadSpace.Tracker;

public sealed partial class TrackerSystem : EntitySystem
{
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private DeviceNetworkSystem _deviceNetworkSystem = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;

    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _uiSystem = default!;

    [Dependency] private InventorySystem _inventorySystem = default!;

    private const byte TrackerNameLimit = 10;

    private const float UpdateRate = 3f;
    private float _updateDiff;
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TrackerComponent, AfterInteractEvent>(OnTrackerAfterInteract);
        SubscribeLocalEvent<TrackerComponent, ExaminedEvent>(OnExamine);

        SubscribeLocalEvent<TrackerComponent, BoundUIOpenedEvent>(OnUIOpened);
        SubscribeLocalEvent<TrackerComponent, TrackerSetupSetName>(OnSetName);
        SubscribeLocalEvent<TrackerComponent, GetVerbsEvent<Verb>>(OnGetVerb);
    }
    private void OnTrackerAfterInteract(EntityUid uid, TrackerComponent component, AfterInteractEvent args)
    {
        if (args.Target == null || !args.CanReach || args.Handled)
            return;

        var target = args.Target.Value;
        if (!CheckTarget(target, component.Whitelist, component.Blacklist))
            return;

        TryAttachedTracker(uid, component, target, args.User);
    }

    public void TryAttachedTracker(EntityUid uid, TrackerComponent comp, EntityUid target, EntityUid user)
    {
        if (!CheckTarget(target, comp.Whitelist, comp.Blacklist))
            return;

        EntityUid? clothes = null;

        if (HasComp<ClothingComponent>(target))
        {
            clothes = target;
        }

        if (clothes == null && !_inventorySystem.TryGetSlotEntity(target, comp.TargetSlotId, out clothes))
        {
            _popup.PopupEntity(Loc.GetString("tracker-attach-failed-clothes"), target, user);
            return;
        }

        var trackerComp = EnsureComp<TrackerAttachedComponent>(clothes.Value);
        var trackerContainer = trackerComp.TrackerContainer;

        if (trackerContainer.Count != 0)
        {
            _popup.PopupEntity(Loc.GetString("tracker-attach-failed"), target, user);
            return;
        }

        if (!_container.CanInsert(uid, trackerContainer))
            return;

        _container.Insert(uid, trackerContainer);

        _popup.PopupEntity(Loc.GetString("tracker-attached"), target, user);

        _adminLogger.Add(LogType.Action,
            $"{ToPrettyString(user):entity} attached tracker:{ToPrettyString(uid):entity}" +
            $" on {ToPrettyString(target):entity}.");
    }

    private void OnUIOpened(EntityUid uid, TrackerComponent component, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(TrackerNameSetupUIKey.Key))
            return;

        UpdateSetupInterface(uid, component);
    }
    private void OnSetName(Entity<TrackerComponent> ent, ref TrackerSetupSetName args)
    {
        if (string.IsNullOrEmpty(args.Name)
        || args.Name.Length > TrackerNameLimit
        )
        {
            return;
        }

        ent.Comp.Name = args.Name;
        ent.Comp.NameSet = true;
        UpdateSetupInterface(ent, ent.Comp);
    }

    private void OnExamine(EntityUid uid, TrackerComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;
        var device = EnsureComp<DeviceNetworkComponent>(uid);
        bool connected = _deviceNetworkSystem.IsAddressPresent(device.DeviceNetId, component.ConnectedServer);

        args.PushMarkup(Loc.GetString(connected ? "tracker-examine-connected" : "tracker-examine-not-connected"), 1);
    }
    private void UpdateSetupInterface(EntityUid uid, TrackerComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (component.NameSet)
        {
            _uiSystem.CloseUi(uid, TrackerNameSetupUIKey.Key);
            return;
        }

        if (!_uiSystem.IsUiOpen(uid, TrackerNameSetupUIKey.Key))
            return;

        _uiSystem.SetUiState(uid, TrackerNameSetupUIKey.Key,
            new TrackerNameSetupState(component.Name));
    }

    private void OnGetVerb(EntityUid uid, TrackerComponent component, GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess ||
            !args.CanInteract ||
            !args.CanComplexInteract)
        {
            return;
        }

        if (component.NameSet)
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("tracker-verb-rename"),
            Impact = LogImpact.Low,
            DoContactInteraction = false,
            CloseMenu = true,
            Act = () => OpenSetupInterface(uid, args.User, component),
        });
    }

    private void OpenSetupInterface(EntityUid uid, EntityUid player, TrackerComponent? comp = null)
    {
        if (!Resolve(uid, ref comp))
            return;

        if (!_uiSystem.TryOpenUi(uid, TrackerNameSetupUIKey.Key, player))
            return;

        UpdateSetupInterface(uid, comp);
    }

    private bool CheckTarget(EntityUid target, EntityWhitelist? whitelist, EntityWhitelist? blacklist)
    {
        return _whitelistSystem.IsWhitelistPassOrNull(whitelist, target) &&
            _whitelistSystem.IsWhitelistFailOrNull(blacklist, target);
    }
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _updateDiff += frameTime;
        if (_updateDiff < UpdateRate)
            return;
        _updateDiff -= UpdateRate;

        var curTime = _gameTiming.CurTime;
        var trackers = EntityQueryEnumerator<TrackerComponent, DeviceNetworkComponent>();

        while (trackers.MoveNext(out var uid, out var tracker, out var device))
        {
            if (device.TransmitFrequency is null)
                continue;


            if (curTime < tracker.NextUpdate)
                continue;

            if (tracker.ConnectedServer == null)
                continue;
            if (!_deviceNetworkSystem.IsAddressPresent(device.DeviceNetId, tracker.ConnectedServer))
                continue;

            var payload = TrackerToPacket(uid);
            if (payload == null)
                continue;

            tracker.NextUpdate = curTime + tracker.UpdateRate;
            _deviceNetworkSystem.QueuePacket(uid, tracker.ConnectedServer, payload, device: device);
        }
    }

    public NetworkPayload? TrackerToPacket(Entity<TrackerComponent?, TransformComponent?> ent)
    {

        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, false))
            return null;

        var tracker = ent.Comp1;
        var transform = ent.Comp2;
        EntityCoordinates coordinates;
        var xformQuery = GetEntityQuery<TransformComponent>();

        if (transform.GridUid != null)
        {
            coordinates = new EntityCoordinates(transform.GridUid.Value,
                Vector2.Transform(_transform.GetWorldPosition(transform, xformQuery),
                    _transform.GetInvWorldMatrix(xformQuery.GetComponent(transform.GridUid.Value), xformQuery)));
        }
        else if (transform.MapUid != null)
        {
            coordinates = new EntityCoordinates(transform.MapUid.Value,
                _transform.GetWorldPosition(transform, xformQuery));
        }
        else
        {
            coordinates = EntityCoordinates.Invalid;
        }

        var payload = new NetworkPayload()
        {
            [DeviceNetworkConstants.Command] = DeviceNetworkConstants.CmdUpdatedState,
            [SuitSensorConstants.NET_NAME] = tracker.Name,
            [SuitSensorConstants.NET_COORDINATES] = GetNetCoordinates(coordinates),
            [SuitSensorConstants.NET_SUIT_SENSOR_UID] = GetNetEntity(ent)
        };

        return payload;
    }
}
