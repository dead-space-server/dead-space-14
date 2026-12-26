// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.FixedPoint;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Shared.DeadSpace.TheCircle.Mor;

public sealed partial class SharedMorSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;

    private bool _healing;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MorComponent, GetMeleeAttackRateEvent>(OnAttackRate);
        SubscribeLocalEvent<MorComponent, LimbSeverProofEvent>(OnSeverProof);
        SubscribeLocalEvent<MorComponent, BeforeDamageChangedEvent>(OnBeforeDamage, before: [typeof(LimbWoundSystem)]);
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
