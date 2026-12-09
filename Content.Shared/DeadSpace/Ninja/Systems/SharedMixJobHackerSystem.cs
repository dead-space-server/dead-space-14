using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Ninja.Systems;
using Robust.Shared.Serialization;
using Content.Shared.DeadSpace.Ninja.Components;

namespace Content.Shared.DeadSpace.Ninja.Systems;

public abstract partial class SharedMixJobHackerSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedNinjaGlovesSystem _gloves = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MixJobHackerComponent, BeforeInteractHandEvent>(OnBeforeInteractHand);
    }

    private void OnBeforeInteractHand(Entity<MixJobHackerComponent> ent, ref BeforeInteractHandEvent args)
    {
        if (args.Handled || !_gloves.AbilityCheck(ent, args, out var target))
            return;

        if (MetaData(target).EntityPrototype is not { } proto)
            return;

        if (proto != ent.Comp.ComputerStationRecordsPrototype)
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager, ent, ent.Comp.Delay, new MixJobDoAfterEvent(), target: target, used: ent, eventTarget: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            MovementThreshold = 0.5f,
            AttemptFrequency = AttemptFrequency.EveryTick
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
        args.Handled = true;
    }
}

[Serializable, NetSerializable]
public sealed partial class MixJobDoAfterEvent : SimpleDoAfterEvent
{
}
