// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Linq;
using Content.Server.Kitchen.Components;
using Content.Server.Kitchen.EntitySystems;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Kitchen;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Robust.Shared.Prototypes;
using Content.Server.DeadSpace.Genetics;
using Content.Server.DeadSpace.OrganPrinter;
using Content.Server.DeadSpace.Venus;
using Content.Server.DeviceLinking.Systems;
using Content.Server.GameTicking;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Materials;
using Content.Server.Power.Components;
using Content.Shared.Access.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Alert;
using Content.Shared.Explosion;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Roles;
using Content.Shared.Stunnable;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.OrganPrinter;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class VenusTest
{
    private static bool Target(IEntityManager em, EntityUid mother, EntityUid target, VenusSkill skill)
    {
        var ev = new VenusTargetEvent { Performer = mother, Target = target, Skill = skill };
        em.EventBus.RaiseLocalEvent(mother, ev);
        return ev.Handled;
    }

    private static bool Cast(IEntityManager em, EntityUid mother, VenusSkill skill)
    {
        var ev = new VenusInstantEvent { Performer = mother, Skill = skill };
        em.EventBus.RaiseLocalEvent(mother, ev);
        return ev.Handled;
    }

    private static EntityUid TakeRole(IEntityManager em, EntityUid body)
    {
        var minds = em.System<SharedMindSystem>();
        var mind = minds.CreateMind(null, "Gardener");
        minds.TransferTo(mind, body);
        return mind;
    }

    [Test]
    public async Task FeedingConsumesOnePancakeAndRespectsCooldownAndFullness()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var chef = Spawn("MobHuman");
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            var life = em.GetComponent<VenusLifeComponent>(mother);
            var pancakes = Spawn("FoodBakedPancake");
            var stack = em.GetComponent<Content.Shared.Stacks.StackComponent>(pancakes);
            em.System<Content.Shared.Stacks.SharedStackSystem>().SetCount((pancakes, stack), 3);
            bool Feed(EntityUid food)
            {
                var feed = new InteractUsingEvent(chef, food, mother, grid.GridCoords);
                em.EventBus.RaiseLocalEvent(mother, feed);
                return feed.Handled;
            }

            plant.Food = 0;
            Assert.That(Feed(pancakes), Is.True);
            Assert.That(plant.Food, Is.EqualTo(10));
            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(em.IsQueuedForDeletion(pancakes), Is.False);
            Assert.That(Feed(pancakes), Is.False);
            Assert.That(stack.Count, Is.EqualTo(2));
            plant.Food = 100;
            life.NextFeed = TimeSpan.Zero;
            Assert.That(Feed(pancakes), Is.False);
            Assert.That(stack.Count, Is.EqualTo(2));
            plant.Food = 98;
            Assert.That(Feed(pancakes), Is.True);
            Assert.That(plant.Food, Is.EqualTo(100));
            Assert.That(stack.Count, Is.EqualTo(1));
            life.NextFeed = TimeSpan.Zero;
            plant.Food = 0;
            Assert.That(Feed(pancakes), Is.True);
            Assert.That(em.IsQueuedForDeletion(pancakes), Is.True);
            life.NextFeed = TimeSpan.Zero;
            var tomato = Spawn("FoodTomato");
            Assert.That(Feed(tomato), Is.True);
            Assert.That(em.IsQueuedForDeletion(tomato), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LegacySurvivesDeathAndCrossesWithLavaOnlyAfterPlanting()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var venus = em.System<VenusMotherSystem>();
            var mother = venus.Awaken(tray, tray);
            var founder = TakeRole(em, mother);
            var goals = em.GetComponent<MindComponent>(founder).Objectives
                .Select(id => em.GetComponent<VenusMissionComponent>(id).Goal).Distinct().ToList();
            Assert.That(goals, Has.Count.EqualTo(2));
            var seed = em.GetComponent<SeedComponent>(Spawn("VenusHeirloom"));
            Assert.That(seed.PlantData, Is.Not.Null);
            var data = em.GetComponent<GeneticCropComponent>(seed.PlantData.Value);
            Assert.That(data.Venus, Is.True);
            Assert.That(data.Line, Is.EqualTo(11));
            Assert.That(data.Secondary, Is.Zero);
            em.System<MobStateSystem>().ChangeMobState(mother, MobState.Dead);
            Assert.That(venus.Analyze(Spawn("FoodTomato")), Is.Null);
            Assert.That(venus.Progress(VenusGoal.Bank), Is.Zero);
            var lab = Spawn("GeneticsConsole");
            var user = Spawn("MobHuman");
            var sample = Spawn("VenusPetal");
            em.RemoveComponent<ApcPowerReceiverComponent>(lab);
            em.System<SharedTransformSystem>().AnchorEntity(lab);
            Assert.That(em.System<SharedHandsSystem>().TryPickup(user, sample), Is.True);
            Assert.That(em.System<InventorySystem>().TryEquip(user, Spawn("ResearchIDCard"), "id",
                silent: true, force: true), Is.True);
            var scan = new InteractUsingEvent(user, sample, lab, grid.GridCoords);
            em.EventBus.RaiseLocalEvent(lab, scan);
            Assert.That(scan.Handled, Is.True);
            Assert.That(em.GetComponent<GeneticsResearchComponent>(lab).VenusSample, Is.EqualTo(venus.WeaknessKey));
            Assert.That(venus.Progress(VenusGoal.Bank), Is.EqualTo(1));
            var plant = Spawn("TomatoPlants");
            var botany = em.System<BotanySystem>();
            botany.ApplyPlantSnapshotData(seed.PlantData, plant);
            em.System<PlantTraySystem>().PlantingPlantInTray(Spawn("hydroponicsTray"), plant);
            var line = em.GetComponent<GeneticCropComponent>(plant);
            Assert.That(line.Venus, Is.True);
            Assert.That(venus.Progress(VenusGoal.Hybrid), Is.Zero);
            var donor = Spawn("TomatoPlants");
            em.EnsureComponent<GeneticCropComponent>(donor).Line = 17;
            var pollen = new PlantCrossPollinateEvent(donor, "TomatoPlants");
            em.EventBus.RaiseLocalEvent(plant, ref pollen);
            Assert.That(line.Secondary, Is.EqualTo(17));
            Assert.That(venus.Progress(VenusGoal.Hybrid), Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FruitSurvivesCookingAndCountsDifferentDinersOnly()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var venus = em.System<VenusMotherSystem>();
            var mother = venus.Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            plant.Taste = VenusTaste.Trace;
            var fruit = venus.BearFruit((mother, plant));
            Assert.That(venus.Survey(fruit), Is.Not.Null);
            var oven = em.GetComponent<MicrowaveComponent>(Spawn("KitchenMicrowave"));
            var container = em.System<SharedContainerSystem>();
            foreach (var item in new[] { fruit, Spawn("FoodTomato"), Spawn("FoodTomato"), Spawn("FoodTomato"),
                         Spawn("FoodDoughFlat"), Spawn("FoodCheeseSlice") })
                Assert.That(container.Insert(item, oven.Storage), Is.True);
            var cooking = em.System<MicrowaveSystem>();
            ProtoId<FoodRecipePrototype> pizza = "RecipeMargheritaPizza";
            var recipe = server.ResolveDependency<IPrototypeManager>().Index(pizza);
            var batch = cooking.SubtractContents(oven, recipe);
            Assert.That(batch.GetTotalPrototypeQuantity("VenusPulpTrace").Float(), Is.EqualTo(4));
            var food = Spawn(recipe.Result);
            cooking.TransferCropPulp(food, batch);
            Assert.That(venus.Survey(food), Is.Not.Null);
            var chef = Spawn("MobHuman");
            var knife = Spawn("KitchenKnife");
            Assert.That(em.System<SharedHandsSystem>().TryPickup(chef, knife), Is.True);
            var cut = new InteractUsingEvent(chef, knife, food, grid.GridCoords);
            em.EventBus.RaiseLocalEvent(food, cut);
            Assert.That(cut.Handled, Is.True);
        });
        await pair.RunTicksSync(150);
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var venus = em.System<VenusMotherSystem>();
            var solutions = em.System<SharedSolutionContainerSystem>();
            var slices = em.EntityQueryEnumerator<VenusMealComponent>();
            var portions = new System.Collections.Generic.Queue<EntityUid>();
            while (slices.MoveNext(out var piece, out _))
                portions.Enqueue(piece);
            Assert.That(portions, Has.Count.EqualTo(8));
            void Eat(EntityUid diner)
            {
                var slice = portions.Dequeue();
                Assert.That(em.GetComponent<MetaDataComponent>(slice).EntityPrototype.ID, Is.EqualTo("FoodPizzaMargheritaSlice"));
                var edible = em.GetComponent<EdibleComponent>(slice);
                Assert.That(solutions.TryGetSolution(slice, edible.Solution, out var entity, out var meal), Is.True);
                var bite = solutions.SplitSolution(entity.Value, meal.Volume);
                Assert.That(bite.GetTotalPrototypeQuantity("VenusPulpTrace").Float(), Is.GreaterThan(0));
                var eaten = new IngestingEvent(slice, bite, false);
                em.EventBus.RaiseLocalEvent(diner, ref eaten);
                Assert.That(bite.GetTotalPrototypeQuantity("VenusPulpTrace").Float(), Is.Zero);
                Assert.That(em.GetComponent<VenusConsumerComponent>(diner).MarkUntil,
                    Is.GreaterThan(server.ResolveDependency<IGameTiming>().CurTime));
            }
            var first = Spawn("MobHuman");
            TakeRole(em, first);
            Eat(first);
            Eat(first);
            Assert.That(venus.Progress(VenusGoal.Meals), Is.EqualTo(1f / 3));
            for (var i = 0; i < 2; i++)
            {
                var diner = Spawn("MobHuman");
                TakeRole(em, diner);
                Eat(diner);
            }
            Assert.That(venus.Progress(VenusGoal.Meals), Is.EqualTo(1));
            var ipc = Spawn("MobIPC");
            venus.DigestPulp(ipc, portions.Peek(), new Solution("VenusPulpSpores", 1), false);
            Assert.That(em.HasComponent<VenusConsumerComponent>(ipc), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SymbiosisRequiresConsentAndEndsOnShield()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            var gardener = Spawn("MobHuman");
            var mind = TakeRole(em, gardener);
            Assert.That(Target(em, mother, gardener, VenusSkill.Offer), Is.False);
            Assert.That(Target(em, mother, gardener, VenusSkill.Pollen), Is.True);
            Assert.That(Cast(em, gardener, VenusSkill.Accept), Is.False);
            var link = em.GetComponent<VenusServantComponent>(gardener);
            Assert.That(Target(em, mother, gardener, VenusSkill.Offer), Is.True);
            Assert.That(link.Gift, Is.Null);
            link.Until = TimeSpan.Zero;
            Assert.That(Cast(em, gardener, VenusSkill.Accept), Is.False);
            plant.Gift = VenusGift.Water;
            Assert.That(Target(em, mother, gardener, VenusSkill.Offer), Is.True);
            Assert.That(Cast(em, gardener, VenusSkill.Accept), Is.True);
            Assert.That(link.Gift, Is.EqualTo(VenusGift.Water));
            Assert.That(Target(em, mother, gardener, VenusSkill.Offer), Is.False);
            plant.Water = 0;
            Assert.That(Cast(em, gardener, VenusSkill.Share), Is.True);
            var second = Spawn("MobHuman");
            em.System<SharedMindSystem>().TransferTo(mind, second);
            Assert.That(Cast(em, gardener, VenusSkill.Share), Is.False);
            Assert.That(Cast(em, second, VenusSkill.Share), Is.True);
            Assert.That(Cast(em, second, VenusSkill.Share), Is.True);
            Assert.That(Cast(em, second, VenusSkill.Share), Is.False);
            Assert.That(plant.Water, Is.EqualTo(60));
            em.EnsureComponent<MindShieldComponent>(second);
            Assert.That(em.HasComponent<VenusServantComponent>(second), Is.False);
            Assert.That(Cast(em, second, VenusSkill.Share), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void RootsDetectMovementByDistanceAndSpeed()
    {
        Assert.That(VenusMotherSystem.DetectStep(0, 1, true), Is.False);
        Assert.That(VenusMotherSystem.DetectStep(1, 9, false), Is.True);
        Assert.That(VenusMotherSystem.DetectStep(1, 10, false), Is.False);
        Assert.That(VenusMotherSystem.DetectStep(1, 81, true), Is.True);
        Assert.That(VenusMotherSystem.DetectStep(1, 82, true), Is.False);
    }

    [Test]
    public async Task BrineNeedsBothIngredientsAndTheMatchingWeakness()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var venus = em.System<VenusMotherSystem>();
            var mother = venus.Awaken(tray, tray);
            TakeRole(em, mother);
            var health = em.GetComponent<DamageableComponent>(mother);
            var user = Spawn("MobHuman");
            var flask = Spawn("Beaker");
            Assert.That(em.System<SharedHandsSystem>().TryPickup(user, flask), Is.True);
            var originalFood = em.GetComponent<VenusMotherComponent>(mother).Food;
            var solutions = em.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetDrainableSolution(flask, out var solution, out var mix), Is.True);
            Assert.That(solutions.TryAddReagent(solution.Value, "TableSalt", 1), Is.True);
            void Pour() => em.EventBus.RaiseLocalEvent(mother, new InteractUsingEvent(user, flask, mother, grid.GridCoords));
            venus.Weakness = VenusWeakness.Salt;
            Pour();
            Assert.That(health.TotalDamage.Float(), Is.Zero);
            Assert.That(em.IsQueuedForDeletion(flask), Is.False);
            Assert.That(em.GetComponent<VenusMotherComponent>(mother).Food, Is.EqualTo(originalFood));
            Assert.That(solutions.TryAddReagent(solution.Value, "Water", 4), Is.True);
            em.GetComponent<VenusMotherComponent>(mother).Water = 100;
            venus.Weakness = VenusWeakness.Cold;
            Pour();
            Assert.That(health.TotalDamage.Float(), Is.Zero);
            Assert.That(mix.GetTotalPrototypeQuantity("Saline").Float(), Is.EqualTo(5));
            venus.Weakness = VenusWeakness.Salt;
            Pour();
            Assert.That(em.IsQueuedForDeletion(flask), Is.False);
            Assert.That(mix.Volume.Float(), Is.Zero);
            Assert.That(health.TotalDamage.Float(), Is.GreaterThan(0));
            var petals = em.EntityQueryEnumerator<VenusSpecimenComponent>();
            Assert.That(petals.MoveNext(out _, out _), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(0, 35, false)]
    [TestCase(2, 70, true)]
    public async Task SnareArmsOnlyWhenCastAndDisappearsOnTriggerOrMotherDeath(int vine, int seconds, bool killMother)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
        EntityUid mother = default;
        EntityUid target = default;
        EntityUid trap = default;
        EntityUid ipc = default;
        NetEntity netTrap = default;
        await server.WaitAssertion(() =>
        {
            var tray = Spawn("hydroponicsTray");
            mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            plant.Water = plant.Food = 100;
            plant.Vine = vine;
            var ground = new VenusGroundEvent { Performer = mother, Target = grid.GridCoords, Skill = VenusSkill.Snare };
            em.EventBus.RaiseLocalEvent(mother, ground);
            Assert.That(ground.Handled, Is.False);
            Assert.That(em.EntityQuery<VenusTrapComponent>(), Is.Empty);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            var water = plant.Water;
            var cast = new VenusGroundEvent { Performer = mother, Target = grid.GridCoords, Skill = VenusSkill.Snare };
            em.EventBus.RaiseLocalEvent(mother, cast);
            Assert.That(cast.Handled, Is.True);
            Assert.That(plant.Water, Is.EqualTo(water - VenusMotherComponent.Cost(VenusSkill.Snare)));
            (trap, var roots) = em.AllComponents<VenusTrapComponent>().Single();
            netTrap = em.GetNetEntity(trap);
            Assert.That(roots.Source, Is.EqualTo(mother));
            Assert.That(roots.Armed - server.ResolveDependency<IGameTiming>().CurTime, Is.EqualTo(TimeSpan.FromSeconds(1)));
            Assert.That(roots.End - roots.Armed, Is.EqualTo(TimeSpan.FromSeconds(seconds)));
            ipc = Spawn("MobIPC");
            if (!killMother)
                target = Spawn("MobHuman");
        });
        await pair.RunTicksSync(10);
        await pair.Client.WaitAssertion(() => Assert.That(pair.Client.EntMan.TryGetEntity(netTrap, out _), Is.True));
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(trap), Is.True);
            if (!killMother)
                Assert.That(em.HasComponent<StunnedComponent>(target), Is.False);
        });
        await pair.RunTicksSync(50);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<StunnedComponent>(ipc), Is.False);
            if (killMother)
            {
                Assert.That(em.EntityExists(trap), Is.True);
                em.System<MobStateSystem>().ChangeMobState(mother, MobState.Dead);
            }
            else
            {
                Assert.That(em.HasComponent<StunnedComponent>(target), Is.True);
                Assert.That(em.EntityExists(trap), Is.False);
            }
        });
        await pair.RunTicksSync(20);
        await server.WaitAssertion(() => Assert.That(em.EntityExists(trap), Is.False));
        await pair.Client.WaitAssertion(() => Assert.That(pair.Client.EntMan.TryGetEntity(netTrap, out _), Is.False));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FloweringRootsMotherAndDamageCancelsReward()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        EntityUid mother = default;
        await server.WaitAssertion(() =>
        {
            var tray = em.SpawnAtPosition("hydroponicsTray", grid.GridCoords);
            mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            var life = em.GetComponent<VenusLifeComponent>(mother);
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Bloom), Is.False);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Season), Is.True);
            Assert.That(plant.Season, Is.EqualTo(VenusSeason.Summer));
            Assert.That(Cast(em, mother, VenusSkill.Bloom), Is.True);
            Assert.That(life.BloomEnd - server.ResolveDependency<IGameTiming>().CurTime, Is.EqualTo(TimeSpan.FromSeconds(60)));
            Assert.That(plant.Blooming && plant.Braced, Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Anchor), Is.False);
            Assert.That(Cast(em, mother, VenusSkill.Season), Is.True);
            Assert.That(plant.Season, Is.EqualTo(VenusSeason.Autumn));
            plant.Season = VenusSeason.Summer;
            var damage = new DamageSpecifier();
            damage.DamageDict["Blunt"] = 5;
            var blast = new BeforeExplodeEvent(damage, "Default", []);
            em.EventBus.RaiseLocalEvent(mother, ref blast);
            Assert.That(life.DeafUntil - server.ResolveDependency<IGameTiming>().CurTime, Is.EqualTo(TimeSpan.FromSeconds(10)));
            em.System<DamageableSystem>().TryChangeDamage(mother, damage);
            Assert.That(plant.Blooming, Is.False);
            Assert.That(life.SummerEnd, Is.EqualTo(TimeSpan.Zero));
            Assert.That(Cast(em, mother, VenusSkill.Bloom), Is.True);
            life.BloomEnd = TimeSpan.Zero;
        });
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            Assert.That(plant.Blooming, Is.False);
            Assert.That(em.GetComponent<VenusLifeComponent>(mother).SummerEnd,
                Is.GreaterThan(server.ResolveDependency<IGameTiming>().CurTime));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GraftsRequireShearsAndThreeDifferentPlants()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            var life = em.GetComponent<VenusLifeComponent>(mother);
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            var hands = em.System<SharedHandsSystem>();
            bool Graft(string id, bool shears = true)
            {
                var gardener = Spawn("MobHuman");
                var cutting = Spawn(id);
                Assert.That(hands.TryPickup(gardener, cutting), Is.True);
                if (shears)
                    Assert.That(hands.TryPickupAnyHand(gardener, Spawn("HydroponicsToolClippers")), Is.True);
                var count = life.Grafts.Count;
                var use = new InteractUsingEvent(gardener, cutting, mother, grid.GridCoords);
                em.EventBus.RaiseLocalEvent(mother, use);
                if (shears)
                    Assert.That(em.IsQueuedForDeletion(cutting), Is.EqualTo(life.Grafts.Count > count));
                return life.Grafts.Count > count;
            }

            var before = plant.Food;
            Assert.That(Graft("FoodTomato", false), Is.False);
            Assert.That(plant.Food, Is.GreaterThan(before));
            Assert.That(Graft("FoodVenusSunflower"), Is.True);
            Assert.That(Graft("FoodVenusSunflower"), Is.False);
            Assert.That(Graft("FoodPotato"), Is.True);
            Assert.That(Graft("FoodGrape"), Is.True);
            Assert.That(Graft("FoodTomato"), Is.False);
            Assert.That(life.Grafts, Is.EquivalentTo(new[] { VenusGraft.Potato, VenusGraft.Sunflower, VenusGraft.Grape }));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RuleNeedsLivingPlantAndCanOnlySucceedOnce()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var ticker = em.System<GameTicker>();
            var tray = em.SpawnAtPosition("hydroponicsTray", grid.GridCoords);
            var tomato = em.SpawnAtPosition("TomatoPlants", grid.GridCoords);
            var crop = em.EnsureComponent<GeneticCropComponent>(tomato);
            crop.Line = 20;
            Assert.That(VenusRuleSystem.Chance(crop), Is.GreaterThan(VenusRuleSystem.Chance(null)).And.LessThan(1));
            var trays = em.System<PlantTraySystem>();
            trays.PlantingPlantInTray(tray, tomato);
            ticker.StartGameRule("VenusMother", out var rule);
            var mother = em.GetComponent<VenusMotherRuleComponent>(rule).Mother;
            Assert.That(mother, Is.Not.Null);
            Assert.That(em.HasComponent<GhostRoleComponent>(mother.Value), Is.True);
            Assert.That(em.GetComponent<VenusLifeComponent>(mother.Value).Inherited(20), Is.True);
            Assert.That(em.GetComponent<VenusBedComponent>(tray).Occupant, Is.EqualTo(mother));
            em.DeleteEntity(mother.Value);
            var second = em.SpawnAtPosition("hydroponicsTray", grid.GridCoords);
            trays.PlantingPlantInTray(second, em.SpawnAtPosition("TomatoPlants", grid.GridCoords));
            ticker.StartGameRule("VenusMother", out var again);
            Assert.That(em.GetComponent<VenusMotherRuleComponent>(again).Mother, Is.Null);
            Assert.That(trays.TryGetPlant(second, out _), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GrowthRequiresGhostAndResourcesButNeverAutoEvolves()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        EntityUid mother = default;
        EntityUid tray = default;
        await server.WaitAssertion(() =>
        {
            tray = em.SpawnAtPosition("hydroponicsTray", grid.GridCoords);
            mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            plant.Water = 39;
            plant.Food = 24;
            Assert.That(Cast(em, mother, VenusSkill.Drink), Is.False);
        });
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            Assert.That(plant.Water, Is.EqualTo(39));
            Assert.That(plant.Food, Is.EqualTo(24));
            TakeRole(em, mother);
            em.GetComponent<VenusLifeComponent>(mother).NextTick = TimeSpan.Zero;
        });
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            var bed = em.GetComponent<PlantTrayComponent>(tray);
            Assert.That(plant.Stage, Is.EqualTo(1));
            Assert.That(plant.Ready, Is.True);
            Assert.That(plant.Water, Is.EqualTo(43));
            Assert.That(plant.Food, Is.EqualTo(26));
            Assert.That(bed.WaterLevel, Is.EqualTo(96));
            Assert.That(bed.NutritionLevel, Is.EqualTo(98));
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            Assert.That(plant.Water, Is.EqualTo(23));
            Assert.That(plant.Food, Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PottedMotherUsesTheStationFlowerAndRevealsOnTransplant()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, map.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            var meta = em.GetComponent<MetaDataComponent>(mother);
            var original = meta.EntityName;
            Assert.That(Cast(em, mother, VenusSkill.Disguise), Is.False);
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            plant.Full = true;
            Assert.That(Cast(em, mother, VenusSkill.Disguise), Is.False);
            plant.Full = false;
            Assert.That(Cast(em, mother, VenusSkill.Disguise), Is.True);
            var damage = new DamageSpecifier();
            damage.DamageDict["Blunt"] = 5;
            em.System<DamageableSystem>().TryChangeDamage(mother, damage);
            Assert.That(plant.Potted, Is.False);
            Assert.That(meta.EntityName, Is.EqualTo(original));
            Assert.That(Cast(em, mother, VenusSkill.Disguise), Is.True);
            var flower = em.GetComponent<MetaDataComponent>(Spawn("PottedPlant10"));
            Assert.That(meta.EntityName, Is.EqualTo(flower.EntityName));
            Assert.That(meta.EntityDescription, Is.EqualTo(flower.EntityDescription));
            Assert.That(plant.Potted && !plant.Planted, Is.True);
            Assert.That(em.HasComponent<Content.Shared.Item.MultiHandedItemComponent>(mother), Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.False);
            Assert.That(Cast(em, mother, VenusSkill.Fold), Is.False);
            var user = Spawn("MobHuman");
            Assert.That(em.System<SharedHandsSystem>().TryPickup(user, mother), Is.True);
            var move = new AfterInteractEvent(user, mother, Spawn("hydroponicsTray"), map.GridCoords, true);
            em.EventBus.RaiseLocalEvent(mother, move);
            Assert.That(move.Handled && plant.Planted && !plant.Potted, Is.True);
            Assert.That(em.HasComponent<Content.Shared.Item.MultiHandedItemComponent>(mother), Is.False);
            Assert.That(meta.EntityName, Is.EqualTo(original));
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Disguise), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GrowthAndTransplantNeedPlayerActions()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, map.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.False);
            var life = em.GetComponent<VenusLifeComponent>(mother);
            Assert.That(life.Actions.ContainsKey(VenusSkill.Leap), Is.False);
            Assert.That(plant.Status(), Does.Contain("30").And.Contain("40"));
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            Assert.That(plant.Stage, Is.EqualTo(2));
            Assert.That(Cast(em, mother, VenusSkill.Crown), Is.True);
            Assert.That(plant.Crown, Is.EqualTo(1));
            var user = Spawn("MobHuman");
            var shovel = Spawn("Shovel");
            var dig = new InteractUsingEvent(user, shovel, mother, map.GridCoords);
            em.EventBus.RaiseLocalEvent(mother, dig);
            Assert.That(plant.Planted, Is.False);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.False);
            var other = Spawn("hydroponicsTray");
            var move = new AfterInteractEvent(user, mother, other, map.GridCoords, true);
            em.EventBus.RaiseLocalEvent(mother, move);
            Assert.That(move.Handled, Is.True);
            Assert.That(plant.Planted, Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            Assert.That(plant.Stage, Is.EqualTo(3));
            Assert.That(life.Actions.ContainsKey(VenusSkill.Leap), Is.True);
            Assert.That(life.Actions.ContainsKey(VenusSkill.Drink), Is.False);
            foreach (var (skill, action) in life.Actions)
            {
                if (em.TryGetComponent<TargetActionComponent>(action, out var target))
                    Assert.That(target.Range, Is.EqualTo(VenusMotherComponent.Range(skill)), skill.ToString());
            }
            Assert.That(em.HasComponent<VenusRootedComponent>(mother), Is.False);
            Assert.That(Cast(em, mother, VenusSkill.Crown), Is.False);
            Assert.That(Cast(em, mother, VenusSkill.Anchor), Is.True);
            Assert.That(em.HasComponent<VenusRootedComponent>(mother), Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Anchor), Is.True);
            Assert.That(em.HasComponent<VenusRootedComponent>(mother), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PollenRespectsProtectionAndEndsOnShieldOrLossOfMother()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, map.GridCoords);
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var gardener = Spawn("MobHuman");
            var mind = TakeRole(em, gardener);
            var life = em.GetComponent<VenusLifeComponent>(mother);
            var inventory = em.System<InventorySystem>();
            var roles = em.System<SharedRoleSystem>();
            var mask = Spawn("ClothingMaskBreath");
            Assert.That(inventory.TryEquip(gardener, mask, "mask", silent: true, force: true), Is.True);
            Assert.That(Target(em, mother, gardener, VenusSkill.Pollen), Is.False);
            Assert.That(inventory.TryUnequip(gardener, "mask", silent: true, force: true), Is.True);
            var ipc = Spawn("MobIPC");
            TakeRole(em, ipc);
            Assert.That(Target(em, mother, ipc, VenusSkill.Pollen), Is.False);
            Assert.That(Target(em, mother, gardener, VenusSkill.Pollen), Is.True);
            Assert.That(life.Gardeners[mind], Is.EqualTo(gardener));
            Assert.That(roles.MindIsAntagonist(mind), Is.True);
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(gardener));
            var newBody = Spawn("MobHuman");
            em.System<SharedMindSystem>().TransferTo(mind, newBody);
            Assert.That(em.HasComponent<VenusServantComponent>(gardener), Is.False);
            Assert.That(em.HasComponent<VenusServantComponent>(newBody), Is.True);
            em.EnsureComponent<MindShieldComponent>(newBody);
            Assert.That(life.Gardeners, Is.Empty);
            Assert.That(roles.MindIsAntagonist(mind), Is.False);
            Assert.That(em.HasComponent<VenusServantComponent>(newBody), Is.False);
            Assert.That(Target(em, mother, newBody, VenusSkill.Pollen), Is.False);
            var other = Spawn("MobHuman");
            var otherMind = TakeRole(em, other);
            Assert.That(Target(em, mother, other, VenusSkill.Pollen), Is.True);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            plant.Water = plant.Food = 100;
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            var captive = Spawn("MobHuman");
            Assert.That(Target(em, mother, captive, VenusSkill.Swallow), Is.True);
            em.System<MobStateSystem>().ChangeMobState(mother, MobState.Dead);
            Assert.That(em.HasComponent<VenusCaptiveComponent>(captive), Is.False);
            Assert.That(em.System<SharedContainerSystem>().IsEntityInContainer(captive), Is.False);
            Assert.That(em.HasComponent<VenusServantComponent>(other), Is.False);
            Assert.That(roles.MindIsAntagonist(otherMind), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(0, null)]
    [TestCase(1, null)]
    [TestCase(2, null)]
    [TestCase(1, true)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public async Task CaptiveRequiresExternalRescueThenIncubatorRestoresSameMind(int leaveAt, bool? accept)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = accept.HasValue,
            DummyTicker = !accept.HasValue,
            Dirty = accept.HasValue
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var em = server.EntMan;
        EntityUid Spawn(string id) => em.SpawnAtPosition(id, map.GridCoords);
        EntityUid victim = default;
        EntityUid item = default;
        EntityUid mind = default;
        EntityUid invited = default;
        string originalName = null;
        await server.WaitAssertion(() =>
        {
            var tray = Spawn("hydroponicsTray");
            var mother = em.System<VenusMotherSystem>().Awaken(tray, tray);
            TakeRole(em, mother);
            var plant = em.GetComponent<VenusMotherComponent>(mother);
            plant.Food = plant.Water = 100;
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.True);
            victim = Spawn("MobHuman");
            if (accept.HasValue)
            {
                var minds = em.System<SharedMindSystem>();
                mind = minds.CreateMind(pair.Client.Session.UserId, "Gardener");
                minds.TransferTo(mind, victim);
                Assert.That(server.PlayerMan.Sessions.Single().AttachedEntity, Is.EqualTo(victim));
            }
            else
                mind = TakeRole(em, victim);
            item = Spawn("ClothingMaskBreath");
            Assert.That(em.System<InventorySystem>().TryEquip(victim, item, "mask", silent: true, force: true), Is.True);
            Assert.That(Target(em, mother, Spawn("MobIPC"), VenusSkill.Swallow), Is.False);
            Assert.That(Target(em, mother, victim, VenusSkill.Swallow), Is.True);
            var life = em.GetComponent<VenusLifeComponent>(mother);
            Assert.That(life.DigestAt - server.ResolveDependency<IGameTiming>().CurTime, Is.EqualTo(TimeSpan.FromSeconds(300)));
            Assert.That(plant.Full, Is.True);
            Assert.That(em.GetComponent<VenusCaptiveComponent>(victim).Deadline, Is.EqualTo(life.DigestAt));
            Assert.That(Cast(em, victim, VenusSkill.Knock), Is.True);
            Assert.That(em.System<AlertsSystem>().IsShowingAlert(victim, "VenusAbsorption"), Is.True);
            Assert.That(Cast(em, mother, VenusSkill.Evolve), Is.False);
            var container = em.System<SharedContainerSystem>();
            Assert.That(container.RemoveEntity(mother, victim), Is.False);
            var rescuer = Spawn("MobHuman");
            var knife = Spawn("KitchenKnife");
            Assert.That(em.System<SharedHandsSystem>().TryPickup(rescuer, knife), Is.True);
            var cut = new InteractUsingEvent(rescuer, knife, mother, map.GridCoords);
            em.EventBus.RaiseLocalEvent(mother, cut);
            Assert.That(cut.Handled, Is.True);
            Assert.That(container.IsEntityInContainer(victim), Is.False);
            Assert.That(Cast(em, victim, VenusSkill.Knock), Is.False);
            Assert.That(em.System<AlertsSystem>().IsShowingAlert(victim, "VenusAbsorption"), Is.False);
            Assert.That(Target(em, mother, victim, VenusSkill.Swallow), Is.True);
            life.DigestAt = TimeSpan.Zero;
        });
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(victim), Is.False);
            Assert.That(em.EntityExists(item), Is.True);
            Assert.That(em.System<SharedContainerSystem>().IsEntityInContainer(item), Is.False);
            var remains = em.EntityQueryEnumerator<GeneticRemainsComponent>();
            Assert.That(remains.MoveNext(out var piece, out var tissue), Is.True);
            Assert.That(tissue.Recovery, Is.Not.Null);
            var proxy = tissue.Recovery.Owner;
            void Leave()
            {
                var leave = new Content.Shared.DeadSpace.Changeling.LeaveAbsorbedVoiceEvent { Performer = proxy };
                em.EventBus.RaiseLocalEvent(proxy, leave);
                Assert.That(leave.Handled, Is.True);
                Assert.That(em.HasComponent<Content.Shared.Ghost.GhostComponent>(tissue.Recovery.Owner), Is.True);
            }
            if (leaveAt == 1)
                Leave();
            Assert.That(remains.MoveNext(out _, out _), Is.False);
            var console = Spawn("GeneticsConsole");
            var printer = Spawn("GeneticIncubator");
            var scientist = Spawn("MobHuman");
            var hands = server.System<SharedHandsSystem>();
            var card = Spawn("ResearchIDCard");
            Assert.That(em.System<InventorySystem>().TryEquip(scientist, card, "id", silent: true, force: true), Is.True);
            Assert.That(hands.TryPickupAnyHand(scientist, piece), Is.True);
            foreach (var id in new[] { console, printer })
            {
                em.RemoveComponent<ApcPowerReceiverComponent>(id);
                server.System<SharedTransformSystem>().AnchorEntity(id);
            }
            server.System<DeviceLinkSystem>().LinkDefaults(null, console, printer);
            var materials = server.System<MaterialStorageSystem>();
            Assert.That(materials.TryChangeMaterialAmount(printer, "Biomass", 150), Is.True);
            em.EventBus.RaiseLocalEvent(console, new InteractUsingEvent(scientist, piece, console, map.GridCoords));
            Assert.That(materials.GetMaterialAmount(printer, "Biomass"), Is.EqualTo(150));
            var access = em.System<Content.Shared.Access.Systems.SharedAccessSystem>();
            Assert.That(access.TrySetTags(card, ["Research", "Genetics"]), Is.True);
            var use = new InteractUsingEvent(scientist, piece, console, map.GridCoords);
            em.EventBus.RaiseLocalEvent(console, use);
            Assert.That(use.Handled, Is.True);
            Assert.That(materials.GetMaterialAmount(printer, "Biomass"), Is.Zero);
            if (leaveAt == 2)
                Leave();
            em.GetComponent<OrganPrinterComponent>(printer).PrintEndTime = TimeSpan.Zero;
            server.System<OrganPrinterSystem>().Update(0f);
            if (leaveAt != 0)
            {
                var ghost = tissue.Recovery.Owner;
                Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(ghost));
                if (accept.HasValue)
                {
                    invited = ghost;
                    originalName = tissue.Name;
                    Assert.That(server.PlayerMan.Sessions.Single().AttachedEntity, Is.EqualTo(ghost));
                    Assert.That(em.HasComponent<PendingPlantRecoveryComponent>(ghost), Is.False);
                    return;
                }
                var pending = em.GetComponent<PendingPlantRecoveryComponent>(ghost);
                Assert.That(pending.Mind, Is.EqualTo(mind));
                var lab = server.System<GeneticsSystem>();
                TakeRole(em, scientist);
                Assert.That(lab.AcceptRecovery(ghost, mind, scientist), Is.False);
                Assert.That(lab.AcceptRecovery(ghost, mind, pending.Body), Is.True);
                Assert.That(lab.AcceptRecovery(ghost, mind, pending.Body), Is.False);
            }
            var body = em.GetComponent<MindComponent>(mind).OwnedEntity;
            Assert.That(body, Is.Not.Null.And.Not.EqualTo(proxy).And.Not.EqualTo(victim));
            Assert.That(server.System<MobStateSystem>().IsAlive(body.Value), Is.True);
            Assert.That(em.GetComponent<MetaDataComponent>(body.Value).EntityName, Is.EqualTo(tissue.Name));
        });
        if (accept is { } answer)
        {
            await CloningInvitationTest.Respond(pair, answer);
            await server.WaitAssertion(() =>
            {
                var owner = em.GetComponent<MindComponent>(mind).OwnedEntity;
                Assert.That(server.PlayerMan.Sessions.Single().AttachedEntity, Is.EqualTo(owner));
                Assert.That(owner, Is.Not.Null);
                if (!answer)
                {
                    Assert.That(owner, Is.EqualTo(invited));
                    return;
                }
                Assert.That(owner, Is.Not.EqualTo(invited).And.Not.EqualTo(victim));
                Assert.That(server.System<MobStateSystem>().IsAlive(owner.Value), Is.True);
                Assert.That(em.GetComponent<MetaDataComponent>(owner.Value).EntityName, Is.EqualTo(originalName));
            });
        }
        await pair.CleanReturnAsync();
    }
}
