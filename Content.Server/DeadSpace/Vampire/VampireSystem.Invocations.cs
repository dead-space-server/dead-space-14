// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Limbs;
using System.Numerics;
using Content.Shared.Actions.Events;
using Content.Shared.Administration.Systems;
using Content.Shared.Body.Components;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;
using LegacyStatusEffectsSystem = Content.Shared.StatusEffect.StatusEffectsSystem;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private LegacyStatusEffectsSystem _legacyStatusEffects = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private LimbWoundSystem _limbs = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;

    [Dependency] private VampireBarrierSystem _bloodBarrier = default!;
    [Dependency] private MovementModStatusSystem _vampireSlow = default!;

    private static readonly EntProtoId Slow = "VampireClingingBloodStatus";
    private static readonly EntProtoId Mute = "StatusEffectMuted";
    private static readonly EntProtoId Mist = "VampireVeilEffect";

    private bool ApplyClingingBlood(EntityUid target, TimeSpan duration) =>
        _vampireSlow.TryUpdateMovementSpeedModDuration(target, Slow, duration, 0.72f, 0.65f);

    private void InitializeInvocations()
    {
        SubscribeLocalEvent<VampireComponent, VampireSelfInvocationEvent>(OnSelfInvocation);
        SubscribeLocalEvent<VampireComponent, VampireTargetInvocationEvent>(OnTargetInvocation);
        SubscribeLocalEvent<VampireComponent, VampireWorldInvocationEvent>(OnWorldInvocation);
        SubscribeLocalEvent<VampireComponent, VampireRecallDoAfterEvent>(OnRecallComplete);
        SubscribeLocalEvent<VampireActionComponent, ActionPerformedEvent>(OnInvocationPerformed);
    }

    private bool CanInvoke(Entity<VampireComponent> caster, VampireInvocation spell) =>
        caster.Comp.Profile != null && _mobs.IsAlive(caster) && CanSpend(caster, InvocationCost(caster, spell));

    private float InvocationCost(Entity<VampireComponent> caster, VampireInvocation spell) =>
        spell.Effect switch
        {
            VampireEffect.SigilReturn when HasReturnSigil(caster.Owner) => 0,
            VampireEffect.Mark or VampireEffect.Glyph or VampireEffect.Damage or VampireEffect.Drain or
                VampireEffect.Silence or VampireEffect.StolenWhisper or VampireEffect.BloodDetonation => RitualCost(caster.Comp, spell.Blood),
            _ => spell.Blood,
        };

    private void FinishInvocation(Entity<VampireComponent> caster, VampireInvocation spell, EntityCoordinates position, float? cost = null)
    {
        if (spell.Overt)
        {
            Reveal(caster);
            Witness(caster);
        }

        PlayMagic(spell.Effect, position);
        ChangeBlood(caster, -(cost ?? InvocationCost(caster, spell)));
    }

    private void OnSelfInvocation(Entity<VampireComponent> caster, ref VampireSelfInvocationEvent args)
    {
        var spell = ScaleInvocation(caster.Comp, args.Spell);
        if (args.Handled)
            return;

        if (StopGreaterRite(caster, spell.Effect))
        {
            args.Handled = true;
            return;
        }

        if (!CanInvoke(caster, spell))
            return;

        if (spell.Effect == VampireEffect.Recall)
        {
            args.Handled = StartRecall(caster, args.Action, TimeSpan.FromSeconds(spell.Seconds));
            return;
        }

        if (spell.Effect == VampireEffect.SigilReturn)
        {
            var cost = InvocationCost(caster, spell);
            if (UseReturnSigil(caster, spell, args.Action))
            {
                FinishInvocation(caster, spell, Transform(caster).Coordinates, cost);
                args.Handled = true;
            }
            return;
        }

        if (spell.Effect is VampireEffect.BatForm or VampireEffect.BloodForm or VampireEffect.HoundForm)
        {
            args.Handled = MorphVampire(caster, spell);
            return;
        }

        if (!InvokeOnSelf(caster, spell))
            return;

        FinishInvocation(caster, spell, Transform(caster).Coordinates);
        args.Handled = true;
    }

    private bool InvokeOnSelf(Entity<VampireComponent> caster, VampireInvocation spell)
    {
        var duration = TimeSpan.FromSeconds(spell.Seconds);
        var position = Transform(caster).Coordinates;
        switch (spell.Effect)
        {
            case VampireEffect.VeiledReflex:
                return ArmVeiledReflex(caster, spell, duration);
            case VampireEffect.BloodBond:
                return BeginBloodBond(caster);
            case VampireEffect.MassHysteria:
                return InvokeMassHysteria(caster, position, spell);
            case VampireEffect.BloodMarch:
                InvokeBloodMarch(caster, position, spell);
                return true;
            case VampireEffect.EternalDarkness:
                PulseEternalDarkness(caster, position);
                caster.Comp.EternalDarknessPulse = _timing.CurTime + TimeSpan.FromSeconds(1);
                SetGreaterRiteToggled(caster, EternalDarknessLesson, true);
                return true;
            case VampireEffect.Claws:
                return ManifestClaws(caster, position);
            case VampireEffect.BloodArmor:
                if (caster.Comp.BloodArmorUntil > _timing.CurTime)
                    return false;
                caster.Comp.BloodArmorUntil = _timing.CurTime + duration;
                RefreshCombatState(caster);
                return true;
            case VampireEffect.FamiliarSwap:
                return SwapWithFamiliar(caster);
            case VampireEffect.HealingCoffin:
                return caster.Comp.Coffin is { } coffin &&
                       TryComp<VampireHavenComponent>(coffin, out var haven) &&
                       BeginRest(caster, (coffin, haven), empowered: true);
            case VampireEffect.Bloodquake:
                return BurstBlood(caster, position, spell, knockdown: true);
            case VampireEffect.Camouflage:
                return ToggleHavenDisguise(caster);
            case VampireEffect.DeepMend:
                return Mend(caster, spell.Magnitude, deep: true);
            case VampireEffect.Rebirth:
                _rejuvenate.PerformRejuvenate(caster);
                return true;
            case VampireEffect.Heal:
                return Mend(caster, spell.Magnitude);
            case VampireEffect.Haste:
                if (caster.Comp.HasteUntil is not null)
                    return false;
                caster.Comp.Haste = spell.Magnitude;
                caster.Comp.HasteUntil = _timing.CurTime + duration;
                _speed.RefreshMovementSpeedModifiers(caster);
                return true;
            case VampireEffect.BloodTrail:
                return StartHunt(caster, spell.Range, trails: true);
            case VampireEffect.HonkParade:
                PlayHonk(position);
                for (var i = 0; i < 6; i++)
                {
                    var offset = Angle.FromDegrees(i * 60f).ToVec() * 0.9f;
                    if (TryGetFloor(caster, position.Offset(offset), 2f, out var tile))
                        SpawnAtPosition("VampireHonkPeel", tile);
                }
                ScatterBats(position, 8);
                return true;
            case VampireEffect.Hunt:
                return StartHunt(caster, spell.Range);
            case VampireEffect.Sense:
                var prey = 0;
                foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, spell.Range))
                {
                    if (target.Owner != caster.Owner && !HasComp<VampireComponent>(target.Owner) &&
                        _mobs.IsAlive(target.Owner) && HasCompatibleBlood(target.Owner))
                        prey++;
                }
                _popup.PopupEntity(Loc.GetString("vampire-sense-count", ("count", prey)), caster, caster);
                return true;
            case VampireEffect.Veil:
                SpawnAtPosition(Mist, position);
                return true;
            case VampireEffect.Call:
                ScatterBats(position, (int) spell.Magnitude);
                return true;
            case VampireEffect.Sanguine:
                return _stamina.TryTakeStamina(caster, -spell.Magnitude, visual: false);
            default:
                return false;
        }
    }

    private void OnTargetInvocation(Entity<VampireComponent> caster, ref VampireTargetInvocationEvent args)
    {
        var spell = ScaleInvocation(caster.Comp, args.Spell);
        var inRange = spell.Effect == VampireEffect.FamiliarPuppet
            ? CanCastThroughFamiliar(caster, args.Target, spell.Range)
            : _interaction.InRangeUnobstructed(caster.Owner, args.Target, range: spell.Range);
        if (!args.Handled && spell.Effect == VampireEffect.OrganTrophy &&
            inRange && CanInvoke(caster, spell) && ConsumeTrophy(caster, args.Target))
        {
            FinishInvocation(caster, spell, Transform(caster).Coordinates);
            args.Handled = true;
            return;
        }

        var support = spell.Effect is VampireEffect.Rouse or VampireEffect.Soothe;
        var requiresBlood = spell.RequiresCompatibleBlood || spell.Effect is
            VampireEffect.Rouse or VampireEffect.Soothe or VampireEffect.Command or VampireEffect.Tendrils or
            VampireEffect.LeapingMark or VampireEffect.Drain or VampireEffect.Mark;
        if (args.Handled || !CanInvoke(caster, spell) || args.Target == caster.Owner ||
            (support ? _mobs.IsDead(args.Target) : !_mobs.IsAlive(args.Target)) || !inRange ||
            (requiresBlood && !CheckBloodSpellTarget(caster, args.Target)) ||
            !InvokeOnTarget(caster, args.Target, spell))
            return;

        FinishInvocation(caster, spell, Transform(args.Target).Coordinates);
        args.Handled = true;
    }

    private bool InvokeOnTarget(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell)
    {
        var duration = TimeSpan.FromSeconds(spell.Seconds);
        if (spell.Effect is VampireEffect.Puppet or VampireEffect.Lure or VampireEffect.FamiliarPuppet)
            return BeginDomination(caster, target, spell, duration);

        var ownThrall = TryComp<VampireThrallComponent>(target, out var thrall) && thrall.Sire == caster.Owner;
        var protectedKin = caster.Comp.Sire == target || ownThrall ||
            TryComp<VampireComponent>(target, out var child) && child.Sire == caster.Owner;
        if (spell.Effect is VampireEffect.Rouse or VampireEffect.Soothe or VampireEffect.Command)
        {
            if (!ownThrall && (spell.Effect == VampireEffect.Command || !protectedKin))
            {
                _popup.PopupEntity(Loc.GetString("vampire-own-thrall-required"), caster, caster);
                return false;
            }

            if (spell.Effect == VampireEffect.Rouse)
                return Mend(target, spell.Magnitude);

            if (spell.Effect == VampireEffect.Soothe)
            {
                var unstunned = _stun.TryUnstun(target);
                return _stamina.TryTakeStamina(target, -spell.Magnitude, visual: false) || unstunned;
            }
        }
        else if (protectedKin)
            return false;

        switch (spell.Effect)
        {
            case VampireEffect.BloodDetonation:
                return CurseBlood(caster, target, spell, duration);
            case VampireEffect.LivingRam:
                return LaunchLivingRam(caster, target, spell);
            case VampireEffect.BloodChallenge:
                return StartBloodChallenge(caster, target, spell, duration);
            case VampireEffect.DreadFlight:
                return DriveFromShadow(caster, target, spell, duration);
            case VampireEffect.Pacify:
                return _legacyStatusEffects.TryAddStatusEffect<PacifiedComponent>(
                    target, "Pacified", duration, true);
            case VampireEffect.Tendrils:
                if (!ApplyClingingBlood(target, duration))
                    return false;
                _stun.TryKnockdown(target, TimeSpan.FromSeconds(1.5 * caster.Comp.PowerMultiplier), drop: false);
                return true;
            case VampireEffect.TrophySkull:
                LaunchTrophySkull(caster, target, spell, duration);
                return true;
            case VampireEffect.LeapingMark:
                var jump = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(caster.Owner);
                _throwing.TryThrow(caster.Owner, jump, 10f, playSound: false, doSpin: false);
                caster.Comp.BrandedTarget = target;
                caster.Comp.BrandExpires = _timing.CurTime + duration;
                ApplyClingingBlood(target, TimeSpan.FromSeconds(2 * caster.Comp.PowerMultiplier));
                return true;
            case VampireEffect.Mesmerize:
                return Mesmerize(caster, target, duration);
            case VampireEffect.HonkPie:
                PlayHonk(Transform(target).Coordinates);
                var pie = SpawnAtPosition("FoodPieBananaCream", Transform(caster).Coordinates);
                var trajectory = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(caster.Owner);
                _throwing.TryThrow(pie, trajectory, 10f, caster, recoil: false);
                return true;
            case VampireEffect.Damage:
            {
                var bruiser = caster.Comp.Clan == VampireClan.Brujah;
                var marked = caster.Comp.Clan == VampireClan.Tremere && caster.Comp.BrandedTarget == target &&
                    caster.Comp.BrandExpires > _timing.CurTime;
                var damage = spell.Magnitude * 1.65f + (marked ? 16 * caster.Comp.PowerMultiplier : 0);
                if (!_damage.TryChangeDamage(target, new DamageSpecifier
                    { DamageDict = { [bruiser ? "Blunt" : "Piercing"] = damage } }, origin: caster.Owner))
                    return false;

                if (marked)
                {
                    caster.Comp.BrandedTarget = null;
                    PlayMagic(VampireEffect.Mark, Transform(target).Coordinates);
                }
                return true;
            }
            case VampireEffect.Drain:
                return _bloodstream.TryModifyBloodLevel(target, -(int) spell.Magnitude);
            case VampireEffect.Slow:
                return ApplyClingingBlood(target, duration);
            case VampireEffect.StolenWhisper:
                if (caster.Comp.Learned.ContainsKey(WhisperRank))
                    duration *= 2.5;
                goto case VampireEffect.Silence;
            case VampireEffect.Silence:
                return _status.TryAddStatusEffectDuration(target, Mute, duration);
            case VampireEffect.ColdPanic:
                if (!TryComp<StaminaComponent>(target, out var stamina))
                    return false;

                var previousDamage = stamina.StaminaDamage;
                var panicDamage = IsMaintenance(caster) ? 80f * caster.Comp.PowerMultiplier : spell.Magnitude;
                _stamina.TakeStaminaDamage(target, panicDamage, stamina, source: caster.Owner, visual: false);
                if (stamina.StaminaDamage <= previousDamage)
                    return false;

                _popup.PopupEntity(Loc.GetString("vampire-terror-victim"), target, target);
                return true;
            case VampireEffect.Terror:
                var terror = caster.Comp.Clan == VampireClan.Nosferatu && IsMaintenance(caster)
                    ? spell.Magnitude * 1.5f
                    : spell.Magnitude;
                if (!_stamina.TryTakeStamina(target, terror, visual: false, source: caster.Owner))
                    return false;
                _popup.PopupEntity(Loc.GetString("vampire-terror-victim"), target, target);
                return true;
            case VampireEffect.Repel:
            case VampireEffect.Pull:
            case VampireEffect.Command:
                var delta = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(caster.Owner);
                var sign = spell.Effect == VampireEffect.Repel ? 1 : -1;
                if (delta.LengthSquared() < 0.1f)
                    return false;
                _throwing.TryThrow(target, Vector2.Normalize(delta) * spell.Magnitude * sign, 5f, caster,
                    recoil: false, playSound: false, doSpin: false);
                if (spell.Effect == VampireEffect.Pull && duration > TimeSpan.Zero)
                    _stun.TryKnockdown(target, duration, drop: false);
                if (spell.Effect == VampireEffect.Command)
                    _popup.PopupEntity(Loc.GetString("vampire-command-felt", ("sire", Name(caster))), target, target);
                return true;
            case VampireEffect.DarkTrip:
                return _stun.TryUpdateParalyzeDuration(target, duration, drop: false);
            case VampireEffect.Daze:
                return _stun.TryKnockdown(target, duration, drop: false);
            case VampireEffect.Mark:
                caster.Comp.BrandedTarget = target;
                caster.Comp.BrandExpires = _timing.CurTime + duration;
                return true;
            default:
                return false;
        }
    }

    private void OnWorldInvocation(Entity<VampireComponent> caster, ref VampireWorldInvocationEvent args)
    {
        var spell = ScaleInvocation(caster.Comp, args.Spell);
        if (args.Handled || !CanInvoke(caster, spell))
            return;

        if (spell.Effect == VampireEffect.BloodBarrier)
        {
            if (!_bloodBarrier.TryFindTile(args.Target, out var tile, out var center) ||
                !_bloodBarrier.CanPlace(caster, tile, center, spell.Range))
                return;

            SpawnAtPosition("VampireBloodBarrier", center);
            FinishInvocation(caster, spell, center);
            args.Handled = true;
            return;
        }

        if (!TryGetFloor(caster, args.Target, spell.Range, out var floor))
            return;

        switch (spell.Effect)
        {
            case VampireEffect.BloodTithe:
            case VampireEffect.ScarletSynod:
                if (!InvokeTremerePrimordial(caster, floor, spell))
                    return;
                break;
            case VampireEffect.BlindNight:
                if (!InvokeBlindNight(caster, floor, spell))
                    return;
                break;
            case VampireEffect.RunningDecoy:
                if (!SendDecoy(caster, floor))
                    return;
                break;
            case VampireEffect.Familiar:
                if (!ConjureFamiliar(caster, floor))
                    return;
                break;
            case VampireEffect.HonkSlip:
                SpawnAtPosition("VampireHonkPeel", floor);
                PlayHonk(floor);
                break;
            case VampireEffect.Eruption:
                if (!BurstBlood(caster, floor, spell, knockdown: false))
                    return;
                break;
            case VampireEffect.Blink:
                if (caster.Comp.Clan == VampireClan.Nosferatu &&
                    (!IsInShadow(Transform(caster).Coordinates) || !IsInShadow(floor)))
                {
                    _popup.PopupEntity(Loc.GetString("vampire-needs-shadow"), caster, caster);
                    return;
                }

                if (_lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(floor, 0.65f).Count > 0)
                    return;
                PlayMagic(VampireEffect.Blink, Transform(caster).Coordinates);
                _transform.SetCoordinates(caster.Owner, floor);
                break;
            case VampireEffect.Dash:
                var delta = _transform.ToMapCoordinates(floor).Position - _transform.GetWorldPosition(caster.Owner);
                if (delta.LengthSquared() < 0.25f)
                    return;
                _throwing.TryThrow(caster.Owner, delta, spell.Magnitude, playSound: false, doSpin: false);
                break;
            case VampireEffect.Blackout:
                if (!DouseLights(floor, spell.Magnitude, TimeSpan.FromSeconds(spell.Seconds)))
                    return;
                break;
            case VampireEffect.ShadowSnare:
                if (!SnareShadows(caster, floor, spell))
                    return;
                break;
            case VampireEffect.Glyph:
                PlaceWard(caster, floor, spell.Seconds);
                break;
            case VampireEffect.Decoy:
                ScatterBats(floor, (int) spell.Magnitude);
                break;
            case VampireEffect.Veil:
                SpawnAtPosition(Mist, floor);
                break;
            case VampireEffect.VaultMist:
                var mist = SpawnAtPosition("VampireVaultMist", floor);
                Comp<TimedDespawnComponent>(mist).Lifetime = spell.Seconds;
                break;
            default:
                return;
        }

        FinishInvocation(caster, spell, floor);
        args.Handled = true;
    }

    private bool BurstBlood(Entity<VampireComponent> caster, EntityCoordinates position, VampireInvocation spell, bool knockdown)
    {
        var hit = false;
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, spell.Magnitude))
        {
            if (IsRiteAlly(caster, target.Owner) || !_mobs.IsAlive(target) || !HasCompatibleBlood(target.Owner) ||
                !_interaction.InRangeUnobstructed(target.Owner, position, range: spell.Magnitude))
                continue;

            var type = knockdown ? "Blunt" : "Heat";
            _damage.TryChangeDamage(target.Owner, new DamageSpecifier { DamageDict = { [type] = (knockdown ? 54 : 42) * caster.Comp.PowerMultiplier } },
                ignoreResistances: true, origin: caster);
            if (knockdown)
                _stun.TryKnockdown(target.Owner, TimeSpan.FromSeconds(spell.Seconds), drop: false);
            else
                _bloodstream.TryModifyBloodLevel(target.Owner, -caster.Comp.ScaleWhole(22));
            SpawnAtPosition(BloodbreakFx, Transform(target).Coordinates);
            hit = true;
        }

        return hit;
    }

    private bool Mend(EntityUid target, float amount, bool deep = false)
    {
        var healing = new DamageSpecifier
        {
            DamageDict = { ["Slash"] = -amount, ["Piercing"] = -amount, ["Blunt"] = -amount, ["Heat"] = -amount, ["Holy"] = -amount },
        };
        var healed = _damage.TryChangeDamage(target, healing, interruptsDoAfters: false);
        if (!deep)
            return healed;

        if (TryComp<LimbBodyComponent>(target, out var limbs))
        {
            healed |= _limbs.BleedTotal(target, limbs) > 0;
            _limbs.ClearInsides(target, limbs);
        }

        if (TryComp<BloodstreamComponent>(target, out var bloodstream) && bloodstream.BleedAmount > 0)
            healed |= _bloodstream.TryModifyBleedAmount((target, bloodstream), -bloodstream.BleedAmount);

        var unstunned = _stamina.TryExitStaminaCritical(target);
        unstunned |= _status.TryRemoveStatusEffect(target, SharedStunSystem.StunId);
        if (HasComp<StunnedComponent>(target))
            unstunned |= _stun.TryUnstun(target);
        if (HasComp<KnockedDownComponent>(target))
        {
            _stun.SetKnockdownTime(target, TimeSpan.Zero);
            _stun.SetAutoStand(target, true);
            _stun.TryStanding(target);
            unstunned = true;
        }
        return healed || unstunned;
    }

    private void OnInvocationPerformed(Entity<VampireActionComponent> action, ref ActionPerformedEvent args)
    {
        if (_actions.GetEvent(action.Owner) is not VampireSelfInvocationEvent { Spell.Effect: VampireEffect.Recall } invocation ||
            !TryComp<VampireComponent>(args.Performer, out var vampire))
            return;

        var castTime = ScaleInvocation(vampire, invocation.Spell).Seconds;
        _actions.SetCooldown(action.Owner, TimeSpan.FromSeconds(castTime));
    }

    private bool StartRecall(Entity<VampireComponent> caster, EntityUid action, TimeSpan duration)
    {
        if (caster.Comp.Coffin is not { } coffin || !Exists(coffin) ||
            Transform(coffin).MapID != Transform(caster).MapID || _containers.IsEntityInContainer(caster))
            return false;

        var delay = new DoAfterArgs(EntityManager, caster, duration, new VampireRecallDoAfterEvent(GetNetEntity(action)), caster)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        };
        return _doAfter.TryStartDoAfter(delay);
    }

    private void OnRecallComplete(Entity<VampireComponent> caster, ref VampireRecallDoAfterEvent args)
    {
        if (args.Handled || !TryGetEntity(args.Action, out var actionUid) ||
            _actions.GetAction(actionUid.Value, logError: false) is not { } action || action.Comp.AttachedEntity != caster.Owner)
            return;

        if (args.Cancelled || caster.Comp.Coffin is not { } coffin || TerminatingOrDeleted(coffin) ||
            Transform(coffin).MapID != Transform(caster).MapID || _containers.IsEntityInContainer(caster) ||
            _actions.GetEvent(action.Owner) is not VampireSelfInvocationEvent invocation || !CanInvoke(caster, invocation.Spell))
        {
            _actions.RemoveCooldown((action.Owner, action.Comp));
            return;
        }

        _transform.DropNextTo(caster.Owner, coffin);
        FinishInvocation(caster, invocation.Spell, Transform(caster).Coordinates);
        _actions.StartUseDelay((action.Owner, action.Comp));
        args.Handled = true;
    }

}
