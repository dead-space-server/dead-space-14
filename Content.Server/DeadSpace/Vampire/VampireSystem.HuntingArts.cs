// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Ninja.Systems;
using System.Numerics;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Humanoid;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Components;
using Content.Shared.Maps;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private SharedHandsSystem _vampireHands = default!;
    [Dependency] private NinjaCloneSystem _decoyClones = default!;

    private void InitializeHuntingArts()
    {
        SubscribeLocalEvent<VampireClawsComponent, MeleeHitEvent>(OnClawsHit);
        SubscribeLocalEvent<VampireClawsComponent, GetMeleeDamageEvent>(OnClawsDamage);
        SubscribeLocalEvent<VampireHuntFormComponent, VampireSelfInvocationEvent>(OnHuntFormAction);
    }

    private bool ManifestClaws(Entity<VampireComponent> caster, EntityCoordinates position)
    {
        if (!_vampireHands.TryGetEmptyHand(caster.Owner, out _))
            return false;

        var claws = SpawnAtPosition("VampireHuntingClaws", position);
        Comp<VampireClawsComponent>(claws).OwnerVampire = caster;
        if (TryComp<TimedDespawnComponent>(claws, out var despawn))
            despawn.Lifetime *= caster.Comp.PowerMultiplier;
        if (_vampireHands.TryPickupAnyHand(caster.Owner, claws))
            return true;

        QueueDel(claws);
        return false;
    }

    private void OnClawsDamage(Entity<VampireClawsComponent> claws, ref GetMeleeDamageEvent args)
    {
        if (claws.Comp.OwnerVampire == args.User && TryComp<VampireComponent>(args.User, out var vampire) && vampire.MidroundElder)
            args.Damage *= vampire.PowerMultiplier;
    }

    private void OnClawsHit(EntityUid uid, VampireClawsComponent claws, MeleeHitEvent args)
    {
        if (!args.IsHit || args.User != claws.OwnerVampire || !TryComp<VampireComponent>(args.User, out var vampire) ||
            vampire.Profile == null || FeedingBlocked((args.User, vampire), silent: true))
            return;

        foreach (var target in args.HitEntities)
        {
            if (!HasCompatibleBlood(target) || !CanFeed(args.User, target, DonorBlood.Compatible, out var available, range: 1.5f) ||
                !TryComp<BloodstreamComponent>(target, out var bloodstream))
                continue;

            var before = _bloodstream.GetBloodLevel((target, bloodstream));
            if (!_bloodstream.TryModifyBloodLevel(target, -Math.Min(available, vampire.ScaleWhole(4 + vampire.OrganTrophies / 2))))
                continue;

            var after = _bloodstream.GetBloodLevel((target, bloodstream));
            var full = bloodstream.BloodReferenceSolution.Volume;
            var drained = (int) MathF.Round((before - after) * (float) full);
            if (drained <= 0)
                continue;

            if (HasComp<HumanoidAppearanceComponent>(target))
                vampire.HumanBloodDrunk += drained;
            RestoreAfterFeeding((args.User, vampire), drained);
            _bloodstream.TryModifyBloodLevel(args.User, drained);
            ChangeBlood((args.User, vampire), Math.Min(drained, vampire.ScaleWhole(3)));
            PlayMagic(VampireEffect.Drain, Transform(target).Coordinates);
            break;
        }
    }

    private bool ConsumeTrophy(Entity<VampireComponent> caster, EntityUid target)
    {
        if (!TryComp<OrganComponent>(target, out var organ) || organ.Body != null ||
            caster.Comp.OrganTrophies >= 6 || EntityManager.IsQueuedForDeletion(target) ||
            MetaData(target).EntityPrototype?.ID.Contains("IPC", StringComparison.OrdinalIgnoreCase) == true)
            return false;

        QueueDel(target);
        caster.Comp.OrganTrophies++;
        _popup.PopupEntity(Loc.GetString("vampire-organ-trophy", ("count", caster.Comp.OrganTrophies)), caster, caster);
        return true;
    }

    private bool RaiseBloodBarrier(Entity<VampireComponent> caster, EntityCoordinates floor)
    {
        var world = _transform.ToMapCoordinates(floor);
        if (!_map.TryFindGridAt(world, out var gridUid, out var grid))
            return false;

        var index = _map.TileIndicesFor(gridUid, grid, world);
        if (!_map.TryGetTileRef(gridUid, grid, index, out var tile) ||
            _lookup.GetEntitiesInTile(tile, LookupFlags.Dynamic | LookupFlags.Static).Count > 0)
            return false;

        SpawnAtPosition("VampireBloodBarrier", floor);
        return true;
    }

    private void LaunchTrophySkull(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell, TimeSpan duration)
    {
        var origin = Transform(caster).Coordinates;
        var delta = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(caster.Owner);
        var flightTime = TimeSpan.FromSeconds(Math.Max(0.12, delta.Length() / 12f));
        var projectile = SpawnAtPosition("VampireTrophySkullEffect", origin);
        Comp<VampireFlightEffectComponent>(projectile).Velocity = delta / (float) flightTime.TotalSeconds;
        var damage = spell.Magnitude + caster.Comp.OrganTrophies * 2 * caster.Comp.PowerMultiplier;

        Timer.Spawn(flightTime, () =>
        {
            if (TerminatingOrDeleted(projectile))
                return;

            if (_mobs.IsAlive(target) && _interaction.InRangeUnobstructed(projectile, target, range: 1.1f))
            {
                _damage.TryChangeDamage(target, new DamageSpecifier { DamageDict = { ["Poison"] = damage } }, origin: caster.Owner);
                _status.TryAddStatusEffectDuration(target, Slow, duration);
                PlayMagic(VampireEffect.Drain, Transform(target).Coordinates);
            }

            QueueDel(projectile);
        });
    }

    private bool SendDecoy(Entity<VampireComponent> caster, EntityCoordinates floor)
    {
        var direction = _transform.ToMapCoordinates(floor).Position - _transform.GetWorldPosition(caster.Owner);
        if (direction.LengthSquared() < 0.25f)
            return false;

        var doubleBody = _decoyClones.SpawnVisualClone(caster, floor, "VampireRunningDecoy");
        Comp<VampireDecoyComponent>(doubleBody).Direction = Vector2.Normalize(direction);
        return true;
    }

    private bool SwapWithFamiliar(Entity<VampireComponent> caster)
    {
        return caster.Comp.Familiar is { } familiar && TrySwapFamiliar(caster, familiar);
    }

    private bool TrySwapFamiliar(Entity<VampireComponent> caster, EntityUid familiar)
    {
        if (TerminatingOrDeleted(familiar) ||
            !_mobs.IsAlive(familiar) || _containers.IsEntityInContainer(familiar) ||
            !TryGetFloor(caster, Transform(familiar).Coordinates, 9f * caster.Comp.PowerMultiplier, out var destination))
            return false;

        var origin = Transform(caster).Coordinates;
        _transform.SetCoordinates(familiar, origin);
        _transform.SetCoordinates(caster.Owner, destination);
        PlayMagic(VampireEffect.Blink, origin);
        return true;
    }

    private void GrantHuntFormAction(EntityUid vampire, EntityUid form, VampireEffect effect)
    {
        var formState = EnsureComp<VampireHuntFormComponent>(form);
        formState.Vampire = vampire;
        var action = effect == VampireEffect.HoundForm ? "ActionVampireHoundPounce" : "ActionVampireBatShriek";
        if (_actions.AddAction(form, action) is { } uid && TryComp<VampireComponent>(vampire, out var source))
        {
            PrepareDiscipline(source, uid);
            RefreshBloodCost((vampire, source), uid);
        }
    }

    private void OnHuntFormAction(Entity<VampireHuntFormComponent> form, ref VampireSelfInvocationEvent args)
    {
        if (args.Handled || !_mobs.IsAlive(form) || _containers.IsEntityInContainer(form) ||
            !TryComp<VampireComponent>(form.Comp.Vampire, out var vampire) || vampire.Blood < args.Spell.Blood)
            return;

        if (args.Spell.Effect == VampireEffect.HoundPounce)
        {
            form.Comp.Leaps = vampire.ScaleWhole(3 + vampire.OrganTrophies / 3);
            form.Comp.NextLeap = _timing.CurTime;
            form.Comp.Hit.Clear();
            form.Comp.LandingTarget = null;
        }
        else if (args.Spell.Effect == VampireEffect.BatShriek)
        {
            var position = Transform(form).Coordinates;
            var radius = 2.5f * vampire.PowerMultiplier;
            foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(position, radius))
            {
                if (target.Owner != form.Owner && _mobs.IsAlive(target) &&
                    _interaction.InRangeUnobstructed(form.Owner, target.Owner, range: radius))
                    _stun.TryKnockdown(target.Owner, TimeSpan.FromSeconds(1.5 * vampire.PowerMultiplier), drop: false);
            }
            PlayMagic(VampireEffect.Terror, position);
            ScatterBats(position, 5);
        }
        else
            return;

        ChangeBlood((form.Comp.Vampire, vampire), -args.Spell.Blood);
        args.Handled = true;
    }

    private void UpdateHuntingArts(float frameTime)
    {
        var copies = EntityQueryEnumerator<VampireDecoyComponent, TransformComponent>();
        while (copies.MoveNext(out var uid, out var copy, out var xform))
        {
            var next = xform.Coordinates.Offset(copy.Direction * 3f * frameTime);
            if (_interaction.InRangeUnobstructed(uid, next, range: 1f))
                _transform.SetCoordinates(uid, next);
        }

        var hunters = EntityQueryEnumerator<VampireHuntFormComponent>();
        while (hunters.MoveNext(out var uid, out var form))
        {
            if (form.NextLeap > _timing.CurTime || !_mobs.IsAlive(uid) ||
                !TryComp<VampireComponent>(form.Vampire, out var vampire))
                continue;

            var power = vampire.PowerMultiplier;
            if (form.LandingTarget is { } landing)
            {
                form.LandingTarget = null;
                if (_mobs.IsAlive(landing) && _interaction.InRangeUnobstructed(uid, landing, range: 1.65f))
                {
                    _damage.TryChangeDamage(landing, new DamageSpecifier { DamageDict = { ["Slash"] = 16 * power } }, origin: uid);
                    _stun.TryKnockdown(landing, TimeSpan.FromSeconds(1.2 * power), drop: false);
                    PlayMagic(VampireEffect.Damage, Transform(landing).Coordinates);
                }
            }

            if (form.Leaps <= 0)
                continue;

            form.NextLeap = _timing.CurTime + TimeSpan.FromSeconds(0.55 / power);
            var position = Transform(uid).Coordinates;
            foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, 4f * power))
            {
                if (target.Owner == form.Vampire || !_mobs.IsAlive(target) || form.Hit.Contains(target.Owner) ||
                    !_interaction.InRangeUnobstructed(uid, target.Owner, range: 4f * power))
                    continue;

                form.Hit.Add(target.Owner);
                var delta = _transform.GetWorldPosition(target.Owner) - _transform.GetWorldPosition(uid);
                _throwing.TryThrow(uid, delta, 10f, playSound: false, doSpin: false);
                form.LandingTarget = target.Owner;
                break;
            }

            form.Leaps--;
        }
    }
}
