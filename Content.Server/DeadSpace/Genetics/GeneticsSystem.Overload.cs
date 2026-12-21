// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.DeadSpace.Necromorphs.PlasmaCutter;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Gibbing;
using Content.Shared.Humanoid;
using Content.Shared.Jittering;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Species.Components;
using Content.Shared.Storage;
using Content.Shared.Stunnable;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private const int BufferBonus = 20;
    private const int CriticalExcess = 30;
    private static readonly TimeSpan ConversionDuration = TimeSpan.FromSeconds(8);
    private static readonly EntProtoId ConvertedInfector = "MobNecromorfInfector";
    private static readonly EntProtoId InfectorBurst = "GeneticsInfectorBurst";
    private static readonly EntProtoId InfectorFragments = "GeneticsInfectorFragments";
    private static readonly EntProtoId MeatBase = "FoodMeatBase";
    private const float InfectorBurstDuration = 1.12f;
    private TimeSpan _nextOverloadUpdate;

    [Dependency] private SharedStunSystem _overloadStun = default!;
    [Dependency] private SharedJitteringSystem _overloadJitter = default!;
    [Dependency] private GibbingSystem _overloadGibbing = default!;

    private void InitializeOverload()
    {
        SubscribeLocalEvent<GenomeComponent, BeingGibbedEvent>(OnInfectorRupture);
    }

    private int EffectiveTolerance(GenomeComponent genome) => genome.Tolerance +
        (genome.BufferUntil > _timing.CurTime ? BufferBonus : 0);

    private int RemainingSeconds(TimeSpan deadline) => Math.Max(0, (int) Math.Ceiling((deadline - _timing.CurTime).TotalSeconds));

    public void ApplyGeneticBuffer(EntityUid patient)
    {
        if (!IsSubject(patient) || HasComp<NecromorfComponent>(patient))
            return;

        var genome = GetGenome(patient);
        if (genome.BufferUntil > _timing.CurTime)
            return;

        genome.BufferUntil = _timing.CurTime + TimeSpan.FromMinutes(10);
        RefreshChamber(patient);
    }

    private void UpdateOverload(TimeSpan now)
    {
        if (now < _nextOverloadUpdate)
            return;

        _nextOverloadUpdate = now + TimeSpan.FromSeconds(1);
        var patients = EntityQueryEnumerator<GenomeComponent>();
        while (patients.MoveNext(out var patient, out var genome))
        {
            if (genome.Boosts.Count != 0)
                TickDependence(patient, genome, now);
            UpdateTerrain(patient, genome, now);
            if (genome.Light != null && genome.LumenUntil is { } until)
            {
                if (now >= until)
                {
                    ExtinguishGland(genome);
                    if (genome.Actions.TryGetValue(LightAction, out var button) && button != null)
                        _actions.SetToggled(button.Value, false);
                    SyncManifestedComponents(patient, genome);
                    _popup.PopupEntity(Loc.GetString("genetics-lumen-empty"), patient, patient);
                }
                else if (!genome.LowLumen && now + TimeSpan.FromMinutes(2) >= until)
                {
                    genome.LowLumen = true;
                    _popup.PopupEntity(Loc.GetString("genetics-lumen-low"), patient, patient);
                }
            }

            if (genome.HasGraft || genome.Active.Any(id => OrganFor(id.Id) != null))
                RefreshGraftTraits(patient, genome);

            if (genome.MorphogenicConversion && genome.ConversionAt is { } morphogenicDeadline)
            {
                if (now >= morphogenicDeadline)
                {
                    genome.MorphogenicConversion = false;
                    FinishOverloadConversion(patient, genome);
                }
                continue;
            }

            if (genome.BufferUntil != TimeSpan.Zero && genome.BufferUntil <= now)
            {
                genome.BufferUntil = TimeSpan.Zero;
                RefreshChamber(patient);
            }

            if (genome.ConversionAt == null && genome.Load + genome.Strain <= genome.Tolerance)
                continue;

            var excess = genome.Load + genome.Strain - EffectiveTolerance(genome);
            if (!IsSubject(patient) || HasComp<NecromorfComponent>(patient) || HasComp<NecromorphMissingHeadComponent>(patient) ||
                excess < CriticalExcess)
            {
                if (genome.ConversionAt != null)
                {
                    genome.ConversionAt = null;
                    RemComp<GeneticConversionVisualComponent>(patient);
                    RefreshChamber(patient);
                }

                if (excess > 0 && IsSubject(patient) && !HasComp<NecromorfComponent>(patient) && now >= genome.NextOverloadRoll)
                {
                    genome.NextOverloadRoll = now + TimeSpan.FromSeconds(12);
                    if (_random.Prob(MathF.Min(0.8f, excess / 40f)))
                        TriggerOverloadDebuff(patient, genome);
                }
                continue;
            }

            if (genome.ConversionAt is not { } deadline)
            {
                BeginOverloadConversion(patient, genome, now);
                continue;
            }

            if (now >= deadline)
                FinishOverloadConversion(patient, genome);
        }
    }

    private void TriggerOverloadDebuff(EntityUid patient, GenomeComponent genome)
    {
        var options = _prototypes.EnumeratePrototypes<GeneticTraitPrototype>().Where(trait => trait.OverloadDebuff &&
            trait.Trigger == GeneticTrigger.Immediate && !genome.Active.Contains(trait.ID) &&
            !genome.Latent.ContainsKey(trait.ID) && SupportsGene(patient, trait)).ToArray();
        if (options.Length == 0)
            return;

        var selected = _random.Pick(options);
        if (!Introduce(patient, [selected]))
            return;

        _popup.PopupEntity(Loc.GetString("genetics-overload-mutation"), patient, patient, PopupType.LargeCaution);
        _logs.Add(LogType.Action, LogImpact.Medium, $"Genetic overload caused {selected.ID} in {ToPrettyString(patient)}");
        RefreshChamber(patient);
    }

    private void BeginOverloadConversion(EntityUid patient, GenomeComponent genome, TimeSpan now)
    {
        var deadline = now + ConversionDuration;
        genome.ConversionAt = deadline;
        var animation = EnsureComp<GeneticConversionVisualComponent>(patient);
        animation.StartsAt = now;
        animation.EndsAt = deadline;
        animation.Infector = _random.Prob(0.25f);
        var species = CompOrNull<HumanoidAppearanceComponent>(patient)?.Species.Id;
        animation.GrowthProfile = (species ?? MetaData(patient).EntityPrototype?.ID ??
            GeneticConversionVisualComponent.DefaultProfile).ToLowerInvariant();
        animation.GrowthFallback = (AnimalForm(patient)?.ID ?? GeneticConversionVisualComponent.DefaultProfile).ToLowerInvariant();
        Dirty(patient, animation);
        if (_containers.TryGetContainingContainer(patient, out var chamber) && chamber.ID == GeneticsChamberComponent.Slot &&
            HasComp<GeneticsChamberComponent>(chamber.Owner))
            _containers.RemoveEntity(chamber.Owner, patient);

        _overloadStun.TryKnockdown(patient, ConversionDuration, refresh: true, autoStand: true, drop: true, force: true);
        _overloadJitter.DoJitter(patient, ConversionDuration, true, 28f, 9f);
        _popup.PopupEntity(Loc.GetString("genetics-overload-spasm"), patient, PopupType.LargeCaution);
        RefreshChamber(patient);
    }

    private void FinishOverloadConversion(EntityUid patient, GenomeComponent genome)
    {
        genome.ConversionAt = null;
        var infector = TryComp<GeneticConversionVisualComponent>(patient, out var visual) && visual.Infector;
        RemComp<GeneticConversionVisualComponent>(patient);
        if (infector)
        {
            _transform.AttachToGridOrMap(patient);
            var coordinates = _transform.GetMapCoordinates(patient);
            var transformed = Spawn(ConvertedInfector, coordinates);
            RemComp<InitialNecroficationComponent>(transformed);
            var burst = Spawn(InfectorBurst, coordinates);
            var burstState = visual?.GrowthFallback switch
            {
                "mobdionanymph" => "sap",
                "mobadultslimesblue" or "mobadultslimesgreen" or "mobadultslimesyellow" => "gel",
                _ => visual?.GrowthProfile switch
                {
                    "slimeperson" => "gel",
                    "diona" => "sap",
                    "xenomorph" => "acid",
                    _ => "burst",
                },
            };
            var fragments = Spawn(InfectorFragments, coordinates);
            StartGeneticsEffectAnimation(fragments, burstState, InfectorBurstDuration);
            StartGeneticsAnimation(burst, transformed, burstState, InfectorBurstDuration, 0.18f, 0.46f);
            if (_cranialMind.TryGetMind(patient, out var mind, out var owner))
                _cranialMind.TransferTo(mind, transformed, mind: owner);
            _necromorphs.Necrofication(transformed, "NecroInfector", new InfectionDeadStrainData());
            GiveGeneticsNecromorphRole(transformed);
            RuptureInfectorHost(patient, genome);
            return;
        }

        var prototype = HasComp<HumanoidAppearanceComponent>(patient) ? "NecroSlasher" : _necromorphs.GetRandomNecromorfPrototypeId(isAnimal: true);
        _necromorphs.Necrofication(patient, prototype, new InfectionDeadStrainData());
        if (HasComp<NecromorfComponent>(patient))
            GiveGeneticsNecromorphRole(patient);
    }

    private void RuptureInfectorHost(EntityUid patient, GenomeComponent genome)
    {
        var preservedOrgans = new List<EntityUid>();
        foreach (var organ in _body.GetBodyOrgans(patient))
        {
            _grafts.Mark(organ.Id, patient);
            if (!HasComp<NymphComponent>(organ.Id) || HasComp<SurgeryKeepOrganComponent>(organ.Id))
                continue;

            AddComp<SurgeryKeepOrganComponent>(organ.Id);
            preservedOrgans.Add(organ.Id);
        }

        genome.InfectorRupture = true;
        try
        {
            _overloadGibbing.Gib(patient);
        }
        finally
        {
            genome.InfectorRupture = false;
            foreach (var organ in preservedOrgans)
                RemComp<SurgeryKeepOrganComponent>(organ);
        }
    }

    private void OnInfectorRupture(Entity<GenomeComponent> patient, ref BeingGibbedEvent args)
    {
        if (!patient.Comp.InfectorRupture)
            return;

        if (TryComp<BloodstreamComponent>(patient, out var bloodstream))
            _blood.SpillAllSolutions((patient, bloodstream));

        if (!TryComp<ButcherableComponent>(patient, out var butcherable))
            return;

        var meat = butcherable.SpawnedEntities.Where(entry => entry.PrototypeId is { } id &&
            _prototypes.EnumerateAllParents<EntityPrototype>(id.Id).Any(parent => parent.id == MeatBase.Id));
        var coordinates = Transform(patient).Coordinates;
        foreach (var prototype in EntitySpawnCollection.GetSpawns(meat, _random))
            args.Giblets.Add(SpawnAtPosition(prototype, coordinates));
    }
}
