// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Shared.DeadSpace.TheCircle.Obelisk;
using Content.Shared.Interaction;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class CircleObeliskFleshTest
{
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
                    Assert.That(comp.Stored.GetValueOrDefault(organ), Is.EqualTo(1), organ.Id);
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
