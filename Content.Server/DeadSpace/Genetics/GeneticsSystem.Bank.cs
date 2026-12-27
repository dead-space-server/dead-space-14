// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Database;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private SharedStackSystem _sampleStacks = default!;

    private IEnumerable<string> TrialGenes(GenomeComponent genome)
    {
        foreach (var id in genome.Active.OrderBy(id => id.Id))
        {
            var trait = _prototypes.Index(id);
            if (!genome.Conflict.Contains(id) && !genome.Suppressed.Contains(id) && !genome.Temporary.ContainsKey(id) && trait.TrophyAnalog == null && !trait.Morphogenic &&
                trait.Trigger == GeneticTrigger.Immediate && trait.NativeSpecies == null && trait.Load > 0 &&
                trait.Action == null && trait.Aura == null && trait.ManifestComponents.Count == 0 &&
                id.Id != ScaffoldTrait)
                yield return id.Id;
        }
    }

    internal string ManageBank(Entity<GeneticsWorkbenchComponent> lab, GeneticsMessage args, EntityUid? subject)
    {
        if (args.Buffer < 0 || args.Buffer >= lab.Comp.Records.Length)
            return "genetics-record-unavailable";

        var bank = Archive(lab);
        var record = lab.Comp.Records[args.Buffer];
        switch (args.Action)
        {
            case GeneticsAction.DepositProfile:
                if (record == null || record.Isolated != null || record.Lineage != GenomeLineage.None ||
                    record.Genes.Keys.Any(id => _prototypes.Index(id).Morphogenic))
                    return "genetics-record-unavailable";
                if (bank.Profiles.Count >= 64)
                    return "genetics-bank-full";
                if (!bank.Profiles.TryAdd(record.Barcode, record))
                    return "genetics-duplicate-donor";
                _logs.Add(LogType.Action, LogImpact.Medium,
                    $"{ToPrettyString(args.Actor)} archived {record.Barcode} at {ToPrettyString(lab.Owner)}");
                if (bank.Profiles.Count >= 6 && bank.Adaptations.Count >= 3)
                    AwardResearch(lab, "bank");
                RefreshOtherLabs(lab);
                return "genetics-filed";
            case GeneticsAction.RecallProfile:
                if (record != null || args.Trait is not { Length: > 0 and <= 64 } barcode ||
                    !bank.Profiles.TryGetValue(barcode, out var saved))
                    return "genetics-record-unavailable";
                lab.Comp.Records[args.Buffer] = saved;
                _logs.Add(LogType.Action, LogImpact.Medium,
                    $"{ToPrettyString(args.Actor)} read {barcode} from {ToPrettyString(lab.Owner)}");
                return "genetics-record-captured";
            case GeneticsAction.RemoveTrophy when subject is { } patient:
                var genome = GetGenome(patient);
                if (args.Trait is not { } target || !genome.Active.Contains(target) ||
                    _prototypes.Index<GeneticTraitPrototype>(target).TrophyAnalog == null)
                    return "genetics-record-unavailable";
                ForgetLocus(genome, target);
                Recompute(patient, genome);
                return "genetics-trophy-removed";
            case GeneticsAction.PrintTemporary when subject is { } donor:
                if (args.Trait is not { } trial || args.Dose is not (5 or 15 or 20) ||
                    !TrialGenes(GetGenome(donor)).Contains(trial))
                    return "genetics-record-unavailable";
                return PrepareDose(lab, args.Actor, trial, args.Dose, GetGenome(donor));
        }
        return "genetics-record-unavailable";
    }

    private string PrepareDose(Entity<GeneticsWorkbenchComponent> lab, EntityUid user, string traitId, int minutes, GenomeComponent? donor = null)
    {
        if (_timing.CurTime < lab.Comp.NextPrint || lab.Comp.Syringes <= 0)
            return "genetics-sample-not-ready";

        var trait = _prototypes.Index<GeneticTraitPrototype>(traitId);
        var syringe = SpawnAtPosition("GeneticsInjector", Transform(lab).Coordinates);
        var dose = EnsureComp<GeneticDoseComponent>(syringe);
        dose.Traits = [traitId];
        dose.TemporaryMinutes = minutes;
        if (donor != null)
            dose.Circuits[traitId] = donor.Circuits.GetValueOrDefault(traitId, GeneCircuit.Default);
        var label = minutes == 0 ? Loc.GetString("genetics-trophy-dose", ("gene", Loc.GetString(trait.Name))) :
            Loc.GetString("genetics-trial-dose", ("gene", Loc.GetString(trait.Name)), ("minutes", minutes));
        _meta.SetEntityName(syringe, label);
        lab.Comp.Syringes--;
        lab.Comp.NextPrint = _timing.CurTime + TimeSpan.FromSeconds(minutes >= 15 ? 45 : 20) * ((lab.Comp.Upgrades & 2) != 0 ? 0.75 : 1);
        _logs.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(user)} prepared {traitId} for {minutes} minutes at {ToPrettyString(lab.Owner)}");
        return "genetics-sample-ready";
    }

    private bool TrySequenceTrophy(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || EntityManager.IsQueuedForDeletion(args.Used) ||
            !CanOperate(lab, GeneticsUiKey.Laboratory, args.User))
            return false;

        var trait = MetaData(args.Used).EntityPrototype?.ID switch
        {
            "GeneticsGoldgrubSample" => "GeneticsGoldgrubFilter",
            "GeneticsHivelordSample" => "GeneticsHiveSprint",
            "GeneticsMimicSample" => "GeneticsBasaltSkin",
            "FoodMeatGoliath" or "MaterialGoliathHide" or "MaterialGoliathHide1" or "MaterialGoliathHide10" => "GeneticsGoliathHide",
            "LavalandWatcherSinew" or "LavalandWatcherSinew1" or "LavalandWatcherWing" => "GeneticsWatcherCoat",
            "LavalandLegionSkull" or "LavalandLegionSoulInert" => "GeneticsLegionRepair",
            _ => null,
        };
        if (trait == null)
            return false;

        args.Handled = true;
        if (lab.Comp.NextPrint > _timing.CurTime || lab.Comp.Syringes <= 0)
        {
            _popup.PopupEntity(Loc.GetString("genetics-sample-not-ready"), lab, args.User);
            return true;
        }

        if (TryComp<StackComponent>(args.Used, out var stack))
        {
            if (!_sampleStacks.TryUse((args.Used, stack), 1))
                return true;
        }
        else
            QueueDel(args.Used);

        lab.Comp.Public.Status = PrepareDose(lab, args.User, trait, 0);
        var bank = Archive(lab);
        bank.Adaptations.Add(trait);
        if (bank.Profiles.Count >= 6 && bank.Adaptations.Count >= 3)
            AwardResearch(lab, "bank");
        _popup.PopupEntity(Loc.GetString("genetics-trophy-warning"), lab, args.User);
        RefreshOtherLabs(lab);
        Refresh(lab);
        return true;
    }

    private void CheckTrophies(EntityUid patient, GenomeComponent genome)
    {
        var trophies = genome.Active.Where(id => _prototypes.Index(id).TrophyAnalog != null).ToArray();
        genome.Conflict.Clear();
        foreach (var id in trophies)
        {
            var analog = _prototypes.Index(id).TrophyAnalog!.Value;
            if (trophies.Length > 1)
                genome.Conflict.Add(id);
            if (genome.Active.Contains(analog))
            {
                genome.Conflict.Add(analog);
                genome.Conflict.Add(id);
            }
        }

        if (genome.Conflict.Count == 0)
        {
            genome.ConflictSince = null;
            return;
        }

        if (genome.ConflictSince == null)
        {
            genome.ConflictSince = _timing.CurTime;
            genome.NextConflictDamage = _timing.CurTime + TimeSpan.FromSeconds(20);
            _popup.PopupEntity(Loc.GetString("genetics-trophy-conflict"), patient);
        }
    }

    internal void TickTrials(EntityUid patient, GenomeComponent genome, TimeSpan now)
    {
        if (genome.Temporary.Count == 0 && genome.ConflictSince == null)
            return;

        var recompute = false;
        foreach (var (id, until) in genome.Temporary.ToArray())
        {
            if (now < until)
                continue;
            ForgetLocus(genome, id);
            recompute = true;
        }

        if (genome.ConflictSince is { } since && now >= genome.NextConflictDamage)
        {
            genome.NextConflictDamage = now + TimeSpan.FromSeconds(5);
            var damage = new DamageSpecifier();
            damage.DamageDict["Blunt"] = now - since >= TimeSpan.FromSeconds(40) ? 4 : 2;
            _damage.TryChangeDamage(patient, damage);
            if (now - since >= TimeSpan.FromSeconds(60))
            {
                foreach (var id in genome.Conflict)
                    ForgetLocus(genome, id);
                recompute = true;
            }
        }

        if (recompute)
        {
            Recompute(patient, genome);
            RefreshChamber(patient);
        }
    }
}
