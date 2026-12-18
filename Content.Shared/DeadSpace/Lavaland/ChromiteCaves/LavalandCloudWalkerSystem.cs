// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Movement.Systems;
using Robust.Shared.Map.Components;

namespace Content.Shared.DeadSpace.Lavaland.ChromiteCaves;

public sealed partial class LavalandCloudWalkerSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandCloudWalkerComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<LavalandCloudWalkerComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<LavalandCloudWalkerComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnStartup(Entity<LavalandCloudWalkerComponent> ent, ref ComponentStartup args)
    {
        _movement.RefreshMovementSpeedModifiers(ent);
    }

    private void OnParentChanged(Entity<LavalandCloudWalkerComponent> ent, ref EntParentChangedMessage args)
    {
        _movement.RefreshMovementSpeedModifiers(ent);
    }

    private void OnRefreshSpeed(Entity<LavalandCloudWalkerComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var xform = Transform(ent);
        if (xform.GridUid == null && xform.MapUid is { } map && !HasComp<MapGridComponent>(map))
            args.ModifySpeed(ent.Comp.SpaceSpeed, ent.Comp.SpaceSpeed);
    }
}
