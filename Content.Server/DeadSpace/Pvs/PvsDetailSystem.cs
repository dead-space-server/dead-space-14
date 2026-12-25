// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Access.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Kitchen.Components;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Pvs;

public sealed partial class PvsDetailSystem : EntitySystem
{
    private const string PocketPrefix = "pocket";

    /// <summary>
    /// An item someone has just put away is still sent for this long. Cut off at once, the clients would learn of it
    /// only from the message that it has left their view, and one that missed it would go on seeing the item where it
    /// had lain.
    /// </summary>
    private static readonly TimeSpan HideDelay = TimeSpan.FromSeconds(2);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    private readonly Dictionary<EntityUid, TimeSpan> _toHide = new();
    private readonly List<EntityUid> _due = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ContainedSolutionComponent, ComponentStartup>(OnSolutionStartup);
        SubscribeLocalEvent<ContainerManagerComponent, MapInitEvent>(OnContainersMapInit);
        SubscribeLocalEvent<EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<EntRemovedFromContainerMessage>(OnRemoved);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_toHide.Count == 0)
            return;

        var now = _timing.CurTime;
        foreach (var (uid, time) in _toHide)
        {
            if (now >= time)
                _due.Add(uid);
        }

        foreach (var uid in _due)
        {
            _toHide.Remove(uid);
            if (!TerminatingOrDeleted(uid) && _container.TryGetContainingContainer((uid, null, null), out var container) && IsHidden(container))
                _meta.AddFlag(uid, MetaDataFlags.PvsDetail);
        }

        _due.Clear();
    }

    private void OnSolutionStartup(Entity<ContainedSolutionComponent> ent, ref ComponentStartup args)
    {
        _meta.AddFlag(ent, MetaDataFlags.PvsDetail);
    }

    private void OnContainersMapInit(Entity<ContainerManagerComponent> ent, ref MapInitEvent args)
    {
        foreach (var container in ent.Comp.Containers.Values)
        {
            if (!IsHidden(container))
                continue;

            foreach (var contained in container.ContainedEntities)
            {
                if (!HasComp<IdCardComponent>(contained))
                    _meta.AddFlag(contained, MetaDataFlags.PvsDetail);
            }
        }
    }

    private void OnInserted(EntInsertedIntoContainerMessage args)
    {
        if (!IsHidden(args.Container) || HasComp<IdCardComponent>(args.Entity))
            return;

        // Spawned right inside: no one has seen it anywhere else.
        if (MetaData(args.Entity).CreationTick == _timing.CurTick)
            _meta.AddFlag(args.Entity, MetaDataFlags.PvsDetail);
        else
            _toHide[args.Entity] = _timing.CurTime + HideDelay;
    }

    private void OnRemoved(EntRemovedFromContainerMessage args)
    {
        _toHide.Remove(args.Entity);
        if (IsHidden(args.Container) && !HasComp<ContainedSolutionComponent>(args.Entity))
            _meta.RemoveFlag(args.Entity, MetaDataFlags.PvsDetail);
    }

    private bool IsHidden(BaseContainer container)
    {
        var id = container.ID;
        if (id == SharedEntityStorageSystem.ContainerName ||
            id == StorageComponent.ContainerId ||
            id == SharedBodySystem.BodyRootContainerId ||
            id.StartsWith(SharedBodySystem.PartSlotContainerIdPrefix, StringComparison.Ordinal) ||
            id.StartsWith(SharedBodySystem.OrganSlotContainerIdPrefix, StringComparison.Ordinal) ||
            id.StartsWith(PocketPrefix, StringComparison.Ordinal))
        {
            return true;
        }

        return TryComp<ItemSlotsComponent>(container.Owner, out var slots) &&
               _itemSlots.TryGetSlot(container.Owner, id, out _, slots) &&
               !HasComp<PlateComponent>(container.Owner);
    }
}
