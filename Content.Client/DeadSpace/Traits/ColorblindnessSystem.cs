// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Overlays;
using Content.Shared.DeadSpace.Traits;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Client.Graphics;

namespace Content.Client.DeadSpace.Traits;

public sealed partial class ColorblindnessSystem : EquipmentHudSystem<ColorblindnessComponent>
{
    [Dependency] private IOverlayManager _overlays = default!;

    private ColorblindnessOverlay _overlay = default!;
    protected override SlotFlags TargetSlots => SlotFlags.EYES;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new ColorblindnessOverlay();
    }

    protected override void OnRefreshComponentHud(Entity<ColorblindnessComponent> ent,
        ref RefreshEquipmentHudEvent<ColorblindnessComponent> args)
    {
        if (ent.Comp.Running)
            args.Active = !args.Active;
    }

    protected override void UpdateInternal(RefreshEquipmentHudEvent<ColorblindnessComponent> args)
    {
        _overlays.AddOverlay(_overlay);
    }

    protected override void DeactivateInternal()
    {
        _overlays.RemoveOverlay(_overlay);
    }
}
