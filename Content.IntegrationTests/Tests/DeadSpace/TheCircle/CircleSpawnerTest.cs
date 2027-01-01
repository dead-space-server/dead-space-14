// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.CustomizableHumanoidSpawner;
using Content.Server.Mind;
using Content.Shared.DeadSpace.CustomizableHumanoidSpawner;
using Content.Shared.DeadSpace.TheCircle.Cardinal;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class CircleSpawnerTest
{
    [TestCase("CustomizableSpawnerCircleCommander")]
    [TestCase("CustomizableSpawnerCircleMedicMend")]
    [TestCase("CustomizableSpawnerCircleMorLeap")]
    public async Task APlayerPutIntoTheSpawnerBecomesTheFighter(string id)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var session = server.PlayerMan.Sessions.Single();
            var spawner = server.EntMan.SpawnEntity(id, map.GridCoords);
            server.EntMan.GetComponent<CustomizableHumanoidSpawnerComponent>(spawner).ForceRandom = true;
            server.System<MindSystem>().ControlMob(session.UserId, spawner);

            Assert.That(session.AttachedEntity, Is.Not.Null);
            Assert.That(session.AttachedEntity, Is.Not.EqualTo(spawner));
            Assert.That(server.EntMan.HasComponent<CircleSquadComponent>(session.AttachedEntity));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EveryAntagSpawnerFindsItsRoleInTheRule()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var spawners = server.System<CustomizableHumanoidSpawnerSystem>();

        await server.WaitAssertion(() =>
        {
            var found = 0;
            foreach (var prototype in prototypes.EnumeratePrototypes<EntityPrototype>())
            {
                if (prototype.Abstract ||
                    !prototype.TryComp<CustomizableHumanoidSpawnerComponent>(out var comp, server.EntMan.ComponentFactory) ||
                    comp.AntagRule == null)
                {
                    continue;
                }

                found++;
                Assert.That(comp.JobPrototype, Is.Null, prototype.ID);
                Assert.That(spawners.GetAntag(comp), Is.Not.Null, prototype.ID);
            }

            Assert.That(found, Is.GreaterThan(0));
        });

        await pair.CleanReturnAsync();
    }
}
