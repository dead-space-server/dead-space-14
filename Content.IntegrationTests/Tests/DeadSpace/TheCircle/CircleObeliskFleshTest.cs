// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Shared.DeadSpace.TheCircle.Obelisk;
using Content.Shared.DragDrop;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class CircleObeliskFleshTest
{
    [Test]
    public async Task EveryRecipeIsOpenFromTheStart()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var obelisk = server.EntMan.SpawnEntity("StructureCircleObelisk", map.GridCoords);
            var made = server.EntMan.GetComponent<CircleObeliskComponent>(obelisk).Made;
            foreach (var recipe in server.ProtoMan.EnumeratePrototypes<CircleObeliskRecipePrototype>())
            {
                Assert.That(CircleObeliskRules.IsOpen(recipe.Requires, made), recipe.ID);
            }

            server.EntMan.DeleteEntity(obelisk);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DraggedCorpseGivesAllItsFlesh()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        EntityUid corpse = default;
        EntityUid obelisk = default;
        EntityUid user = default;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            obelisk = entities.SpawnEntity("StructureCircleObelisk", map.GridCoords);
            user = entities.SpawnEntity(null, map.GridCoords);
            corpse = entities.SpawnEntity("MobHuman", map.GridCoords);
            var comp = entities.GetComponent<CircleObeliskComponent>(obelisk);

            void Drag()
            {
                var ev = new DragDropTargetEvent(user, corpse);
                entities.EventBus.RaiseLocalEvent(obelisk, ref ev);
            }

            // Neither the living nor a stranger's offering.
            entities.System<NpcFactionSystem>().AddFaction(user, comp.Faction);
            Drag();
            Assert.That(comp.Stored, Is.Empty);

            entities.System<MobStateSystem>().ChangeMobState(corpse, MobState.Dead);
            entities.System<NpcFactionSystem>().RemoveFaction(user, comp.Faction);
            Drag();
            Assert.That(comp.Stored, Is.Empty);

            entities.System<NpcFactionSystem>().AddFaction(user, comp.Faction);
            Drag();
            Drag();
            Assert.That(comp.Stored.ToDictionary(pair => pair.Key.Id, pair => pair.Value), Is.EquivalentTo(new Dictionary<string, int>
            {
                ["Arm"] = 2, ["Hand"] = 2, ["Leg"] = 2, ["Foot"] = 2, ["Head"] = 1,
                ["Heart"] = 1, ["Lungs"] = 2, ["Liver"] = 1, ["Stomach"] = 1, ["Kidneys"] = 2,
                ["Brain"] = 1, ["Eyes"] = 2, ["Ears"] = 2,
            }));
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.Deleted(corpse));
            server.EntMan.DeleteEntity(obelisk);
            server.EntMan.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }

    [TestCase("MobLavalandGoliath")]
    [TestCase("MobLavalandBasilisk")]
    [TestCase("MobLavalandLegion")]
    [TestCase("MobLavalandLeporid")]
    [TestCase("MobLavalandLeporidPup")]
    public async Task FaunaOrgansAreTakenAndAnimalLegsAreNot(string fauna)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var coords = map.GridCoords;
            var obelisk = entities.SpawnEntity("StructureCircleObelisk", coords);
            var user = entities.SpawnEntity(null, coords);
            var comp = entities.GetComponent<CircleObeliskComponent>(obelisk);
            entities.System<NpcFactionSystem>().AddFaction(user, comp.Faction);

            void Feed(string prototype)
            {
                var item = entities.SpawnEntity(prototype, coords);
                entities.EventBus.RaiseLocalEvent(obelisk, new InteractUsingEvent(user, item, obelisk, coords));
            }

            Assert.That(server.ProtoMan.Index<EntityPrototype>(fauna)
                .TryGetComponent<ButcherableComponent>(out var butcherable, entities.ComponentFactory));

            foreach (var entry in butcherable!.SpawnedEntities.Where(e => e.PrototypeId?.Id.StartsWith("Organ") == true))
            {
                Feed(entry.PrototypeId!.Value);
            }

            Assert.Multiple(() =>
            {
                foreach (var organ in new ProtoId<CircleObeliskResourcePrototype>[] { "Heart", "Lungs", "Liver", "Kidneys" })
                {
                    Assert.That(comp.Stored.GetValueOrDefault(organ), Is.EqualTo(server.ProtoMan.Index(organ).Amount), organ.Id);
                }
            });

            Feed("LegsAnimal");
            Assert.That(comp.Stored.ContainsKey("Leg"), Is.False);

            // Arkans: their parts are called "Demon" in the prototypes.
            Feed("LeftLegDemon");
            Assert.That(comp.Stored.GetValueOrDefault("Leg"), Is.EqualTo(1));

            entities.DeleteEntity(obelisk);
            entities.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }
}
