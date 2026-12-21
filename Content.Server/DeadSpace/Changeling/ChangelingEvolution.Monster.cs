// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingMonstrosityComponent : Component
{
    public static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(25);
    public static readonly TimeSpan DrainInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan PressureDuration = TimeSpan.FromSeconds(7);
    public const int IdleCost = 3;
    public const int PressureCost = 5;

    public TimeSpan NextDrain;
    public TimeSpan UnderFireUntil;
    public int CurrentDrain;
}

public sealed partial class ChangelingEvolutionSystem
{
    private void OnMonsterDamaged(Entity<ChangelingMonstrosityComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || _mobs.IsDead(ent))
            return;

        ent.Comp.UnderFireUntil = _timing.CurTime + ChangelingMonstrosityComponent.PressureDuration;
        if (ent.Comp.CurrentDrain != ChangelingMonstrosityComponent.IdleCost ||
            !TryComp<ChangelingEvolutionComponent>(ent, out var evolution) || !TryGenome(ent, out _, out var genome))
            return;

        ent.Comp.CurrentDrain = ChangelingMonstrosityComponent.PressureCost;
        Refresh((ent, evolution), genome);
    }

    private void UpdateMonsters(TimeSpan now)
    {
        var forms = EntityQueryEnumerator<ChangelingMonstrosityComponent, ChangelingEvolutionComponent>();
        while (forms.MoveNext(out var uid, out var shell, out var evolution))
        {
            if (shell.NextDrain > now || _mobs.IsDead(uid) || !TryGenome(uid, out _, out var genome))
                continue;

            var body = (uid, evolution);
            shell.NextDrain = now + ChangelingMonstrosityComponent.DrainInterval;
            shell.CurrentDrain = shell.UnderFireUntil > now
                ? ChangelingMonstrosityComponent.PressureCost
                : ChangelingMonstrosityComponent.IdleCost;
            AddBiomass(body, genome, -shell.CurrentDrain);
            if (Biomass(uid) > 0)
                continue;

            _popup.PopupEntity(Loc.GetString("changeling-monster-exhausted"), uid, uid);
            RevertMorph(body, genome);
        }
    }

    private bool MonsterBite(EntityUid user, EntityUid target)
    {
        if (!_mobs.IsAlive(target) || !_interaction.InRangeUnobstructed(user, target, 1.65f))
            return false;

        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Piercing", 32);
        damage.DamageDict.Add("Blunt", 12);
        _damage.TryChangeDamage(target, damage, origin: user);
        _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(0.8), drop: false);
        SpawnAtPosition("ChangelingMonsterBiteVisual", Transform(target).Coordinates);
        _audio.PlayPvs(EatSound, user);
        return true;
    }

    private bool MonsterGrasp(EntityUid user, EntityUid target)
    {
        if (!_mobs.IsAlive(target) || Transform(target).Anchored || !_interaction.InRangeUnobstructed(user, target, 4f))
            return false;

        var towardBody = _transform.GetWorldPosition(user) - _transform.GetWorldPosition(target);
        var distance = towardBody.Length();
        if (distance < 1.15f)
            return false;

        DrawLine(user, -towardBody / distance, Math.Min(4, (int) Math.Ceiling(distance)), "ChangelingMonsterGraspVisual");
        _throwing.TryThrow(target, towardBody / distance * Math.Min(2f, distance - 0.7f),
            5f, compensateFriction: true, recoil: false, doSpin: false);
        return true;
    }

    private bool MonsterSweep(EntityUid user, EntityCoordinates point)
    {
        if (!GetDirection(user, point, out var center, out var direction))
            return false;

        var sweep = SpawnAtPosition("ChangelingMonsterSweepVisual", Transform(user).Coordinates);
        _transform.SetWorldRotation(sweep, direction.ToAngle());
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Blunt", 25);
        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(center, 2f))
        {
            if (target.Owner == user || !_mobs.IsAlive(target.Owner) ||
                !_interaction.InRangeUnobstructed(user, target.Owner, 2f))
                continue;

            var offset = _transform.GetWorldPosition(target.Owner) - center.Position;
            if (Vector2.Dot(offset, direction) <= offset.Length() * 0.18f)
                continue;

            _damage.TryChangeDamage(target.Owner, damage, origin: user);
            _stun.TryUpdateParalyzeDuration(target.Owner, TimeSpan.FromSeconds(1), drop: false);
        }
        return true;
    }
}
