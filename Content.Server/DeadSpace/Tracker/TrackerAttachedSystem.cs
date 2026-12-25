using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared.Gibbing;
using Content.Shared.Examine;
using Content.Shared.Verbs;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Robust.Shared.Containers;


namespace Content.Server.DeadSpace.Tracker;

public sealed partial class TrackerAttachedSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TrackerAttachedComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<TrackerAttachedComponent, GetVerbsEvent<Verb>>(OnGetVerb);

        SubscribeLocalEvent<TrackerAttachedComponent, ComponentInit>(OnTrackerAttachedInit);
        SubscribeLocalEvent<TrackerAttachedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<TrackerAttachedComponent, DestructionEventArgs>(OnDestroy);
    }

    private void OnTrackerAttachedInit(Entity<TrackerAttachedComponent> ent, ref ComponentInit args)
    {
        ent.Comp.TrackerContainer = _container.EnsureContainer<Container>(ent.Owner, TrackerComponent.TrackerSlotId);
    }

    private void OnGetVerb(EntityUid uid, TrackerAttachedComponent component, GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess ||
            !args.CanInteract ||
            !args.CanComplexInteract)
        {
            return;
        }

        if (component.TrackerContainer.ContainedEntities.Count == 0)
            return;

        var item = component.TrackerContainer.ContainedEntities.First();
        args.Verbs.Add(new Verb
        {
            Text = "Снять жучок",
            Impact = LogImpact.Low,
            DoContactInteraction = false,
            CloseMenu = true,
            Act = () => RemoveTracker(uid, component, item, args.User),
        });
    }

    private void RemoveTracker(EntityUid uid, TrackerAttachedComponent component, EntityUid item, EntityUid user)
    {
        if (component.TrackerContainer.Count == 0)
            return;

        _container.EmptyContainer(component.TrackerContainer);

        _handsSystem.PickupOrDrop(user, item);
        RemCompDeferred(uid, component);

        _adminLogger.Add(LogType.Action,
            $"{ToPrettyString(user):entity} remove tracker:{ToPrettyString(item):entity}" +
            $"from {ToPrettyString(uid):entity}.");
    }

    private void OnExamine(EntityUid uid, TrackerAttachedComponent component, ExaminedEvent args)
    {
        if (component.TrackerContainer.Count == 0 || !args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("tracker-attached-examine"), 1);
    }
    private void OnShutdown(Entity<TrackerAttachedComponent> ent, ref ComponentShutdown args)
    {
        _container.CleanContainer(ent.Comp.TrackerContainer);
    }

    private void OnDestroy(Entity<TrackerAttachedComponent> ent, ref DestructionEventArgs args)
    {
        _container.EmptyContainer(ent.Comp.TrackerContainer, destination: Transform(ent).Coordinates);
    }
}
