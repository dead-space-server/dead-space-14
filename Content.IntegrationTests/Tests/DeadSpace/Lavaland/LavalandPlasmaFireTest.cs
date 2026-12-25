// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Lavaland;
using Content.Shared.CombatMode;
using Content.Shared.DeadSpace.Lavaland.Components;
using Content.Shared.Standing;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace.Lavaland;

[TestFixture]
public sealed class LavalandPlasmaFireTest
{
    [Test]
    public async Task ThreeQuickTurnsPutTheFireOutAndSwingingDoesNot()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var transform = server.System<SharedTransformSystem>();
        var map = await pair.CreateTestMap();
        var human = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            server.System<SharedCombatModeSystem>().SetInCombatMode(human, true);
            server.System<StandingStateSystem>().Down(human, playSound: false, force: true);
            server.System<LavalandPlasmaFireSystem>().Ignite(human, 1f);
            Assert.That(entMan.HasComponent<LavalandPlasmaFireComponent>(human));
        });

        // To and fro, slowly one way and quickly back.
        for (var i = 0; i < 16; i++)
        {
            await Turn(90, 6);
            await Turn(-90, 1);
        }

        Assert.That(entMan.HasComponent<LavalandPlasmaFireComponent>(human), "Swinging to and fro put the fire out");

        // Two and a half turns a second, a quarter at a time, as the mouse turns a player.
        for (var i = 0; i < 13; i++)
        {
            await Turn(90, 3);
        }

        Assert.That(entMan.HasComponent<LavalandPlasmaFireComponent>(human), Is.False, "Three quick turns did not put the fire out");

        await pair.CleanReturnAsync();

        async Task Turn(int degrees, int ticks)
        {
            await server.WaitPost(() =>
            {
                var rotation = entMan.GetComponent<TransformComponent>(human).LocalRotation;
                transform.SetLocalRotation(human, rotation + Angle.FromDegrees(degrees));
            });
            await server.WaitRunTicks(ticks);
        }
    }
}
