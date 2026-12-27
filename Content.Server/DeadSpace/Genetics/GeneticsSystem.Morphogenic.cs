// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Actions;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DeadSpace.Genetics;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private void InitializeMorphogenicActions()
    {
        SubscribeLocalEvent<GenomeComponent, ChangelingInstantPowerEvent>(OnGraftInstant);
        SubscribeLocalEvent<GenomeComponent, ChangelingEntityPowerEvent>(OnGraftEntity);
    }

    private bool CanUseGraft(Entity<GenomeComponent> ent, BaseActionEvent args, out int strain)
    {
        // Only the action granted by this expressed gene may bypass the role's form check.
        return TryGetAbility(ent, args, out strain) && _mobs.IsAlive(ent.Owner) &&
               !HasComp<ChangelingEvolutionComponent>(ent.Owner) && !_containers.IsEntityOrParentInContainer(ent.Owner);
    }

    private void OnGraftInstant(Entity<GenomeComponent> ent, ref ChangelingInstantPowerEvent args)
    {
        if (!CanUseGraft(ent, args, out var strain))
            return;

        var success = args.Power switch
        {
            ChangelingPower.Carapace => _changelingEvolution.GrowCarapace(ent.Owner),
            ChangelingPower.Stomp => _changelingEvolution.Stomp(ent.Owner),
            _ => false,
        };
        if (success)
            ChargeAbility(ent, args, strain);
    }

    private void OnGraftEntity(Entity<GenomeComponent> ent, ref ChangelingEntityPowerEvent args)
    {
        if (args.Power != ChangelingPower.TendonThread || args.Target == ent.Owner ||
            TerminatingOrDeleted(args.Target) || !CanUseGraft(ent, args, out var strain))
            return;

        if (_changelingEvolution.TendonThread(args.Target))
            ChargeAbility(ent, args, strain);
    }

    private bool IsMorphogenicDonor(EntityUid patient) =>
        (HasComp<ChangelingEvolutionComponent>(patient) || MetaData(patient).EntityPrototype?.ID == "MobChangelingWorm") &&
        !GeneticsExcluded(patient) && HasComp<Content.Shared.Mobs.Components.MobStateComponent>(patient);

    private string? ReadMorphogenicLocus(EntityUid donor)
    {
        if (!IsMorphogenicDonor(donor))
            return null;

        var body = EnsureComp<GeneticMorphogenicSourceComponent>(donor);
        var source = _cranialMind.TryGetMind(donor, out var mind, out _)
            ? EnsureComp<GeneticMorphogenicSourceComponent>(mind)
            : body;
        source.Trait ??= body.Trait ?? _random.Pick(_prototypes.EnumeratePrototypes<GeneticTraitPrototype>()
            .Where(trait => trait.Morphogenic).ToArray()).ID;
        body.Trait = source.Trait;
        return source.Trait;
    }

    private bool CanAcceptMorphogenicLocus(EntityUid patient, GenomeComponent genome, GeneticTraitPrototype trait)
    {
        if (!_mobs.IsAlive(patient) || genome.ConversionAt != null || IsMorphogenicDonor(patient) ||
            genome.Active.Any(id => _prototypes.Index(id).Morphogenic))
            return false;

        return trait.Action is { } action &&
               !_actions.GetActions(patient).Any(existing => MetaData(existing.Owner).EntityPrototype?.ID == action.Id);
    }

    internal static int MorphogenicRisk(int load, int strain, int tolerance) =>
        25 + Math.Clamp(load + strain - tolerance, 0, 25);

    private bool TriggerMorphogenicConversion(EntityUid target, GenomeComponent genome)
    {
        var risk = MorphogenicRisk(genome.Load, genome.Strain, EffectiveTolerance(genome));
        if (!_random.Prob(risk / 100f))
            return false;

        genome.MorphogenicConversion = true;
        BeginOverloadConversion(target, genome, _timing.CurTime);
        _logs.Add(LogType.Action, LogImpact.High, $"Morphogenic transfer induced lethal conversion in {ToPrettyString(target)}");
        return true;
    }

    private void PrintGenomeGraft(Entity<GeneticsWorkbenchComponent> lab, EntityUid operatorUid, GenomeRecord record,
        GenomeTransfer transfer, bool covert)
    {
        var item = SpawnAtPosition(transfer == GenomeTransfer.Species ? FormSyringe : "GeneticsInjector", Transform(lab).Coordinates);
        Comp<GeneticDoseComponent>(item).GenomeGraft = (record with { Lineage = GenomeLineage.None }, transfer, covert);
        var layer = record.Isolated is { } id
            ? Loc.GetString(_prototypes.Index<GeneticTraitPrototype>(id).Name)
            : Loc.GetString($"genetics-transfer-{transfer.ToString().ToLowerInvariant()}");
        _meta.SetEntityName(item, Loc.GetString("genetics-genome-graft-name", ("donor", record.Label), ("layer", layer)));
        lab.Comp.NextPrint = _timing.CurTime + TimeSpan.FromSeconds(transfer == GenomeTransfer.Species ? 8 : 20) * ((lab.Comp.Upgrades & 2) != 0 ? 0.75 : 1);
        _logs.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(operatorUid)} synthesized a {transfer} graft at {ToPrettyString(lab)}");
    }
}
