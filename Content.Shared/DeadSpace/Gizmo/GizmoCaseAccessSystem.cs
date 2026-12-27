// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Access.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Shared.DeadSpace.Gizmo;

public sealed partial class GizmoCaseAccessSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoCaseComponent, ItemSlotEjectAttemptEvent>(OnEjectAttempt);
    }

    public bool HasResearchAccess(EntityUid? card) =>
        HasComp<IdCardComponent>(card) && TryComp<AccessComponent>(card, out var access) &&
        access.Enabled && access.Tags.Contains("Research");

    public bool IsOpenFor(GizmoCaseComponent body, EntityUid user) =>
        body.ServiceUser == user && HasResearchAccess(body.ServiceCard);

    private void OnEjectAttempt(Entity<GizmoCaseComponent> ent, ref ItemSlotEjectAttemptEvent args)
    {
        if (args.SlotEntity == ent.Owner && args.Slot.ID == ent.Comp.BoardSlot &&
            (args.User is not { } user || !IsOpenFor(ent.Comp, user)))
            args.Cancelled = true;
    }
}
