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
    private static readonly GeneDriver[] Drivers = Enum.GetValues<GeneDriver>();

    private void InitializeRegulation()
    {
        SubscribeLocalEvent<GenomeComponent, GeneticSwitchEvent>(ToggleGene);
        InitializeSight();
    }

    private static GeneDriver[] AvailableDrivers(GeneticsResearchComponent archive) =>
        Drivers.Where(driver => GeneticRegulation.Source(driver) is not { } source ||
                                 archive.RegulatorSources.Contains(source)).ToArray();

    private bool EditableSwitch(EntityUid patient, GenomeComponent genome, ProtoId<GeneticTraitPrototype> id)
    {
        return genome.Active.Contains(id) && !genome.Temporary.ContainsKey(id) &&
            !genome.InheritedConditions.Contains(id) && !genome.GraftTraits.Contains(id) &&
            _prototypes.TryIndex(id, out var trait) && trait.Trigger == GeneticTrigger.Immediate &&
            !trait.Morphogenic && !trait.ExposureOnly && trait.NativeSpecies == null &&
            trait.TrophyAnalog == null && !trait.SpeciesBound && SupportsGene(patient, trait);
    }

    internal static bool Concealed(GenomeComponent genome, GeneticLabSession session, EntityUid patient, ProtoId<GeneticTraitPrototype> id)
        => session.Inspected != patient && genome.Circuits.GetValueOrDefault(id).Hidden &&
           genome.Active.Contains(id) && !genome.ObservedCircuits.Contains(id);

    private GeneticSwitchInfo[] ReadSwitches(EntityUid patient, GenomeComponent genome, GeneticLabSession session)
    {
        var list = new List<GeneticSwitchInfo>();
        foreach (var id in genome.Active.OrderBy(gene => gene.Id))
        {
            if (!EditableSwitch(patient, genome, id))
                continue;
            var circuit = genome.Circuits.GetValueOrDefault(id, GeneCircuit.Default);
            if (Concealed(genome, session, patient, id))
                continue;
            list.Add(new(id.Id, circuit.Driver, circuit.Decay, circuit.Hidden, genome.Phenotypes.Contains(id)));
        }
        return list.ToArray();
    }

    internal string Regulate(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, GeneticsMessage args)
    {
        if (lab.Comp.Botanical || !IsSubject(patient) || !CanEditSequence(patient) ||
            !TryComp<GenomeComponent>(patient, out var genome))
            return "genetics-reg-invalid";

        var session = lab.Comp.Public;
        if (args.Action == GeneticsAction.ExamineRegulation)
        {
            session.Inspected = patient;
            return genome.Circuits.Any(pair => pair.Value.Hidden && genome.Active.Contains(pair.Key))
                ? "genetics-reg-found" : "genetics-reg-clean";
        }

        if (args.Action != GeneticsAction.SetRegulation || args.Trait is not { } id ||
            !EditableSwitch(patient, genome, id) || !AvailableDrivers(Archive(lab)).Contains(args.Driver) ||
            args.Dose is < 0 or > 3)
            return "genetics-reg-invalid";
        var old = genome.Circuits.GetValueOrDefault(id, GeneCircuit.Default);
        if (Concealed(genome, session, patient, id))
            return "genetics-reg-invalid";

        var next = old with { Driver = args.Driver, Hidden = args.Hidden, Decay = (byte) args.Dose };
        if (!next.IsValid || next == old)
            return "genetics-reg-invalid";

        genome.ExpressionUntil.Remove(id);
        genome.ObservedCircuits.Remove(id);
        genome.Circuits[id] = next;
        genome.Modified = true;
        if (args.Hidden)
            session.Inspected = null;
        Recompute(patient, genome);
        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(args.Actor)} configured {id} on {ToPrettyString(patient)}: {args.Driver}, hidden={args.Hidden}");
        return "genetics-reg-applied";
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
