// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Buckle.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Ensnaring.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Gravity;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Events;

namespace Content.Shared.DeadSpace.TheCircle.Mor;

public sealed partial class SharedMorSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private bool _healing;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MorComponent, GetMeleeAttackRateEvent>(OnAttackRate);
        SubscribeLocalEvent<MorComponent, LimbSeverProofEvent>(OnSeverProof);
        SubscribeLocalEvent<MorComponent, BeforeDamageChangedEvent>(OnBeforeDamage, before: [typeof(LimbWoundSystem)]);
        SubscribeLocalEvent<MorComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<MorLeapComponent, MorLeapActionEvent>(OnLeap);
    }

    // A thrown bola flies through: it can neither tangle it nor knock it down.
    private void OnPreventCollide(Entity<MorComponent> ent, ref PreventCollideEvent args)
    {
        if (HasComp<EnsnaringComponent>(args.OtherEntity) && HasComp<ThrownItemComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    // Predicted: thrown by the server alone, the leaper sees itself jump straight to the target.
    private void OnLeap(Entity<MorLeapComponent> ent, ref MorLeapActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || args.Target == ent.Owner ||
            !HasComp<MobStateComponent>(args.Target) || _mobState.IsDead(args.Target))
            return;

        if (!CanRush(ent))
        {
            _popup.PopupClient(Loc.GetString("mor-cannot-rush"), ent, ent);
            return;
        }

        if (!_interaction.InRangeUnobstructed(ent.Owner, args.Target, ent.Comp.Range, CollisionGroup.Impassable))
        {
            _popup.PopupClient(Loc.GetString("mor-leap-blocked"), ent, ent);
            return;
        }

        args.Handled = true;
        StopPull(ent);

        var offset = _transform.GetWorldPosition(args.Target) - _transform.GetWorldPosition(ent);
        var distance = offset.Length();
        var started = new MorLeapStartedEvent(args.Target, distance <= ent.Comp.PointBlank);
        RaiseLocalEvent(ent, ref started);
        if (started.PointBlank)
            return;

        _throwing.TryThrow(ent,
            offset,
            MorRules.LeapSpeed(distance, ent.Comp.Speed, ent.Comp.MinFlightTime),
            pushbackRatio: 0f,
            recoil: false,
            animated: false,
            playSound: false,
            doSpin: false);
    }

    public bool CanRush(EntityUid uid)
    {
        return !_containers.IsEntityInContainer(uid) && !_gravity.IsWeightless(uid) && !_standing.IsDown(uid) &&
               !(TryComp<BuckleComponent>(uid, out var buckle) && buckle.Buckled);
    }

    public void StopPull(EntityUid uid)
    {
        if (TryComp<PullableComponent>(uid, out var pullable))
            _pulling.TryStopPull(uid, pullable);
    }

    private void OnAttackRate(Entity<MorComponent> ent, ref GetMeleeAttackRateEvent args)
    {
        if (args.User == ent.Owner)
            args.Multipliers *= ent.Comp.AttackRate;
    }

    // Its body is a single sprite: there is nothing to draw it with a limb torn off.
    private void OnSeverProof(Entity<MorComponent> ent, ref LimbSeverProofEvent args)
    {
        args.Proof = true;
    }

    private void OnBeforeDamage(Entity<MorComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (_healing || args.Cancelled)
            return;

        // Medicine ignores resistances, so a damage modifier would never see it.
        var weakened = new DamageSpecifier(args.Damage);
        var heals = false;
        foreach (var (type, value) in args.Damage.DamageDict)
        {
            if (value >= 0)
                continue;

            heals = true;
            weakened.DamageDict[type] = value * ent.Comp.OutsideHealing;
        }

        if (!heals)
            return;

        args.Cancelled = true;
        ChangeUnscaled(ent, weakened, args.Origin);
    }

    /// <summary>Heals with its own flesh, past the weakness to ordinary medicine.</summary>
    public void Regenerate(Entity<MorComponent> ent, float amount)
    {
        _healing = true;
        try
        {
            _damageable.HealDistributed(ent.Owner, FixedPoint2.New(-amount), origin: ent);
        }
        finally
        {
            _healing = false;
        }
    }

    private void ChangeUnscaled(EntityUid uid, DamageSpecifier damage, EntityUid? origin)
    {
        _healing = true;
        try
        {
            _damageable.ChangeDamage(uid, damage, ignoreResistances: true, interruptsDoAfters: false, origin: origin);
        }
        finally
        {
            _healing = false;
        }
    }
}
