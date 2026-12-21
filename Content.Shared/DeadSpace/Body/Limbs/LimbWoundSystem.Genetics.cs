// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Eye.Blinding.Components;
using Robust.Shared.Random;

namespace Content.Shared.DeadSpace.Body.Limbs;

public sealed partial class LimbWoundSystem
{
    internal readonly record struct HitSelection(LimbZone Zone, GeneticHitPart? Appendage = null);

    internal HitSelection SelectHit(EntityUid target, LimbBodyComponent limbs, LimbZone requested)
    {
        var primary = Present(limbs, requested);
        if (!TryComp<GeneticPhenotypeComponent>(target, out var phenotype) || phenotype.HitParts.Count == 0)
            return new HitSelection(primary);

        var partZone = LimbWoundRules.IsSmall(requested) ? LimbZone.Head : requested;
        var count = primary == requested ? 1 : 0;
        GeneticHitPart? selected = null;
        foreach (var part in phenotype.HitParts)
        {
            if (part.Zone != partZone || !TryGetEntity(part.Entity, out var uid) || TerminatingOrDeleted(uid.Value))
                continue;

            if (_random.Next(++count) == 0)
                selected = part;
        }

        return selected is { } appendage ? new HitSelection(requested, appendage) : new HitSelection(primary);
    }

    private HitSelection SelectShot(EntityUid target, LimbBodyComponent limbs, EntityUid? shooter, LimbZone aim,
        float distance, bool ready)
    {
        var requested = SelectHit(target, limbs, aim);
        var slip = shooter is { } attacker ? Cover(target, attacker, aim, requested.Appendage).Slip : 0f;
        var zone = Place(aim, distance, ready, slip);
        return zone == aim ? requested : SelectHit(target, limbs, zone);
    }

    private static void SetHitArmor(LimbBodyComponent limbs, HitSelection hit)
    {
        limbs.ArmorZone = hit.Zone;
        limbs.ArmorAppendage = hit.Appendage;
    }

    private LimbPartWoundComponent GetExtraWound(EntityUid part, LimbBodyComponent limbs, LimbZone zone)
    {
        if (TryComp<LimbPartWoundComponent>(part, out var existing))
            return existing;

        var wound = EnsureComp<LimbPartWoundComponent>(part);
        wound.Zone = zone;
        wound.State.Health = LimbWoundRules.HealthFor(zone, limbs);
        return wound;
    }

    private LimbStrikeResult StrikeExtra(EntityUid body, LimbBodyComponent limbs, LimbStrike strike, GeneticHitPart appendage)
    {
        if (!TryGetEntity(appendage.Entity, out var part) || TerminatingOrDeleted(part.Value))
            return LimbStrikeResult.Miss();

        var wound = GetExtraWound(part.Value, limbs, appendage.Zone);
        var wasAtrophied = wound.State.Atrophied;
        var result = LimbWoundRules.Apply(ref wound.State, strike, limbs.Soft, limbs.Bleeds);
        Dirty(part.Value, wound);
        if (result.EyeDamage > 0 && TryComp<BlindableComponent>(part, out var eyes))
            _blind.AdjustEyeDamage((part.Value, eyes), result.EyeDamage);

        if (!_net.IsClient)
        {
            if (result.BleedAdded > 0)
                _bloodstream.TryModifyBleedAmount(body, result.BleedAdded);

            if (result.Severed || appendage.Zone == LimbZone.Head && wound.State.Health <= 0f)
                SeverPart(body, appendage.Zone, part);
            else if (!wasAtrophied && wound.State.Atrophied)
            {
                var atrophy = new GeneticTissueAtrophiedEvent();
                RaiseLocalEvent(body, ref atrophy);
            }
        }

        return result;
    }

    private bool NoteExtraDamage(LimbBodyComponent limbs, GeneticHitPart extra, DamageSpecifier delta)
    {
        if (!TryGetEntity(extra.Entity, out var part) || TerminatingOrDeleted(part.Value))
            return false;

        var wound = GetExtraWound(part.Value, limbs, extra.Zone);
        foreach (var (type, amount) in delta.DamageDict)
        {
            if (amount > 0)
                Note(ref wound.State, type, amount.Float());
        }

        Dirty(part.Value, wound);
        return true;
    }
}
