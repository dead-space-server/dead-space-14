// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace.Weapons;

[TestFixture]
public sealed class HitscanLagCompensationTest
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task ShotHitsWhereTheShooterSawTheTarget(bool enabled)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        var transform = server.System<SharedTransformSystem>();
        EntityUid shooter = default;
        EntityUid target = default;

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCCCVars.HitscanNewMode, enabled);
            shooter = ent.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(0.5f, 0.5f), map.MapId));
            target = ent.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(0.4f, 4.5f), map.MapId));
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.First(), shooter);
        });
        await pair.RunTicksSync(5);
        await server.WaitPost(() => transform.SetWorldPosition(target, new Vector2(0.5f, 4.5f)));
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            // The target steps aside, but a shooter with ping still sees it straight ahead.
            transform.SetWorldPosition(target, new Vector2(2.5f, 4.5f));
            server.PlayerMan.SetPing(server.PlayerMan.Sessions.First(), 100);

            var bullet = ent.SpawnEntity("BulletPistolTrace", new MapCoordinates(new Vector2(0.5f, 0.5f), map.MapId));
            var traces = new List<HitscanTrace>();
            var ev = new HitscanTraceEvent
            {
                FromCoordinates = ent.GetComponent<TransformComponent>(shooter).Coordinates,
                ShotDirection = Vector2.UnitY,
                Gun = shooter,
                Shooter = shooter,
                OutputTrace = traces,
                LagCompensate = true,
            };
            ent.EventBus.RaiseLocalEvent(bullet, ref ev);

            var hit = traces.Any(trace => trace.ImpactedEnt == ent.GetNetEntity(target));
            Assert.That(hit, Is.EqualTo(enabled));
        });

        await pair.CleanReturnAsync();
    }
}
