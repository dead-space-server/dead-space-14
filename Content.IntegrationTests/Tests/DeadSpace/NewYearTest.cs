// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Numerics;
using System.Linq;
using Content.Client.DeadSpace.NewYear;
using Content.Server.Maps;
using Content.Server.Kitchen.Components;
using Content.Server.Kitchen.EntitySystems;
using Content.Shared.Kitchen;
using Content.Shared.Maps;
using Content.Shared.GameTicking.Prototypes;
using Robust.Client.ResourceManagement;
using Robust.Shared.Prototypes;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.DeadSpace.NewYear;
using Content.Server.Inventory;
using Content.Shared.DeadSpace.NewYear;
using Content.Shared.Stacks;
using Robust.Shared.Maths;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed class NewYearTest : InteractionTest
{
    [Test]
    public void ChimesOnceAtOneHour()
    {
        var bells = new NewYearChimes();
        var hour = TimeSpan.FromHours(1);
        Assert.That(bells.TryRing(hour - TimeSpan.FromMilliseconds(1), true, out _), Is.False);
        for (var i = 0; i < 12; i++)
        {
            var tick = hour + TimeSpan.FromSeconds(2 * i);
            Assert.That(bells.TryRing(tick, true, out var first), Is.True);
            Assert.That(first, Is.EqualTo(i == 0));
            Assert.That(bells.TryRing(tick + TimeSpan.FromSeconds(1), true, out _), Is.False);
        }

        Assert.That(bells.Finished, Is.True);
        Assert.That(bells.TryRing(hour + hour, true, out _), Is.False);
    }

    [Test]
    public void NoChimesDuringAlert()
    {
        var bells = new NewYearChimes();
        var hour = TimeSpan.FromHours(1);
        Assert.That(bells.TryRing(hour, false, out _), Is.False);
        Assert.That(bells.TryRing(hour + TimeSpan.FromSeconds(5), true, out _), Is.False);
        Assert.That(bells.Finished, Is.True);
    }

    [Test]
    public void NoLateChimes()
    {
        var bells = new NewYearChimes();
        Assert.That(bells.TryRing(TimeSpan.FromMinutes(61), true, out _), Is.False);
        Assert.That(bells.Finished, Is.True);
    }

    [Test]
    public void AlertCancelsChimes()
    {
        var bells = new NewYearChimes();
        var hour = TimeSpan.FromHours(1);
        Assert.That(bells.TryRing(hour, true, out _), Is.True);
        Assert.That(bells.TryRing(hour + TimeSpan.FromSeconds(1), false, out _), Is.False);
        Assert.That(bells.TryRing(hour + TimeSpan.FromSeconds(2), true, out _), Is.False);
        Assert.That(bells.Finished, Is.True);
    }

    [Test]
    public void GlobeLoginWindow()
    {
        var opens = new DateTimeOffset(2026, 12, 30, 21, 0, 0, TimeSpan.Zero);
        var closes = new DateTimeOffset(2027, 1, 3, 21, 0, 0, TimeSpan.Zero);
        Assert.That(NewYearSeason.GlobeAvailable(opens.AddTicks(-1)), Is.False);
        Assert.That(NewYearSeason.GlobeAvailable(opens), Is.True);
        Assert.That(NewYearSeason.GlobeAvailable(closes.AddTicks(-1)), Is.True);
        Assert.That(NewYearSeason.GlobeAvailable(closes), Is.False);
        Assert.That(NewYearSeason.GlobeAvailable(closes.AddDays(4)), Is.False);
        Assert.That(NewYearSeason.Includes(closes), Is.True);
    }

    [Test]
    public void MoscowCalendar()
    {
        var midnight = new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero);
        Assert.That(NewYearSeason.Midnight, Is.EqualTo(midnight));
        Assert.That(NewYearSeason.Includes(midnight.AddDays(-1).AddTicks(-1)), Is.False);
        Assert.That(NewYearSeason.Includes(midnight.AddDays(-1)), Is.True);
        Assert.That(NewYearSeason.Includes(midnight.AddDays(8).AddTicks(-1)), Is.True);
        Assert.That(NewYearSeason.Includes(midnight.AddDays(8)), Is.False);
    }

    [Test]
    public async Task BarLocationsInRotation()
    {
        await Server.WaitAssertion(() =>
        {
            var prototypes = Server.ResolveDependency<IPrototypeManager>();
            ProtoId<GameMapPoolPrototype> defaultPool = "DefaultMapPool";
            var rotation = prototypes.Index(defaultPool);
            foreach (var id in rotation.Maps)
            {
                var stations = prototypes.Index<GameMapPrototype>(id).Stations.Values;
                var bars = stations.SelectMany(station => station.StationComponentOverrides.Values)
                    .Select(entry => entry.Component)
                    .OfType<NewYearBarComponent>()
                    .ToArray();
                Assert.That(bars, Is.Not.Empty, id);
                foreach (var bar in bars)
                    Assert.That(bar.Tree, Is.Not.EqualTo(bar.Crate), id);
            }
        });
    }

    [Test]
    public async Task SeasonalArtwork()
    {
        await Client.WaitAssertion(() =>
        {
            var cache = Client.ResolveDependency<IResourceCache>();
            var prototypes = Client.ResolveDependency<IPrototypeManager>();
            var art = prototypes.EnumeratePrototypes<LobbyBackgroundPrototype>()
                .Where(proto => NewYearDisplay.IsFestiveArt(proto.ID)).ToArray();
            Assert.That(art, Is.Not.Empty);
            Assert.That(art.Any(proto => proto.ID == "HappyHolydays"));
            Assert.That(NewYearDisplay.IsFestiveArt("Classic"), Is.False);
            foreach (var credits in new[] { false, true })
            {
                var decor = new NewYearBackdrop(Client.CfgMan, cache, credits);
                Assert.That(decor.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
            }
        });
    }

    [Test]
    public async Task GlobeStopsSnowing()
    {
        var globe = await PlaceInHands("NewYearGlobe2027");
        await UseInHand();
        await AssertSnow(true);
        await RunSeconds(6);
        await AssertSnow(false);

        Task AssertSnow(bool expected) => Server.WaitAssertion(() =>
        {
            var appearance = SEntMan.System<SharedAppearanceSystem>();
            Assert.That(appearance.TryGetData(ToServer(globe), NewYearGlobeVisuals.Snow, out bool snow));
            Assert.That(snow, Is.EqualTo(expected));
        });
    }

    [Test]
    public async Task OpenGift()
    {
        await PlaceInHands("NewYearPresent");
        await UseInHand();
        await FindEntity("NewYearMandarin");
        await FindEntity("NewYearCookie");
        await FindEntity("Sparkler");
        var snow = await FindEntity("BlockSnow10");
        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<StackComponent>(snow).Count, Is.EqualTo(10)));
        await UseInHand();
        await FindEntity("NewYearPeeledMandarin");
    }

    [Test]
    public async Task WrapGift()
    {
        await SpawnTarget("NewYearMandarin");
        await InteractUsing("NewYearWrap");
        await FindEntity("NewYearParcel");
    }

    [Test]
    public async Task OpenChampagne()
    {
        await PlaceInHands("NewYearChampagne");
        await UseInHand();
        await FindEntity("NewYearCork");
    }

    [Test]
    public async Task CrewTree()
    {
        await SpawnTarget("NewYearTree");
        await Interact();
        var active = NewYearSeason.Enabled(Server.CfgMan);
        Assert.That(await FindEntity("NewYearPresent", shouldSucceed: false) != default, Is.EqualTo(active));
        if (!active)
            return;

        await DeleteHeldEntity();
        await Interact();
        Assert.That(await FindEntity("NewYearPresent", shouldSucceed: false), Is.EqualTo(default(EntityUid)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task BarPlacement(bool blocked)
    {
        for (var x = 0; x <= 4; x++)
        for (var y = 0; y <= 3; y++)
        {
            var point = MapData.GridCoords.Offset(new Vector2(x + 0.5f, y + 0.5f));
            await SetTile(Plating, SEntMan.GetNetCoordinates(point), MapData.Grid);
        }

        await Server.WaitAssertion(() =>
        {
            var grid = MapData.Grid.Owner;
            var tree = new Vector2i(1, 1);
            var crate = new Vector2i(3, 1);
            if (blocked)
                SEntMan.SpawnAttachedTo("WallSolid", MapData.GridCoords.Offset(new Vector2(1.5f, 1.5f)));

            SEntMan.System<NewYearSystem>().DecorateBar(grid, MapData.Grid.Comp, tree, crate);
        });
        await RunTicks(4);
        var treeId = await FindEntity("NewYearTree");
        var crateId = await FindEntity("NewYearFeastCrate");
        await Server.WaitAssertion(() =>
        {
            var pos = SEntMan.GetComponent<TransformComponent>(treeId).LocalPosition;
            Assert.That((pos - new Vector2(1.5f, 1.5f)).Length(), Is.EqualTo(blocked ? 1f : 0f));
            Assert.That(SEntMan.GetComponent<TransformComponent>(crateId).LocalPosition, Is.EqualTo(new Vector2(3.5f, 1.5f)));
        });
    }

    [Test]
    public async Task ExistingTreeIsKept()
    {
        await SetTile(Plating, TargetCoords, MapData.Grid);
        await SpawnTarget("NewYearTree");
        await Server.WaitAssertion(() =>
        {
            var grid = MapData.Grid.Owner;
            SEntMan.System<NewYearSystem>().DecorateBar(grid, MapData.Grid.Comp, Vector2i.Zero, new Vector2i(2, 0));
            var trees = SEntMan.EntityQueryEnumerator<NewYearTreeComponent, TransformComponent>();
            var count = 0;
            while (trees.MoveNext(out _, out _, out var transform))
            {
                if (transform.GridUid == grid)
                    count++;
            }

            Assert.That(count, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task SnowOutsideReinforcedGlass()
    {
        await SetTile(Plating, TargetCoords, MapData.Grid);
        await SpawnTarget("ReinforcedWindow");
        await Server.WaitPost(() => SEntMan.System<NewYearSystem>().DecorateGrid(
            MapData.Grid.Owner, MapData.Grid.Comp));
        await RunTicks(4);
        await FindEntity("NewYearFlakes");
    }

    [Test]
    public async Task CorgiHatUsesHeadSlot()
    {
        await SetTile(Plating, TargetCoords, MapData.Grid);
        var dog = ToServer(await SpawnTarget("MobCorgiIan"));
        await Server.WaitAssertion(() =>
        {
            var system = SEntMan.System<NewYearSystem>();
            var inventory = SEntMan.System<ServerInventorySystem>();
            system.DecorateGrid(MapData.Grid.Owner, MapData.Grid.Comp);
            Assert.That(inventory.TryGetSlotEntity(dog, "head", out var hat));
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(hat.Value).EntityPrototype.ID,
                Is.EqualTo("ClothingHeadHatNewYearFrost"));
            system.DecorateGrid(MapData.Grid.Owner, MapData.Grid.Comp);
            Assert.That(inventory.TryGetSlotEntity(dog, "head", out var sameHat));
            Assert.That(sameHat, Is.EqualTo(hat));
        });
    }

    [TestCase("MobCatRuntime", "NewYearCatHat")]
    [TestCase("MobCorgiIanPup", "NewYearPuppyHat")]
    public async Task SmallPetHat(string mob, string hat)
    {
        await SetTile(Plating, TargetCoords, MapData.Grid);
        var pet = ToServer(await SpawnTarget(mob));
        await Server.WaitPost(() => SEntMan.System<NewYearSystem>().DecorateGrid(
            MapData.Grid.Owner, MapData.Grid.Comp));
        var decoration = await FindEntity(hat);
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<TransformComponent>(decoration).ParentUid, Is.EqualTo(pet)));
    }

    [Test]
    public async Task BarDecoration()
    {
        await SetTile(Plating, TargetCoords, MapData.Grid);
        await SpawnTarget("AirlockBarLocked");
        await Server.WaitPost(() => SEntMan.System<NewYearSystem>().DecorateGrid(
            MapData.Grid.Owner, MapData.Grid.Comp));
        await RunTicks(4);
        await FindEntity("NewYearMistletoe");
    }

    [TestCase("NewYearOlivier", 10u, "FoodBowlBig", "FoodPotato", "FoodCarrot", "FoodMeatCooked", "FoodEgg")]
    [TestCase("NewYearHerring", 10u, "FoodBowlBig", "FoodMeatFish", "FoodPotato", "FoodOnionRedSlice", "FoodCarrot")]
    [TestCase("NewYearMimosa", 10u, "FoodBowlBig", "FoodEgg", "FoodMeatFish", "FoodCheeseSlice", "FoodOnionSlice")]
    [TestCase("NewYearAspic", 10u, "FoodBowlBig", "FoodMeatCooked", "FoodGarlic", "FoodOnionSlice")]
    [TestCase("NewYearCookie", 5u, "FoodBakedCookie", "Paper")]
    public async Task MicrowaveDish(string dish, uint seconds, params string[] ingredients)
    {
        var oven = await SpawnTarget("KitchenMicrowave");
        await Server.WaitAssertion(() =>
        {
            var microwave = SEntMan.GetComponent<MicrowaveComponent>(ToServer(oven));
            ProtoId<FoodRecipePrototype> id = "Recipe" + dish;
            var recipe = Server.ProtoMan.Index(id);
            Assert.That(recipe.Result, Is.EqualTo(dish));
            Assert.That(recipe.CookTime, Is.EqualTo(seconds));
            Assert.That(recipe.CookTime % 5, Is.Zero);
            Assert.That(recipe.CookTime, Is.LessThanOrEqualTo(microwave.MaxCookTime));
            Assert.That(recipe.IngredientsSolids.Keys, Is.EquivalentTo(ingredients));

            microwave.CurrentCookTimerTime = seconds;
            var solids = ingredients.ToDictionary(item => item, _ => 1);
            var (_, portions) = MicrowaveSystem.CanSatisfyRecipe(microwave, recipe, solids, []);
            Assert.That(portions, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Feast()
    {
        await SpawnTarget("NewYearFeastCrate");
        await FindEntity("NewYearChampagne");
        await FindEntity("ClothingHeadHatNewYearFrost");
        await FindEntity("ClothingHeadHatSantahat");
        await FindEntity("NewYearOlivier");
        await FindEntity("NewYearAspic");
        await Server.WaitAssertion(() =>
        {
            var stacks = SEntMan.EntityQueryEnumerator<StackComponent, MetaDataComponent>();
            var snow = 0;
            while (stacks.MoveNext(out _, out var stack, out var meta))
            {
                if (meta.EntityPrototype?.ID == "BlockSnow")
                    snow += stack.Count;
            }

            Assert.That(snow, Is.EqualTo(90));
        });
    }
}
