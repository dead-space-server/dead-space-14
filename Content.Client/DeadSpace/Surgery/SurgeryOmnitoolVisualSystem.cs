// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Clothing;
using Content.Shared.Clothing;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Item;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryOmnitoolVisualSystem : EntitySystem
{
    [Dependency] private SurgeryOmnitoolSystem _tools = default!;
    [Dependency] private SharedItemSystem _items = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SurgeryOmnitoolComponent, GetEquipmentVisualsEvent>(OnVisuals, after: [typeof(ClientClothingSystem)]);
    }

    private void OnVisuals(Entity<SurgeryOmnitoolComponent> ent, ref GetEquipmentVisualsEvent args)
    {
        if (args.Slot != "gloves" || args.Layers.Count == 0)
            return;

        args.Layers[0].Item2.State = SurgeryOmnitoolComponent.State(ent.Comp.Displayed);
    }

    public override void FrameUpdate(float frameTime)
    {
        var query = EntityQueryEnumerator<SurgeryOmnitoolComponent>();
        while (query.MoveNext(out var uid, out var omni))
        {
            var selected = omni.Enabled && omni.Selected != SurgeryVerbKind.Inspect && _tools.Active(Transform(uid).ParentUid) == uid
                ? omni.Selected : SurgeryVerbKind.Inspect;
            if (omni.Displayed == selected)
                continue;

            omni.Displayed = selected;
            _items.VisualsChanged(uid);
        }
    }
}
