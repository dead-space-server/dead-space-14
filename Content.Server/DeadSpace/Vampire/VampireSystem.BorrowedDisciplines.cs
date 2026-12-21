// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Physics;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private SharedPhysicsSystem _disciplinePhysics = default!;
    [Dependency] private TurfSystem _disciplineTurf = default!;

    private static readonly EntProtoId ReturnSigil = "VampireReturnSigil";
    private static readonly Angle[] EscapeTurns = [Angle.Zero, Angle.FromDegrees(50), Angle.FromDegrees(-50)];

    private void InitializeBorrowedDisciplines()
    {
        SubscribeLocalEvent<VampireCursedBloodComponent, DamageChangedEvent>(OnCursedBloodDamage);
        SubscribeLocalEvent<VampireReturnSigilComponent, ComponentShutdown>(OnReturnSigilShutdown);
        SubscribeLocalEvent<VampireRamPayloadComponent, ThrowDoHitEvent>(OnRamCollision);
        SubscribeLocalEvent<VampireRamPayloadComponent, LandEvent>(OnRamLand);
        SubscribeLocalEvent<VampireRamPayloadComponent, StopThrowEvent>(OnRamStop);
        SubscribeLocalEvent<VampireBloodChallengeComponent, DamageModifyEvent>(OnChallengeDamage);
        SubscribeLocalEvent<VampireDreadFlightComponent, UpdateCanMoveEvent>(OnDreadMove);
        SubscribeLocalEvent<VampireDreadFlightComponent, ComponentShutdown>(OnDreadShutdown);
        SubscribeLocalEvent<VampireVeiledReflexComponent, DamageModifyEvent>(OnVeiledReflex);
    }

    private bool CurseBlood(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell, TimeSpan duration)
    {
        if (caster.Comp.Clan != VampireClan.Tremere || !HasComp<DamageableComponent>(target) ||
            HasComp<VampireCursedBloodComponent>(target))
            return false;

        var curse = AddComp<VampireCursedBloodComponent>(target);
        curse.Caster = caster;
        curse.EndsAt = _timing.CurTime + duration;
        curse.Power = spell.Magnitude;
        _popup.PopupEntity(Loc.GetString("vampire-detonation-victim"), target, target);
        return true;
    }

    private void OnCursedBloodDamage(Entity<VampireCursedBloodComponent> target, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased && args.Origin is { } source && source != target.Owner &&
            _timing.CurTime < target.Comp.EndsAt)
            target.Comp.Triggered = true;
    }

    private void BurstCurse(Entity<VampireCursedBloodComponent> target)
    {
        const float radius = 2.3f;
        var centre = _transform.GetMapCoordinates(target);
        if (centre.MapId == MapId.Nullspace || _containers.IsEntityInContainer(target) || !HasCompatibleBlood(target.Owner))
            return;

        PlayMagic(VampireEffect.Eruption, Transform(target).Coordinates);
        var source = TerminatingOrDeleted(target.Comp.Caster) ? target.Owner : target.Comp.Caster;
        _damage.TryChangeDamage(target.Owner, new DamageSpecifier { DamageDict = { ["Piercing"] = target.Comp.Power } }, origin: source);
        foreach (var other in _lookup.GetEntitiesInRange<MobStateComponent>(centre, radius))
        {
            if (other.Owner == target.Owner || other.Owner == target.Comp.Caster || !_mobs.IsAlive(other) || !HasCompatibleBlood(other.Owner) ||
                !_interaction.InRangeUnobstructed(centre, _transform.GetMapCoordinates(other), radius,
                    predicate: uid => uid == target.Owner || uid == other.Owner))
                continue;

            _damage.TryChangeDamage(other.Owner, new DamageSpecifier { DamageDict = { ["Blunt"] = target.Comp.Power / 2f } }, origin: source);
        }
    }

    private bool HasReturnSigil(EntityUid caster) =>
        TryComp<VampireComponent>(caster, out var vampire) && vampire.ReturnSigil is { } marker && !TerminatingOrDeleted(marker);

    private bool UseReturnSigil(Entity<VampireComponent> caster, VampireInvocation spell, Entity<ActionComponent> action)
    {
        if (caster.Comp.Clan != VampireClan.Tremere || _containers.IsEntityInContainer(caster))
            return false;

        var current = Transform(caster).Coordinates;
        if (!HasReturnSigil(caster.Owner))
        {
            if (!TryGetFloor(caster, current, 1f, out var floor) || !SigilCanReceive(floor))
                return false;

            var sigil = SpawnAtPosition(ReturnSigil, floor);
            var component = Comp<VampireReturnSigilComponent>(sigil);
            component.Caster = caster;
            component.Action = action.Owner;
            caster.Comp.ReturnSigil = sigil;
            if (Exists(action.Owner))
            {
                _actions.SetUseDelay(action.Owner, TimeSpan.FromSeconds(3 / caster.Comp.PowerMultiplier));
                _actions.SetToggled(action.Owner, true);
            }
            return true;
        }

        var active = caster.Comp.ReturnSigil.GetValueOrDefault();
        var destination = Transform(active).Coordinates;
        var origin = _transform.ToMapCoordinates(current);
        var marked = _transform.ToMapCoordinates(destination);
        if (origin.MapId != marked.MapId || Vector2.DistanceSquared(origin.Position, marked.Position) > spell.Range * spell.Range ||
            !SigilCanReceive(destination) ||
            _lookup.GetEntitiesInRange<MobStateComponent>(marked, 0.55f).Any(mob => mob.Owner != caster.Owner && _mobs.IsAlive(mob)))
        {
            _popup.PopupEntity(Loc.GetString("vampire-sigil-blocked"), caster, caster);
            return false;
        }

        PlayMagic(VampireEffect.Blink, current);
        _transform.SetCoordinates(caster, destination);
        _disciplinePhysics.SetLinearVelocity(caster, Vector2.Zero);
        Del(active);
        return true;
    }

    private bool SigilCanReceive(EntityCoordinates destination) =>
        _disciplineTurf.GetTileRef(destination) is { } tile && !tile.Tile.IsEmpty && !_disciplineTurf.IsSpace(tile) &&
        !_disciplineTurf.IsTileBlocked(tile, CollisionGroup.MobMask);

    private void OnReturnSigilShutdown(Entity<VampireReturnSigilComponent> marker, ref ComponentShutdown args)
    {
        if (!TryComp<VampireComponent>(marker.Comp.Caster, out var vampire) || vampire.ReturnSigil != marker.Owner)
            return;

        vampire.ReturnSigil = null;
        if (Exists(marker.Comp.Action) && !TerminatingOrDeleted(marker.Comp.Action))
        {
            var delay = TimeSpan.FromSeconds(22 / vampire.PowerMultiplier);
            _actions.SetUseDelay(marker.Comp.Action, delay);
            _actions.SetCooldown(marker.Comp.Action, delay);
            _actions.SetToggled(marker.Comp.Action, false);
            RefreshBloodCost((marker.Comp.Caster, vampire), marker.Comp.Action);
        }
    }

    private bool LaunchLivingRam(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell)
    {
        if (caster.Comp.Clan != VampireClan.Brujah || HasComp<ThrownItemComponent>(target) ||
            HasComp<ThrownItemComponent>(caster) || _containers.IsEntityInContainer(target) ||
            !TryComp<PhysicsComponent>(target, out var body) || body.BodyType != BodyType.KinematicController)
            return false;

        var direction = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(caster.Owner);
        if (direction.LengthSquared() < 0.0625f)
            return false;

        direction = Vector2.Normalize(direction);
        var payload = EnsureComp<VampireRamPayloadComponent>(target);
        payload.Caster = caster;
        payload.Impact = spell.Magnitude;
        _throwing.TryThrow(target, direction * 4f, 9.5f, caster, recoil: false, playSound: false, doSpin: false);
        if (!HasComp<ThrownItemComponent>(target))
        {
            RemComp(target, payload);
            return false;
        }

        _throwing.TryThrow(caster.Owner, direction * 2.8f, 7.5f, playSound: false, doSpin: false);
        _popup.PopupEntity(Loc.GetString("vampire-ram-victim"), target, target);
        return true;
    }

    private void OnRamCollision(Entity<VampireRamPayloadComponent> payload, ref ThrowDoHitEvent args)
    {
        if (args.Component.Thrower != payload.Comp.Caster || args.Target == payload.Comp.Caster || payload.Comp.Spent)
            return;

        payload.Comp.Spent = true;
        PlayMagic(VampireEffect.LivingRam, Transform(payload).Coordinates);
        var source = TerminatingOrDeleted(payload.Comp.Caster) ? payload.Owner : payload.Comp.Caster;
        var impact = new DamageSpecifier { DamageDict = { ["Blunt"] = payload.Comp.Impact } };
        _damage.TryChangeDamage(payload.Owner, impact, origin: source);
        _stun.TryKnockdown(payload.Owner, TimeSpan.FromSeconds(1.7), drop: false);
        if (_mobs.IsAlive(args.Target))
        {
            _damage.TryChangeDamage(args.Target, impact, origin: source);
            _stun.TryKnockdown(args.Target, TimeSpan.FromSeconds(1.7), drop: false);
        }
        RemCompDeferred<VampireRamPayloadComponent>(payload);
    }

    private void OnRamLand(Entity<VampireRamPayloadComponent> payload, ref LandEvent args)
    {
        payload.Comp.Spent = true;
        RemCompDeferred<VampireRamPayloadComponent>(payload);
    }

    private void OnRamStop(Entity<VampireRamPayloadComponent> payload, ref StopThrowEvent args)
    {
        payload.Comp.Spent = true;
        RemCompDeferred<VampireRamPayloadComponent>(payload);
    }

    private bool StartBloodChallenge(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell, TimeSpan duration)
    {
        if (caster.Comp.Clan != VampireClan.Brujah || HasComp<VampireBloodChallengeComponent>(target))
            return false;

        var challenge = AddComp<VampireBloodChallengeComponent>(target);
        challenge.Caster = caster;
        challenge.EndsAt = _timing.CurTime + duration;
        challenge.Multiplier = 1f + spell.Magnitude / 100f;
        if (_vampireHands.TryGetActiveItem(target, out var held) &&
            (HasComp<GunComponent>(held) || HasComp<MeleeWeaponComponent>(held)))
            _vampireHands.TryDrop(target, held.Value, checkActionBlocker: false);

        _popup.PopupEntity(Loc.GetString("vampire-challenge-victim"), target, target);
        return true;
    }

    private void OnChallengeDamage(Entity<VampireBloodChallengeComponent> target, ref DamageModifyEvent args)
    {
        if (args.Origin != target.Comp.Caster || _timing.CurTime >= target.Comp.EndsAt)
            return;

        var damage = new DamageSpecifier();
        foreach (var (type, amount) in args.Damage.DamageDict)
            damage.DamageDict[type] = amount > 0 && IsPhysicalDamage(type) ? amount * target.Comp.Multiplier : amount;

        args.Damage = damage;
    }

    private bool DriveFromShadow(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell, TimeSpan duration)
    {
        if (caster.Comp.Clan != VampireClan.Nosferatu || !CheckBorrowedShadow(caster) ||
            _containers.IsEntityInContainer(target) || HasComp<VampireDreadFlightComponent>(target) ||
            !_vampireBlocker.CanMove(target) || !EscapeDirection(target, caster, out _))
            return false;

        var dread = AddComp<VampireDreadFlightComponent>(target);
        dread.Caster = caster;
        dread.EndsAt = _timing.CurTime + duration;
        dread.Speed = spell.Magnitude;
        _vampireBlocker.UpdateCanMove(target);
        _popup.PopupEntity(Loc.GetString("vampire-dread-victim"), target, target);
        return true;
    }

    private bool EscapeDirection(EntityUid target, EntityUid caster, out Vector2 direction)
    {
        direction = Vector2.Zero;
        if (TerminatingOrDeleted(caster) || !TryComp<PhysicsComponent>(target, out var body) || body.BodyStatus != BodyStatus.OnGround)
            return false;

        var transform = Transform(target);
        var location = _transform.GetMapCoordinates(transform);
        var threat = _transform.GetMapCoordinates(caster);
        var away = location.Position - threat.Position;
        if (threat.MapId != location.MapId || away.LengthSquared() < 0.0625f)
            return false;

        var worldRotation = _transform.GetWorldRotation(transform.ParentUid);
        var local = (-worldRotation).RotateVec(Vector2.Normalize(away));
        foreach (var turn in EscapeTurns)
        {
            var candidate = turn.RotateVec(local);
            if (TryGetFloor(target, transform.Coordinates.Offset(candidate * 0.85f), 1.4f, out var floor) && SigilCanReceive(floor))
            {
                direction = worldRotation.RotateVec(candidate);
                return true;
            }
        }
        return false;
    }

    private void OnDreadMove(Entity<VampireDreadFlightComponent> target, ref UpdateCanMoveEvent args)
    {
        if (target.Comp.EndsAt > _timing.CurTime)
            args.Cancel();
    }

    private void OnDreadShutdown(Entity<VampireDreadFlightComponent> target, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(target.Owner))
            return;

        target.Comp.EndsAt = TimeSpan.Zero;
        if (target.Comp.Moving)
        {
            _disciplinePhysics.SetLinearVelocity(target, Vector2.Zero);
            var movement = new SpriteMoveEvent(TryComp<InputMoverComponent>(target, out var mover) && mover.HasDirectionalMovement);
            RaiseLocalEvent(target, ref movement);
        }
        _vampireBlocker.UpdateCanMove(target);
    }

    private bool ArmVeiledReflex(Entity<VampireComponent> caster, VampireInvocation spell, TimeSpan duration)
    {
        if (caster.Comp.Clan != VampireClan.Nosferatu || !CheckBorrowedShadow(caster) ||
            HasComp<VampireVeiledReflexComponent>(caster))
            return false;

        var reflex = AddComp<VampireVeiledReflexComponent>(caster);
        reflex.EndsAt = _timing.CurTime + duration;
        reflex.Evasions = Math.Max(1, (int) spell.Magnitude);
        return true;
    }

    private bool CheckBorrowedShadow(EntityUid caster)
    {
        if (IsInShadow(Transform(caster).Coordinates))
            return true;

        _popup.PopupEntity(Loc.GetString("vampire-needs-shadow"), caster, caster);
        return false;
    }

    private void OnVeiledReflex(Entity<VampireVeiledReflexComponent> vampire, ref DamageModifyEvent args)
    {
        if (args.Origin is not { } attacker || attacker == vampire.Owner || vampire.Comp.Evasions <= 0 ||
            _timing.CurTime >= vampire.Comp.EndsAt || !args.Damage.DamageDict.Any(pair => pair.Value > 0 && IsPhysicalDamage(pair.Key)))
            return;

        var avoided = new DamageSpecifier();
        foreach (var (type, amount) in args.Damage.DamageDict)
        {
            if (amount <= 0 || !IsPhysicalDamage(type))
                avoided.DamageDict[type] = amount;
        }

        args.Damage = avoided;
        vampire.Comp.Evasions--;
        PlayMagic(VampireEffect.VeiledReflex, Transform(vampire).Coordinates);
        _popup.PopupEntity(Loc.GetString("vampire-reflex-avoided"), vampire, vampire);
    }

    private static bool IsPhysicalDamage(string kind) => kind is "Blunt" or "Piercing" or "Slash";

    private void UpdateBorrowedDisciplines()
    {
        var now = _timing.CurTime;
        var curses = EntityQueryEnumerator<VampireCursedBloodComponent>();
        while (curses.MoveNext(out var victim, out var curse))
        {
            if (!curse.Triggered && now < curse.EndsAt)
                continue;

            RemCompDeferred<VampireCursedBloodComponent>(victim);
            if (curse.Triggered)
            {
                curse.Triggered = false;
                curse.EndsAt = TimeSpan.Zero;
                BurstCurse((victim, curse));
            }
        }

        var challenges = EntityQueryEnumerator<VampireBloodChallengeComponent>();
        while (challenges.MoveNext(out var challenged, out var challenge))
        {
            if (now >= challenge.EndsAt)
                RemCompDeferred<VampireBloodChallengeComponent>(challenged);
        }

        var reflexes = EntityQueryEnumerator<VampireVeiledReflexComponent>();
        while (reflexes.MoveNext(out var reflexOwner, out var reflex))
        {
            if (reflex.Evasions <= 0 || now >= reflex.EndsAt)
                RemCompDeferred<VampireVeiledReflexComponent>(reflexOwner);
        }

        var flights = EntityQueryEnumerator<VampireDreadFlightComponent>();
        while (flights.MoveNext(out var fleeing, out var dread))
        {
            if (now >= dread.EndsAt || !_mobs.IsAlive(fleeing) || _containers.IsEntityInContainer(fleeing) ||
                TryComp<PullableComponent>(fleeing, out var pulled) && pulled.BeingPulled ||
                !EscapeDirection(fleeing, dread.Caster, out var direction))
            {
                RemCompDeferred<VampireDreadFlightComponent>(fleeing);
                continue;
            }

            _disciplinePhysics.SetLinearVelocity(fleeing, direction * dread.Speed);
            if (!HasComp<NoRotateOnMoveComponent>(fleeing))
                _transform.SetWorldRotation(fleeing, direction.ToWorldAngle());
            if (!dread.Moving)
            {
                dread.Moving = true;
                var movement = new SpriteMoveEvent(true);
                RaiseLocalEvent(fleeing, ref movement);
            }
        }
    }
}
