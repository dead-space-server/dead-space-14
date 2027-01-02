// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Changeling;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Mobs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Spawners;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingDebrisComponent : Component
{
    public Vector2 Direction;
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private GunSystem _gun = default!;

    [Dependency] private BloodstreamSystem _sealBlood = default!;
    [Dependency] private StatusEffectsSystem _stunEffects = default!;

    private bool InspectLocus(EntityUid user, EntityUid target, ChangelingGenomeComponent genome)
    {
        if (!HasComp<MobStateComponent>(target) || !TryGenome(user, out var mind, out _))
            return false;

        if (GetLoci(target).TryGetValue(mind, out var form))
        {
            genome.KnownDonors[form] = Name(target);
            _popup.PopupEntity(Loc.GetString("changeling-locus-present", ("form", FormName(form))), user, user);
            if (TryComp<ChangelingEvolutionComponent>(user, out var evolution))
                Refresh((user, evolution), genome);
        }
        else
            _popup.PopupEntity(Loc.GetString("changeling-locus-absent"), user, user);
        return true;
    }

    private bool SealWounds(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (Biomass(ent) < 7)
            return PowerHint(ent, "changeling-biomass-short", ("need", 7), ("have", Biomass(ent)));

        var healing = new DamageSpecifier();
        healing.DamageDict.Add("Slash", -16);
        healing.DamageDict.Add("Piercing", -12);
        healing.DamageDict.Add("Blunt", -14);
        healing.DamageDict.Add("Heat", -8);
        _damage.TryChangeDamage(ent.Owner, healing);
        _sealBlood.TryModifyBleedAmount(ent.Owner, -6);
        if (TryComp<LimbBodyComponent>(ent, out var limbs))
        {
            var selected = -1;
            var worst = 0f;
            for (var i = 0; i < limbs.Organs.Count; i++)
            {
                var organ = limbs.Organs[i];
                if (organ.Missing || (limbs.Present & (LimbOrganMask) (1 << i)) == 0)
                    continue;
                var score = organ.Damage + (organ.Ruptured ? 100 : 0);
                if (score <= worst)
                    continue;
                selected = i;
                worst = score;
            }
            if (selected >= 0)
                EntityManager.System<LimbWoundSystem>().ApplyOrganEdit(ent.Owner, (LimbOrgan) selected,
                    new LimbOrganEdit { Damage = -22, SetRuptured = true, SetBleedStopped = true, BleedStopped = true });
        }
        AddBiomass(ent, genome, -7);
        return true;
    }

    private bool BreakStun(EntityUid body)
    {
        return HasComp<StunnedComponent>(body) &&
            (_stunEffects.TryRemoveStatusEffect(body, SharedStunSystem.StunId) || _stun.TryUnstun(body));
    }

    private bool ShedShell(EntityUid user)
    {
        if (!HasComp<ChangelingCarapaceComponent>(user))
            return PowerHint(user, "changeling-need-shell");

        RemComp<ChangelingCarapaceComponent>(user);
        _movement.RefreshMovementSpeedModifiers(user);
        BreakStun(user);
        SpawnAtPosition("ChangelingWallDebris", Transform(user).Coordinates);
        var stamina = EntityManager.System<Content.Shared.Damage.Systems.SharedStaminaSystem>();
        stamina.TryExitStaminaCritical(user);
        stamina.TakeStaminaDamage(user, -100f, visual: false, ignoreResist: true);
        return true;
    }

    private bool GrowChitin(EntityUid user)
    {
        if (HasComp<ChangelingChitinComponent>(user))
            return false;

        var shell = AddComp<ChangelingChitinComponent>(user);
        shell.End = _timing.CurTime + TimeSpan.FromSeconds(50);
        shell.Visual = SpawnAttachedTo("ChangelingChitinVisual", new EntityCoordinates(user, Vector2.Zero));
        SetChitin(user, true);
        return true;
    }

    private void SetChitin(EntityUid user, bool active)
    {
        var vitals = EnsureComp<ChangelingVitalsComponent>(user);
        vitals.Chitin = active;
        Dirty(user, vitals);
        ChangeReserve(user, 0);
        _movement.RefreshMovementSpeedModifiers(user);
    }

    private bool PushLiving(EntityUid user, EntityUid target, float distance)
    {
        if (!_mobs.IsAlive(target))
            return false;

        return _throwing.PushFrom(user, target, distance);
    }

    private bool ShieldBash(EntityUid user, EntityUid target)
    {
        if (!_mobs.IsAlive(target) || !GetDirection(user, Transform(target).Coordinates, out var origin, out var direction))
            return false;
        Strike(ChangelingStrike.Shove, origin, direction * 2.25f);
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(origin, 2.25f))
        {
            var offset = _transform.GetWorldPosition(mob.Owner) - origin.Position;
            if (mob.Owner == user || Vector2.Dot(offset, direction) < 0.5f * offset.Length() ||
                !_mobs.IsAlive(mob.Owner) || !_interaction.InRangeUnobstructed(user, mob.Owner, 2.25f))
                continue;
            _throwing.PushFrom(user, mob.Owner, 3.5f);
            _stun.TryUpdateParalyzeDuration(mob.Owner, TimeSpan.FromSeconds(1.25), drop: false);
        }
        return true;
    }

    private bool Shoulder(EntityUid user, EntityUid target)
    {
        if (!_mobs.IsAlive(target) || !GetDirection(user, Transform(target).Coordinates, out var origin, out var direction))
            return false;
        var end = _transform.GetMapCoordinates(target);
        if (Vector2.DistanceSquared(end.Position, origin.Position) > 1)
        {
            var to = new MapCoordinates(end.Position - direction * 0.8f, end.MapId);
            if (!_interaction.InRangeUnobstructed(origin, to, 3.5f) ||
                !GetClearTile(_transform.ToCoordinates(to), out _))
                return false;
            _transform.SetMapCoordinates(user, to);
        }
        var impact = ClearDistance(end, direction, 1.5f) < 1.5f;
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Blunt", impact ? 26 : 14);
        _damage.TryChangeDamage(target, damage, origin: user);
        _throwing.PushFrom(user, target, 3.2f);
        _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(impact ? 2 : 0.8), drop: false);
        SpawnAtPosition("ChangelingWallDebris", Transform(target).Coordinates);
        return true;
    }

    private bool HurlDebris(EntityUid user, EntityCoordinates point)
    {
        if (!GetDirection(user, point, out _, out var direction))
            return false;

        var origin = Transform(user).Coordinates;
        var shard = SpawnAtPosition("ChangelingDebrisProjectile", origin);
        Comp<ChangelingDebrisComponent>(shard).Direction = direction;
        _gun.ShootProjectile(shard, direction, Vector2.Zero, user, user, 10f);
        _audio.PlayPvs(WallBreak, origin);
        return true;
    }

    private void OnDebrisHit(Entity<ChangelingDebrisComponent> ent, ref ProjectileHitEvent args)
    {
        if (!HasComp<MobStateComponent>(args.Target) || _mobs.IsDead(args.Target))
            return;
        _throwing.TryThrow(args.Target, ent.Comp.Direction * 3f, 7f, recoil: false, doSpin: false);
        _stun.TryUpdateParalyzeDuration(args.Target, TimeSpan.FromSeconds(1.5));
    }

    internal bool Stomp(EntityUid body)
    {
        var center = _transform.GetMapCoordinates(body);
        Strike(ChangelingStrike.Quake, center, Vector2.UnitX * 4);
        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(center, 4))
        {
            if (target.Owner == body || _mobs.IsDead(target.Owner) || !_interaction.InRangeUnobstructed(body, target.Owner, 4))
                continue;
            Slow(target.Owner, 3, 0.48f);
            if (Vector2.DistanceSquared(center.Position, _transform.GetWorldPosition(target.Owner)) <= 4)
                _stun.TryUpdateParalyzeDuration(target.Owner, TimeSpan.FromSeconds(1.2), drop: false);
        }
        _audio.PlayPvs(WallBreak, body);
        SpawnAtPosition("ChangelingWallDebris", Transform(body).Coordinates);
        return true;
    }

    private bool Brace(EntityUid body)
    {
        var recovered = BreakStun(body);
        if (_pulling.GetPuller(body) is { } puller && _mobs.IsAlive(puller))
        {
            if (TryComp<Content.Shared.Movement.Pulling.Components.PullableComponent>(body, out var pulled))
                _pulling.TryStopPull(body, pulled, body);
            PushLiving(body, puller, 1.8f);
            return true;
        }
        return recovered;
    }

    private bool MakePeel(EntityCoordinates point)
    {
        if (!GetClearTile(point, out _))
            return false;

        EnsureComp<TimedDespawnComponent>(SpawnAtPosition("TrashBananaPeel", point)).Lifetime = 22;
        return true;
    }

    private bool ScatterConfetti(EntityUid user, EntityCoordinates point)
    {
        if (!GetClearTile(point, out _))
            return false;

        SpawnAtPosition(Confetti, point);
        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(_transform.ToMapCoordinates(point), 1.2f))
        {
            if (target.Owner != user && _interaction.InRangeUnobstructed(target.Owner, point, 1.3f))
                Slow(target.Owner, 1.2, 0.65f);
        }
        return true;
    }

    private bool PlaceMimeDouble(EntityUid user, EntityCoordinates point)
    {
        if (!GetClearTile(point, out _))
            return false;

        CreateDouble(user, point);
        return true;
    }
}
