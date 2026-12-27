// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Chemistry.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Nutrition.Components;
using Content.Shared.DeadSpace.Genetics;

namespace Content.Server.DeadSpace.Genetics;

public sealed record GeneticInjuries(LimbZoneState[] Zones, LimbOrganState[] Organs, float Mouth, float Ears,
    bool EarsGone, byte EyesGone, float EyeBurn, float LiquidSever, bool LungWhistle, bool SwappedAbdominalOrgans);

public sealed partial class GeneticsSystem
{
    private void TransferCondition(EntityUid source, EntityUid target)
    {
        if (TryComp<SatiationComponent>(source, out var from))
        {
            var to = EnsureComp<SatiationComponent>(target);
            foreach (var (type, satiation) in from.Satiations)
            {
                if (_geneticSatiation.GetValueOrNull((source, from), type) is not { } value)
                    continue;

                if (!to.Has(type))
                    _geneticSatiation.AddSatiation((target, to), type, _geneticSerialization.CreateCopy(satiation, notNullableOverride: true));
                _geneticSatiation.SetValue((target, to), type, value);
            }
        }

        if (TryComp<BloodstreamComponent>(source, out var before) && TryComp<BloodstreamComponent>(target, out var after))
        {
            _blood.TryRegulateBloodLevel((target, after), after.BloodReferenceSolution.Volume, _blood.GetBloodLevel((source, before)));
            _blood.TryModifyBleedAmount((target, after), before.BleedAmount - after.BleedAmount);
            if (_solutions.TryGetInjectableSolution(source, out _, out var blood) &&
                _solutions.TryGetInjectableSolution(target, out var destination, out _))
            {
                var mixture = new Solution();
                var native = before.BloodReferenceSolution;
                foreach (var item in blood.Contents)
                {
                    if (!native.ContainsPrototype(item.Reagent.Prototype))
                        mixture.AddReagent(item);
                }

                if (mixture.Volume > 0)
                    _solutions.ForceAddSolution(destination.Value, mixture);
            }
        }

        var original = GetGenome(source);
        var current = GetGenome(target);
        current.Strain = original.Strain;
        current.Trials.AddRange(original.Trials);
        current.ConversionAt = original.ConversionAt;
        current.MorphogenicConversion = original.MorphogenicConversion;
        current.InfectorRupture = original.InfectorRupture;
        current.Recipient = original.Recipient;
        current.ReliefUntil = original.ReliefUntil;
        current.ClarityUntil = original.ClarityUntil;
        current.NextWithdrawal = original.NextWithdrawal;
        current.Boosts.Clear();
        foreach (var (gene, history) in original.Boosts)
            current.Boosts[gene] = history with { Console = null, CorrectionEnds = default };
        current.Modified = original.Modified;
        current.TissueAge = original.TissueAge;
        current.Generation = original.Generation;
        current.Drift = original.Drift;
        current.LumenUntil = original.LumenUntil;
        current.LowLumen = original.LowLumen;
        foreach (var (trace, sourceEntity) in original.Traces)
            current.Traces[trace] = sourceEntity;
        current.Identified.UnionWith(original.Identified);
        current.InheritedConditions.UnionWith(original.InheritedConditions);
        current.ConflictSince = original.ConflictSince;
        current.NextConflictDamage = original.NextConflictDamage;
        foreach (var (id, expiry) in original.Temporary)
        {
            if (expiry <= _timing.CurTime || current.Active.Contains(id))
                continue;
            current.Active.Add(id);
            current.Temporary[id] = expiry;
            current.Circuits[id] = original.Circuits.GetValueOrDefault(id, GeneCircuit.Default);
            if (original.ExpressionUntil.TryGetValue(id, out var end))
                current.ExpressionUntil[id] = end;
        }
        if (current.Boosts.Count > 0 || current.Temporary.Count > 0 || current.ConflictSince != null || current.Drift != 0 ||
            current.InheritedConditions.Count > 0)
            Recompute(target, current);
        current.MissingParts.UnionWith(original.MissingParts);
        if (TryComp<BodyComponent>(source, out var body) && body.Prototype is { } template &&
            _prototypes.TryIndex(template, out var plan))
        {
            foreach (var slot in plan.Slots.Values)
            {
                if (slot.Part is not { } id || !_prototypes.TryIndex(id, out var prototype) ||
                    !prototype.TryComp<BodyPartComponent>(out var part, _components) ||
                    part.PartType is not (BodyPartType.Arm or BodyPartType.Leg or BodyPartType.Hand or BodyPartType.Foot) ||
                    part.Symmetry == BodyPartSymmetry.None)
                    continue;

                var key = (part.PartType, part.Symmetry);
                if (_body.GetBodyChildrenOfType(source, part.PartType).Any(entry =>
                        entry.Component.Symmetry == part.Symmetry && !original.ExtraParts.ContainsValue(entry.Id)))
                    current.MissingParts.Remove(key);
                else if (!original.SuspendedParts.Values.Any(site => site.Type == part.PartType))
                    current.MissingParts.Add(key);
            }
        }

        foreach (var (type, side) in current.MissingParts)
        {
            foreach (var (uid, part) in _body.GetBodyChildrenOfType(target, type).ToArray())
            {
                if (part.Symmetry == side && !current.ExtraParts.ContainsValue(uid) &&
                    _containers.TryRemoveFromContainer(uid, force: true))
                    QueueDel(uid);
            }
        }

        var injuries = original.DormantInjuries;
        if (TryComp<LimbBodyComponent>(source, out var previous))
            injuries = new(previous.Zones.ToArray(), previous.Organs.ToArray(), previous.Mouth, previous.Ears,
                previous.EarsGone, previous.EyesGone, previous.EyeBurn, previous.LiquidSever, previous.LungWhistle, previous.SwappedAbdominalOrgans);

        if (injuries == null)
            return;

        if (!TryComp<LimbBodyComponent>(target, out var next))
        {
            current.DormantInjuries = injuries;
            return;
        }

        next.Zones = new(injuries.Zones);
        next.Organs = new(injuries.Organs);
        next.Mouth = injuries.Mouth;
        next.Ears = injuries.Ears;
        next.EarsGone = injuries.EarsGone;
        next.EyesGone = injuries.EyesGone;
        next.EyeBurn = injuries.EyeBurn;
        next.LiquidSever = injuries.LiquidSever;
        next.LungWhistle = injuries.LungWhistle;
        next.SwappedAbdominalOrgans = injuries.SwappedAbdominalOrgans;
        Dirty(target, next);
    }
}
