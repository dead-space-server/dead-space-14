// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Gravity;
using Content.Shared.DeadSpace.Lavaland.Bosses;
using Content.Shared.DeadSpace.TheCircle.Mor;
using Content.Shared.Gravity;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class MorParticlesTest
{
    [Test]
    public async Task LeapAndChargeThrowParticlesOnTheClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, DummyTicker = false });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        EntityUid mor = default;
        EntityUid victim = default;

        await server.WaitPost(() =>
        {
            // It cannot charge while weightless.
            var gravity = server.EntMan.EnsureComponent<GravityComponent>(map.Grid);
            server.EntMan.System<GravitySystem>().EnableGravity(map.Grid, gravity);
            mor = server.EntMan.SpawnEntity("MobCircleMor", map.GridCoords);
            server.EntMan.EnsureComponent<MorLeapComponent>(mor);
            server.EntMan.EnsureComponent<MorChargeComponent>(mor);
            victim = server.EntMan.SpawnEntity("MobHuman", map.GridCoords.Offset(new Vector2(0.5f, 0f)));
            server.PlayerMan.SetAttachedEntity(pair.Player!, mor);
        });
        await pair.RunTicksSync(20);

        await server.WaitPost(() =>
        {
            var started = new MorLeapStartedEvent(victim, true);
            server.EntMan.EventBus.RaiseLocalEvent(mor, ref started);
        });
        await pair.RunTicksSync(6);
        await client.WaitAssertion(() => Assert.That(Count(client, "EffectMorBlood"), Is.GreaterThanOrEqualTo(20)));

        await pair.RunSeconds(3);
        await client.WaitAssertion(() => Assert.That(Count(client, "EffectMorBlood"), Is.Zero, "particles must go away"));

        await server.WaitPost(() =>
        {
            var charge = new MorChargeActionEvent { Performer = mor };
            server.EntMan.EventBus.RaiseLocalEvent(mor, charge);
        });
        await pair.RunTicksSync(8);
        await client.WaitAssertion(() =>
        {
            Assert.That(Count(client, "EffectMorDust"), Is.GreaterThanOrEqualTo(10));
            Assert.That(Count(client, "EffectMorBlood"), Is.GreaterThanOrEqualTo(10), "the one caught bleeds");
        });

        await pair.CleanReturnAsync();
    }

    private static int Count(RobustIntegrationTest.ClientIntegrationInstance client, string prototype)
    {
        var entities = client.EntMan;
        return entities.AllEntities<LavalandSpriteMotionComponent>()
            .Count(ent => entities.GetComponent<MetaDataComponent>(ent).EntityPrototype?.ID == prototype);
    }
}
