// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Components;
using Content.Shared.DragDrop;
using Content.Shared.Mobs.Systems;

namespace Content.Shared.DeadSpace.TheCircle.Obelisk;

/// <summary>Shows that a dead body can be dragged onto the obelisk. The server takes it from there.</summary>
public sealed partial class CircleObeliskDropSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CircleObeliskComponent, CanDropTargetEvent>(OnCanDrop);
    }

    private void OnCanDrop(Entity<CircleObeliskComponent> ent, ref CanDropTargetEvent args)
    {
        if (args.Handled || !CanTake(args.Dragged))
            return;

        args.CanDrop = true;
        args.Handled = true;
    }

    public bool CanTake(EntityUid body)
    {
        return HasComp<BodyComponent>(body) && _mobState.IsDead(body);
    }
}
