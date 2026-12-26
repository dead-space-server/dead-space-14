// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.IntegrationTests.Tests.DeadSpace.Weapons;

[TestFixture]
public sealed class HitscanLagCompensationTest
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task ShotHitsWhereTheShooterSawTheTarget(bool enabled)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        // The ping of a real test client is always zero.
        var player = await server.AddDummySession();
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
            server.PlayerMan.SetAttachedEntity(player, shooter);
        });
        await pair.RunTicksSync(5);
        await server.WaitPost(() => transform.SetWorldPosition(target, new Vector2(0.5f, 4.5f)));
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            // The target steps aside, but a shooter with ping still sees it straight ahead.
            transform.SetWorldPosition(target, new Vector2(2.5f, 4.5f));
            server.PlayerMan.SetPing(player, 100);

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

    /// <summary>The rays of one tick share the work on the mobs, a ray must not pay for every mob around.</summary>
    [Test]
    public async Task ManyMovingMobsDoNotMakeEveryRayAllocate()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        // The ping of a real test client is always zero.
        var player = await server.AddDummySession();
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        var transform = server.System<SharedTransformSystem>();
        var mobs = new List<EntityUid>();
        EntityUid shooter = default;

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCCCVars.HitscanNewMode, true);
            shooter = ent.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(0.5f, 0.5f), map.MapId));
            server.PlayerMan.SetAttachedEntity(player, shooter);
            mobs.Add(ent.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(0.5f, 10f), map.MapId)));
            for (var i = 0; i < 50; i++)
            {
                mobs.Add(ent.SpawnEntity("MobMouse", new MapCoordinates(new Vector2(20f + i * 2f, 20f), map.MapId)));
            }
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            foreach (var mob in mobs)
            {
                transform.SetWorldPosition(mob, transform.GetWorldPosition(mob) + new Vector2(0f, 0.5f));
            }

            server.PlayerMan.SetPing(player, 100);
            var ray = new CollisionRay(new Vector2(0.5f, 0.5f), Vector2.UnitY, -1);
            var results = new List<RayCastResults>();
            var ev = new HitscanLagCompensationEvent(shooter, map.MapId, ray, 20f, results);
            ent.EventBus.RaiseEvent(EventSource.Local, ref ev);
            Assert.That(results.Select(hit => hit.HitEntity), Is.EqualTo(new[] { mobs[0] }), "The rewind did not run.");

            const int rays = 100;
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < rays; i++)
            {
                ent.EventBus.RaiseEvent(EventSource.Local, ref ev);
            }

            // It used to be about 4400 bytes a ray with this many mobs.
            Assert.That((GC.GetAllocatedBytesForCurrentThread() - before) / rays, Is.LessThan(500));
        });

        await pair.CleanReturnAsync();
    }
}
