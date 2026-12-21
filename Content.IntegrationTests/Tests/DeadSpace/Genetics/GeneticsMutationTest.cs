// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Genetics;
using Content.Shared.Atmos.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Camera;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Drunk;
using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IgnitionSource;
using Content.Shared.Interaction.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticsMutationTest
{
    [Test]
    public async Task StickyHandsReplaceHeldItemsUntilCured()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid patient = default;
        EntityUid tool = default;
        EntityUid extra = default;
        EntityUid[] original = [];

        await server.WaitAssertion(() =>
        {
            patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var hands = entities.System<SharedHandsSystem>();
            tool = entities.SpawnAtPosition("Crowbar", map.GridCoords);
            Assert.That(hands.TryPickup(patient, tool), Is.True);

            var layout = entities.System<GeneticsSystem>().GetSequenceLayout(patient);
            var ids = layout.Select(locus => locus.Trait?.ID).ToArray();
            Assert.That(ids, Does.Not.Contain("GeneticsThermalSight"));
            Assert.That(ids, Is.SupersetOf(new[] { "GeneticsLivingBrewery", "GeneticsPlantSense",
                "GeneticsLavalandPheromones", "GeneticsSharpEye", "GeneticsStickyHands" }));
            var trait = layout.Single(locus => locus.Trait?.ID == "GeneticsStickyHands").Trait;
            Assert.That(trait.OverloadDebuff, Is.True);

            entities.AddComponent<GeneticStickyHandsComponent>(patient);
            original = hands.EnumerateHeld(patient).ToArray();
            Assert.That(original, Has.Length.EqualTo(2));
            Assert.That(original, Does.Not.Contain(tool));
            foreach (var item in original)
            {
                Assert.That(entities.HasComponent<GrapplingGunComponent>(item), Is.True);
                Assert.That(entities.HasComponent<UnremoveableComponent>(item), Is.True);
                Assert.That(hands.TryDrop(patient, item, checkActionBlocker: false), Is.False);
            }

            hands.AddHand(patient, "testExtraHand", HandLocation.Middle);
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            var hands = entities.System<SharedHandsSystem>();
            extra = hands.EnumerateHeld(patient).Except(original).Single();
            Assert.That(entities.HasComponent<GrapplingGunComponent>(extra), Is.True);
            hands.RemoveHand(patient, "testExtraHand");
            entities.RemoveComponent<GeneticStickyHandsComponent>(patient);
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            var hands = entities.System<SharedHandsSystem>();
            Assert.That(hands.EnumerateHeld(patient), Is.Empty);
            foreach (var item in original.Append(extra))
                Assert.That(entities.EntityExists(item), Is.False);
            Assert.That(hands.TryPickup(patient, tool), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BreweryNeedsHeldFlameAndPreservesOrdinaryIntoxication()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid patient = default;
        EntityUid original = default;

        await server.WaitAssertion(() =>
        {
            patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var destination = map.GridCoords.Offset(new Vector2(2, 0));
            var target = entities.SpawnAtPosition("MobHuman", destination);
            var hands = entities.System<SharedHandsSystem>();
            var status = entities.System<StatusEffectsSystem>();
            var lighter = entities.SpawnAtPosition("Lighter", map.GridCoords);
            Assert.That(status.TryUpdateStatusEffectDuration(patient, SharedDrunkSystem.Drunk, TimeSpan.FromSeconds(60)), Is.True);
            Assert.That(status.TryGetMaxTime<DrunkStatusEffectComponent>(patient, out var timed), Is.True);
            original = timed.EffectEnt;
            entities.AddComponent<GeneticBreweryComponent>(patient);
            Assert.That(status.TryGetMaxTime<DrunkStatusEffectComponent>(patient, out var drunk), Is.True);
            Assert.That(drunk.EndEffectTime, Is.Null);
            Assert.That(Breathe(), Is.False);
            var active = entities.GetComponent<HandsComponent>(patient).ActiveHandId;
            var other = hands.EnumerateHands(patient).Single(hand => hand != active);
            Assert.That(hands.TryPickup(patient, lighter, other), Is.True);
            Assert.That(Breathe(), Is.False);
            entities.System<SharedIgnitionSourceSystem>().SetIgnited(lighter);
            Assert.That(Breathe(), Is.True);
            Assert.That(entities.GetComponent<FlammableComponent>(target).OnFire, Is.True);
            Assert.That(entities.GetComponent<FlammableComponent>(patient).OnFire, Is.False);
            entities.RemoveComponent<GeneticBreweryComponent>(patient);
            Assert.That(Breathe(), Is.False);

            bool Breathe()
            {
                var ev = new GeneticFireBreathActionEvent { Performer = patient, Target = destination };
                entities.EventBus.RaiseLocalEvent(patient, ev);
                return ev.Handled;
            }
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            var status = entities.System<StatusEffectsSystem>();
            Assert.That(status.TryGetMaxTime<DrunkStatusEffectComponent>(patient, out var drunk), Is.True);
            Assert.That(drunk.EffectEnt, Is.EqualTo(original));
            Assert.That(drunk.EndEffectTime, Is.Not.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FaunaIgnoresCarrierExceptBossesAndNonLavalandMobs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var fauna = entities.SpawnAtPosition("MobLavalandGoliath", map.GridCoords);
            var boss = entities.SpawnAtPosition("MobLavalandAshDrake", map.GridCoords);
            var other = entities.SpawnAtPosition("MobGoliath", map.GridCoords);
            var factions = entities.System<NpcFactionSystem>();
            Assert.That(factions.IsEntityHostile(fauna, patient), Is.True);
            entities.AddComponent<GeneticFaunaPheromonesComponent>(patient);
            Assert.That(factions.IsEntityFriendly(fauna, patient), Is.True);
            Assert.That(factions.IsEntityHostile(fauna, patient), Is.False);
            Assert.That(factions.GetNearbyHostiles(fauna, 5), Does.Not.Contain(patient));
            Assert.That(factions.IsEntityHostile(boss, patient), Is.True);
            Assert.That(factions.IsEntityHostile(other, patient), Is.True);
            entities.RemoveComponent<GeneticFaunaPheromonesComponent>(patient);
            Assert.That(factions.IsEntityHostile(fauna, patient), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlantSenseShowsNeedsOnlyForPlantsInReach()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var tray = entities.SpawnAtPosition("hydroponicsTray", map.GridCoords);
            var plant = entities.SpawnAtPosition("TomatoPlants", map.GridCoords);
            var trays = entities.System<PlantTraySystem>();
            var loc = server.ResolveDependency<ILocalizationManager>();
            var quiet = loc.GetString("genetics-plant-quiet");
            var needs = loc.GetString("genetics-plant-sense", ("plant", loc.GetString("seeds-tomato-name")),
                ("water", 1), ("nutrient", 1), ("pest", 0), ("toxin", 0));
            trays.PlantingPlantInTray(tray, plant);
            trays.AdjustWater(tray, -1000);
            trays.AdjustNutrient(tray, -1000);
            Assert.That(Examine(), Does.Not.Contain(needs));
            entities.AddComponent<GeneticPlantSenseComponent>(patient);
            Assert.That(Examine(false), Does.Not.Contain(needs));
            Assert.That(Examine(), Does.Contain(needs));
            entities.System<PlantHolderSystem>().KillPlant(plant);
            Assert.That(Examine(), Does.Contain(quiet).And.Not.Contain(needs));
            entities.RemoveComponent<GeneticPlantSenseComponent>(patient);
            Assert.That(Examine(), Does.Not.Contain(quiet));

            string Examine(bool close = true)
            {
                var ev = new ExaminedEvent(new FormattedMessage(), tray, patient, close, false);
                entities.EventBus.RaiseLocalEvent(tray, ev);
                return ev.GetTotalMessage().ToString();
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SharpEyeFollowsActiveHandAndStopsWhenCured()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid patient = default;
        string original = null;
        float baseline = 0;
        await server.WaitAssertion(() =>
        {
            patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var hands = entities.System<SharedHandsSystem>();
            original = entities.GetComponent<HandsComponent>(patient).ActiveHandId;
            baseline = Scale();
            var gun = entities.SpawnAtPosition("WeaponPistolMk58", map.GridCoords);
            Assert.That(hands.TryPickup(patient, gun, original), Is.True);
            entities.AddComponent<GeneticSharpEyeComponent>(patient);
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(Scale(), Is.EqualTo(baseline + 0.3f).Within(0.001f));
            var hands = entities.System<SharedHandsSystem>();
            hands.SetActiveHand(patient, hands.EnumerateHands(patient).Single(hand => hand != original));
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(Scale(), Is.EqualTo(baseline));
            entities.System<SharedHandsSystem>().SetActiveHand(patient, original);
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(Scale(), Is.EqualTo(baseline + 0.3f).Within(0.001f));
            entities.RemoveComponent<GeneticSharpEyeComponent>(patient);
            Assert.That(Scale(), Is.EqualTo(baseline));
        });
        await pair.CleanReturnAsync();

        float Scale()
        {
            var ev = new GetEyePvsScaleEvent();
            entities.EventBus.RaiseLocalEvent(patient, ref ev);
            return ev.Scale;
        }
    }
}
