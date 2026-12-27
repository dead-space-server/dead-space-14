// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private AtmosphereSystem _geneAir = default!;
    [Dependency] private SharedChangelingShadowSystem _geneLighting = default!;
    private static readonly EntProtoId SwitchButton = "ActionGeneSwitch";
    private void InitializeRegulation()
    {
        SubscribeLocalEvent<GenomeComponent, GeneticSwitchEvent>(ToggleGene);
        InitializeSight();
    }

    internal static bool Concealed(GenomeComponent genome, GeneticLabSession session, EntityUid patient, ProtoId<GeneticTraitPrototype> id)
        => session.Inspected != patient && genome.Circuits.GetValueOrDefault(id).Hidden &&
           genome.Active.Contains(id) && !genome.ObservedCircuits.Contains(id);

    internal string ExamineRegulation(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient)
    {
        if (lab.Comp.Botanical || !IsSubject(patient) || !CanEditSequence(patient) ||
            !TryComp<GenomeComponent>(patient, out var genome))
            return "genetics-reg-invalid";

        lab.Comp.Public.Inspected = patient;
        return genome.Circuits.Any(pair => pair.Value.Hidden && genome.Active.Contains(pair.Key))
            ? "genetics-reg-found" : "genetics-reg-clean";
    }

    private void SyncSwitches(EntityUid patient, GenomeComponent genome)
    {
        genome.EnvironmentalSwitches = false;
        foreach (var (id, button) in genome.SwitchActions.ToArray())
        {
            if (genome.Active.Contains(id) && genome.Circuits.GetValueOrDefault(id).Driver == GeneDriver.Manual &&
                !TerminatingOrDeleted(button))
                continue;
            if (!TerminatingOrDeleted(button))
                _actions.RemoveAction(patient, button);
            genome.SwitchActions.Remove(id);
        }
        foreach (var (id, circuit) in genome.Circuits)
        {
            if (!genome.Active.Contains(id))
                continue;
            if (circuit.Driver is GeneDriver.Darkness or GeneDriver.Vacuum or GeneDriver.Critical)
                genome.EnvironmentalSwitches = true;
            if (circuit.Driver != GeneDriver.Manual)
                continue;
            if (!genome.SwitchActions.TryGetValue(id, out var action))
            {
                if (_actions.AddAction(patient, SwitchButton, patient) is not { } button)
                    continue;
                action = button;
                genome.SwitchActions[id] = button;
                _meta.SetEntityName(button, Loc.GetString("genetics-reg-switch", ("gene", Loc.GetString(_prototypes.Index(id).Name))));
            }
            _actions.SetToggled(action, genome.Phenotypes.Contains(id));
        }
    }

    private void ToggleGene(Entity<GenomeComponent> ent, ref GeneticSwitchEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !IsSubject(ent) || !_mobs.IsAlive(ent))
            return;
        foreach (var (id, button) in ent.Comp.SwitchActions)
        {
            if (button != args.Action.Owner || ent.Comp.Circuits.GetValueOrDefault(id).Driver != GeneDriver.Manual ||
                !ent.Comp.Active.Contains(id))
                continue;

            if (!ent.Comp.ExpressionUntil.Remove(id))
                ent.Comp.ExpressionUntil[id] = TimeSpan.MaxValue;
            Recompute(ent.Owner, ent.Comp);
            RefreshChamber(ent.Owner);
            args.Handled = true;
            return;
        }
    }

    private void CheckEnvironment(EntityUid patient, GenomeComponent genome, TimeSpan now)
    {
        genome.NextEnvironment = now + TimeSpan.FromSeconds(2);
        if (!IsSubject(patient) || _mobs.IsDead(patient))
            return;
        var dark = false;
        var vacuum = false;
        var critical = false;
        if (genome.EnvironmentalSwitches)
        {
            foreach (var (id, circuit) in genome.Circuits)
            {
                if (!genome.Active.Contains(id))
                    continue;
                dark |= circuit.Driver == GeneDriver.Darkness;
                vacuum |= circuit.Driver == GeneDriver.Vacuum;
                critical |= circuit.Driver == GeneDriver.Critical;
            }
        }

        var sensitive = genome.Phenotypes.Contains("GeneticsPhotophobia");
        var light = dark || sensitive ? _geneLighting.RealmLight<PointLightComponent>(Transform(patient).Coordinates).Intensity : 0f;
        if (sensitive)
            ExposeEyes(patient, genome, light);

        var changed = false;
        if (dark && light < 0.1f)
            changed |= ActivateCircuits((patient, genome), GeneDriver.Darkness);
        if (vacuum && _geneAir.GetContainingMixture(patient, true, true) is null or { Pressure: < 25f })
            changed |= ActivateCircuits((patient, genome), GeneDriver.Vacuum);
        if (critical && _mobs.IsCritical(patient))
            changed |= ActivateCircuits((patient, genome), GeneDriver.Critical);
        if (changed)
        {
            Recompute(patient, genome);
            RefreshChamber(patient);
        }
    }

    private void TriggerFood(Entity<GenomeComponent> ent, IngestingEvent args)
    {
        if (ent.Comp.Circuits.Count == 0 || !IsSubject(ent))
            return;

        var changed = false;
        foreach (var part in args.Split.Contents)
        {
            var driver = part.Reagent.Prototype switch
            {
                "Coffee" or "IcedCoffee" or "CafeLatte" or "CafeMocha" => GeneDriver.Coffee,
                "Water" => GeneDriver.Water,
                "Beer" or "Ethanol" or "Wine" or "Vodka" or "Rum" or "Whiskey" or "Gin" or "Tequila" => GeneDriver.Alcohol,
                _ => GeneDriver.Continuous,
            };
            if (driver != GeneDriver.Continuous)
                changed |= ActivateCircuits(ent, driver);
        }
        if (changed)
        {
            Recompute(ent.Owner, ent.Comp);
            RefreshChamber(ent.Owner);
        }
    }
}
