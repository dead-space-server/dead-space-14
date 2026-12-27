// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Nutrition;
using Content.Shared.Damage.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Body.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Server.DeadSpace.Genetics;
using Content.Server.DeadSpace.OrganPrinter;
using Content.Server.DeadSpace.Surgery;
using Content.Server.Materials;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Map;
using Content.Server.Power.Components;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.OrganPrinter;
using Content.Shared.Humanoid;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticExpansionTest
{
    [TestCase("DrinkWaterBottleFull", "Water", true)]
    [TestCase("DrinkBeerBottleFull", "Beer", true)]
    [TestCase("FoodSoupTomato", "Water", true)]
    [TestCase("FoodBreadPlain", "Nutriment", false)]
    public async Task AquaphobiaOnlyReactsToIngestedLiquids(string food, string reagent, bool panic)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var meal = em.SpawnAtPosition(food, grid.GridCoords);
            const string id = "GeneticsAquaphobia";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);
            Assert.That(server.System<GeneticsSystem>().Introduce(patient, [gene]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Phenotypes.Contains(id), Is.True);
            var attempt = new IngestingEvent(meal, new Solution(), false);
            em.EventBus.RaiseLocalEvent(patient, ref attempt);
            Assert.That(genome.NextReaction, Is.EqualTo(TimeSpan.Zero));
            var bite = new IngestingEvent(meal, new Solution(reagent, 5), false);
            em.EventBus.RaiseLocalEvent(patient, ref bite);
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            Assert.That(genome.NextReaction > now, Is.EqualTo(panic));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GeneticsStopwatch")]
    [TestCase("GeneticsPocket")]
    [TestCase("GeneticsSonar")]
    public async Task AcquiredAbilityWorksFromItsGrantedAction(string id)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);
            Assert.That(server.System<GeneticsSystem>().Introduce(patient, [gene]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            var action = genome.Actions[gene.Action.Value].Value;
            var actions = server.System<SharedActionsSystem>();
            void Use()
            {
                actions.ClearCooldown(action);
                actions.PerformAction(patient, (action, em.GetComponent<ActionComponent>(action)), predicted: false);
            }

            switch (id)
            {
                case "GeneticsStopwatch":
                    Use();
                    Assert.That(genome.Stopwatch, Is.Not.Null);
                    Use();
                    Assert.That(genome.Stopwatch, Is.Null);
                    break;
                case "GeneticsPocket":
                    var pen = em.SpawnAtPosition("Pen", grid.GridCoords);
                    var hands = server.System<SharedHandsSystem>();
                    Assert.That(hands.TryPickup(patient, pen), Is.True);
                    var cavity = em.GetComponent<SurgeryCavityComponent>(patient);
                    Use();
                    Assert.That(genome.Pocket, Is.EqualTo(pen));
                    Assert.That(cavity.AbdomenItem, Is.EqualTo(em.GetNetEntity(pen)));
                    Use();
                    Assert.That(genome.Pocket, Is.Null);
                    Assert.That(cavity.Holds(LimbZone.Groin), Is.False);
                    Assert.That(hands.IsHolding(patient, pen), Is.True);
                    break;
                case "GeneticsSonar":
                    var before = genome.Strain;
                    Use();
                    Assert.That(genome.Strain, Is.EqualTo(before + 3));
                    break;
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ClimateMemoryNeedsSustainedExposureTravelAndRecovery()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var genetics = server.System<GeneticsSystem>();
            var origin = new MapCoordinates(Vector2.Zero, grid.MapId);
            var away = new MapCoordinates(new Vector2(8, 0), grid.MapId);
            var tick = 0;
            void Observe(MapCoordinates where, float temperature, int count)
            {
                for (var i = 0; i < count; i++)
                    genetics.ObserveClimate(patient, where, temperature, TimeSpan.FromSeconds(tick++));
            }

            Observe(origin, 270, 10);
            Observe(away, 293, 36);
            var genome = em.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Traces, Is.Empty);
            Observe(origin, 270, 48);
            Observe(origin, 293, 40);
            Assert.That(genome.Traces, Is.Empty);
            Observe(away, 293, 30);
            Assert.That(genome.Traces, Is.Empty);
            Observe(away, 293, 1);
            Assert.That(genome.Traces.Keys, Is.EquivalentTo(new[] { "GeneticsColdStorage" }));
            Assert.That(genome.Identified, Is.Empty);
            Observe(origin, 270, 48);
            Observe(away, 293, 42);
            Assert.That(genome.Traces.Count, Is.EqualTo(1));
            Observe(origin, 328, 48);
            Observe(away, 293, 42);
            Assert.That(genome.Traces.ContainsKey("GeneticsPrismCuticle"), Is.True);
            genetics.LeaveTrace(patient, "GeneticsPhaseSkin");
            Assert.That(genome.Traces.Count, Is.EqualTo(2));
            Assert.That(genome.Active.Contains("GeneticsPrismCuticle"), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SelectionChangesOnlyOneSeedAndSurvivesPropagation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var botany = server.System<BotanySystem>();
            var control = em.SpawnAtPosition("TomatoSeeds", grid.GridCoords);
            var baseline = em.GetComponent<SeedComponent>(control);
            Assert.That(botany.TryGetPlantComponent<PlantComponent>(null, baseline.PlantProtoId, out var initial), Is.True);
            var baselineYield = initial.Yield;
            Assert.That(botany.EditSeed((control, baseline), 2), Is.False);
            foreach (var line in new[] { 1, 5, 7 })
            {
                var packet = em.SpawnAtPosition("TomatoSeeds", grid.GridCoords);
                var seed = em.GetComponent<SeedComponent>(packet);
                Assert.That(botany.EditSeed((packet, seed), line), Is.True, $"line {line}");
                Assert.That(botany.EditSeed((packet, seed), 1), Is.False);
                var copy = botany.ClonePlantSnapshotData(seed.PlantData.Value, control);
                Assert.That(em.GetComponent<GeneticCropComponent>(copy.Value).Line, Is.EqualTo(line));
                if (line == 1)
                    Assert.That(em.GetComponent<PlantComponent>(copy.Value).Maturation, Is.LessThan(initial.Maturation));
                if (line == 7)
                    Assert.That(em.GetComponent<PlantComponent>(copy.Value).Potency, Is.LessThan(initial.Potency));
                botany.DeletePlantSnapshot(copy);
                Assert.That(initial.Yield, Is.EqualTo(baselineYield));
                Assert.That(baseline.PlantData, Is.Null);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ConflictsAndTemporaryGenesCannotBeBankedAsPermanentEffects()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = server.System<GeneticsSystem>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            var lab = em.SpawnAtPosition("GeneticsConsole", grid.GridCoords);
            var workbench = em.GetComponent<GeneticsWorkbenchComponent>(lab);
            var human = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            GeneticTraitPrototype Gene(string id) => prototypes.Index<GeneticTraitPrototype>(id);
            Assert.That(system.Introduce(human, [Gene("GeneticsStride")]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(human);
            genome.Temporary["GeneticsStride"] = now + TimeSpan.FromMinutes(5);
            workbench.Records[0] = system.ReadGenome(human, false);
            Assert.That(workbench.Records[0].Genes.ContainsKey("GeneticsStride"), Is.False);
            var deposit = new GeneticsMessage(0, GeneticsAction.DepositProfile) { Actor = human };
            Assert.That(system.ManageBank((lab, workbench), deposit, human), Is.EqualTo("genetics-filed"));
            Assert.That(system.ManageBank((lab, workbench), deposit, human), Is.EqualTo("genetics-duplicate-donor"));
            var recall = new GeneticsMessage(0, GeneticsAction.RecallProfile, genome.Barcode, buffer: 1) { Actor = human };
            Assert.That(system.ManageBank((lab, workbench), recall, human), Is.EqualTo("genetics-record-captured"));
            Assert.That(workbench.Records[1], Is.SameAs(workbench.Records[0]));
            Assert.That(system.ManageBank((lab, workbench), recall, human), Is.EqualTo("genetics-record-unavailable"));
            Assert.That(system.Introduce(human, [Gene("GeneticsGoliathHide"), Gene("GeneticsWatcherCoat")]), Is.True);
            Assert.That(genome.Conflict.Count, Is.EqualTo(2));
            Assert.That(genome.Phenotypes.Contains("GeneticsGoliathHide"), Is.False);
            var remove = new GeneticsMessage(0, GeneticsAction.RemoveTrophy, "GeneticsWatcherCoat") { Actor = human };
            Assert.That(system.ManageBank((lab, workbench), remove, human), Is.EqualTo("genetics-trophy-removed"));
            Assert.That(genome.Phenotypes.Contains("GeneticsGoliathHide"), Is.True);
            Assert.That(system.Introduce(human, [Gene("GeneticsDermalWeave")]), Is.True);
            Assert.That(genome.ConflictSince, Is.Not.Null);
            system.TickTrials(human, genome, now + TimeSpan.FromSeconds(61));
            Assert.That(genome.Active.Contains("GeneticsDermalWeave"), Is.False);
            Assert.That(genome.Active.Contains("GeneticsGoliathHide"), Is.False);
            Assert.That(genome.Active.Contains("GeneticsStride"), Is.True);
            system.TickTrials(human, genome, now + TimeSpan.FromMinutes(6));
            Assert.That(genome.Active.Contains("GeneticsStride"), Is.False);
            Assert.That(genome.ConflictSince, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GeneticsThermalAura", "Heat", "Cold")]
    [TestCase("GeneticsCryoAura", "Cold", "Heat")]
    public async Task AuraDamageIsIsolatedFromGeneticIrradiation(string field, string expected, string disabled)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = server.System<GeneticsSystem>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var witness = em.SpawnAtPosition("MobHuman", grid.GridCoords.Offset(new Vector2(0.7f, 0f)));
            GeneticTraitPrototype Gene(string id) => prototypes.Index<GeneticTraitPrototype>(id);
            Assert.That(system.Introduce(patient, [Gene(field), Gene("GeneticsRadioactiveAura")]), Is.True);
            var temperature = em.GetComponent<Content.Shared.Temperature.Components.TemperatureComponent>(witness);
            var baseline = temperature.CurrentTemperature;
            system.PulseAuras(server.ResolveDependency<IGameTiming>().CurTime);
            var damage = em.GetComponent<DamageableComponent>(witness).Damage.DamageDict;
            Assert.That(temperature.CurrentTemperature - baseline, Is.EqualTo(expected == "Heat" ? 3f : -3f).Within(0.01f));
            Assert.That(damage.GetValueOrDefault(expected).Float(), Is.Zero);
            Assert.That(damage.GetValueOrDefault(disabled).Float(), Is.Zero);
            Assert.That(damage.GetValueOrDefault("Radiation").Float(), Is.GreaterThan(0f));
            var carrier = server.EntMan.GetComponent<DamageableComponent>(patient).Damage.DamageDict;
            Assert.That(carrier.GetValueOrDefault("Radiation").Float(), Is.GreaterThan(0f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SpecimenIsFrozenAndMajorBenefitsAreLimited()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = server.System<GeneticsSystem>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            GeneticTraitPrototype Gene(string id) => prototypes.Index<GeneticTraitPrototype>("Genetics" + id);
            var human = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var first = new GeneticBloodData { Specimen = system.DescribeSpecimen(human) };
            var saved = (GeneticBloodData) first.Clone();
            Assert.That(system.Introduce(human, [Gene("DermalWeave"), Gene("FastTwitch")]), Is.True);
            Assert.That(system.Introduce(human, [Gene("Regrowth")]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(human);
            Assert.That(genome.Suppressed.Single().Id, Is.EqualTo("GeneticsRegrowth"));
            Assert.That(genome.Phenotypes.Contains("GeneticsRegrowth"), Is.False);
            Assert.That(genome.Active.Contains("GeneticsRegrowth"), Is.True);
            Assert.That(saved.Specimen.Value.Edited, Is.False);
            Assert.That(first.Equals(saved), Is.True);
            first.Specimen = system.DescribeSpecimen(human);
            Assert.That(first.Specimen.Value.Edited, Is.True);
            Assert.That(first.Equals(saved), Is.False);
            Assert.That(system.Introduce(human, [Gene("CryoAura"), Gene("ThermalAura")]), Is.True);
            Assert.That(genome.Auras, Is.Empty);
            var other = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            Assert.That(system.Introduce(other, [Gene("Photophobia"), Gene("Hunger"), Gene("Vessels"), Gene("Blindness")]), Is.True);
            var status = em.GetComponent<GenomeComponent>(other);
            Assert.That(status.Load, Is.GreaterThanOrEqualTo(-(status.Tolerance / 4)));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChangingAnatomyDoesNotHealAmputationOrMoveMissingOrgans()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = server.System<GeneticsSystem>();
            var body = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var genome = em.EnsureComponent<GenomeComponent>(body);
            var limbs = em.GetComponent<LimbBodyComponent>(body);
            var wounds = server.System<LimbWoundSystem>();
            Assert.That(system.TryMoveOrgans(body), Is.True);
            Assert.That(limbs.SwappedAbdominalOrgans, Is.True);
            Assert.That(system.TryMoveOrgans(body), Is.True);
            Assert.That(limbs.SwappedAbdominalOrgans, Is.False);
            limbs.Present &= ~LimbOrganMask.Liver;
            Assert.That(system.TryMoveOrgans(body), Is.False);
            Assert.That(wounds.Amputate(body, LimbZone.ArmLeft, Vector2.Zero), Is.True);
            int Arms() => server.System<SharedBodySystem>().GetBodyChildrenOfType(body, BodyPartType.Arm).Count();
            Assert.That(Arms(), Is.EqualTo(1));
            system.ApplyAnatomy(body, genome, new GenomeAnatomy(3, 2, 1));
            Assert.That(Arms(), Is.EqualTo(2));
            system.ApplyAnatomy(body, genome, new GenomeAnatomy(2, 2, 1));
            Assert.That(Arms(), Is.EqualTo(1));
            system.ApplyAnatomy(body, genome, null);
            Assert.That(Arms(), Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OrganFunctionFollowsTheTransplantedOrganAndCannotBeCopied()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = server.System<GeneticsSystem>();
            var bodies = server.System<SharedBodySystem>();
            var donor = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(new ProtoId<GeneticTraitPrototype>("GeneticsVenomSieve"));
            Assert.That(system.Introduce(donor, [gene]), Is.True);
            EntityUid Liver(EntityUid uid) => bodies.GetBodyOrgans(uid).Select(entry => entry.Id)
                .First(id => em.GetComponent<MetaDataComponent>(id).EntityPrototype.ID.Contains("Liver"));
            em.GetComponent<GenomeComponent>(donor).TissueAge = 89;
            var donated = Liver(donor);
            var native = Liver(patient);
            var torso = em.GetComponent<TransformComponent>(native).ParentUid;
            Assert.That(bodies.RemoveOrgan(donated), Is.True);
            Assert.That(em.GetComponent<GeneticGraftComponent>(donated).Gene.Id, Is.EqualTo(gene.ID));
            Assert.That(em.GetComponent<TissueAgeComponent>(donated).Years, Is.EqualTo(89));
            Assert.That(bodies.RemoveOrgan(native), Is.True);
            Assert.That(bodies.InsertOrgan(torso, donated, "liver"), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            server.System<LimbWoundSystem>().ApplyOrganEdit(patient, LimbOrgan.Liver,
                new LimbOrganEdit { SetMissing = true, Missing = false });
            system.RefreshGraftTraits(patient, genome);
            Assert.That(genome.Phenotypes.Contains(gene.ID), Is.True);
            Assert.That(genome.Active.Contains(gene.ID), Is.False);
            Assert.That(system.ReadGenome(patient, false).Genes.ContainsKey(gene.ID), Is.False);
            Assert.That(bodies.RemoveOrgan(donated), Is.True);
            system.RefreshGraftTraits(patient, genome);
            Assert.That(genome.Phenotypes.Contains(gene.ID), Is.False);
            Assert.That(genome.GraftTraits, Is.Empty);
            Assert.That(em.GetComponent<TissueAgeComponent>(donated).Years, Is.EqualTo(89));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IncubatorRequiresUpgradesAndNeverPrintsAMind()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var at = grid.GridCoords;
            var donor = em.SpawnAtPosition("MobHuman", at);
            var machine = em.SpawnAtPosition("GeneticIncubator", at);
            var lab = em.SpawnAtPosition("GeneticsConsole", at);
            var bench = em.GetComponent<GeneticsWorkbenchComponent>(lab);
            var genetics = server.System<GeneticsSystem>();
            bench.Records[0] = genetics.ReadGenome(donor, false);
            var request = new GeneticsMessage(0, GeneticsAction.GrowShell) { Actor = donor };
            em.RemoveComponent<ApcPowerReceiverComponent>(machine);
            server.System<SharedTransformSystem>().AnchorEntity(machine);
            var materials = server.System<MaterialStorageSystem>();
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", 132), Is.True);
            Assert.That(genetics.OrderShell((lab, bench), request), Is.EqualTo("genetics-shell-needs"));
            bench.Upgrades = 3;
            Assert.That(genetics.OrderShell((lab, bench), request), Is.EqualTo("genetics-shell-start"));
            em.GetComponent<OrganPrinterComponent>(machine).PrintEndTime = TimeSpan.Zero;
            server.System<OrganPrinterSystem>().Update(0f);
            var bodies = em.EntityQueryEnumerator<GeneticShellComponent>();
            Assert.That(bodies.MoveNext(out var shell, out _), Is.True);
            Assert.That(server.System<MobStateSystem>().IsDead(shell), Is.True);
            Assert.That(server.System<SharedMindSystem>().TryGetMind(shell, out _, out _), Is.False);
            Assert.That(server.System<SharedBodySystem>().GetBodyOrgans(shell).Any(part =>
                em.HasComponent<BrainComponent>(part.Id)), Is.False);
            Assert.That(server.System<SharedContainerSystem>().IsEntityInContainer(shell), Is.True);
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(12));
            var animal = em.SpawnAtPosition("MobCorgi", at);
            Assert.That(genetics.AwakenPet((lab, bench), donor, donor), Is.EqualTo("genetics-pet-unavailable"));
            Assert.That(genetics.AwakenPet((lab, bench), animal, donor), Is.EqualTo("genetics-pet-ready"));
            Assert.That(genetics.AwakenPet((lab, bench), animal, donor), Is.EqualTo("genetics-pet-unavailable"));
            Assert.That(em.HasComponent<GhostRoleComponent>(animal), Is.True);
            Assert.That(em.GetComponent<LanguageComponent>(animal).KnownLanguages.Contains("GeneralLanguage"), Is.True);
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobLavalandGoldgrub", "GeneticsGoldgrubFilter")]
    [TestCase("MobLavalandHivelord", "GeneticsHiveSprint")]
    [TestCase("MobLavalandRockMimic", "GeneticsBasaltSkin")]
    public async Task LocalFaunaProvideOnlyOneSampleAndConflictWithAnalogs(string species, string mutation)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var animal = em.SpawnAtPosition(species, grid.GridCoords);
            var source = em.GetComponent<GeneticSampleSourceComponent>(animal);
            server.System<MobStateSystem>().ChangeMobState(animal, Content.Shared.Mobs.MobState.Dead);
            Assert.That(source.Harvested, Is.True);
            var user = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var traits = server.ResolveDependency<IPrototypeManager>();
            var sample = traits.Index<GeneticTraitPrototype>(mutation);
            var analog = traits.Index(sample.TrophyAnalog.Value);
            Assert.That(server.System<GeneticsSystem>().Introduce(user, [sample, analog]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(user);
            Assert.That(genome.Conflict.Count, Is.EqualTo(2));
            Assert.That(genome.Phenotypes.Contains(sample.ID), Is.False);
            Assert.That(genome.Phenotypes.Contains(analog.ID), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DepartmentRequestsRejectDuplicatesAndStaleUpdates()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = server.System<GeneticsSystem>();
            var lab = em.SpawnAtPosition("GeneticsConsole", grid.GridCoords);
            var user = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var sheet = em.SpawnAtPosition("Paper", grid.GridCoords);
            var bench = em.GetComponent<GeneticsWorkbenchComponent>(lab);
            string Create(string input) => system.FileRequest((lab, bench), sheet, user, input);
            Assert.That(Create("broken"), Is.EqualTo("genetics-request-invalid"));
            Assert.That(Create("Med | arm | OR"), Is.EqualTo("genetics-request-filed"));
            Assert.That(Create("Med | arm | OR"), Is.EqualTo("genetics-request-invalid"));
            var queue = em.GetComponent<GeneticsResearchComponent>(lab).Requests;
            for (var stage = 0; stage < 4; stage++)
            {
                var advance = new GeneticsMessage(0, GeneticsAction.AdvanceRequest, dose: 1, segment: stage) { Actor = user };
                Assert.That(system.ChangeRequest((lab, bench), advance), Is.EqualTo("genetics-request-changed"));
                Assert.That(system.ChangeRequest((lab, bench), advance), Is.EqualTo("genetics-record-unavailable"));
            }
            Assert.That(queue, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IncubatorReservesBiomassAndMatchesOnlyOnePatient()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var at = grid.GridCoords;
            var donor = em.SpawnAtPosition("MobHuman", at);
            var other = em.SpawnAtPosition("MobHuman", at);
            var target = em.EnsureComponent<GenomeComponent>(donor);
            em.EnsureComponent<GenomeComponent>(other);
            var machine = em.SpawnAtPosition("GeneticIncubator", at);
            em.RemoveComponent<ApcPowerReceiverComponent>(machine);
            server.System<SharedTransformSystem>().AnchorEntity(machine);
            var materials = server.System<MaterialStorageSystem>();
            var incubator = server.System<OrganPrinterSystem>();
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", 6), Is.True);
            var order = new TissueOrder("LeftHandHuman", null, "", Content.Shared.Body.Part.BodyPartType.Other,
                target.Recipient, "Human", "Patient", "test-dna", Color.White);
            Assert.That(incubator.Reserve(donor, 7, order), Is.EqualTo("genetics-incubator-short"));
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", 1), Is.True);
            Assert.That(incubator.Reserve(donor, 7, order), Is.Null);
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.Zero);
            Assert.That(incubator.Reserve(donor, 7, order), Is.Not.Null);
            var printer = em.GetComponent<OrganPrinterComponent>(machine);
            printer.PrintEndTime = TimeSpan.Zero;
            incubator.Update(0f);
            incubator.Update(0f);
            var grafts = server.System<SurgeryGraftSystem>();
            var parts = em.EntityQueryEnumerator<TissueAdaptationComponent>();
            Assert.That(parts.MoveNext(out var uid, out _), Is.True);
            Assert.That(grafts.Adapted(donor, uid), Is.True);
            Assert.That(grafts.Adapted(other, uid), Is.False);
            Assert.That(grafts.TryOrigin(uid, out var species, out var dna, out _), Is.True);
            Assert.That(species, Is.EqualTo("Human"));
            Assert.That(dna, Is.EqualTo("test-dna"));
            Assert.That(parts.MoveNext(out _, out _), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
