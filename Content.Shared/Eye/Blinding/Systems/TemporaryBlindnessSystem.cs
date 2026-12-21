using Content.Shared.Eye.Blinding.Components;
using Content.Shared.StatusEffect;
using Robust.Shared.Prototypes;

namespace Content.Shared.Eye.Blinding.Systems;

//DS-14 start
[ByRefEvent]
public struct TemporaryBlindnessAttemptEvent
{
    public bool Cancelled;
}
//DS-14 end

public sealed partial class TemporaryBlindnessSystem : EntitySystem
{
    public static readonly ProtoId<StatusEffectPrototype> BlindingStatusEffect = "TemporaryBlindness";

    [Dependency] private BlindableSystem _blindableSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TemporaryBlindnessComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<TemporaryBlindnessComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<TemporaryBlindnessComponent, CanSeeAttemptEvent>(OnBlindTrySee);
        SubscribeLocalEvent<CancelBlindnessEvent>(OnCancelBlindness); //DS-14
    }

    private void OnStartup(EntityUid uid, TemporaryBlindnessComponent component, ComponentStartup args)
    {
        //DS-14 start
        var attempt = new TemporaryBlindnessAttemptEvent();
        RaiseLocalEvent(uid, ref attempt);
        if (attempt.Cancelled)
        {
            QueueLocalEvent(new CancelBlindnessEvent((uid, component)));
            return;
        }
        //DS-14 end

        _blindableSystem.UpdateIsBlind(uid);
    }

    //DS-14 start
    private sealed partial class CancelBlindnessEvent(Entity<TemporaryBlindnessComponent> target) : EntityEventArgs
    {
        public readonly Entity<TemporaryBlindnessComponent> Target = target;
    }

    private void OnCancelBlindness(CancelBlindnessEvent args)
    {
        if (!args.Target.Comp.Deleted)
            RemComp<TemporaryBlindnessComponent>(args.Target.Owner);
    }
    //DS-14 end

    private void OnShutdown(EntityUid uid, TemporaryBlindnessComponent component, ComponentShutdown args)
    {
        _blindableSystem.UpdateIsBlind(uid);
    }

    private void OnBlindTrySee(EntityUid uid, TemporaryBlindnessComponent component, CanSeeAttemptEvent args)
    {
        if (component.LifeStage <= ComponentLifeStage.Running)
            args.Cancel();
    }
}
