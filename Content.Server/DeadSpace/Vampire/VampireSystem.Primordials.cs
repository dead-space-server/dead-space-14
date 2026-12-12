// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Humanoid;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private bool InvokeTremerePrimordial(Entity<VampireComponent> caster, EntityCoordinates position, VampireInvocation spell)
    {
        var thralls = CountLivingThralls(caster);
        var tithe = spell.Effect == VampireEffect.BloodTithe;
        var power = caster.Comp.PowerMultiplier;
        var radius = spell.Magnitude + thralls * 0.3f * power;
        var touched = 0;
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, radius))
        {
            if (!_mobs.IsAlive(target.Owner) || IsRiteAlly(caster, target.Owner) || !HasCompatibleBlood(target.Owner) ||
                !_interaction.InRangeUnobstructed(target.Owner, position, range: radius))
                continue;

            if (tithe)
            {
                if (!_bloodstream.TryModifyBloodLevel(target.Owner, -caster.Comp.ScaleWhole(10 + 3 * thralls)))
                    continue;

                _damage.TryChangeDamage(target.Owner, new DamageSpecifier { DamageDict = { ["Piercing"] = (12 + 4 * thralls) * power } },
                    origin: caster);
            }
            else
            {
                var duration = TimeSpan.FromSeconds(spell.Seconds + 0.5 * thralls * power);
                if (!_stun.TryUpdateStunDuration(target.Owner, duration, drop: false))
                    continue;

                _stamina.TryTakeStamina(target.Owner, (24 + 6 * thralls) * power, visual: false, source: caster.Owner);
            }

            SpawnAtPosition(tithe ? BloodbreakFx : ChainsFx, Transform(target.Owner).Coordinates);
            touched++;
        }

        if (tithe && touched > 0)
            Mend(caster.Owner, Math.Min(18, touched * (3 + thralls)) * power);

        return touched > 0;
    }

    private void InvokeBloodMarch(Entity<VampireComponent> caster, EntityCoordinates position, VampireInvocation spell)
    {
        var expires = _timing.CurTime + TimeSpan.FromSeconds(spell.Seconds);
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, spell.Range))
        {
            if (!IsRiteAlly(caster, target.Owner) || _mobs.IsDead(target.Owner) || !HasCompatibleBlood(target.Owner))
                continue;

            if (TryComp<VampireComponent>(target.Owner, out var ally) && ally.BloodArmorUntil < expires)
            {
                ally.BloodArmorUntil = expires;
                RefreshCombatState((target.Owner, ally));
            }

            _stun.TryUnstun(target.Owner);
            _stamina.TryTakeStamina(target.Owner, -spell.Magnitude, visual: false);
            if (target.Owner != caster.Owner)
                SpawnAtPosition(VitalFx, Transform(target.Owner).Coordinates);
        }
    }

    private bool InvokeBlindNight(Entity<VampireComponent> caster, EntityCoordinates position, VampireInvocation spell)
    {
        var duration = TimeSpan.FromSeconds(spell.Seconds);
        var affected = DouseLights(position, spell.Magnitude, duration);
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(position, spell.Magnitude))
        {
            if (!_mobs.IsAlive(target.Owner) || IsRiteAlly(caster, target.Owner) ||
                !_interaction.InRangeUnobstructed(target.Owner, position, range: spell.Magnitude))
                continue;

            if (_legacyStatusEffects.TryAddStatusEffect<TemporaryBlindnessComponent>(target.Owner,
                    TemporaryBlindnessSystem.BlindingStatusEffect, duration, true))
            {
                affected = true;
                SpawnAtPosition(ShadowFx, Transform(target.Owner).Coordinates);
            }
        }

        return affected;
    }
}
