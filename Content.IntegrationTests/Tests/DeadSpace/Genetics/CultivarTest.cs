// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Genetics;
using Content.Server.Kitchen.Components;
using Content.Server.Kitchen.EntitySystems;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;
using Content.Shared.Kitchen;
using Content.Shared.Lathe;
using Content.Shared.Lathe.Prototypes;
using Content.Shared.Research.Prototypes;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class CultivarTest
{
    [Test]
    public async Task OnlyMedicalStarterKitIsPrintableBeforeResearch()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var protos = server.ResolveDependency<IPrototypeManager>();
            var boards = em.GetComponent<LatheComponent>(em.SpawnAtPosition("CircuitImprinter", grid.GridCoords));
            var tools = em.GetComponent<LatheComponent>(em.SpawnAtPosition("Protolathe", grid.GridCoords));
            var initial = boards.StaticPacks.Concat(tools.StaticPacks)
                .SelectMany(id => protos.Index(id).Recipes).Select(id => id.Id).ToHashSet();
            Assert.That(initial, Does.Contain("GeneticsConsoleMachineCircuitboard"));
            Assert.That(initial, Does.Contain("GeneticsWorkbenchMachineCircuitboard"));
            void Needs(LatheComponent lathe, string name, string tech, string discipline)
            {
                Assert.That(initial, Does.Not.Contain(name));
                Assert.That(lathe.DynamicPacks.Any(id => protos.Index(id).Recipes.Contains(name)), Is.True, name);
                var study = protos.Index<TechnologyPrototype>(tech);
                Assert.That(study.Discipline.Id, Is.EqualTo(discipline));
                Assert.That(study.RecipeUnlocks.Any(r => r.Id == name), Is.True, name);
                Assert.That(protos.Index<LatheRecipePrototype>(name).Result?.Id, Is.EqualTo(name));
            }

            Needs(boards, "GeneticsPlantStationMachineCircuitboard", "CultivarSelection", "CivilianServices");
            Needs(tools, "CultivarScanner", "CultivarSelection", "CivilianServices");
            Needs(tools, "CultivarSampler", "CultivarExpeditions", "CivilianServices");
            Needs(boards, "GeneticsReconstructorMachineCircuitboard", "GeneticsEvidence", "Arsenal");
            Needs(boards, "OrganPrinterMachineCircuitboard", "MeatManipulation", "CivilianServices");
            Needs(boards, "GeneticIncubatorMachineCircuitboard", "GeneticsTissueCulture", "Experimental");
            foreach (var module in new[] { "GeneticsCooling", "GeneticsFabrication", "GeneticsOptics" })
                Needs(boards, module + "Module", module, "Experimental");

            var medical = em.SpawnAtPosition("GeneticsWorkbench", grid.GridCoords);
            var botany = em.SpawnAtPosition("GeneticsPlantStation", grid.GridCoords);
            var containers = server.System<SharedContainerSystem>();
            var packet = em.SpawnAtPosition("TomatoSeeds", grid.GridCoords);
            var person = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            Assert.That(containers.Insert(packet, containers.GetContainer(medical, "subject")), Is.False);
            Assert.That(containers.Insert(person, containers.GetContainer(botany, "subject")), Is.False);
            Assert.That(containers.Insert(packet, containers.GetContainer(botany, "subject")), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SelectionUsesRealTraitsAndOneLavalandSamplePerPacket()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var botany = server.System<BotanySystem>();
            var plant = server.System<PlantSystem>();
            var growth = server.System<PlantGrowthSystem>();
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var user = Spawn("MobHuman");
            var sampler = Spawn("CultivarSampler");
            var scanner = Spawn("CultivarScanner");
            bool Use(EntityUid item, EntityUid target)
            {
                var ev = new AfterInteractEvent(user, item, target, grid.GridCoords, true);
                em.EventBus.RaiseLocalEvent(item, ev);
                return ev.Handled;
            }

            var source = Spawn("TomatoPlants");
            var data = em.GetComponent<PlantDataComponent>(source);
            plant.AdjustEndurance(source, 10);
            plant.AdjustPotency(source, 5);
            plant.AdjustLifespan(source, 10);
            plant.AdjustYield(source, 2);
            plant.AdjustMaturation(source, -4);
            plant.AdjustProduction(source, -1);
            growth.AdjustWaterConsumption(source, -0.2f);
            growth.AdjustNutrientConsumption(source, -0.2f);
            server.System<PlantToxinsSystem>().AdjustToxinsTolerance(source, 1);
            server.System<PlantWeedPestSystem>().AdjustWeedTolerance(source, 1);
            var samples = new[] { "FoodLavalandPolypore", "FoodLavalandPorcini", "FoodLavalandInocybe",
                "FoodLavalandEmber", "FoodLavalandCactus", "FoodMeatGoliath", "MobLavalandGoldgrub",
                "MobLavalandBasilisk", "LavalandWatcherWing", "LavalandLegionSoulInert" };
            for (var i = 1; i <= CropSurvey.Count; i++)
            {
                var packet = botany.SpawnSeedPacket(data, "TomatoPlants", source, grid.GridCoords, user);
                var seed = em.GetComponent<SeedComponent>(packet);
                if (i >= CropSurvey.FirstDonor)
                {
                    Assert.That(botany.EditSeed((packet, seed), i), Is.False);
                    var sample = Spawn(samples[i - CropSurvey.FirstDonor]);
                    if (i is 21 or 22)
                    {
                        Assert.That(Use(sampler, sample), Is.False);
                        server.System<Content.Shared.Mobs.Systems.MobStateSystem>().ChangeMobState(sample, Content.Shared.Mobs.MobState.Dead);
                    }
                    Assert.That(Use(sampler, sample), Is.True, $"sample {i}");
                    Assert.That(Use(sampler, packet), Is.True);
                    Assert.That(Use(sampler, packet), Is.False);
                    Assert.That(Use(sampler, sample), Is.False);
                }
                Assert.That(Use(scanner, packet), Is.True);
                var survey = botany.InspectSeed(packet, seed);
                Assert.That(survey.Qualifies(i), Is.True, survey.Requirements(i));
                Assert.That(botany.EditSeed((packet, seed), i), Is.True, $"line {i}");
                Assert.That(botany.CanEditSeed(seed), Is.False);
                Assert.That(em.GetComponent<GeneticCropComponent>(seed.PlantData.Value).Line, Is.EqualTo(i));
                if (i == 8)
                {
                    plant.AdjustPotency(seed.PlantData.Value, -5);
                    Assert.That(botany.InspectSeed(packet, seed).Values[1], Is.EqualTo(survey.Values[1]));
                }
            }

            var tomato = Spawn("FoodTomato");
            var solutions = server.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(tomato, "food", out var entity, out var pulp), Is.True);
            pulp.MaxVolume += 2;
            solutions.TryAddSolution(entity.Value, new Solution("CropPulp3", 2));
            var grinder = server.System<Content.Shared.Kitchen.EntitySystems.SharedReagentGrinderSystem>();
            var juice = grinder.GetGrinderSolution(tomato, GrinderProgram.Juice);
            Assert.That(juice.GetTotalPrototypeQuantity("JuiceTomato").Float(), Is.EqualTo(10));
            Assert.That(juice.GetTotalPrototypeQuantity("CropPulp3").Float(), Is.EqualTo(2));
            var plain = grinder.GetGrinderSolution(Spawn("FoodTomato"), GrinderProgram.Juice);
            Assert.That(plain.GetTotalPrototypeQuantity("CropPulp3").Float(), Is.Zero);

            var lava = Spawn("LavalandCactusSeeds");
            Assert.That(botany.InspectSeed(lava, em.GetComponent<SeedComponent>(lava)).Donor, Is.EqualTo(19));
            Assert.That(em.HasComponent<GeneticCropComponent>(source), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(7, 50, 1)]
    [TestCase(21, 100, 3)]
    [TestCase(23, 300, 1)]
    public async Task GlowingHarvestUsesOnlyFruitLightsAndRespectsContainers(int line, int count, int generation)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var lights = server.System<SharedPointLightSystem>();
            var botany = server.System<BotanySystem>();
            var plant = em.SpawnAtPosition("PotatoPlants", grid.GridCoords);
            var crop = em.EnsureComponent<GeneticCropComponent>(plant);
            crop.Line = line;
            crop.Generation = generation;
            var total = em.AllComponents<Robust.Server.GameObjects.PointLightComponent>().Length;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            botany.SpawnProduce(plant, grid.GridCoords, count);
            watch.Stop();
            TestContext.WriteLine($"Spawned {count} fruits in {watch.Elapsed.TotalMilliseconds:F2} ms.");
            var fruits = em.AllComponents<CultivarFruitComponent>();
            Assert.That(fruits, Has.Length.EqualTo(count));
            Assert.That(em.AllComponents<Robust.Server.GameObjects.PointLightComponent>(), Has.Length.EqualTo(total + count));
            foreach (var (uid, _) in fruits)
            {
                Assert.That(lights.TryGetLight(uid, out var light), Is.True);
                Assert.That(light!.CastShadows, Is.False);
                Assert.That(light.Radius, Is.EqualTo(2f));
                Assert.That(light.ContainerOccluded, Is.False);
            }

            var fruit = fruits[0].Uid;
            var containers = server.System<SharedContainerSystem>();
            var holder = em.SpawnAtPosition(null, grid.GridCoords);
            var slot = containers.EnsureContainer<ContainerSlot>(holder, "opaque");
            Assert.That(slot.OccludesLight, Is.True);
            Assert.That(containers.Insert(fruit, slot), Is.True);
            Assert.That(lights.TryGetLight(fruit, out var stored), Is.True);
            Assert.That(stored!.ContainerOccluded, Is.True);
            Assert.That(containers.Remove(fruit, slot), Is.True);
            Assert.That(stored.ContainerOccluded, Is.False);
            foreach (var (uid, _) in fruits)
                em.DeleteEntity(uid);
            Assert.That(em.AllComponents<Robust.Server.GameObjects.PointLightComponent>(), Has.Length.EqualTo(total));
            crop.Line = 1;
            botany.SpawnProduce(plant, grid.GridCoords, 1);
            Assert.That(em.AllComponents<Robust.Server.GameObjects.PointLightComponent>(), Has.Length.EqualTo(total));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PollenPersistsAcrossGenerationsAndCookingPreservesOnlyTheConsumedPortion()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var botany = server.System<BotanySystem>();
            var solutions = server.System<SharedSolutionContainerSystem>();
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            EntityUid Grow(int line)
            {
                var packet = Spawn("PotatoSeeds");
                var seed = em.GetComponent<SeedComponent>(packet);
                Assert.That(botany.EditSeed((packet, seed), line), Is.True);
                var plant = Spawn("PotatoPlants");
                botany.ApplyPlantSnapshotData(seed.PlantData, plant);
                return plant;
            }

            var first = Grow(1);
            var second = Grow(7);
            var pollen = new PlantCrossPollinateEvent(second, "PotatoPlants");
            em.EventBus.RaiseLocalEvent(first, ref pollen);
            em.EventBus.RaiseLocalEvent(first, ref pollen);
            var hybrid = em.GetComponent<GeneticCropComponent>(first);
            Assert.That((hybrid.Line, hybrid.Secondary, hybrid.Generation), Is.EqualTo((1, 7, 2)));
            var next = Spawn("PotatoPlants");
            var copy = botany.ClonePlantSnapshotData(first, next);
            botany.ApplyPlantSnapshotData(copy, next);
            em.EventBus.RaiseLocalEvent(next, ref pollen);
            var inherited = em.GetComponent<GeneticCropComponent>(next);
            Assert.That((inherited.Line, inherited.Secondary, inherited.Generation), Is.EqualTo((1, 7, 3)));
            botany.SpawnProduce(next, grid.GridCoords, 1);
            var fruits = em.EntityQueryEnumerator<CultivarFruitComponent>();
            Assert.That(fruits.MoveNext(out var potato, out _), Is.True);
            Assert.That(fruits.MoveNext(out _, out _), Is.False);
            Assert.That(em.GetComponent<MetaDataComponent>(potato).EntityPrototype.ID, Is.EqualTo("FoodPotato"));

            var cooking = server.System<MicrowaveSystem>();
            var oven = em.GetComponent<MicrowaveComponent>(Spawn("KitchenMicrowave"));
            var container = server.System<SharedContainerSystem>();
            ProtoId<FoodRecipePrototype> friesRecipe = "RecipeFries";
            var recipe = server.ResolveDependency<IPrototypeManager>().Index(friesRecipe);
            Assert.That(container.Insert(potato, oven.Storage), Is.True);
            Assert.That(container.Insert(Spawn("FoodPotato"), oven.Storage), Is.True);
            var batch = cooking.SubtractContents(oven, recipe);
            Assert.That(batch.Volume.Float(), Is.EqualTo(3f));
            Assert.That(cooking.SubtractContents(oven, recipe).Volume.Float(), Is.Zero);
            var fries = Spawn(recipe.Result);
            cooking.TransferCropPulp(fries, batch);
            Assert.That(batch.Volume.Float(), Is.Zero);
            var edible = em.GetComponent<EdibleComponent>(fries);
            Assert.That(solutions.TryGetSolution(fries, edible.Solution, out _, out var meal), Is.True);
            Assert.That(meal.GetTotalPrototypeQuantity("CropPulp1").Float(), Is.EqualTo(1.5f));
            Assert.That(meal.GetTotalPrototypeQuantity("CropPulp7").Float(), Is.EqualTo(1.5f));
            var bite = new Solution();
            CropCuisine.Collect(meal, bite, 2);
            Assert.That(CropCuisine.Digest(bite, false), Is.EqualTo(270));
            Assert.That(bite.GetTotalPrototypeQuantity("Vitamin").Float(), Is.EqualTo(1.5f));
            Assert.That(CropCuisine.Digest(bite, false), Is.Zero);
            var rotten = new Solution("CropPulp7", 2);
            Assert.That(CropCuisine.Digest(rotten, true), Is.Zero);
            Assert.That(rotten.Volume.Float(), Is.Zero);
            var eaten = new IngestingEvent(fries, new Solution("CropPulp3", 1), false);
            em.EventBus.RaiseLocalEvent(Spawn("MobHuman"), ref eaten);
            Assert.That(eaten.Split.GetTotalPrototypeQuantity("Saline").Float(), Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }
}