// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Pinpointer;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace;

[TestFixture]
public sealed class NavMapSnapshotTest
{
    [Test]
    public async Task ReplacingChunkPreservesPreviousDelta()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var em = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var floor = new Tile(server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId);
        var edge = new Vector2i(SharedNavMapSystem.ChunkSize, 0);
        NavMapComponent nav = null;
        await server.WaitAssertion(() =>
        {
            nav = em.EnsureComponent<NavMapComponent>(map.Grid);
            for (var x = 0; x <= edge.X; x++)
                maps.SetTile(map.Grid, map.Grid.Comp, new Vector2i(x, 0), floor);
        });
        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            var baseline = server.Timing.CurTick;
            em.GetComponentState(em.EventBus, nav, null, baseline);
            var first = nav.ChunkKeysSnapshot;
            Assert.That(first, Is.Not.Null);
            Assert.That(first, Is.EquivalentTo(nav.Chunks.Keys));
            Assert.That(first, Does.Contain(new Vector2i(1, 0)));
            em.GetComponentState(em.EventBus, nav, null, baseline);
            Assert.That(nav.ChunkKeysSnapshot, Is.SameAs(first));

            maps.SetTile(map.Grid, map.Grid.Comp, edge, Tile.Empty);
            maps.SetTile(map.Grid, map.Grid.Comp, new Vector2i(-1, 0), floor);
            em.GetComponentState(em.EventBus, nav, null, baseline);
            Assert.That(nav.ChunkKeysSnapshot, Is.EquivalentTo(nav.Chunks.Keys));
            Assert.That(nav.ChunkKeysSnapshot, Does.Not.Contain(new Vector2i(1, 0)));
            Assert.That(nav.ChunkKeysSnapshot, Does.Contain(new Vector2i(-1, 0)));
            Assert.That(first, Does.Contain(new Vector2i(1, 0)));
            Assert.That(first, Does.Not.Contain(new Vector2i(-1, 0)));
        });

        await pair.CleanReturnAsync();
    }
}
