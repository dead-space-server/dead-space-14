using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Pinpointer;
using Content.Server.Power.EntitySystems;
using Content.Server.Construction;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Destructible;
using Content.Shared.Interaction;
using Content.Shared.Doors;
using Content.Shared.Database;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Verbs;
using Content.Shared.Popups;
using Content.Shared.Examine;
using Content.Shared.Whitelist;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using Robust.Shared.Utility;


namespace Content.Server.DeadSpace.DoorAlarm;

public sealed partial class DoorAlarmSystem : EntitySystem
{
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;
    [Dependency] private IdExaminableSystem _idExaminableSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DoorAlarmComponent, AfterInteractEvent>(OnDoorAlarmAfterInteract);

        SubscribeLocalEvent<DoorAlarmAttachedComponent, ComponentInit>(OnDoorAlarmAttachedInit);
        SubscribeLocalEvent<DoorAlarmAttachedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<DoorAlarmAttachedComponent, DestructionEventArgs>(OnDestroy);
        SubscribeLocalEvent<DoorAlarmAttachedComponent, ConstructionChangeEntityEvent>(OnConstructionDeconstructed);

        SubscribeLocalEvent<DoorAlarmAttachedComponent, DoorOpenedEvent>(TryActivateDoorAlarm);
        SubscribeLocalEvent<DoorAlarmAttachedComponent, GetVerbsEvent<Verb>>(OnGetVerb);
        SubscribeLocalEvent<DoorAlarmAttachedComponent, ExaminedEvent>(OnExamine);
    }

    private void OnDoorAlarmAfterInteract(EntityUid uid, DoorAlarmComponent component, AfterInteractEvent args)
    {
        if (args.Target == null || !args.CanReach || args.Handled)
            return;

        var target = args.Target.Value;
        if (!CheckTarget(target, component.Whitelist, component.Blacklist))
            return;

        TryAttachDoorAlarm(uid, component, target, args.User);
    }

    public void TryActivateDoorAlarm(Entity<DoorAlarmAttachedComponent> ent, ref DoorOpenedEvent args)
    {
        if (ent.Comp.Settings == null || ent.Comp.DoorAlarmContainer.Count == 0)
            return;

        if (ent.Comp.ReInstallNeeded)
            return;

        var curTime = _timing.CurTime;
        if (ent.Comp.NextNotification > curTime)
            return;

        ent.Comp.NextNotification = curTime + ent.Comp.Settings.NotificationInterval;

        var locationInfo = FormattedMessage.RemoveMarkupOrThrow(_navMap.GetNearestBeaconString(ent.Owner));

        string? user = GetNameAndJob(ent, args.User);

        var message = user == null ?
        Loc.GetString("dooralarm-notification-triggered-without-user", ("door", ent.Owner), ("position", locationInfo)) :
        Loc.GetString("dooralarm-notification-triggered", ("door", ent.Owner), ("position", locationInfo), ("user", user));

        _radio.SendRadioMessage(ent.Comp.DoorAlarmContainer.ContainedEntities.First(), message, ent.Comp.Settings.RadioChannel, ent.Owner);
    }

    private string? GetNameAndJob(EntityUid ent, EntityUid? userUid)
    {
        string? user = null;

        if (userUid == null)
            return null;

        if (this.IsPowered(ent, EntityManager))
        {
            user = _idExaminableSystem.GetInfo(userUid.Value);

            //Если в дверь была брошена Id карта берем по компоненту
            if (user == null && TryComp<IdCardComponent>(userUid, out var id))
            {
                var jobSuffix = string.IsNullOrWhiteSpace(id.LocalizedJobTitle) ? string.Empty : $" ({id.LocalizedJobTitle})";

                user = string.IsNullOrWhiteSpace(id.FullName)
                    ? Loc.GetString(id.NameLocId,
                        ("jobSuffix", jobSuffix))
                    : Loc.GetString(id.FullNameLocId,
                        ("fullName", id.FullName),
                        ("jobSuffix", jobSuffix));
            }
        }

        return user;
    }

    private void OnDoorAlarmAttachedInit(Entity<DoorAlarmAttachedComponent> ent, ref ComponentInit args)
    {
        ent.Comp.DoorAlarmContainer = _container.EnsureContainer<Container>(ent.Owner, DoorAlarmComponent.DoorAlarmSlotId);
    }

    private void OnShutdown(Entity<DoorAlarmAttachedComponent> ent, ref ComponentShutdown args)
    {
        _container.CleanContainer(ent.Comp.DoorAlarmContainer);
    }

    private void OnDestroy(Entity<DoorAlarmAttachedComponent> ent, ref DestructionEventArgs args)
    {
        _container.EmptyContainer(ent.Comp.DoorAlarmContainer, destination: Transform(ent).Coordinates);
    }

    private void OnConstructionDeconstructed(Entity<DoorAlarmAttachedComponent> ent, ref ConstructionChangeEntityEvent args)
    {
        _container.EmptyContainer(ent.Comp.DoorAlarmContainer, destination: Transform(ent).Coordinates);
    }

    public void TryAttachDoorAlarm(EntityUid uid, DoorAlarmComponent comp, EntityUid target, EntityUid user)
    {
        if (!CheckTarget(target, comp.Whitelist, comp.Blacklist))
            return;

        var alertComp = EnsureComp<DoorAlarmAttachedComponent>(target);
        var alertContainer = alertComp.DoorAlarmContainer;

        if (alertContainer.Count != 0)
        {
            _popup.PopupEntity(Loc.GetString("dooralarm-have-alarm"), target, user);
            return;
        }

        if (!_container.CanInsert(uid, alertContainer))
            return;

        alertComp.Settings = comp;

        var curTime = _timing.CurTime;
        alertComp.NextReInstall = curTime + alertComp.Settings.ReInstallInterval;

        _container.Insert(uid, alertContainer);

        var msg2 = Loc.GetString("dooralarm-set-succeed");
        _popup.PopupEntity(msg2, target, user);

        _adminLogger.Add(LogType.Action,
            $"{ToPrettyString(user):entity} attached dooralarm:{ToPrettyString(uid):entity}" +
            $" on {ToPrettyString(target):entity}.");
    }

    private bool CheckTarget(EntityUid target, EntityWhitelist? whitelist, EntityWhitelist? blacklist)
    {
        return _whitelistSystem.IsWhitelistPassOrNull(whitelist, target) &&
            _whitelistSystem.IsWhitelistFailOrNull(blacklist, target);
    }
    private void RemoveAlarm(EntityUid ent, DoorAlarmAttachedComponent? comp, EntityUid user, EntityUid item)
    {
        if (!Resolve(ent, ref comp))
            return;


        _container.EmptyContainer(comp.DoorAlarmContainer);

        _handsSystem.PickupOrDrop(user, item);
        RemCompDeferred(ent, comp);
        _adminLogger.Add(LogType.Action,
            $"{ToPrettyString(user):entity} remove dooralarm:{ToPrettyString(item):entity}" +
            $" from {ToPrettyString(ent):entity}.");
    }

    private void OnGetVerb(Entity<DoorAlarmAttachedComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess ||
            !args.CanInteract ||
            !args.CanComplexInteract)
        {
            return;
        }

        if (ent.Comp.Settings == null || ent.Comp.DoorAlarmContainer.Count == 0)
            return;

        if (ent.Comp.DoorAlarmContainer.ContainedEntities.Count == 0)
            return;
        var item = ent.Comp.DoorAlarmContainer.ContainedEntities.First();

        if (ent.Comp.ReInstallNeeded)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("dooralarm-verb-reinstall"),
                Impact = LogImpact.Low,
                DoContactInteraction = false,
                CloseMenu = true,
                Act = () =>
                {
                    ent.Comp.ReInstallNeeded = false;

                    var curTime = _timing.CurTime;
                    ent.Comp.NextReInstall = curTime + ent.Comp.Settings.ReInstallInterval;
                },
            });
        }

        var user = args.User;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("dooralarm-verb-remove"),
            Impact = LogImpact.Low,
            DoContactInteraction = false,
            CloseMenu = true,
            Act = () =>
            {
                RemoveAlarm(ent, ent.Comp, user, item);
            },
        });
    }

    private void OnExamine(EntityUid uid, DoorAlarmAttachedComponent component, ExaminedEvent args)
    {
        if (component.DoorAlarmContainer.Count == 0 || !args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("dooralarm-attached-onexamine"), 1);
    }
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<DoorAlarmAttachedComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Settings == null || comp.DoorAlarmContainer.Count == 0)
                continue;

            var curTime = _timing.CurTime;
            if (!comp.ReInstallNeeded && comp.NextReInstall < curTime)
            {
                comp.ReInstallNeeded = true;

                var locationInfo = FormattedMessage.RemoveMarkupOrThrow(_navMap.GetNearestBeaconString(uid));
                var message = Loc.GetString("dooralarm-notification-recoil", ("door", uid), ("position", locationInfo));

                _radio.SendRadioMessage(uid, message, comp.Settings.RadioChannel, uid);
            }
        }
    }


}



