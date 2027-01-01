// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.TheCircle.ArchitectArm;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class ArchitectDashTest
{
    [TestCase("FloorLavaEntity", false)]
    [TestCase("FloorLiquidPlasmaEntity", false)]
    [TestCase("FloorChasmEntity", false)]
    [TestCase("WallSolid", true)]
    public async Task DashBreaksWallsAndNotTheGround(string obstacleId, bool breaks)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var timing = server.ResolveDependency<IGameTiming>();

        EntityUid obstacle = default, architect = default;
        var start = Vector2.Zero;
        await server.WaitPost(() =>
        {
            var tile = map.Tile.Tile;
            var maps = entities.System<SharedMapSystem>();
            for (var x = 0; x <= 8; x++)
            {
                maps.SetTile(map.Grid, map.Grid.Comp, new Vector2i(x, 0), tile);
            }

            obstacle = entities.SpawnEntity(obstacleId, new EntityCoordinates(map.Grid, 3.5f, 0.5f));
            architect = entities.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            var transform = entities.System<SharedTransformSystem>();
            transform.SetWorldRotation(architect, Vector2.UnitX.ToWorldAngle());
            start = transform.GetWorldPosition(architect);

            var dash = entities.AddComponent<ActiveArchitectDashComponent>(architect);
            dash.Dashing = true;
            dash.Direction = Vector2.UnitX;
            dash.Origin = transform.GetMapCoordinates(architect);
            dash.StartTime = timing.CurTime;
            dash.EndTime = timing.CurTime + TimeSpan.FromSeconds(1);
            dash.Speed = dash.InitialSpeed = 10f;
            dash.Range = 6f;
        });
        await pair.RunSeconds(1.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entities.Deleted(obstacle), Is.EqualTo(breaks));
            if (!entities.Deleted(architect))
            {
                var passed = entities.System<SharedTransformSystem>().GetWorldPosition(architect).X - start.X;
                Assert.That(passed, Is.GreaterThan(2f), "The architect never reached the obstacle.");
            }
        });

        await pair.CleanReturnAsync();
    }
}
