// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Destructible;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Changeling.Systems;
using Content.Shared.Mobs;
using Content.Shared.Nutrition.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Wall;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingCarapaceComponent : Component
{
    public bool Shield;
    public TimeSpan End;
    public EntityUid? Visual;
}

[RegisterComponent]
public sealed partial class ChangelingChitinComponent : Component
{
    public TimeSpan End;
    public EntityUid? Visual;
}

[RegisterComponent]
public sealed partial class ChangelingEyeDurationComponent : Component
{
    public TimeSpan End;
}

[RegisterComponent]
public sealed partial class ChangelingHeavyHaulComponent : Component;

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private MovementModStatusSystem _slowdown = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private PullingSystem _pulling = default!;

    private const string BeamAction = "ActionChangelingBeam";
    private static readonly EntProtoId BeamEffect = "ChangelingBeamPulse";
    private static readonly SoundSpecifier WallBreak = new SoundPathSpecifier("/Audio/Effects/metal_break1.ogg");
    private static readonly SoundSpecifier ChargeSound = new SoundCollectionSpecifier("ChangelingDevourWindup",
        AudioParams.Default.WithMaxDistance(14));

    private void InitializePowers()
    {
        SubscribeLocalEvent<ChangelingDebrisComponent, Content.Shared.Projectiles.ProjectileHitEvent>(OnDebrisHit);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingInstantPowerEvent>(OnInstantPower);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingEntityPowerEvent>(OnEntityPower);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingWorldPowerEvent>(OnWorldPower);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingChargedPowerEvent>(OnChargeFinished);
        SubscribeLocalEvent<ChangelingEvolutionComponent, EntityTerminatingEvent>(OnBodyDeleting);
        SubscribeLocalEvent<ChangelingMonstrosityComponent, DamageChangedEvent>(OnMonsterDamaged);
        SubscribeLocalEvent<ChangelingChitinComponent, DamageModifyEvent>(OnChitinHit);
        SubscribeLocalEvent<ChangelingChitinComponent, RefreshMovementSpeedModifiersEvent>(OnChitinSpeed);
        SubscribeLocalEvent<ChangelingChitinComponent, ComponentShutdown>(OnChitinRemoved);
        SubscribeLocalEvent<ChangelingCarapaceComponent, DamageModifyEvent>(OnArmorHit);
        SubscribeLocalEvent<ChangelingCarapaceComponent, ComponentShutdown>(OnCarapaceShutdown);
        SubscribeLocalEvent<ChangelingCarapaceComponent, RefreshMovementSpeedModifiersEvent>(OnArmorSpeed);
        SubscribeLocalEvent<ChangelingHeavyHaulComponent, RefreshMovementSpeedModifiersEvent>(OnHeavyHaul);
        SubscribeLocalEvent<ChangelingCarapaceComponent, AttackAttemptEvent>(OnShieldAttack);
        SubscribeLocalEvent<GunComponent, ShotAttemptedEvent>(OnShieldShot);
        InitializeTricks();
        InitializeFollowers();
        SubscribeLocalEvent<ChangelingEvolutionComponent, Content.Shared.Changeling.ShadowMealCheck>(OnShadowMeal);
        SubscribeLocalEvent<MobStateComponent, Content.Shared.Weapons.Melee.Events.AttackedEvent>(OnFeastHit);
        SubscribeLocalEvent<ChangelingLentFaceComponent, ComponentShutdown>(OnFaceRemoved);
        SubscribeLocalEvent<ChangelingCompelledComponent, DamageChangedEvent>(OnCompelledDamage);
    }

    private static ChangelingForm RequiredForm(ChangelingPower power)
    {
        return power switch
        {
            ChangelingPower.LendFace or ChangelingPower.RecordFauna or ChangelingPower.Monster or ChangelingPower.InspectLocus => ChangelingForm.Envy,
            ChangelingPower.Carapace or ChangelingPower.Shield or ChangelingPower.SealWounds or
                ChangelingPower.ShedShell or ChangelingPower.ShieldShove => ChangelingForm.Greed,
            ChangelingPower.Eye or ChangelingPower.Sidestep or ChangelingPower.Hamstring or
                ChangelingPower.Feint or ChangelingPower.FollowThrough => ChangelingForm.Wrath,
            ChangelingPower.Recruit or ChangelingPower.Compel or ChangelingPower.DisarmMind or ChangelingPower.Spear or
                ChangelingPower.SpearFan or ChangelingPower.HookSpear or ChangelingPower.TendonThread => ChangelingForm.Lust,
            ChangelingPower.Breach or ChangelingPower.Rush or ChangelingPower.Stomp or ChangelingPower.Shoulder or
                ChangelingPower.Brace or ChangelingPower.HurlDebris => ChangelingForm.Sloth,
            ChangelingPower.Brood or ChangelingPower.Eat or ChangelingPower.Sniff or ChangelingPower.Spit or ChangelingPower.Inhale or ChangelingPower.Jaws or ChangelingPower.Beam => ChangelingForm.Hunger,
            ChangelingPower.ShadowTrap or ChangelingPower.ViewEye or ChangelingPower.ShadowEye or ChangelingPower.ShadowSnare or ChangelingPower.ShadowWatch or ChangelingPower.ShadowRealm => ChangelingForm.Pride,
            _ => ChangelingForm.Honk,
        };
    }

    private bool CanUsePower(Entity<ChangelingEvolutionComponent> ent, EntityUid performer, ChangelingPower power,
        out ChangelingGenomeComponent genome)
    {
        genome = default!;
        if (performer != ent.Owner || !_mobs.IsAlive(ent) || !TryGenome(ent, out _, out genome))
            return false;
        if (ent.Comp.Worm)
            return power == ChangelingPower.Bite ||
                power is ChangelingPower.Eat or ChangelingPower.Occupy && !_containers.IsEntityOrParentInContainer(ent.Owner);

        if (HasComp<ChangelingMonstrosityComponent>(ent))
            return (power is ChangelingPower.MonsterBite or ChangelingPower.MonsterGrasp or ChangelingPower.MonsterSweep) &&
                !_containers.IsEntityOrParentInContainer(ent.Owner);

        return !HasComp<ChangelingMorphComponent>(ent) && !_containers.IsEntityOrParentInContainer(ent.Owner) &&
            genome.Forms.Contains(RequiredForm(power));
    }

    private void OnInstantPower(Entity<ChangelingEvolutionComponent> ent, ref ChangelingInstantPowerEvent args)
    {
        if (args.Handled || !CanUsePower(ent, args.Performer, args.Power, out var genome))
            return;

        args.Handled = args.Power switch
        {
            ChangelingPower.Monster => BecomeMonster(ent, genome),
            ChangelingPower.Bite => BiteHolder(ent),
            ChangelingPower.Carapace => Carapace(ent, genome, false),
            ChangelingPower.Shield => Carapace(ent, genome, true),
            ChangelingPower.Eye => AbsoluteEye(ent, genome),
            ChangelingPower.Sniff => Sniff(ent),
            ChangelingPower.Brood => CallBrood(ent),
            ChangelingPower.ViewEye => ViewEye(ent),
            ChangelingPower.ShadowRealm => SummonShadowRealm(ent, genome),
            ChangelingPower.HonkExit => HonkExit(ent, genome),
            ChangelingPower.SealWounds => SealWounds(ent, genome),
            ChangelingPower.ShedShell => ShedShell(ent),
            ChangelingPower.FollowThrough => GrowChitin(ent),
            ChangelingPower.Stomp => Stomp(ent),
            ChangelingPower.Brace => Brace(ent),
            _ => false,
        };
    }

    private void OnEntityPower(Entity<ChangelingEvolutionComponent> ent, ref ChangelingEntityPowerEvent args)
    {
        if (args.Handled || args.Target == ent.Owner || TerminatingOrDeleted(args.Target) ||
            !CanUsePower(ent, args.Performer, args.Power, out var genome))
            return;

        var target = args.Target;
        if (args.Power is (ChangelingPower.InspectLocus or ChangelingPower.RecordFauna or ChangelingPower.Eat or
            ChangelingPower.Compel or ChangelingPower.DisarmMind or ChangelingPower.TendonThread or ChangelingPower.Hamstring) &&
            ChangelingSkills.IsIpc(EntityManager, target))
            return;

        args.Handled = args.Power switch
        {
            ChangelingPower.LendFace => LendFace(ent.Owner, genome, target),
            ChangelingPower.RecordFauna => RecordFauna(ent, genome, target),
            ChangelingPower.Eat => EatOrganic(ent, target),
            ChangelingPower.Occupy => BeginOccupation(ent, target),
            ChangelingPower.Spear when HasComp<MobStateComponent>(target) =>
                Charge(ent, args.Power, Transform(target).Coordinates, target, 0.65),
            ChangelingPower.Breach => IsOrdinaryWall(target)
                ? Charge(ent, args.Power, Transform(target).Coordinates, target, 1.25)
                : PowerHint(ent, "changeling-need-wall"),
            ChangelingPower.Inhale when HasComp<MobStateComponent>(target) =>
                Charge(ent, args.Power, Transform(target).Coordinates, target, 0.55),
            ChangelingPower.Jaws when HasComp<MobStateComponent>(target) => ClampingJaws(ent, target),
            ChangelingPower.ShadowSnare => ShadowSnare(ent, target),
            ChangelingPower.HonkPie when HasComp<MobStateComponent>(target) => HonkPie(ent, target),
            ChangelingPower.MonsterBite when HasComp<MobStateComponent>(target) => MonsterBite(ent, target),
            ChangelingPower.MonsterGrasp when HasComp<MobStateComponent>(target) => MonsterGrasp(ent, target),
            ChangelingPower.InspectLocus => InspectLocus(ent, target, genome),
            ChangelingPower.ShieldShove => HasComp<ChangelingCarapaceComponent>(ent)
                ? ShieldBash(ent, target) : PowerHint(ent, "changeling-need-shell"),
            ChangelingPower.Hamstring when _mobs.IsAlive(target) => ApplyPiercingDamage(ent, target, 8, 4),
            ChangelingPower.Feint when _mobs.IsAlive(target) => Trip(ent, target),
            ChangelingPower.Compel => Compel(ent, target),
            ChangelingPower.Recruit => StartRecruitment(ent, target, genome),
            ChangelingPower.DisarmMind => DisarmMind(ent, target),
            ChangelingPower.HookSpear => Repel(ent, target),
            ChangelingPower.TendonThread => TendonThread(target),
            ChangelingPower.Shoulder => Shoulder(ent, target),
            _ => false,
        };
    }

    private void OnWorldPower(Entity<ChangelingEvolutionComponent> ent, ref ChangelingWorldPowerEvent args)
    {
        if (args.Handled || !CanUsePower(ent, args.Performer, args.Power, out var genome))
            return;

        var point = args.Target;
        args.Handled = args.Power switch
        {
            ChangelingPower.HurlDebris => HurlDebris(ent, point),
            ChangelingPower.ShadowTrap => SetShadowTrap(ent, point),
            ChangelingPower.Spit => Spit(ent, point),
            ChangelingPower.Sidestep => Sidestep(ent, point),
            ChangelingPower.SpearFan when CanUseUltimate(ent, genome, 25) => Charge(ent, args.Power, point, null, 0.9),
            ChangelingPower.Rush when CanUseUltimate(ent, genome, 28) => Charge(ent, args.Power, point, null, 1.15),
            ChangelingPower.Beam when genome.Profile.BeamReady <= _timing.CurTime && CanUseUltimate(ent, genome, 32) => Charge(ent, args.Power, point, null, 2.4),
            ChangelingPower.ShadowEye => ShadowEye(ent, point),
            ChangelingPower.ShadowWatch => SetShadowWatch(ent, point),
            ChangelingPower.HonkWall => PlaceHonkWall(ent, point),
            ChangelingPower.HonkDecoy => FakeHonk(point),
            ChangelingPower.MonsterSweep => MonsterSweep(ent, point),
            ChangelingPower.PeelTrap => MakePeel(point),
            ChangelingPower.ConfettiBurst => ScatterConfetti(ent, point),
            ChangelingPower.MimeDouble => PlaceMimeDouble(ent, point),
            _ => false,
        };
    }

    private bool Charge(EntityUid user, ChangelingPower power, EntityCoordinates point, EntityUid? target, double seconds)
    {
        var action = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(seconds),
            new ChangelingChargedPowerEvent(power, GetNetCoordinates(point)), user, target: target)
        {
            BreakOnMove = power is not (ChangelingPower.Spear or ChangelingPower.Inhale),
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
            DistanceThreshold = null,
        };
        if (!_doAfter.TryStartDoAfter(action))
            return false;
        _audio.PlayPvs(ChargeSound, user);
        switch (power)
        {
            case ChangelingPower.Beam:
                DrawLine(user, point, 8, "ChangelingBeamCharge");
                break;
            case ChangelingPower.Rush:
                DrawLine(user, point, ChangelingSkills.RushRange, "ChangelingRushCharge");
                break;
            case ChangelingPower.SpearFan:
                if (GetDirection(user, point, out _, out var direction))
                    foreach (var angle in ChangelingSkills.FanAngles)
                    {
                        var ray = new Angle(angle).RotateVec(direction);
                        var reach = (int) ClearDistance(_transform.GetMapCoordinates(user), ray, 5);
                        DrawLine(user, ray, reach, "ChangelingSpearCharge");
                    }
                break;
        }
        return true;
    }

    private void OnChargeFinished(Entity<ChangelingEvolutionComponent> ent, ref ChangelingChargedPowerEvent args)
    {
        if (args.Handled || args.Cancelled || !CanUsePower(ent, args.User, args.Power, out var genome) ||
            !TryGetEntity(args.Location.NetEntity, out var anchor))
            return;
        var point = new EntityCoordinates(anchor.Value, args.Location.Position);

        if (args.Target is { } target && !TerminatingOrDeleted(target))
        {
            args.Handled = args.Power switch
            {
                ChangelingPower.Spear when _interaction.InRangeUnobstructed(ent.Owner, target, 3.8f) => Pierce(ent, target),
                ChangelingPower.Breach when _interaction.InRangeUnobstructed(ent.Owner, target, 1.75f) => BreakWall(ent, target),
                ChangelingPower.Inhale when _interaction.InRangeUnobstructed(ent.Owner, target, 6) => Inhale(ent, target),
                _ => false,
            };
            return;
        }

        switch (args.Power)
        {
            case ChangelingPower.SpearFan when CanUseUltimate(ent, genome, 25):
                args.Handled = SpearFan(ent, point);
                if (args.Handled)
                    SpendUltimate(ent, genome, 25);
                break;
            case ChangelingPower.Rush when CanUseUltimate(ent, genome, 28):
                args.Handled = Rush(ent, point);
                if (args.Handled)
                    SpendUltimate(ent, genome, 28);
                break;
            case ChangelingPower.Beam when genome.Profile.BeamReady <= _timing.CurTime && CanUseUltimate(ent, genome, 32):
                args.Handled = Beam(ent, genome, point);
                break;
        }
    }

    private bool CanUseUltimate(EntityUid owner, ChangelingGenomeComponent genome, int cost)
    {
        if (genome.UltimateReady > _timing.CurTime)
            return PowerHint(owner, "changeling-ultimate-wait",
                ("seconds", (int) Math.Ceiling((genome.UltimateReady - _timing.CurTime).TotalSeconds)));
        if (Biomass(owner) >= cost)
            return true;
        _popup.PopupEntity(Loc.GetString("changeling-biomass-short", ("need", cost), ("have", Biomass(owner))), owner, owner);
        return false;
    }

    private void SetUltimateCooldown(EntityUid action, string? id, ChangelingGenomeComponent genome)
    {
        var beam = id == BeamAction && genome.Profile.BeamReady > genome.UltimateReady;
        var end = beam ? genome.Profile.BeamReady : genome.UltimateReady;
        if (end > _timing.CurTime)
            _actions.SetCooldown(action, end - (beam ? ChangelingSkills.BeamRecovery : ChangelingSkills.Recovery), end);
    }

    private void SpendUltimate(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, int cost)
    {
        genome.UltimateReady = _timing.CurTime + ChangelingSkills.Recovery;
        foreach (var action in ent.Comp.FormActions)
        {
            var id = MetaData(action).EntityPrototype?.ID;
            if (ChangelingSkills.UltimateCost(id) > 0)
                SetUltimateCooldown(action, id, genome);
        }
        AddBiomass(ent, genome, -cost);
    }

    private bool Carapace(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, bool shield)
    {
        if (shield && !CanUseUltimate(ent, genome, 28))
            return false;
        if (!GrowCarapace(ent.Owner, shield))
            return false;
        if (shield)
            SpendUltimate(ent, genome, 28);
        return true;
    }

    internal bool GrowCarapace(EntityUid body) => GrowCarapace(body, false);

    private bool GrowCarapace(EntityUid body, bool shield)
    {
        var armor = EnsureComp<ChangelingCarapaceComponent>(body);
        if (armor.Shield && !shield)
            return false;
        if (TryComp<ChangelingVitalsComponent>(body, out var vitals))
        {
            vitals.Shell = true;
            Dirty(body, vitals);
        }
        armor.Shield = shield;
        armor.End = _timing.CurTime + TimeSpan.FromSeconds(shield ? 7 : 12);
        QueueDel(armor.Visual);
        armor.Visual = null;
        if (shield)
            EnsureComp<ChangelingDiamondComponent>(body);
        else
            armor.Visual = SpawnAttachedTo("ChangelingCarapaceVisual", new EntityCoordinates(body, Vector2.Zero));
        _movement.RefreshMovementSpeedModifiers(body);
        return true;
    }

    private void OnCarapaceShutdown(Entity<ChangelingCarapaceComponent> ent, ref ComponentShutdown args)
    {
        QueueDel(ent.Comp.Visual);
        if (TerminatingOrDeleted(ent.Owner))
            return;
        RemComp<ChangelingDiamondComponent>(ent);
        if (TryComp<ChangelingVitalsComponent>(ent, out var vitals))
        {
            vitals.Shell = false;
            Dirty(ent, vitals);
        }
    }

    private static readonly EntProtoId ChitinArmor = "ClothingOuterArmorChangeling";

    private void OnChitinHit(Entity<ChangelingChitinComponent> ent, ref DamageModifyEvent args)
    {
        if (_prototypes.Index(ChitinArmor)
            .TryComp<Content.Shared.Armor.ArmorComponent>(out var armor, EntityManager.ComponentFactory))
            args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, armor.Modifiers);
    }

    private void OnChitinSpeed(Entity<ChangelingChitinComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
        => args.ModifySpeed(0.7375f, 0.7375f);

    private void OnChitinRemoved(Entity<ChangelingChitinComponent> ent, ref ComponentShutdown args)
    {
        QueueDel(ent.Comp.Visual);
        if (!TerminatingOrDeleted(ent.Owner))
            SetChitin(ent.Owner, false);
    }

    private void OnArmorHit(Entity<ChangelingCarapaceComponent> ent, ref DamageModifyEvent args)
    {
        if (ent.Comp.Shield)
            args.Damage *= 0.28f;
        else if (args.Origin is { } source && !TerminatingOrDeleted(source))
        {
            var delta = _transform.GetWorldPosition(source) - _transform.GetWorldPosition(ent);
            if (delta.LengthSquared() > 0.01f && Vector2.Dot(Vector2.Normalize(delta), _transform.GetWorldRotation(ent).ToWorldVec()) > 0)
                args.Damage *= 0.52f;
        }
    }

    private void OnArmorSpeed(Entity<ChangelingCarapaceComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
        => args.ModifySpeed(ent.Comp.Shield ? 0.46f : 0.86f, ent.Comp.Shield ? 0.46f : 0.86f);

    private void OnHeavyHaul(Entity<ChangelingHeavyHaulComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (_pulling.GetPulling(ent.Owner) != null)
            args.ModifySpeed(1.42f, 1.42f);
    }

    private void OnShieldAttack(Entity<ChangelingCarapaceComponent> ent, ref AttackAttemptEvent args)
    {
        if (ent.Comp.Shield)
            args.Cancel();
    }

    private void OnShieldShot(Entity<GunComponent> ent, ref ShotAttemptedEvent args)
    {
        if (TryComp<ChangelingCarapaceComponent>(args.User, out var armor) && armor.Shield)
            args.Cancel();
    }

    private bool AbsoluteEye(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (!CanUseUltimate(ent, genome, 25))
            return false;
        EnsureComp<ChangelingAbsoluteEyeComponent>(ent);
        EnsureComp<ChangelingEyeDurationComponent>(ent).End = _timing.CurTime + TimeSpan.FromSeconds(11);
        SpendUltimate(ent, genome, 25);
        return true;
    }

    internal bool TendonThread(EntityUid target)
    {
        if (!_mobs.IsAlive(target) || ChangelingSkills.IsIpc(EntityManager, target) || !Slow(target, 4, 0.62f))
            return false;

        var thread = EnsureComp<ChangelingThreadComponent>(target);
        thread.End = _timing.CurTime + TimeSpan.FromSeconds(4);
        Dirty(target, thread);
        return true;
    }

    private bool Slow(EntityUid target, double seconds, float speed)
        => _slowdown.TryUpdateMovementSpeedModDuration(target, MovementModStatusSystem.TaserSlowdown, TimeSpan.FromSeconds(seconds), speed);

    private bool ClampingJaws(EntityUid user, EntityUid target)
    {
        if (_mobs.IsDead(target) || !Slow(user, 1.6, 0.1f))
            return false;
        _stun.TryAddParalyzeDuration(target, TimeSpan.FromSeconds(1.6), drop: false);
        SpawnAtPosition("ChangelingJawsVisual", new EntityCoordinates(target, Vector2.Zero));
        _audio.PlayPvs(EatSound, user);
        return true;
    }

    private bool Inhale(EntityUid user, EntityUid target)
    {
        if (_mobs.IsDead(target))
            return false;
        var delta = _transform.GetWorldPosition(user) - _transform.GetWorldPosition(target);
        if (delta.LengthSquared() < 0.49f)
            return false;
        DrawLine(target, Transform(user).Coordinates, Math.Min(6, (int) Math.Ceiling(delta.Length())), "ChangelingInhaleVisual");
        _throwing.TryThrow(target, Vector2.Normalize(delta) * Math.Min(5.5f, delta.Length() - 0.6f),
            9f, compensateFriction: true, recoil: false, doSpin: false);
        Slow(target, 1.8, 0.48f);
        return true;
    }

    private bool Pierce(EntityUid user, EntityUid target)
    {
        if (_mobs.IsDead(target))
            return false;

        var start = _transform.GetMapCoordinates(user);
        var end = _transform.GetMapCoordinates(target);
        var delta = end.Position - start.Position;
        if (delta.LengthSquared() < 0.01f)
            return false;
        Strike(ChangelingStrike.Lance, start, delta);
        var pinned = !_interaction.InRangeUnobstructed(end,
            new MapCoordinates(end.Position + Vector2.Normalize(delta), end.MapId), 1.1f);
        if (pinned)
            _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(1.6), drop: false);
        else
            _sealBlood.TryModifyBleedAmount(target, 3);

        return ApplyPiercingDamage(user, target, 26, pinned ? 1.6 : 0);
    }

    private bool ApplyPiercingDamage(EntityUid user, EntityUid target, int amount, double hold)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Piercing", amount);
        _damage.TryChangeDamage(target, damage, origin: user);
        if (hold > 0)
            Slow(target, hold, 0.1f);
        return true;
    }

    private bool SpearFan(EntityUid user, EntityCoordinates at)
    {
        if (!GetDirection(user, at, out var center, out var direction))
            return false;

        var hit = new HashSet<EntityUid>();
        foreach (var angle in ChangelingSkills.FanAngles)
        {
            var ray = new Angle(angle).RotateVec(direction);
            var length = ClearDistance(center, ray, 5);
            Strike(ChangelingStrike.Lance, center, ray * length);
            foreach (var target in LineEntities(user, center, ray, length, 0.55f).ToArray())
            {
                if (!HasComp<MobStateComponent>(target) || _mobs.IsDead(target) || !hit.Add(target))
                    continue;

                ApplyPiercingDamage(user, target, 30, 2);
                _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(1), drop: false);
            }
        }
        return true;
    }

    private bool IsOrdinaryWall(EntityUid entity)
    {
        if (!HasComp<WallComponent>(entity) || MetaData(entity).EntityPrototype is not { } prototype)
            return false;
        return ChangelingSkills.Breakable(_prototypes, prototype);
    }

    private bool BreakWall(EntityUid user, EntityUid target)
    {
        if (!IsOrdinaryWall(target))
            return false;
        return SmashObstacle(user, target);
    }

    private bool RushObstacle(EntityUid uid)
    {
        const CollisionGroup mask = CollisionGroup.MobMask | CollisionGroup.InteractImpassable;
        return !TerminatingOrDeleted(uid) && !EntityManager.IsQueuedForDeletion(uid) &&
            !HasComp<MobStateComponent>(uid) && TryComp<PhysicsComponent>(uid, out var physics) &&
            physics.CanCollide && physics.Hard && (physics.CollisionLayer & (int) mask) != 0;
    }

    private bool ResistsRush(EntityUid uid)
    {
        if (!HasComp<DestructibleComponent>(uid) || !HasComp<DamageableComponent>(uid))
            return true;
        if (MetaData(uid).EntityPrototype is not { } prototype)
            return false;
        return _prototypes.EnumerateParents(prototype, includeSelf: true)
            .Any(p => p.ID.StartsWith("WallReinforced", StringComparison.Ordinal));
    }

    private bool SmashObstacle(EntityUid user, EntityUid target)
    {
        var at = Transform(target).Coordinates;
        var threshold = _destructible.DestroyedAt(target);
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Structural", threshold > 900 && threshold < FixedPoint2.MaxValue ? threshold : 900);
        _damage.TryChangeDamage(target, damage, ignoreResistances: true, origin: user);
        SpawnAtPosition("ChangelingWallDebris", at);
        _audio.PlayPvs(WallBreak, at, AudioParams.Default.WithMaxDistance(22));
        return !RushObstacle(target);
    }

    private bool Rush(EntityUid user, EntityCoordinates at)
    {
        if (!GetDirection(user, at, out var center, out var direction) ||
            Transform(user).GridUid is not { } gridId || !TryComp<MapGridComponent>(gridId, out var grid))
            return false;

        var trampled = new HashSet<EntityUid>();
        var obstacles = new HashSet<EntityUid>();
        var destination = Transform(user).Coordinates;
        var gridAngle = _transform.GetWorldRotation(gridId);
        var step = (-gridAngle).RotateVec(direction);
        var origin = new EntityCoordinates(gridId, Vector2.Transform(center.Position, _transform.GetInvWorldMatrix(gridId)));
        var previous = origin.Position.Floored();
        for (var i = 1; i <= ChangelingSkills.RushRange * 4; i++)
        {
            var next = new EntityCoordinates(gridId, origin.Position + step * (i * 0.25f));
            if (!_map.TryGetTileRef(gridId, grid, next, out var tile) || tile.Tile.IsEmpty)
                break;
            if (previous == tile.GridIndices)
            {
                destination = next;
                continue;
            }
            previous = tile.GridIndices;
            var middle = new EntityCoordinates(gridId, tile.GridIndices.X + 0.5f, tile.GridIndices.Y + 0.5f);
            var occupants = _lookup.GetEntitiesInRange(_transform.ToMapCoordinates(middle), 0.65f);
            obstacles.Clear();
            foreach (var structure in _map.GetAnchoredEntities(gridId, grid, tile.GridIndices))
            {
                if (RushObstacle(structure))
                    obstacles.Add(structure);
            }

            foreach (var other in occupants)
            {
                if (other == user || !RushObstacle(other) || Transform(other).Anchored ||
                    _containers.IsEntityOrParentInContainer(other))
                    continue;
                if (_map.TryGetTileRef(gridId, grid, Transform(other).Coordinates, out var atTile) &&
                    atTile.GridIndices == tile.GridIndices)
                    obstacles.Add(other);
            }

            var blocker = obstacles.FirstOrDefault(ResistsRush);
            if (blocker == EntityUid.Invalid)
                blocker = obstacles.FirstOrDefault(obstacle => !SmashObstacle(user, obstacle));
            if (blocker != EntityUid.Invalid)
            {
                _popup.PopupEntity(Loc.GetString("changeling-rush-stopped", ("obstacle", Name(blocker))), user, user);
                _audio.PlayPvs(WallBreak, next);
                _stun.TryAddParalyzeDuration(user, TimeSpan.FromSeconds(1.2), drop: false);
                break;
            }

            foreach (var occupant in occupants)
            {
                if (occupant == user || !HasComp<MobStateComponent>(occupant) || !trampled.Add(occupant))
                    continue;
                _throwing.TryThrow(occupant, direction * 2, 6, recoil: false, doSpin: false);
                _stun.TryUpdateParalyzeDuration(occupant, TimeSpan.FromSeconds(1.5));
            }
            var trace = SpawnAtPosition("ChangelingRushTrail", next);
            _transform.SetWorldRotation(trace, direction.ToAngle());
            destination = middle;
        }
        _transform.SetCoordinates(user, destination);
        if (HasPair(user, ChangelingPair.Bastion))
            GrowCarapace(user, false);
        return true;
    }

    private bool Beam(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, EntityCoordinates at)
    {
        if (!GetDirection(ent, at, out var center, out var direction))
            return false;
        if (!TryGenome(ent, out var mind, out _) || genome.Profile.BeamReady > _timing.CurTime)
            return false;

        genome.Profile.BeamReady = _timing.CurTime + ChangelingSkills.BeamRecovery;
        SpendUltimate(ent, genome, 32);
        DrawLine(ent, at, 8, BeamEffect);
        var devour = EntityManager.System<ChangelingDevourSystem>();
        var meals = 0;
        foreach (var target in LineEntities(ent, center, direction, 8, 0.85f).ToArray())
        {
            if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target) ||
                Transform(target).Anchored || _containers.IsEntityOrParentInContainer(target) ||
                HasComp<ChangelingHonkDoubleComponent>(target) || ChangelingSkills.IsIpc(EntityManager, target))
                continue;

            if (HasComp<MobStateComponent>(target))
            {
                if (HasComp<HumanoidAppearanceComponent>(target))
                {
                    if (devour.DevourByBeam(ent, target))
                        meals++;
                    continue;
                }

                var controlled = _mind.TryGetMind(target, out _, out _);
                if (!controlled && !HasComp<ButcherableComponent>(target))
                    continue;
                if (!_mobs.IsDead(target))
                    _mobs.ChangeMobState(target, MobState.Dead, origin: ent.Owner);
                if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target) || !_mobs.IsDead(target))
                    continue;
                if (controlled)
                {
                    EntityManager.System<AbsorbedVoiceSystem>().Remember(mind, genome, target);
                    meals++;
                }
                ChangeReserve(ent, OrganicValue(target));
                QueueDel(target);
                continue;
            }

            var amount = OrganicValue(target);
            if (amount <= 0)
                continue;
            ChangeReserve(ent, amount);
            QueueDel(target);
        }

        genome.BeamMeals += meals;
        Refresh(ent, genome);
        if (meals > 0 && TryComp<SatiationComponent>(ent, out var needs))
            _satiation.SetValue((ent.Owner, needs), ChangelingSkills.BiomassType, ChangelingSkills.Reserve(EntityManager, ent));
        _popup.PopupEntity(Loc.GetString("changeling-beam-spent", ("count", meals),
            ("bonus", genome.BeamMeals * ChangelingSkills.RegenPerMeal)), ent.Owner, ent.Owner);
        return true;
    }

    private bool Sniff(EntityUid body)
    {
        EnsureComp<ChangelingScentComponent>(body).Until = _timing.CurTime + TimeSpan.FromSeconds(10);
        TrackBlood(body, true);
        return true;
    }

    private void TrackBlood(EntityUid body, bool active)
    {
        if (!TryComp<ChangelingVitalsComponent>(body, out var vitals))
            return;

        var center = _transform.GetMapCoordinates(body);
        MapCoordinates[] prey = active ? _lookup.GetEntitiesInRange<DamageableComponent>(center, 14)
            .Where(other => other.Owner != body && other.Comp.TotalDamage >= 5 &&
                HasComp<MobStateComponent>(other.Owner) && !_mobs.IsDead(other.Owner) &&
                !_containers.IsEntityOrParentInContainer(other.Owner))
            .Select(other => _transform.GetMapCoordinates(other.Owner))
            .OrderBy(point => Vector2.DistanceSquared(center.Position, point.Position)).Take(12).ToArray() : [];
        if (vitals.Prey.SequenceEqual(prey))
            return;
        vitals.Prey = prey;
        Dirty(body, vitals);
    }

    private bool Sidestep(EntityUid body, EntityCoordinates point)
    {
        if (!GetDirection(body, point, out var center, out var direction) ||
            !_interaction.InRangeUnobstructed(body, point, 3f) || !GetClearTile(point, out _))
            return false;
        var trace = SpawnAtPosition("ChangelingSidestepVisual", Transform(body).Coordinates);
        _transform.SetWorldRotation(trace, direction.ToAngle());
        var destination = _transform.ToMapCoordinates(point);
        _transform.SetMapCoordinates(body, destination);
        return true;
    }

    private bool GetDirection(EntityUid body, EntityCoordinates at, out MapCoordinates center, out Vector2 direction)
    {
        center = _transform.GetMapCoordinates(body);
        var target = _transform.ToMapCoordinates(at);
        var delta = target.Position - center.Position;
        direction = Vector2.Zero;
        if (target.MapId != center.MapId || delta.LengthSquared() < 0.04f)
            return false;
        direction = Vector2.Normalize(delta);
        return true;
    }

    private IEnumerable<EntityUid> LineEntities(EntityUid body, MapCoordinates center, Vector2 direction, float length, float width)
    {
        return _lookup.GetEntitiesInRange(center, length)
            .Where(item => item != body)
            .Select(item => (Item: item, Offset: _transform.GetWorldPosition(item) - center.Position))
            .Select(item => (item.Item, item.Offset, Ahead: Vector2.Dot(item.Offset, direction)))
            .Where(item => item.Ahead is > 0 && item.Ahead <= length &&
                (item.Offset - direction * item.Ahead).LengthSquared() <= width * width &&
                _interaction.InRangeUnobstructed(body, item.Item, length + 0.1f))
            .OrderBy(item => item.Ahead).Select(item => item.Item);
    }

    private void DrawLine(EntityUid body, EntityCoordinates at, int length, EntProtoId effect)
    {
        if (GetDirection(body, at, out _, out var direction))
            DrawLine(body, direction, length, effect);
    }

    private void DrawLine(EntityUid body, Vector2 direction, int length, EntProtoId effect)
    {
        var atBody = Transform(body).Coordinates;
        var gridAngle = _transform.GetWorldRotation(atBody.EntityId);
        var vector = (-gridAngle).RotateVec(direction);
        for (var i = 1; i <= length; i++)
        {
            var point = new EntityCoordinates(atBody.EntityId, atBody.Position + vector * i);
            if (!_interaction.InRangeUnobstructed(body, point, length + 0.2f))
                break;
            var segment = SpawnAtPosition(effect, point);
            _transform.SetWorldRotation(segment, direction.ToAngle());
        }
    }

    private void ClearPowers(EntityUid body)
    {
        RemComp<ChangelingChitinComponent>(body);
        var refresh = RemComp<ChangelingCarapaceComponent>(body);
        refresh |= RemComp<ChangelingHeavyHaulComponent>(body);
        if (refresh)
            _movement.RefreshMovementSpeedModifiers(body);
        RemComp<ChangelingAbsoluteEyeComponent>(body);
        RemComp<ChangelingEyeDurationComponent>(body);
        ClearShadow(body);
        ClearFollowers(body);
        if (TryComp<ChangelingRemoteEyeComponent>(body, out var remote))
            LeaveEye(body, remote);
        if (RemComp<ChangelingScentComponent>(body))
            TrackBlood(body, false);
    }

    private void OnBodyDeleting(Entity<ChangelingEvolutionComponent> ent, ref EntityTerminatingEvent args)
    {
        ClearEye(ent);
        ClearFollowers(ent.Owner);
        if (ent.Comp.Dragon)
            ReleaseStomach(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var threads = EntityQueryEnumerator<ChangelingThreadComponent>();
        while (threads.MoveNext(out var victim, out var thread))
            if (thread.End <= now)
                RemComp<ChangelingThreadComponent>(victim);

        var shells = EntityQueryEnumerator<ChangelingChitinComponent>();
        while (shells.MoveNext(out var body, out var shell))
            if (shell.End <= now)
                RemComp<ChangelingChitinComponent>(body);

        var armor = EntityQueryEnumerator<ChangelingCarapaceComponent>();
        while (armor.MoveNext(out var owner, out var carapace))
        {
            if (carapace.End > now)
                continue;
            RemComp<ChangelingCarapaceComponent>(owner);
            _movement.RefreshMovementSpeedModifiers(owner);
        }
        var sight = EntityQueryEnumerator<ChangelingEyeDurationComponent>();
        while (sight.MoveNext(out var owner, out var eye))
        {
            if (eye.End > now)
                continue;
            RemComp<ChangelingAbsoluteEyeComponent>(owner);
            RemComp<ChangelingEyeDurationComponent>(owner);
        }
        UpdateFollowers(now);
        UpdateCompelled(now);
        UpdateDragonMeals();
        UpdateTricks(now);
        UpdateFaces(now);
        UpdateSpit(now);
        UpdateMonsters(now);
        UpdateCarriers(now);
    }
}
