// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Changeling;
using Content.Server.Mind;
using Content.Shared.DeadSpace.Changeling;
using Robust.Server.GameObjects;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

using static Content.IntegrationTests.Tests.DeadSpace.Changeling.ChangelingTestReserve;

namespace Content.IntegrationTests.Tests.DeadSpace.Changeling;

[TestFixture]
public sealed class ShadowRealmTest
{
    [Test]
    public async Task ShadowPreviewIgnoresDeletedLightBeforeNextRefresh()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var point = map.GridCoords;
            var lamp = entities.SpawnAtPosition(null, new EntityCoordinates(map.Grid.Owner, point.Position.X + 3, point.Position.Y));
            var source = entities.EnsureComponent<PointLightComponent>(lamp);
            var lights = server.System<SharedPointLightSystem>();
            lights.SetRadius(lamp, 5, source);
            lights.SetEnabled(lamp, true, source);
            var shade = server.System<SharedChangelingShadowSystem>();
            var preview = shade.Lights<PointLightComponent>(server.System<SharedTransformSystem>().ToMapCoordinates(point), 4);
            Assert.That(shade.HasShadow<PointLightComponent>(point, preview), Is.True);
            Assert.That(shade.RealmLight(point, preview).Shadow, Is.True);
            entities.DeleteEntity(lamp);
            Assert.That(shade.HasShadow<PointLightComponent>(point, preview), Is.False);
            Assert.That(shade.RealmLight(point, preview).Shadow, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OnlyAdditionalUnobstructedLightReleasesTheVictim()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var transform = server.System<SharedTransformSystem>();
        var lights = server.System<SharedPointLightSystem>();
        var target = EntityUid.Invalid;
        var second = EntityUid.Invalid;
        var wall = EntityUid.Invalid;
        var lamp = EntityUid.Invalid;
        var firstLamp = EntityUid.Invalid;

        EntityCoordinates Cell(int x, int y) => new(map.Grid.Owner, x + 0.5f, y + 0.5f);
        EntityUid Light(int x, int y, float radius)
        {
            var id = entities.SpawnAtPosition(null, Cell(x, y));
            var source = entities.EnsureComponent<PointLightComponent>(id);
            lights.SetRadius(id, radius, source);
            lights.SetEnabled(id, true, source);
            return id;
        }

        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -6; x <= 6; x++)
            for (var y = -5; y <= 5; y++)
                maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);

            var ling = entities.SpawnAtPosition("MobLing", Cell(0, 0));
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, ling);
            entities.EventBus.RaiseLocalEvent(ling, new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, ChangelingForm.Pride)
            {
                Actor = ling,
                UiKey = ChangelingEvolutionUi.Key,
            });
            var genome = entities.GetComponent<ChangelingGenomeComponent>(mind);
            SetReserve(entities, ling, 100);
            firstLamp = Light(0, 3, 5);
            var shade = server.System<SharedChangelingShadowSystem>();
            Assert.That(shade.CanReach<PointLightComponent>(ling, Cell(2, 0), 5), Is.True);
            Assert.That(shade.CanReach<PointLightComponent>(ling, Cell(2, 0), 1), Is.False);
            Assert.That(shade.CanReach<PointLightComponent>(ling, Cell(0, 2), 5), Is.False);
            var preview = new System.Collections.Generic.HashSet<Vector2i>(
                shade.ConnectedTiles<PointLightComponent>(ling, map.Grid, 5));
            Assert.That(preview, Does.Contain(new Vector2i(2, 0)));
            Assert.That(preview, Does.Not.Contain(new Vector2i(0, 2)));
            target = entities.SpawnAtPosition("MobHuman", Cell(2, 0));
            second = entities.SpawnAtPosition("MobHuman", Cell(-3, 0));
            var bright = entities.SpawnAtPosition("MobHuman", Cell(0, 2));
            var far = entities.SpawnAtPosition("MobHuman", Cell(5, 0));
            var cast = new ChangelingInstantPowerEvent { Performer = ling, Power = ChangelingPower.ShadowRealm };
            entities.EventBus.RaiseLocalEvent(ling, cast);
            Assert.That(cast.Handled, Is.True);
            Assert.That(Reserve(entities, ling), Is.EqualTo(70));
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.True);
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(second), Is.True);
            foreach (var other in new[] { ling, bright, far })
                Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(other), Is.False);

            transform.SetCoordinates(target, Cell(2, 1));
            Assert.That(entities.GetComponent<TransformComponent>(target).Coordinates, Is.EqualTo(Cell(2, 1)));
            transform.SetCoordinates(target, Cell(0, 2));
            Assert.That(entities.GetComponent<TransformComponent>(target).Coordinates, Is.EqualTo(Cell(2, 1)));
            transform.SetCoordinates(target, Cell(5, 0));
            Assert.That(entities.GetComponent<TransformComponent>(target).Coordinates, Is.EqualTo(Cell(2, 1)));
        });

        await server.WaitRunTicks(ticks * 8);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.True);
            var pda = entities.SpawnAtPosition("PassengerPDA", Cell(2, 1));
            lights.SetEnabled(pda, true);
            Assert.That(entities.GetComponent<PointLightComponent>(pda).Enabled, Is.True);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.True);
            wall = entities.SpawnAtPosition("WallSolid", Cell(2, 2));
            lamp = Light(2, 3, 3.5f);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.True);
            lights.SetEnabled(lamp, false);
            entities.DeleteEntity(wall);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.True);
            lights.SetEnabled(lamp, true);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.False);
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(second), Is.True);
            transform.SetCoordinates(target, Cell(5, 1));
            Assert.That(entities.GetComponent<TransformComponent>(target).Coordinates, Is.EqualTo(Cell(5, 1)));
            lights.SetEnabled(lamp, false);
            lights.SetEnabled(firstLamp, false);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(target), Is.False);
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(second), Is.True);
            Light(-3, 1, 4);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
            Assert.That(entities.HasComponent<ChangelingShadowBoundComponent>(second), Is.False));

        await pair.CleanReturnAsync();
    }
}
