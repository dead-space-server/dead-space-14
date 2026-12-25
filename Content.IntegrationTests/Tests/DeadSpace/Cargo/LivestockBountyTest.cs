// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Cargo.Systems;
using Content.Shared.Body.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Cargo;

[TestFixture]
public sealed class LivestockBountyTest
{
    [TestCase("CrateNPCRak", "BountyOrgans")]
    [TestCase("CrateNPCBee", "BountyFood")]
    public async Task OnlyExtractedOrgansCount(string crateId, string bountyId)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        var cargo = server.System<CargoSystem>();
        var bodies = server.System<SharedBodySystem>();
        var containers = server.System<SharedContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var crate = server.EntMan.SpawnAtPosition(crateId, map.GridCoords);
            Assert.That(cargo.IsBountyComplete(crate, bountyId), Is.False);

            var contents = containers.GetContainer(crate, "entity_storage");
            var organs = contents.ContainedEntities
                .SelectMany(mob => bodies.GetBodyOrgans(mob))
                .ToArray();
            foreach (var organ in organs)
                Assert.That(containers.Insert(organ.Id, contents), Is.True);

            Assert.That(cargo.IsBountyComplete(crate, bountyId), Is.True);
        });

        await pair.CleanReturnAsync();
    }
}
