// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Power.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Power;

[TestFixture]
public sealed class PowerStateTest
{
    private static readonly EntProtoId Freezer = "GasThermoMachineFreezer";

    [Test]
    public async Task CablesSurviveGridSplit()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var maps = server.System<SharedMapSystem>();
        EntityUid left = default;
        EntityUid right = default;
        EntityUid middle = default;

        await server.WaitPost(() =>
        {
            var tile = maps.GetTileRef(map.Grid.Owner, map.Grid.Comp, Vector2i.Zero).Tile;
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(1, 0), tile);
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(2, 0), tile);
            left = em.SpawnEntity("CableApcExtension", new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f));
            right = em.SpawnEntity("CableApcExtension", new EntityCoordinates(map.Grid.Owner, 2.5f, 0.5f));
            middle = em.SpawnEntity("CableApcExtension", new EntityCoordinates(map.Grid.Owner, 1.5f, 0.5f));
        });
        await pair.RunTicksSync(5);

        await server.WaitPost(() => maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(1, 0), Tile.Empty));
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            foreach (var cable in new[] { left, right })
            {
                Assert.That(em.EntityExists(cable), Is.True, "The split must not cut the cable.");
                Assert.That(server.Transform(cable).Anchored, Is.True);
            }

            Assert.That(em.EntityExists(middle), Is.False, "Losing the tile below must still cut the cable.");
            Assert.That(server.Transform(left).GridUid, Is.Not.EqualTo(server.Transform(right).GridUid));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ClientKnowsThatFreezerStartsSwitchedOff()
    {
        // The server never sends a state equal to the prototype, so the client must read it from there.
        await using var pair = await PoolManager.GetServerClient();
        var client = pair.Client;

        await client.WaitAssertion(() =>
        {
            var freezer = client.ProtoMan.Index(Freezer);
            Assert.That(freezer.TryGetComponent<ApcPowerReceiverComponent>(out var power, client.EntMan.ComponentFactory), Is.True);
            Assert.That(power!.PowerDisabled, Is.True);
        });

        await pair.CleanReturnAsync();
    }
}
