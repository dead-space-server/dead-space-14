// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Atmos.Hallucinations;
using Content.Server.Temperature.Systems;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Temperature.Components;
using Content.Shared.Traits.Assorted;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private TemperatureSystem _vampireTemperature = default!;

    private const float GreaterRiteUpkeep = 2.5f;
    private static readonly TimeSpan GreaterRiteInterval = TimeSpan.FromSeconds(1);
    private static readonly ProtoId<VampireLessonPrototype> BloodBondLesson = "VampireSharedBlood";
    private static readonly ProtoId<VampireLessonPrototype> EternalDarknessLesson = "VampireEternalDarkness";

    private IEnumerable<EntityUid> GetRetinue(Entity<VampireComponent> sire)
    {
        foreach (var body in sire.Comp.BoundBodies)
        {
            if (IsMindlessThrall(body, sire.Owner) && !_mobs.IsDead(body))
                yield return body;
        }

        foreach (var mindId in sire.Comp.BoundMinds)
        {
            if (!TryComp<MindComponent>(mindId, out var mind) || mind.OwnedEntity is not { } body ||
                _mobs.IsDead(body))
                continue;

            if (TryComp<VampireThrallComponent>(body, out var thrall) && thrall.Sire == sire.Owner && thrall.Mind == mindId ||
                TryComp<VampireComponent>(body, out var follower) && follower.Fledgling && follower.Sire == sire.Owner)
                yield return body;
        }
    }

    private bool IsRiteAlly(Entity<VampireComponent> caster, EntityUid target)
    {
        var source = TryComp<VampireThrallComponent>(target, out var thrall) ? thrall.Sire : target;
        return source == caster.Owner || TryComp<VampireComponent>(source, out var other) &&
            (FindClanElder((source, other)) == FindClanElder(caster) ||
                caster.Comp.ClanWar != null && other.ClanWar == caster.Comp.ClanWar &&
                other.Profile != null && other.Clan == caster.Comp.Clan);
    }

    private bool InvokeMassHysteria(Entity<VampireComponent> caster, EntityCoordinates position, VampireInvocation spell)
    {
        var affected = false;
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, spell.Range))
        {
            if (!_mobs.IsAlive(target.Owner) || IsRiteAlly(caster, target.Owner) ||
                !_interaction.InRangeUnobstructed(target.Owner, position, range: spell.Range))
                continue;

            var slowed = _status.TryUpdateStatusEffectDuration(target.Owner, Slow, TimeSpan.FromSeconds(spell.Seconds));
            var hallucinating = (!HasComp<ParacusiaComponent>(target.Owner) ||
                    _status.TryGetStatusEffect(target.Owner, ParacusiaHallucinationsSystem.StatusEffectParacusia, out _)) &&
                _status.TryUpdateStatusEffectDuration(target.Owner, ParacusiaHallucinationsSystem.StatusEffectParacusia,
                    TimeSpan.FromSeconds(spell.Magnitude));
            if (slowed || hallucinating)
            {
                _stamina.TryTakeStamina(target.Owner, 24, visual: false);
                SpawnAtPosition(StringsFx, Transform(target.Owner).Coordinates);
                affected = true;
            }
        }

        return affected;
    }

    private void PulseEternalDarkness(Entity<VampireComponent> caster, EntityCoordinates position)
    {
        DouseLights(position, 4f, GreaterRiteInterval + TimeSpan.FromSeconds(0.25));
        foreach (var target in _lookup.GetEntitiesInRange<TemperatureComponent>(position, 6f))
        {
            if (!HasComp<HumanoidAppearanceComponent>(target.Owner) || !_mobs.IsAlive(target.Owner) ||
                IsRiteAlly(caster, target.Owner) ||
                !_interaction.InRangeUnobstructed(target.Owner, position, range: 6f))
                continue;

            var temperature = target.Comp.CurrentTemperature;
            var minimum = Atmospherics.T0C - 40;
            if (temperature > minimum)
                _vampireTemperature.ForceChangeTemperature(target.Owner, Math.Max(minimum, temperature - 40), target.Comp);
        }
    }

    private List<Entity<DamageableComponent>> GetBloodBondMembers(Entity<VampireComponent> caster)
    {
        var members = new List<Entity<DamageableComponent>>();
        if (!HasCompatibleBlood(caster.Owner) || !TryComp<DamageableComponent>(caster, out var ownDamage))
            return members;

        members.Add((caster.Owner, ownDamage));

        foreach (var body in GetClanRetinue(caster))
        {
            if (HasCompatibleBlood(body) && TryComp<DamageableComponent>(body, out var damage))
                members.Add((body, damage));
        }

        return members;
    }

    private void BalanceBloodBondDamage(List<Entity<DamageableComponent>> members)
    {
        var totals = new Dictionary<string, FixedPoint2>();
        var eligible = new Dictionary<string, int>();
        foreach (var member in members)
        {
            foreach (var (type, damage) in member.Comp.Damage.DamageDict)
            {
                totals[type] = totals.GetValueOrDefault(type) + damage;
                eligible[type] = eligible.GetValueOrDefault(type) + 1;
            }
        }

        foreach (var member in members)
        {
            var change = new DamageSpecifier();
            foreach (var (type, damage) in member.Comp.Damage.DamageDict)
            {
                var equalShare = totals[type] / eligible[type];
                totals[type] -= equalShare;
                eligible[type]--;
                if (equalShare != damage)
                    change.DamageDict[type] = equalShare - damage;
            }

            _damage.TryChangeDamage((member.Owner, member.Comp), change, ignoreResistances: true,
                interruptsDoAfters: false, ignoreGlobalModifiers: true);
        }
    }

    private bool BeginBloodBond(Entity<VampireComponent> caster)
    {
        var members = GetBloodBondMembers(caster);
        if (members.Count < 2)
        {
            _popup.PopupEntity(Loc.GetString("vampire-rite-needs-retinue"), caster, caster);
            return false;
        }

        caster.Comp.BloodBondPulse = _timing.CurTime + GreaterRiteInterval;
        SetGreaterRiteToggled(caster, BloodBondLesson, true);
        BalanceBloodBondDamage(members);
        return true;
    }

    private void UpdateGreaterRites(Entity<VampireComponent> caster)
    {
        if (caster.Comp.BloodBondPulse is { } bondPulse && _timing.CurTime >= bondPulse)
        {
            var members = GetBloodBondMembers(caster);
            if (members.Count < 2 || !CanSpend(caster, GreaterRiteUpkeep))
                StopGreaterRite(caster, VampireEffect.BloodBond);
            else
            {
                caster.Comp.BloodBondPulse = _timing.CurTime + GreaterRiteInterval;
                ChangeBlood(caster, -GreaterRiteUpkeep);
                BalanceBloodBondDamage(members);
            }
        }

        if (caster.Comp.EternalDarknessPulse is { } darknessPulse && _timing.CurTime >= darknessPulse)
        {
            if (!CanSpend(caster, GreaterRiteUpkeep))
                StopGreaterRite(caster, VampireEffect.EternalDarkness);
            else
            {
                caster.Comp.EternalDarknessPulse = _timing.CurTime + GreaterRiteInterval;
                ChangeBlood(caster, -GreaterRiteUpkeep);
                PulseEternalDarkness(caster, Transform(caster).Coordinates);
            }
        }
    }

    private bool StopGreaterRite(Entity<VampireComponent> caster, VampireEffect effect)
    {
        switch (effect)
        {
            case VampireEffect.BloodBond when caster.Comp.BloodBondPulse != null:
                caster.Comp.BloodBondPulse = null;
                SetGreaterRiteToggled(caster, BloodBondLesson, false);
                return true;
            case VampireEffect.EternalDarkness when caster.Comp.EternalDarknessPulse != null:
                caster.Comp.EternalDarknessPulse = null;
                SetGreaterRiteToggled(caster, EternalDarknessLesson, false);
                return true;
            default:
                return false;
        }
    }

    private void SetGreaterRiteToggled(Entity<VampireComponent> caster, ProtoId<VampireLessonPrototype> lesson, bool toggled)
    {
        if (caster.Comp.Learned.TryGetValue(lesson, out var action) && action is { } uid)
            _actions.SetToggled(uid, toggled);
    }
}
