// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Speech.Components;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Paper;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private Content.Server.DeadSpace.Changeling.ChangelingEvolutionSystem _changelingEvolution = default!;
    private void InitializeResearch()
    {
        InitializeTraces();
        InitializeAdaptations();
        InitializeForensics();
        SubscribeLocalEvent<BloodstreamComponent, GeneticBloodSampleDrawnEvent>(OnBloodSampleDrawn);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, InteractUsingEvent>(OnWorkbenchItem);
    }

    private EntityUid Repository(EntityUid machine)
    {
        return _station.GetOwningStation(machine) ?? machine;
    }

    private GeneticsResearchComponent Archive(EntityUid machine)
    {
        return EnsureComp<GeneticsResearchComponent>(Repository(machine));
    }

    private GeneticLineage SampleLineage(EntityUid donor)
    {
        if (GeneticsExcluded(donor))
            return GeneticLineage.None;

        if (HasComp<NecromorfComponent>(donor))
            return GeneticLineage.Necrotic;

        if (HasComp<MonkeyAccentComponent>(donor) ||
            HasComp<BodyComponent>(donor) && HasComp<MobStateComponent>(donor) && !HasComp<HumanoidAppearanceComponent>(donor))
            return GeneticLineage.Fauna;

        return HasComp<HumanoidAppearanceComponent>(donor) && HasComp<MobStateComponent>(donor)
            ? GetGenome(donor).Affinity
            : GeneticLineage.None;
    }

    [Dependency] private PaperSystem _geneticReports = default!;

    internal GeneticSpecimen? DescribeSpecimen(EntityUid donor)
    {
        if (GeneticsExcluded(donor))
            return null;

        var genome = GetGenome(donor);
        var appearance = CompOrNull<HumanoidAppearanceComponent>(donor);
        var acquired = 0;
        var foreign = genome.HasGraft || HasComp<SurgeryRejectionComponent>(donor);
        foreach (var id in genome.Active)
        {
            var trait = _prototypes.Index(id);
            if (genome.InheritedConditions.Contains(id) ||
                trait.NativeSpecies != null && trait.NativeSpecies == appearance?.Species)
                continue;
            acquired++;
            foreign |= trait.TrophyAnalog != null || trait.Morphogenic || trait.NativeSpecies != null;
        }
        return new(appearance?.Species.Id, appearance?.Sex ?? Sex.Unsexed, appearance?.SkinColor ?? Color.White,
            appearance?.EyeColor ?? Color.White, acquired, genome.Modified || genome.MimicPhase != null, foreign,
            appearance == null ? 0 : appearance.Age / 5 * 5, NaturalHair(appearance),
            appearance == null ? default : _scale.GetSpriteScale(donor), InbornFeatures(appearance));
    }

    private void PrintSpecimen(Entity<GeneticsWorkbenchComponent> lab, GeneticSpecimen specimen)
    {
        var unknown = Loc.GetString("genetics-forensics-unknown");
        var humanoid = specimen.Species != null;
        var species = specimen.Species != null && _prototypes.TryIndex<SpeciesPrototype>(specimen.Species, out var proto)
            ? Loc.GetString(proto.Name) : unknown;
        var text = Loc.GetString("genetics-forensics-report", ("species", species),
            ("sex", humanoid ? Loc.GetString("genetics-forensics-" + specimen.Sex.ToString().ToLowerInvariant()) : unknown),
            ("skin", humanoid && specimen.Quality >= 45 ? specimen.Skin.ToHex() : unknown),
            ("eyes", humanoid && specimen.Quality >= 65 ? specimen.Eyes.ToHex() : unknown),
            ("genes", specimen.Acquired), ("edited", specimen.Edited ? "+" : "-"), ("foreign", specimen.Foreign ? "+" : "-"));
        text += "\n" + SpecimenSummary(specimen);
        var result = SpawnAtPosition("Paper", Transform(lab).Coordinates);
        _geneticReports.SetContent((result, Comp<PaperComponent>(result)), text);
        _meta.SetEntityName(result, Loc.GetString("genetics-forensics-name"));
        lab.Comp.LastSpecimen = specimen;
    }

    private void OnBloodSampleDrawn(Entity<BloodstreamComponent> donor, ref GeneticBloodSampleDrawnEvent args)
    {
        var lineage = SampleLineage(donor);
        if (lineage == GeneticLineage.None || _blood.GetEntityBloodData(donor.AsNullable()).OfType<DnaData>().FirstOrDefault() is not { } donorDna)
            return;

        var genome = GetGenome(donor);
        if (args.Spill && !_mobs.IsAlive(donor) && !HasComp<HumanoidAppearanceComponent>(donor))
            return;
        var barcode = genome.Barcode;
        var nativeBlood = donor.Comp.BloodReferenceSolution;
        foreach (var portion in args.Blood.Contents.ToArray())
        {
            var reagent = portion.Reagent;
            if (!nativeBlood.ContainsPrototype(reagent.Prototype) || reagent.Data is not { } data ||
                data.Any(entry => entry is GeneticBloodData) || !data.OfType<DnaData>().Any(dna => dna.DNA == donorDna.DNA))
                continue;

            var sample = new GeneticBloodData
            {
                Specimen = DescribeSpecimen(donor),
                Donor = GetNetEntity(donor),
                Source = genome.Recipient,
                Collected = TimeSpan.FromMinutes(Math.Floor(_timing.CurTime.TotalMinutes)),
                Spill = args.Spill,
                ChangelingCarrier = args.Spill ? null : _changelingEvolution.SampleCarrier(donor),
                Barcode = barcode,
                Lineage = lineage,
                ReagentPrototype = reagent.Prototype,
            };
            args.Blood.RemoveReagent(portion);
            args.Blood.AddReagent(new ReagentId(reagent.Prototype, [.. data, sample]), portion.Quantity);
        }
    }

    private void OnWorkbenchItem(Entity<GeneticsWorkbenchComponent> ent, ref InteractUsingEvent args)
    {
        if (!args.Handled && CanOperate(ent, GeneticsUiKey.Laboratory, args.User) &&
            EntityManager.System<Content.Server.DeadSpace.Venus.VenusMotherSystem>().Analyze(args.Used) is { } sample)
        {
            args.Handled = true;
            Archive(ent).VenusSample = sample;
            _popup.PopupEntity(Loc.GetString("venus-record", ("weakness", Loc.GetString(sample))), ent.Owner, args.User);
            RefreshOtherLabs(ent.Owner);
            Refresh(ent);
            return;
        }
        if (ent.Comp.Botanical)
            return;

        if (TryRecoverRemains(ent, ref args) || TryFileRequest(ent, ref args) ||
            TryUpgrade(ent, ref args) || TryStockWorkbench(ent, ref args) ||
            TryAdaptTissue(ent, ref args) || TrySequenceTrophy(ent, ref args))
            return;

        TryLoadResonance(ent, ref args);
        if (args.Handled)
            return;

        if (HasComp<GenomeCassetteComponent>(args.Used))
            OnCassetteInsert(ent, ref args);
        else
            OnSampleDeposit(ent, ref args);
    }

    private void OnSampleDeposit(Entity<GeneticsWorkbenchComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !CanOperate(ent, GeneticsUiKey.Laboratory, args.User))
            return;

        Entity<SolutionComponent>? solution;
        Solution? contents;
        if (TryComp<InjectorComponent>(args.Used, out var injector))
        {
            if (!_solutions.TryGetSolution(args.Used, injector.SolutionName, out solution, out contents))
                return;
        }
        else if (!_solutions.TryGetDrainableSolution(args.Used, out solution, out contents) ||
                 !contents.Contents.Any(portion => portion.Reagent.Data?.Any(data => data is GeneticBloodData) == true))
        {
            return;
        }

        args.Handled = true;
        var status = FileBloodSample(ent, args.User, solution.Value, contents);
        ent.Comp.Public.Status = status;
        _popup.PopupEntity(Loc.GetString(status), ent.Owner, args.User);
        if (status.Id != "genetics-filed")
        {
            Refresh(ent, advance: false);
            return;
        }

        Refresh(ent);
        RefreshOtherLabs(ent.Owner);
    }

    private void RefreshOtherLabs(EntityUid machine)
    {
        var repository = Repository(machine);
        var labs = EntityQueryEnumerator<GeneticsWorkbenchComponent>();
        while (labs.MoveNext(out var uid, out var workbench))
        {
            if (uid != machine && Repository(uid) == repository)
                Refresh((uid, workbench), advance: false);
        }
    }

    internal bool IsNativeCell(string reagent, GeneticBloodData donor)
    {
        return donor.Specimen?.Species is { } species &&
               _prototypes.TryIndex(GraftRules, out var rules) &&
               SurgerySpeciesPrototype.LineageOf(_prototypes, species) is { } lineage &&
               reagent == rules.Cells + lineage;
    }

    private LocId FileBloodSample(Entity<GeneticsWorkbenchComponent> lab, EntityUid user,
        Entity<SolutionComponent> solution, Solution contents)
    {
        GeneticBloodData? donor = null;
        var impurities = new List<string>();
        foreach (var portion in contents.Contents)
        {
            var identified = false;
            foreach (var sample in portion.Reagent.Data?.OfType<GeneticBloodData>() ?? [])
            {
                if (sample.ReagentPrototype != portion.Reagent.Prototype)
                    continue;

                if (donor != null && (donor.Donor != sample.Donor || donor.Barcode != sample.Barcode || donor.Lineage != sample.Lineage ||
                    donor.Specimen != sample.Specimen))
                    return "genetics-blood-mixed";

                donor ??= sample;
                identified = true;
            }
            if (!identified)
                impurities.Add(portion.Reagent.Prototype);
        }

        if (donor == null)
            return "genetics-blood-missing";

        if (impurities.Any(id => !IsNativeCell(id, donor)))
            return "genetics-blood-contaminated";

        var analysis = AnalyzeBlood(donor, contents, false);
        var isolated = !donor.Spill && _changelingEvolution.PrintCarrierDose(Transform(lab).Coordinates, donor.Donor, donor.ChangelingCarrier);
        var duplicate = !Archive(lab.Owner).Samples.TryAdd(donor.Barcode, donor.Lineage) && !isolated;
        if (duplicate && (analysis == null || donor.Lineage == GeneticLineage.Fauna))
            return "genetics-duplicate-donor";

        _solutions.RemoveAllSolution(solution);
        if (analysis is { } evidence)
        {
            StoreEvidence(lab, evidence);
            PrintSpecimen(lab, evidence.Image);
        }
        if (isolated)
            _popup.PopupEntity(Loc.GetString("changeling-genome-carrier-dose"), lab.Owner, user);
        _logs.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user)} archived a {donor.Lineage} blood specimen at {ToPrettyString(lab.Owner)}");
        return "genetics-filed";
    }
}
