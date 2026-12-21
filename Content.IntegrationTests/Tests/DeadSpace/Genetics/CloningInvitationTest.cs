// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Concurrent;
using System.Linq;
using System.Numerics;
using Content.Client.Cloning.UI;
using Content.IntegrationTests.Pair;
using Content.Server.Cloning;
using Content.Server.Materials;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Log;
using Robust.Shared.Maths;
using Serilog.Events;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class CloningInvitationTest
{
    private sealed class InvitationLog : ILogHandler
    {
        public readonly ConcurrentQueue<string> Warnings = new();

        public void Log(string sawmillName, LogEvent message)
        {
            if (message.Level >= LogEventLevel.Warning)
                Warnings.Enqueue(message.RenderMessage());
        }
    }

    internal static async Task Respond(TestPair pair, bool? accept)
    {
        await pair.RunTicksSync(10);
        var client = pair.Client;
        var log = pair.Server.ResolveDependency<ILogManager>().GetSawmill("eui");
        var handler = new InvitationLog();
        log.AddHandler(handler);
        try
        {
            await client.WaitAssertion(() =>
            {
                var root = client.ResolveDependency<IUserInterfaceManager>().WindowRoot;
                var window = root.Children.OfType<AcceptCloningWindow>().Single();
                var size = new Vector2(560, 250);
                window.Measure(size);
                window.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
                if (accept is { } choice)
                    GeneticsWindowTest.Click(choice ? window.AcceptButton : window.DenyButton);
                else
                    window.Close();
                Assert.That(root.Children.OfType<AcceptCloningWindow>(), Is.Empty);
            });
            await pair.RunTicksSync(10);
        }
        finally
        {
            log.RemoveHandler(handler);
        }
        Assert.That(handler.Warnings, Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    [TestCase(null)]
    public async Task OrdinaryCloneOnlyReceivesThePlayerAfterConsent(bool? accept)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            DummyTicker = false,
            Connected = true,
            Dirty = true
        });
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid original = default;
        EntityUid clone = default;
        Entity<MindComponent> mind = default;
        await server.WaitAssertion(() =>
        {
            var pod = em.SpawnAtPosition("CloningPod", map.GridCoords);
            original = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var minds = em.System<SharedMindSystem>();
            mind = minds.CreateMind(pair.Client.Session.UserId, "Donor");
            minds.TransferTo(mind, original, mind: mind.Comp);
            var cloning = em.System<CloningPodSystem>();
            var materials = em.System<MaterialStorageSystem>();
            Assert.That(materials.TryChangeMaterialAmount(pod, "Biomass", 150), Is.True);
            Assert.That(cloning.TryCloning(pod, original, mind, null), Is.False);
            Assert.That(materials.GetMaterialAmount(pod, "Biomass"), Is.EqualTo(150));
            em.System<MobStateSystem>().ChangeMobState(original, MobState.Dead);
            Assert.That(cloning.TryCloning(pod, original, mind, null), Is.True);
            Assert.That(materials.GetMaterialAmount(pod, "Biomass"), Is.LessThan(150));
            clone = cloning.ClonesWaitingForMind[mind.Comp];
            Assert.That(cloning.TryCloning(pod, original, mind, null), Is.False);
            Assert.That(mind.Comp.OwnedEntity, Is.EqualTo(original));
        });
        await Respond(pair, accept);
        await server.WaitAssertion(() =>
        {
            var expected = accept == true ? clone : original;
            Assert.That(mind.Comp.OwnedEntity, Is.EqualTo(expected));
            Assert.That(server.PlayerMan.Sessions.Single().AttachedEntity, Is.EqualTo(expected));
            Assert.That(em.System<CloningPodSystem>().ClonesWaitingForMind.ContainsKey(mind.Comp), Is.EqualTo(accept != true));
        });
        await pair.CleanReturnAsync();
    }
}
