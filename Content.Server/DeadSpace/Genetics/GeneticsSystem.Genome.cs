// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Speech.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.SlimeForm;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    private void InitializeGenome()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _roundSequenceSeed = Guid.NewGuid());
        SubscribeLocalEvent<GenomeComponent, DamageChangedEvent>(OnInjury);
        SubscribeLocalEvent<GenomeComponent, Content.Shared.Body.Part.BodyPartAddedEvent>(OnAppendageAdded);
        SubscribeLocalEvent<GenomeComponent, Content.Shared.Body.Part.BodyPartRemovedEvent>(OnAppendageRemoved);
        SubscribeLocalEvent<GenomeComponent, GeneticTissueAtrophiedEvent>(OnTissueAtrophied);
        SubscribeLocalEvent<GenomeComponent, SlimeFormActivationEvent>(OnSlimeActivation);
    }

    private bool IsSubject(EntityUid entity)
    {
        return HasComp<MobStateComponent>(entity) && !_mobs.IsDead(entity) && !GeneticsExcluded(entity) &&
               (HasComp<HumanoidAppearanceComponent>(entity) || HasComp<MonkeyAccentComponent>(entity) || AnimalForm(entity) != null);
    }

    private GenomeComponent GetGenome(EntityUid patient)
    {
        var genome = EnsureComp<GenomeComponent>(patient);
        if (string.IsNullOrEmpty(genome.Barcode))
            genome.Barcode = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        if (genome.SequenceLayoutSeed != Guid.Empty && genome.SequenceLayoutSeed != _roundSequenceSeed)
            SetSequenceIdentity(genome, genome.Barcode, _roundSequenceSeed);
        if (genome.TissueAge == 0 && TryComp<HumanoidAppearanceComponent>(patient, out var age))
            genome.TissueAge = age.Age;

        if (genome.Tolerance == 0)
        {
            genome.Tolerance = _random.Next(30, 43);
            if (HasComp<MonkeyAccentComponent>(patient) || AnimalForm(patient) != null)
                genome.Affinity = GeneticLineage.Fauna;
            else
            {
                var axis = _random.Next(3);
                genome.Affinity = (GeneticLineage) (axis + 1);
                genome.Sensitivity = (GeneticLineage) ((axis + _random.Next(1, 3)) % 3 + 1);
            }
        }

        if (!genome.NativeLociInitialized)
        {
            genome.NativeLociInitialized = true;
            if (TryComp<HumanoidAppearanceComponent>(patient, out var appearance))
            {
                foreach (var trait in _prototypes.EnumeratePrototypes<GeneticTraitPrototype>())
                {
                    if (trait.NativeSpecies == appearance.Species)
                        genome.Active.Add(trait.ID);
                }
            }

            if (genome.Active.Count > 0)
                Recompute(patient, genome);
        }

        return genome;
    }

    private bool CanIntroduce(EntityUid patient, GenomeComponent genome, IReadOnlyList<GeneticTraitPrototype> traits,
        EntityUid? transmitter)
    {
        return traits.Count(trait => trait.Morphogenic) <= 1 && traits.All(trait => SupportsGene(patient, trait) &&
            (!trait.Morphogenic || CanAcceptMorphogenicLocus(patient, genome, trait)) &&
            !genome.Active.Contains(trait.ID) && !genome.Latent.ContainsKey(trait.ID) &&
            (trait.Trigger != GeneticTrigger.Signal || HasComp<GeneticsTransmitterComponent>(transmitter)));
    }

    internal bool Introduce(EntityUid patient, IReadOnlyList<GeneticTraitPrototype> traits, EntityUid? transmitter = null,
        IReadOnlyList<GeneCircuit>? circuits = null)
    {
        if (GeneticsExcluded(patient))
            return false;

        var genome = GetGenome(patient);
        if (!CanIntroduce(patient, genome, traits, transmitter))
            return false;

        if (traits.Any(trait => trait.Morphogenic) && TriggerMorphogenicConversion(patient, genome))
            return true;

        genome.Modified = true;
        for (var index = 0; index < traits.Count; index++)
        {
            var trait = traits[index];
            genome.Circuits[trait.ID] = circuits?[index] ?? GeneCircuit.Default;
            if (trait.Trigger == GeneticTrigger.Immediate)
            {
                genome.Active.Add(trait.ID);
                BeginBoost(genome, trait);
                continue;
            }

            var seconds = trait.Trigger == GeneticTrigger.Delayed ? _random.Next(50, 81) : 0;
            genome.Latent.Add(trait.ID, _timing.CurTime + TimeSpan.FromSeconds(seconds));
            if (trait.Trigger == GeneticTrigger.Signal && transmitter is { } receiver)
                genome.Receivers.Add(trait.ID, receiver);
        }

        Recompute(patient, genome);
        return true;
    }

    private static void ForgetLocus(GenomeComponent genome, ProtoId<GeneticTraitPrototype> id)
    {
        genome.PrimaryAdvantages.Remove(id);
        genome.Active.Remove(id);
        genome.Temporary.Remove(id);
        genome.Latent.Remove(id);
        genome.Receivers.Remove(id);
        genome.Circuits.Remove(id);
        genome.ExpressionUntil.Remove(id);
        genome.ObservedCircuits.Remove(id);
    }

    private static GeneticLineage ReserveFor(GeneticLineage tissue)
    {
        return tissue is GeneticLineage.Motor or GeneticLineage.Dermal or GeneticLineage.Visceral ? tissue : GeneticLineage.Visceral;
    }

    private static bool MajorBenefit(GeneticTraitPrototype trait)
    {
        return trait.TrophyAnalog != null || trait.Morphogenic || trait.ID is
            "GeneticsHulk" or "GeneticsVacuumAdaptation" or "GeneticsRegrowth" or "GeneticsChameleon" or
            "GeneticsDermalWeave" or "GeneticsFastTwitch" or "GeneticsInertialAnchors" or "GeneticsSutureLattice";
    }

    private void Recompute(EntityUid patient, GenomeComponent genome)
    {
        var phenotype = EnsureComp<GeneticPhenotypeComponent>(patient);
        phenotype.Walk = phenotype.Sprint = phenotype.Brute = phenotype.Burn = phenotype.Stamina = phenotype.Bleed = phenotype.Clotting =
            phenotype.Poison = phenotype.Radiation = phenotype.Asphyxiation = 1;
        phenotype.Heat = phenotype.Cold = phenotype.Cellular = 1f;
        genome.MetabolicDemand = new Vector2(1f + genome.Drift / 100f, 1f);
        var pigments = Vector4.Zero;
        genome.Load = 0;
        genome.Regrowth = 0;
        genome.OrganRegrowth = 0;
        genome.BurnRegrowth = 0;
        genome.Phenotypes.Clear();
        var loads = new int[4];
        var coupling = new int[4];
        var interactions = new int[4];

        CheckTrophies(patient, genome);
        genome.PrimaryAdvantages.RemoveAll(id => !genome.Active.Contains(id) || genome.Conflict.Contains(id));
        genome.Suppressed.Clear();
        var remainingDiscount = genome.Tolerance / 4;
        var discounted = new HashSet<string>();
        var vestibular = false;
        var exposure = CompOrNull<GeneticExposureComponent>(patient);
        foreach (var id in genome.Active.Union(genome.GraftTraits).OrderBy(id => id.Id))
        {
            if (!_prototypes.TryIndex(id, out var trait) || !SupportsGene(patient, trait))
                continue;

            var circuit = genome.Circuits.GetValueOrDefault(id, GeneCircuit.Default);
            var expressed = !genome.Conflict.Contains(id) && HasWorkingOrgan(patient, id.Id) &&
                (circuit.Driver == GeneDriver.Continuous || genome.ExpressionUntil.GetValueOrDefault(id) > _timing.CurTime);
            var tissue = ReserveFor(circuit.Tissue(trait));
            var baseline = GeneticDesign.TraitLoad(trait, genome.Affinity, genome.Sensitivity);
            var load = circuit.Load(trait, baseline, expressed);
            if (!expressed)
                genome.PrimaryAdvantages.Remove(id);
            if (expressed && MajorBenefit(trait) && !genome.PrimaryAdvantages.Contains(id))
            {
                if (genome.PrimaryAdvantages.Count < 2)
                    genome.PrimaryAdvantages.Add(id);
                else
                {
                    genome.Suppressed.Add(id);
                    expressed = false;
                }
            }

            if (expressed && id.Id is "GeneticsFelineVestibule" or "GeneticsTajaranVestibule")
            {
                expressed = !vestibular;
                vestibular = true;
            }

            if (load < 0)
            {
                var group = id.Id switch
                {
                    "GeneticsHunger" => "hunger",
                    "GeneticsVessels" or "GeneticsLooseClot" or "GeneticsCapillaryFlood" => "bleed",
                    "GeneticsSlowFibers" or "GeneticsNeuralStutter" => "speed",
                    _ => id.Id,
                };
                load = !expressed || genome.InheritedConditions.Contains(id) || !discounted.Add(group)
                    ? 0 : Math.Max(load, -remainingDiscount);
                remainingDiscount += load;
            }
            var gain = circuit.Gain;
            var environmentalGain = exposure?.Locus == id
                ? gain * (exposure.Incident == GeneticIncident.Inversion ? -1f : 0.4f)
                : gain;
            loads[(int) tissue] += load;
            if (expressed)
            {
                if (genome.ObservedCircuits.Add(id))
                    ShowManifestation(patient, trait);
                genome.Phenotypes.Add(id);
                if (load > 0 && circuit != GeneCircuit.Default && circuit.Regulator != GeneRegulator.Insulator)
                    coupling[(int) tissue]++;

                genome.Regrowth += trait.Regrowth * gain;
                genome.OrganRegrowth += trait.OrganRegrowth * gain;
                genome.BurnRegrowth += trait.BurnRegrowth * gain;
                phenotype.Walk *= Express(trait.Walk, environmentalGain);
                phenotype.Sprint *= Express(trait.Sprint, environmentalGain);
                phenotype.Brute *= Express(trait.Brute, gain);
                phenotype.Burn *= Express(trait.Burn, gain);
                phenotype.Stamina *= Express(trait.Stamina, environmentalGain);
                phenotype.Bleed *= Express(trait.Bleed, gain);
                phenotype.Clotting *= Express(trait.Clotting, gain);
                phenotype.Poison *= Express(trait.Poison, gain);
                phenotype.Radiation *= Express(trait.Radiation, gain);
                phenotype.Asphyxiation *= Express(trait.Asphyxiation, gain);
                phenotype.Heat *= Express(trait.Heat, environmentalGain);
                phenotype.Cold *= Express(trait.Cold, environmentalGain);
                phenotype.Cellular *= Express(trait.Cellular, gain);
                genome.MetabolicDemand *= new Vector2(Express(trait.Hunger, gain), Express(trait.Thirst, gain));
                if (trait.ExpressionTint is { } tint)
                    pigments += new Vector4(tint.R, tint.G, tint.B, 1f) * (tint.A * gain);
            }
        }

        foreach (var pair in GeneticDesign.Interactions(genome.Phenotypes, _prototypes))
        {
            var firstCircuit = genome.Circuits.GetValueOrDefault(pair.First, GeneCircuit.Default);
            var secondCircuit = genome.Circuits.GetValueOrDefault(pair.Second, GeneCircuit.Default);
            if (firstCircuit.Regulator == GeneRegulator.Insulator || secondCircuit.Regulator == GeneRegulator.Insulator)
                continue;

            interactions[(int) ReserveFor(firstCircuit.Tissue(_prototypes.Index(pair.First)))] += pair.Load;
        }

        for (var index = 1; index < loads.Length; index++)
        {
            var count = coupling[index];
            genome.Load += loads[index] + interactions[index] + count * (count - 1) / 2;
        }

        if (genome.Dashing && genome.Phenotypes.Contains("GeneticsHiveSprint"))
            phenotype.Sprint *= 1.12f;
        if (genome.TerrainColor is { } camouflage && genome.Light == null && genome.Expression == null &&
            (genome.Phenotypes.Contains("GeneticsChameleon") || genome.Phenotypes.Contains("GeneticsBasaltSkin")))
            pigments += new Vector4(camouflage.R, camouflage.G, camouflage.B, 1f) * camouflage.A;
        if (genome.Phenotypes.Contains("GeneticsFat"))
        {
            if (genome.Phenotypes.Contains("GeneticsThermalAura"))
                phenotype.Heat *= 1.25f;
            if (genome.Phenotypes.Contains("GeneticsCryoAura"))
                genome.MetabolicDemand.X *= 1.15f;
        }
        if (genome.Expression is { } emotion)
            pigments += new Vector4(emotion.R, emotion.G, emotion.B, 1f) * emotion.A;
        if (exposure?.Incident == GeneticIncident.Echo)
            pigments += new Vector4(0.25f, 0.82f, 0.76f, 1f) * 0.65f;
        if (exposure?.Incident == GeneticIncident.PetEvolution)
            phenotype.Walk *= 1.15f;

        phenotype.SkinTint = pigments.W > 0f
            ? new Color(pigments.X / pigments.W, pigments.Y / pigments.W, pigments.Z / pigments.W, Math.Min(pigments.W, 0.85f))
            : Color.Transparent;
        genome.MetabolicDemand = Vector2.Clamp(genome.MetabolicDemand, new Vector2(0.35f), new Vector2(4f));
        ApplyWithdrawal(patient, genome, phenotype);
        UpdateInheritedEffects(patient, genome);
        SyncSwitches(patient, genome);
        SyncAbilities(patient, genome);
        SyncSight(patient, genome);
        SyncManifestedComponents(patient, genome);
        SyncAuras(patient, genome);
        SyncMouseAllegiance(patient, genome);
        RefreshAnatomy(patient, genome, phenotype);
        phenotype.Walk = Math.Clamp(phenotype.Walk, 0.55f, 1.3f);
        phenotype.Sprint = Math.Clamp(phenotype.Sprint, 0.55f, 1.4f);
        phenotype.Brute = Math.Clamp(phenotype.Brute, 0.55f, 2f);
        phenotype.Burn = Math.Clamp(phenotype.Burn, 0.55f, 2f);
        phenotype.Stamina = Math.Clamp(phenotype.Stamina, 0.55f, 2f);
        phenotype.Bleed = Math.Clamp(phenotype.Bleed, 0.4f, 2f);
        phenotype.Clotting = Math.Clamp(phenotype.Clotting, 0.3f, 2f);
        phenotype.Poison = Math.Clamp(phenotype.Poison, 0.5f, 2f);
        phenotype.Radiation = Math.Clamp(phenotype.Radiation, 0.25f, 2.5f);
        phenotype.Asphyxiation = Math.Clamp(phenotype.Asphyxiation, 0.3f, 2f);
        Dirty(patient, phenotype);
        _movement.RefreshMovementSpeedModifiers(patient);
    }

    private static float Express(float multiplier, float gain) => 1 + (multiplier - 1) * gain;

    private void OnInjury(Entity<GenomeComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta is not { } delta ||
            ent.Comp.Latent.Count == 0 && ent.Comp.Circuits.Count == 0 || !IsSubject(ent))
            return;

        var trigger = false;
        if (delta.DamageDict.Any(entry => entry.Value >= 3 && entry.Key is "Blunt" or "Slash" or "Piercing"))
        {
            TryReflexHonk(ent);
            trigger |= ExpressLatent(ent, GeneticTrigger.Injury);
            trigger |= ActivateCircuits(ent, GeneDriver.Trauma);
        }
        if (delta.DamageDict.GetValueOrDefault("Asphyxiation") >= 1)
        {
            trigger |= ExpressLatent(ent, GeneticTrigger.Hypoxia);
            trigger |= ActivateCircuits(ent, GeneDriver.Hypoxia);
        }
        if (delta.DamageDict.GetValueOrDefault("Shock") >= 1)
        {
            trigger |= ExpressLatent(ent, GeneticTrigger.Shock);
            trigger |= ActivateCircuits(ent, GeneDriver.Electrical);
        }

        if (trigger)
        {
            Recompute(ent.Owner, ent.Comp);
            RefreshChamber(ent);
        }
    }

    private bool ActivateCircuits(Entity<GenomeComponent> ent, GeneDriver driver)
    {
        var changed = false;
        foreach (var id in ent.Comp.Active)
        {
            var circuit = ent.Comp.Circuits.GetValueOrDefault(id, GeneCircuit.Default);
            if (circuit.Driver != driver)
                continue;

            changed |= ent.Comp.ExpressionUntil.GetValueOrDefault(id) <= _timing.CurTime;
            ent.Comp.ExpressionUntil[id] = _timing.CurTime + TimeSpan.FromSeconds(circuit.ActivatedSeconds);
        }

        return changed;
    }

    private bool ExpressLatent(Entity<GenomeComponent> ent, GeneticTrigger trigger, EntityUid? transmitter = null)
    {
        if (ent.Comp.Latent.Count == 0)
            return false;

        var ready = ent.Comp.Latent
            .Where(entry => entry.Value <= _timing.CurTime &&
                            _prototypes.TryIndex(entry.Key, out var trait) && trait.Trigger == trigger &&
                            (trigger != GeneticTrigger.Signal || ent.Comp.Receivers.TryGetValue(entry.Key, out var receiver) && receiver == transmitter))
            .Select(entry => entry.Key)
            .ToArray();

        foreach (var id in ready)
        {
            ent.Comp.Latent.Remove(id);
            ent.Comp.Receivers.Remove(id);
            ent.Comp.Active.Add(id);
            BeginBoost(ent.Comp, _prototypes.Index(id));
            _logs.Add(LogType.Action, LogImpact.Medium, $"Latent genetics trait {id} armed in {ToPrettyString(ent.Owner)}");
        }

        if (ready.Length == 0)
            return false;

        Recompute(ent.Owner, ent.Comp);
        return true;
    }

    private void ShowManifestation(EntityUid patient, GeneticTraitPrototype trait)
    {
        if (trait.Manifestation is { } manifestation)
            _popup.PopupEntity(Loc.GetString(manifestation), patient, patient);
    }

    private void RefreshChamber(EntityUid patient)
    {
        if (_containers.TryGetContainingContainer(patient, out var container) &&
            container.ID == GeneticsChamberComponent.Slot &&
            TryComp<GeneticsChamberComponent>(container.Owner, out var chamber) &&
            chamber.Console is { } console && TryComp<GeneticsWorkbenchComponent>(console, out var machine))
            Refresh((console, machine));
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        UpdatePrimates();
        PulseAuras(now);
        UpdateResonance(now);
        UpdateSpecialTraits(now);
        var genomes = EntityQueryEnumerator<GenomeComponent>();
        while (genomes.MoveNext(out var patient, out var genome))
        {
            if (genome.ConflictSince != null || genome.Temporary.Count > 0)
                TickTrials(patient, genome, now);

            if (genome.NextEnvironment <= now && (genome.EnvironmentalSwitches ||
                genome.Phenotypes.Contains("GeneticsPhotophobia")))
                CheckEnvironment(patient, genome, now);

            if (genome.NextPulse > now ||
                genome.Latent.Count == 0 && genome.ExpressionUntil.Count == 0 && genome.Regrowth == 0 &&
                genome.BurnRegrowth == 0 && genome.OrganRegrowth == 0 &&
                genome.Strain == 0 && genome.Light == null)
                continue;

            genome.NextPulse = now + TimeSpan.FromSeconds(4);
            if (!IsSubject(patient))
            {
                ExtinguishGland(genome);
                continue;
            }

            if (ExpressLatent((patient, genome), GeneticTrigger.Delayed))
                RefreshChamber(patient);

            var expired = genome.ExpressionUntil.Where(entry => entry.Value <= now).Select(entry => entry.Key).ToArray();
            if (expired.Length > 0)
            {
                foreach (var id in expired)
                    genome.ExpressionUntil.Remove(id);

                Recompute(patient, genome);
                RefreshChamber(patient);
            }

            var strainBefore = genome.Strain;
            genome.Strain = Math.Clamp(genome.Strain + (genome.Light == null ? -2 : 1), 0, 30);
            if (strainBefore != genome.Strain)
                RefreshChamber(patient);

            var damage = new DamageSpecifier();
            if (genome.Regrowth > 0)
            {
                damage.DamageDict["Blunt"] = -genome.Regrowth;
                damage.DamageDict["Slash"] = -genome.Regrowth;
                damage.DamageDict["Piercing"] = -genome.Regrowth;
            }

            if (genome.BurnRegrowth > 0)
            {
                damage.DamageDict["Heat"] = -genome.BurnRegrowth;
                damage.DamageDict["Cold"] = -genome.BurnRegrowth;
                damage.DamageDict["Shock"] = -genome.BurnRegrowth;
                damage.DamageDict["Caustic"] = -genome.BurnRegrowth;
            }

            if (genome.OrganRegrowth > 0 && TryComp<LimbBodyComponent>(patient, out var limbs))
            {
                for (var index = 0; index < limbs.Organs.Count; index++)
                {
                    var organ = limbs.Organs[index];
                    if (!organ.Missing && !organ.Ruptured && organ.Damage > 0)
                        _wounds.ApplyOrganEdit(patient, (LimbOrgan) index,
                            new LimbOrganEdit { Damage = -Math.Min(genome.OrganRegrowth, organ.Damage) });
                }
            }

            if (!damage.Empty)
                _damage.TryChangeDamage(patient, damage, ignoreResistances: true, interruptsDoAfters: false);
        }

        UpdateOverload(now);

        var sampleVitals = now >= _nextVitals;
        if (sampleVitals)
        {
            _nextVitals = now + TimeSpan.FromSeconds(1);
            UpdateProjectors(now);
        }

        var machines = EntityQueryEnumerator<GeneticsWorkbenchComponent>();
        while (machines.MoveNext(out var uid, out var machine))
        {
            var printReady = machine.NextPrint != TimeSpan.Zero && machine.NextPrint <= now;
            if (printReady)
                machine.NextPrint = TimeSpan.Zero;

            var liveLaboratory = sampleVitals && _ui.IsUiOpen(uid, GeneticsUiKey.Laboratory);
            var liveValues = liveLaboratory || sampleVitals && _ui.IsUiOpen(uid, GeneticsUiKey.Covert);
            var heatChanged = liveValues && ReadPulseHeat(machine, now) != machine.LastPulseHeat;
            var chamberStatus = liveValues ? ChamberStatus((uid, machine)) : null;
            var patient = liveValues && chamberStatus == null ? Occupant(machine.ChamberEntity) : null;
            if (HasComp<PlantGenomeComponent>(patient))
                patient = null;
            var liveTimers = TryComp<GenomeComponent>(patient, out var current) &&
                (current.BufferUntil > now || current.ConversionAt != null ||
                 current.Boosts.Values.Any(history => history.Stage > 0));
            if (liveValues && chamberStatus != machine.LastChamberStatus)
                SubjectChanged((uid, machine));
            else if (printReady || heatChanged || liveLaboratory && _incubator.ReadLinked((uid, machine)) != machine.LastIncubator ||
                liveValues && (liveTimers || ReadVitals(patient) != machine.LastVitals ||
                ReadMedication(machine, patient) != machine.LastMedication))
                Refresh((uid, machine), advance: false);
        }
    }
}


