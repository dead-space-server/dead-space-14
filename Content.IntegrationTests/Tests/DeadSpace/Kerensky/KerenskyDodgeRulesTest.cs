using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server.DeadSpace.Wizard.Runes;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Dodge;
using Content.Shared.DeadSpace.Sandevistan;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using HitscanListenerSystem = Content.IntegrationTests.Tests.DeadSpace.Kerensky.KerenskyHitscanTest.HitscanListenerSystem;

namespace Content.IntegrationTests.Tests.DeadSpace.Kerensky;

[TestFixture]
public sealed class KerenskyDodgeRulesTest
{
    [Test]
    public async Task HitscanDoesNotDodgeUnselectedTarget()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        EntityUid dodger = default;
        EntityUid secondTarget = default;
        EntityUid scan = default;

        await server.WaitPost(() =>
        {
            dodger = SpawnTarget(ent, map.MapId, new Vector2(1.5f, 0.5f));
            secondTarget = SpawnTarget(ent, map.MapId, new Vector2(2.5f, 0.5f));
            scan = SpawnHitscan(ent, map.MapId);
            ent.EnsureComponent<DodgeComponent>(dodger).PassiveChance = 1f;
            FireAt(ent, scan, secondTarget);
        });

        await server.WaitAssertion(() =>
        {
            var hit = server.System<HitscanListenerSystem>().GetEvents(scan).Single();
            Assert.That(hit.Data.HitEntity, Is.EqualTo(dodger));
            Assert.That(hit.Data.IgnoredEntities?.Contains(dodger) != true, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DeadAndFrozenTargetsCannotDodge()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        EntityUid dodger = default;
        EntityUid scan = default;

        await server.WaitPost(() =>
        {
            dodger = SpawnTarget(ent, map.MapId, new Vector2(1.5f, 0.5f));
            scan = SpawnHitscan(ent, map.MapId);
            ent.EnsureComponent<DodgeComponent>(dodger).PassiveChance = 1f;
            ent.EnsureComponent<MobStateComponent>(dodger);
            server.System<MobStateSystem>().ChangeMobState(dodger, MobState.Dead);
            FireAt(ent, scan, dodger);
        });

        await server.WaitPost(() =>
        {
            server.System<MobStateSystem>().ChangeMobState(dodger, MobState.Alive);
            ent.EnsureComponent<RuneFrozenComponent>(dodger).Mob = true;
            FireAt(ent, scan, dodger);
        });

        await server.WaitAssertion(() =>
        {
            var hits = server.System<HitscanListenerSystem>().GetEvents(scan);
            Assert.That(hits.Count, Is.EqualTo(2));
            Assert.That(hits.All(hit => hit.Data.HitEntity == dodger), Is.True);
            Assert.That(hits.All(hit => hit.Data.IgnoredEntities?.Contains(dodger) != true), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TimeStopInterceptsHitscanBeforeDodge()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        EntityUid dodger = default;
        EntityUid scan = default;
        EntityUid field = default;

        await server.WaitPost(() =>
        {
            dodger = SpawnTarget(ent, map.MapId, new Vector2(1.5f, 0.5f));
            SpawnTarget(ent, map.MapId, new Vector2(2.5f, 0.5f));
            scan = SpawnHitscan(ent, map.MapId);
            ent.EnsureComponent<DodgeComponent>(dodger).PassiveChance = 1f;

            field = ent.SpawnEntity(null, new MapCoordinates(new Vector2(1.5f, 0.5f), map.MapId));
            var circle = ent.EnsureComponent<RuneTimeStopCircleComponent>(field);
            circle.Origin = new Vector2(1.5f, 0.5f);
            circle.MapId = map.MapId;
            circle.Radius = 1f;
            circle.Started = server.Timing.CurTime - TimeSpan.FromSeconds(2);
            circle.End = server.Timing.CurTime + TimeSpan.FromSeconds(30);
        });
        await pair.RunTicksSync(1);

        await server.WaitPost(() => FireAt(ent, scan, dodger));

        await server.WaitAssertion(() =>
        {
            var hits = server.System<HitscanListenerSystem>().GetEvents(scan);
            var circle = ent.GetComponent<RuneTimeStopCircleComponent>(field);
            Assert.That(hits, Is.Empty);
            Assert.That(circle.Held.Count, Is.EqualTo(1));
            Assert.That(circle.Held[0].Target, Is.EqualTo(dodger));
            Assert.That(circle.Held[0].Ignored?.Contains(dodger) != true, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ActiveVisualAndEnsnareSettingsReplicateToClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        NetEntity hostNet = default;

        await server.WaitPost(() =>
        {
            var host = ent.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(0.5f, 0.5f), map.MapId));
            hostNet = ent.GetNetEntity(host);
            var implant = ent.SpawnEntity("KerenskyImplant", new MapCoordinates(new Vector2(0.5f, 0.5f), map.MapId));
            ent.GetComponent<LimbImplantComponent>(implant).Host = host;

            var active = ent.EnsureComponent<ActiveSandevistanComponent>(host);
            active.SourceImplant = implant;
            var endTime = server.Timing.CurTime + TimeSpan.FromSeconds(30);
            active.EndTime = endTime;
            active.SoftcapTime = endTime;
            active.NextOverloadTime = endTime;
            active.NextSoftcapPopupTime = endTime;
            active.NextShoutTime = endTime;
            active.NextEndWarningTime = endTime;
            active.WorkingSoundStartTime = endTime;
            active.AfterimageTrail = false;
            active.EnsnareRemovalDurationMultiplier = 0.4f;
            active.MovementSpeedModifier = 2.3f;
            ent.Dirty(host, active);
            server.System<MovementSpeedModifierSystem>().RefreshMovementSpeedModifiers(host);
        });
        await pair.RunTicksSync(10);

        await pair.Client.WaitAssertion(() =>
        {
            var clientEnt = pair.Client.EntMan;
            Assert.That(clientEnt.TryGetEntity(hostNet, out var host), Is.True);
            var active = clientEnt.GetComponent<ActiveSandevistanComponent>(host!.Value);
            Assert.That(active.AfterimageTrail, Is.False);
            Assert.That(active.EnsnareRemovalDurationMultiplier, Is.EqualTo(0.4f).Within(0.001f));

            var movement = clientEnt.GetComponent<MovementSpeedModifierComponent>(host.Value);
            Assert.That(movement.WalkSpeedModifier, Is.EqualTo(2.3f).Within(0.001f));
        });
        await pair.CleanReturnAsync();
    }

    private static EntityUid SpawnTarget(IEntityManager ent, MapId mapId, Vector2 position)
    {
        var uid = ent.SpawnEntity(null, new MapCoordinates(position, mapId));
        var body = ent.AddComponent<PhysicsComponent>(uid);
        ent.System<FixtureSystem>().TryCreateFixture(
            uid,
            new PhysShapeCircle(0.35f),
            "hit",
            collisionLayer: (int) CollisionGroup.MobMask,
            body: body);
        ent.System<SharedPhysicsSystem>().SetCanCollide(uid, true, body: body);
        return uid;
    }

    private static EntityUid SpawnHitscan(IEntityManager ent, MapId mapId)
    {
        var scan = ent.SpawnEntity("BasicHitscan", new MapCoordinates(new Vector2(0.5f, 0.5f), mapId));
        ent.GetComponent<HitscanBasicRaycastComponent>(scan).CollisionMask = CollisionGroup.MobMask;
        ent.EnsureComponent<TestListenerComponent>(scan);
        return scan;
    }

    private static void FireAt(IEntityManager ent, EntityUid scan, EntityUid target)
    {
        var ev = new HitscanTraceEvent
        {
            FromCoordinates = ent.GetComponent<TransformComponent>(scan).Coordinates,
            ShotDirection = Vector2.UnitX,
            Gun = scan,
            Target = target,
        };
        ent.EventBus.RaiseLocalEvent(scan, ref ev);
    }
}
