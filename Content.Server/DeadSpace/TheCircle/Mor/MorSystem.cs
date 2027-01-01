// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Lavaland.Bosses;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.DeadSpace.Necromorphs.Unitology.Components;
using Content.Shared.DeadSpace.TheCircle.Cardinal;
using Content.Shared.DeadSpace.TheCircle.Mor;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.TheCircle.Mor;

public sealed partial class MorSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private LimbWoundSystem _limbs = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private MovementModStatusSystem _movementStatus = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMorSystem _mor = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    /// <summary>Losing more than this share of the speed means something solid is in the way.</summary>
    private const float BlockedShare = 0.6f;

    /// <summary>How far particles fly, in tiles: from a blow and from a trail.</summary>
    private const float BurstSpread = 1.4f;
    private const float TrailSpread = 0.4f;

    private static readonly LimbZone[] BreakableZones =
    [
        LimbZone.Torso,
        LimbZone.ArmLeft, LimbZone.ArmRight, LimbZone.HandLeft, LimbZone.HandRight,
        LimbZone.LegLeft, LimbZone.LegRight, LimbZone.FootLeft, LimbZone.FootRight,
    ];

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MorLeapComponent, MapInitEvent>(OnLeapInit);
        SubscribeLocalEvent<MorLeapComponent, ComponentShutdown>(OnLeapShutdown);
        SubscribeLocalEvent<MorLeapComponent, MorLeapStartedEvent>(OnLeapStarted);
        SubscribeLocalEvent<MorLeapComponent, ThrowDoHitEvent>(OnLeapHit);
        SubscribeLocalEvent<MorLeapComponent, StopThrowEvent>(OnLeapStop);

        SubscribeLocalEvent<MorChargeComponent, MapInitEvent>(OnChargeInit);
        SubscribeLocalEvent<MorChargeComponent, ComponentShutdown>(OnChargeShutdown);
        SubscribeLocalEvent<MorChargeComponent, MorChargeActionEvent>(OnCharge);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var passive = EntityQueryEnumerator<MorComponent, MobStateComponent, DamageableComponent>();
        while (passive.MoveNext(out var uid, out var mor, out var mob, out var damageable))
        {
            if (now < mor.NextUpdate)
                continue;

            mor.NextUpdate = now + mor.UpdateInterval;
            UpdatePassive((uid, mor), mob, damageable);
        }

        var charging = EntityQueryEnumerator<MorChargeComponent, PhysicsComponent>();
        while (charging.MoveNext(out var uid, out var charge, out var body))
        {
            if (charge.EndsAt is { } endsAt)
                UpdateCharge((uid, charge), body, now >= endsAt);
        }

        var leaping = EntityQueryEnumerator<MorLeapComponent, ThrownItemComponent>();
        while (leaping.MoveNext(out var uid, out var leap, out _))
        {
            if (!leap.Flying || now < leap.NextParticle)
                continue;

            leap.NextParticle = now + leap.ParticleInterval;
            Burst(uid, leap.Particle, 1, TrailSpread);
        }
    }

    #region Passive

    private void UpdatePassive(Entity<MorComponent> ent, MobStateComponent mob, DamageableComponent damageable)
    {
        var comp = ent.Comp;
        comp.Solitude = MorRules.Solitude(CountAllies(ent), comp.AlliesToWeaken);

        var share = HealthShare(ent);
        var rate = MorRules.AttackRate(share, comp.MaxAttackRateBonus, MorRules.Power(comp.Solitude, comp.CrowdedPower));
        if (!MathHelper.CloseTo(rate, comp.AttackRate, 0.01f))
        {
            comp.AttackRate = rate;
            Dirty(ent);
        }

        if (mob.CurrentState is not (MobState.Alive or MobState.PreCritical) || damageable.TotalDamage <= 0)
            return;

        var heal = MorRules.Regen(share, comp.MinRegen, comp.MaxRegen, comp.FastRegen, comp.FastRegenShare, comp.Solitude) * (float) comp.UpdateInterval.TotalSeconds;
        if (heal > 0f)
            _mor.Regenerate(ent, heal);
    }

    private int CountAllies(Entity<MorComponent> ent)
    {
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.AllyRange, _mobs);

        var allies = 0;
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner || _mobState.IsDead(mob, mob.Comp) || HasComp<NecromorfComponent>(mob))
                continue;

            if (HasComp<CircleSquadComponent>(mob) || HasComp<UnitologyComponent>(mob) || HasComp<UnitologyEnslavedComponent>(mob))
                allies++;
        }

        return allies;
    }

    private float HealthShare(EntityUid uid)
    {
        return TryComp<DamageableComponent>(uid, out var damageable)
            ? MorRules.HealthShare(damageable.TotalDamage.Float(), MaxHealth(uid))
            : 0f;
    }

    private float MaxHealth(EntityUid uid)
    {
        return _thresholds.GetThresholdForState(uid, MobState.PreCritical).Float();
    }

    #endregion

    #region Leap

    private void OnLeapInit(Entity<MorLeapComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnLeapShutdown(Entity<MorLeapComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    private void OnLeapStarted(Entity<MorLeapComponent> ent, ref MorLeapStartedEvent args)
    {
        // The blow is weighed before paying for the leap, or an unhurt leap would never deal its full damage.
        ent.Comp.Target = args.Target;
        var share = HealthShare(ent);
        ent.Comp.HitShare = MorRules.LeapShare(share, ent.Comp.MinDamageShare, Power(ent));

        var cost = MaxHealth(ent) * share * ent.Comp.HealthCost;
        _damageable.TryChangeDamage(ent.Owner,
            new DamageSpecifier(_prototypes.Index(ent.Comp.CostType), FixedPoint2.New(cost)),
            ignoreResistances: true,
            interruptsDoAfters: false,
            origin: ent);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        Burst(ent, ent.Comp.Particle, ent.Comp.BurstParticles, BurstSpread);

        ent.Comp.Flying = !args.PointBlank;
        if (args.PointBlank)
            LandLeap(ent, args.Target);
    }

    private void OnLeapHit(Entity<MorLeapComponent> ent, ref ThrowDoHitEvent args)
    {
        if (args.Target == ent.Comp.Target)
            LandLeap(ent, args.Target);
    }

    private void OnLeapStop(Entity<MorLeapComponent> ent, ref StopThrowEvent args)
    {
        ent.Comp.Target = null;
        ent.Comp.Flying = false;
    }

    private void LandLeap(Entity<MorLeapComponent> ent, EntityUid target)
    {
        ent.Comp.Target = null;
        _damageable.TryChangeDamage(target, ent.Comp.Damage * ent.Comp.HitShare, origin: ent);
        _audio.PlayPvs(ent.Comp.HitSound, target);
        Burst(target, ent.Comp.Particle, ent.Comp.BurstParticles, BurstSpread);
    }

    private float Power(EntityUid uid)
    {
        return TryComp<MorComponent>(uid, out var mor) ? MorRules.Power(mor.Solitude, mor.CrowdedPower) : 1f;
    }

    #endregion

    #region Charge

    private void OnChargeInit(Entity<MorChargeComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnChargeShutdown(Entity<MorChargeComponent> ent, ref ComponentShutdown args)
    {
        EndCharge(ent);
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    private void OnCharge(Entity<MorChargeComponent> ent, ref MorChargeActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner)
            return;

        if (ent.Comp.EndsAt != null)
        {
            args.Handled = true;
            EndCharge(ent);
            return;
        }

        if (!_mor.CanRush(ent))
        {
            _popup.PopupEntity(Loc.GetString("mor-cannot-rush"), ent, ent);
            return;
        }

        if (!TryComp<PhysicsComponent>(ent, out var body))
            return;

        args.Handled = true;
        _mor.StopPull(ent);
        ent.Comp.Direction = _transform.GetWorldRotation(ent).ToWorldVec();
        ent.Comp.EndsAt = _timing.CurTime + ent.Comp.MaxDuration;
        ent.Comp.Crushed = false;
        Push(ent, body, ent.Comp.Direction * ent.Comp.Speed);
        _actions.SetToggled(ent.Comp.ActionEntity, true);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        Burst(ent, ent.Comp.Particle, ent.Comp.BurstParticles, BurstSpread);
    }

    private void UpdateCharge(Entity<MorChargeComponent> ent, PhysicsComponent body, bool expired)
    {
        var comp = ent.Comp;
        if (expired || !_mobState.IsAlive(ent) || HasComp<StunnedComponent>(ent) || _standing.IsDown(ent.Owner) ||
            _containers.IsEntityInContainer(ent))
        {
            EndCharge(ent);
            return;
        }

        var crashed = Blocked(comp, body);
        foreach (var victim in comp.Carried.ToArray())
        {
            if (TerminatingOrDeleted(victim) || !TryComp<PhysicsComponent>(victim, out var victimBody) ||
                _containers.IsEntityInContainer(victim))
            {
                comp.Carried.Remove(victim);
                continue;
            }

            // Whoever flies ahead meets the wall first.
            if (!crashed && !Blocked(comp, victimBody))
                continue;

            comp.Carried.Remove(victim);
            Release(victim, victimBody);
            Crush(ent, victim);
        }

        if (crashed)
        {
            _audio.PlayPvs(comp.CrashSound, ent);
            Burst(ent, comp.Particle, comp.BurstParticles, BurstSpread);
            Burst(ent, comp.CrashParticle, comp.BurstParticles, BurstSpread);
            if (!comp.Crushed)
            {
                Fracture(ent, comp.SelfFractures);
                _popup.PopupEntity(Loc.GetString("mor-charge-self-crash"), ent, ent, PopupType.MediumCaution);
            }

            EndCharge(ent);
            return;
        }

        if (_timing.CurTime >= comp.NextParticle)
        {
            comp.NextParticle = _timing.CurTime + comp.ParticleInterval;
            Burst(ent, comp.Particle, 1, TrailSpread);
        }

        var velocity = comp.Direction * comp.Speed;
        Push(ent, body, velocity);
        foreach (var victim in comp.Carried)
        {
            if (TryComp<PhysicsComponent>(victim, out var victimBody))
                Push(victim, victimBody, velocity);
        }

        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, comp.CatchRange, _mobs);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner || comp.Carried.Contains(mob) || _mobState.IsDead(mob, mob.Comp) ||
                !TryComp<PhysicsComponent>(mob, out var victimBody) || victimBody.BodyType != BodyType.KinematicController ||
                TryComp<BuckleComponent>(mob, out var buckle) && buckle.Buckled ||
                !_interaction.InRangeUnobstructed(ent.Owner, mob.Owner, comp.CatchRange + 1f, CollisionGroup.Impassable))
                continue;

            comp.Carried.Add(mob);
            _mor.StopPull(mob);
            Push(mob, victimBody, velocity);
        }
    }

    private static bool Blocked(MorChargeComponent comp, PhysicsComponent body)
    {
        return Vector2.Dot(body.LinearVelocity, comp.Direction) < comp.Speed * BlockedShare;
    }

    /// <summary>In the air a mob's own steps and the friction of the floor do not interfere.</summary>
    private void Push(EntityUid uid, PhysicsComponent body, Vector2 velocity)
    {
        _physics.SetBodyStatus(uid, body, BodyStatus.InAir);
        _physics.SetLinearVelocity(uid, velocity, body: body);
    }

    private void Release(EntityUid uid, PhysicsComponent body)
    {
        _physics.SetLinearVelocity(uid, Vector2.Zero, body: body);
        _physics.SetBodyStatus(uid, body, BodyStatus.OnGround);
    }

    private void Crush(Entity<MorChargeComponent> ent, EntityUid victim)
    {
        ent.Comp.Crushed = true;
        _damageable.TryChangeDamage(victim, ent.Comp.CrushDamage, origin: ent);
        Fracture(victim, ent.Comp.VictimFractures);
        _stun.TryUpdateStunDuration(victim, ent.Comp.StunTime);
        _stun.TryKnockdown(victim, ent.Comp.KnockdownTime);
        _movementStatus.TryUpdateMovementSpeedModDuration(victim, MovementModStatusSystem.TaserSlowdown, ent.Comp.SlowTime, ent.Comp.SlowModifier);
        _audio.PlayPvs(ent.Comp.CrashSound, victim);
        _popup.PopupEntity(Loc.GetString("mor-charge-crushed"), victim, victim, PopupType.LargeCaution);
    }

    private void EndCharge(Entity<MorChargeComponent> ent)
    {
        if (ent.Comp.EndsAt == null)
            return;

        ent.Comp.EndsAt = null;
        foreach (var victim in ent.Comp.Carried)
        {
            if (!TerminatingOrDeleted(victim) && TryComp<PhysicsComponent>(victim, out var victimBody))
                Release(victim, victimBody);
        }

        ent.Comp.Carried.Clear();
        if (TerminatingOrDeleted(ent))
            return;

        if (TryComp<PhysicsComponent>(ent, out var body))
            Release(ent, body);

        _actions.SetToggled(ent.Comp.ActionEntity, false);
        _actions.SetCooldown(ent.Comp.ActionEntity, ent.Comp.Cooldown);
    }

    private void Fracture(EntityUid uid, int count)
    {
        if (!TryComp<LimbBodyComponent>(uid, out var limbs))
            return;

        var whole = BreakableZones
            .Where(zone =>
            {
                var state = limbs.Zones[LimbWoundRules.Index(zone)];
                return !state.Severed && state.Bone < LimbWoundRules.BreakBone;
            })
            .ToList();
        _random.Shuffle(whole);

        foreach (var zone in whole.Take(count))
        {
            _limbs.ApplyEdit(uid, zone, new LimbEdit { SetBone = true, Bone = LimbWoundRules.BreakBone, KeepLedger = true });
        }
    }

    #endregion

    /// <summary>Throws particles out to all sides; the client flies and fades them.</summary>
    private void Burst(EntityUid uid, EntProtoId particle, int count, float spread)
    {
        var coords = Transform(uid).Coordinates;
        for (var i = 0; i < count; i++)
        {
            var spawned = Spawn(particle, coords);
            var motion = EnsureComp<LavalandSpriteMotionComponent>(spawned);
            motion.Start = _timing.CurTime;
            motion.Duration = _random.NextFloat(0.35f, 0.6f);
            motion.From = _random.NextVector2(0.25f);
            motion.To = motion.From + _random.NextAngle().ToVec() * _random.NextFloat(0.4f, 1f) * spread;
            motion.Arc = _random.NextFloat(0f, 0.3f);
            motion.Spin = _random.NextFloat(-6f, 6f);
            motion.FadeOut = true;
            Dirty(spawned, motion);
        }
    }
}
