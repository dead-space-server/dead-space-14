// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Shared.DeadSpace.Gizmo;

public sealed partial class GizmoDiskSlotSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoTerminalComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);
    }

    private void OnInsertAttempt(Entity<GizmoTerminalComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.SlotEntity == ent.Owner && args.Slot.ID == ent.Comp.DiskSlot &&
            HasComp<GizmoVirusComponent>(ent) && TryComp<GizmoDiskComponent>(args.Item, out var disk) && disk.IsAntivirus)
            args.Cancelled = true;
    }
}
