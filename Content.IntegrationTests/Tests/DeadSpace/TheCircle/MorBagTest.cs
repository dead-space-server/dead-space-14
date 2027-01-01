// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DamageState;
using Content.Client.DeadSpace.TheCircle.Mor;
using Content.Client.Inventory;
using Content.Shared.DeadSpace.TheCircle.Mor;
using Content.Shared.Inventory;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class MorBagTest
{
    [Test]
    public async Task BodyCoversTheBagFromEverySideButTheBack()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        EntityUid mor = default;

        await server.WaitPost(() =>
        {
            mor = server.EntMan.SpawnEntity("MobCircleMor", map.GridCoords);
            var bag = server.EntMan.SpawnEntity("ClothingBackpackUnitologyFilled", map.GridCoords);
            Assert.That(server.EntMan.System<InventorySystem>().TryEquip(mor, bag, "back", force: true));
        });

        foreach (var direction in new[] { Direction.South, Direction.East, Direction.North, Direction.West })
        {
            await server.WaitPost(() => server.EntMan.System<SharedTransformSystem>().SetWorldRotation(mor, direction.ToAngle()));
            await pair.RunTicksSync(5);

            await client.WaitAssertion(() =>
            {
                var uid = pair.ToClientUid(mor);
                var sprites = client.System<SpriteSystem>();
                var sprite = client.EntMan.GetComponent<SpriteComponent>(uid);
                client.System<MorVisualsSystem>().FrameUpdate(0f);

                Assert.That(sprites.LayerMapTryGet((uid, sprite), DamageStateVisualLayers.Base, out var body, true));
                Assert.That(sprites.LayerMapTryGet((uid, sprite), MorVisualLayers.OverBag, out var over, true));
                var slots = client.EntMan.GetComponent<InventorySlotsComponent>(uid);
                Assert.That(slots.VisualLayerKeys["back"], Is.Not.Empty);
                foreach (var key in slots.VisualLayerKeys["back"])
                {
                    Assert.That(sprites.LayerMapTryGet((uid, sprite), key, out var bag, true));
                    Assert.That(bag, Is.GreaterThan(body).And.LessThan(over));
                }

                Assert.That(sprite[over].Visible, Is.EqualTo(direction != Direction.North), direction.ToString());
            });
        }

        await server.WaitPost(() => server.EntMan.DeleteEntity(mor));
        await pair.CleanReturnAsync();
    }
}
