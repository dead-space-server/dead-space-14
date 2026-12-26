// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Speech;

namespace Content.Shared.DeadSpace.Body.Neurology;

public sealed partial class SharedNeurologySystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NeurologicalComponent, RefreshMovementSpeedModifiersEvent>(OnMove);
        SubscribeLocalEvent<NeurologicalComponent, PickupAttemptEvent>(OnPickup);
        SubscribeLocalEvent<NeurologicalComponent, SpeakAttemptEvent>(OnSpeak);
        SubscribeLocalEvent<NeurologicalComponent, AccentGetEvent>(OnAccent);
    }

    private void OnMove(Entity<NeurologicalComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var speed = 1f;
        if ((ent.Comp.MotorLegs & 1) != 0)
            speed -= 0.14f * ent.Comp.Severity(BrainFunction.Movement, true);
        if ((ent.Comp.MotorLegs & 2) != 0)
            speed -= 0.14f * ent.Comp.Severity(BrainFunction.Movement, false);
        args.ModifySpeed(speed, speed * (1f - ent.Comp.Worst(BrainFunction.Arousal) * 0.13f));
    }

    private void OnPickup(EntityUid uid, NeurologicalComponent comp, PickupAttemptEvent args)
    {
        if (!TryComp<HandsComponent>(uid, out var hands)
            || !_hands.TryGetHand((uid, hands), hands.ActiveHandId, out var hand))
            return;
        var left = hand.Value.Location == HandLocation.Left;
        if ((comp.MotorLegs & (left ? 1 : 2)) == 0 && comp.Severity(BrainFunction.Movement, left) >= 3)
            args.Cancel();
    }

    private void OnAccent(EntityUid uid, NeurologicalComponent comp, AccentGetEvent args)
    {
        if (comp.Worst(BrainFunction.Voice) is 1 or 2)
            args.Message = LimbWoundRules.Garble(args.Message, comp.Worst(BrainFunction.Voice) * 28f);
    }

    private void OnSpeak(EntityUid uid, NeurologicalComponent comp, SpeakAttemptEvent args)
    {
        if (comp.Worst(BrainFunction.Voice) >= 3)
            args.Cancel();
    }
}
