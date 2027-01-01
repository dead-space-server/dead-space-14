// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.DeadSpace.TheCircle.Shuttles;
using Content.Shared.Interaction;
using Content.Shared.Shuttles.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class CircleShuttlePlanetTest
{
    [Test]
    public async Task ShuttleOnThePlanetIsHiddenAndCanBeExtended()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var maps = entities.System<SharedMapSystem>();
            var transform = entities.System<SharedTransformSystem>();
            var tiles = server.ResolveDependency<ITileDefinitionManager>();

            var planet = maps.CreateMap(out var planetId);
            var space = maps.CreateMap(out var spaceId);
            entities.AddComponent<LavalandMapComponent>(planet);
            var ground = entities.EnsureComponent<MapGridComponent>(planet);
            for (var x = -5; x <= 5; x++)
            {
                for (var y = -5; y <= 5; y++)
                {
                    maps.SetTile(planet, ground, new Vector2i(x, y), new Tile(tiles["FloorSnow"].TileId));
                }
            }

            var shuttle = maps.CreateGridEntity(spaceId);
            maps.SetTile(shuttle, shuttle.Comp, Vector2i.Zero, new Tile(tiles["Plating"].TileId));
            entities.AddComponent<CirclePrimaryShuttleComponent>(shuttle);

            bool Hidden() => entities.TryGetComponent<IFFComponent>(shuttle, out var iff) && (iff.Flags & IFFFlags.Hide) != 0;
            Assert.That(Hidden(), Is.False);
            transform.SetMapCoordinates(shuttle, new MapCoordinates(new Vector2(0.3f, 0f), planetId));
            Assert.That(Hidden(), Is.True);

            var user = entities.SpawnEntity(null, new EntityCoordinates(shuttle, 0.5f, 0.5f));
            var rods = entities.SpawnEntity("PartRodMetal", new EntityCoordinates(shuttle, 0.5f, 0.5f));

            void Place(float x)
            {
                entities.EventBus.RaiseLocalEvent(rods,
                    new AfterInteractEvent(user, rods, null, new EntityCoordinates(planet, x, 0.5f), true));
            }

            string TileAt(EntityUid uid, MapGridComponent grid, int x) =>
                tiles[maps.GetTileRef(uid, grid, new Vector2i(x, 0)).Tile.TypeId].ID;

            Place(1.7f);
            Assert.Multiple(() =>
            {
                Assert.That(TileAt(shuttle, shuttle.Comp, 1), Is.EqualTo("Lattice"));
                Assert.That(TileAt(planet, ground, 1), Is.EqualTo("FloorSnow"));
            });

            // Away from the hull the ground is built on, as before.
            Place(4.5f);
            Assert.Multiple(() =>
            {
                Assert.That(TileAt(shuttle, shuttle.Comp, 4), Is.EqualTo("Space"));
                Assert.That(TileAt(planet, ground, 4), Is.EqualTo("FloorReinforced"));
            });

            transform.SetMapCoordinates(shuttle, new MapCoordinates(Vector2.Zero, spaceId));
            Assert.That(Hidden(), Is.False);

            entities.DeleteEntity(planet);
            entities.DeleteEntity(space);
        });

        await pair.CleanReturnAsync();
    }
}
