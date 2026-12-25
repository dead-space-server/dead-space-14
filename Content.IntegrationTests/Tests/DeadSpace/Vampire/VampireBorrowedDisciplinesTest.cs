// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.IntegrationTests.Pair;
using Content.Server.DeadSpace.Vampire;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Vampire;

[TestFixture]
public sealed class VampireBorrowedDisciplinesTest
{
    [Test]
    public async Task ASecondAttackerCanTriggerATremereCurseAndReturnDoesNotChargeTwice()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        var entities = server.EntMan;
        EntityUid caster = default;
        EntityUid victim = default;
        EntityUid nearby = default;
        EntityUid attacker = default;

        await server.WaitAssertion(() =>
        {
            FillFloor(pair, map.GridCoords, map.Tile.Tile);
            caster = SpawnClan(entities, map.GridCoords.Offset(new Vector2(0.5f, 0.5f)), "Tremere");
            victim = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(2.5f, 0.5f)));
            nearby = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(3.5f, 0.5f)));
            attacker = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(2.5f, 4.5f)));
            var actions = server.System<SharedActionsSystem>();
            var tremere = entities.GetComponent<VampireComponent>(caster);
            var returnAction = Grant(entities, actions, caster, "VampireSigilReturn", "ActionVampireSigilReturn");
            var blood = tremere.Blood;
            Invoke(entities, actions, caster, returnAction);
            Assert.That(tremere.ReturnSigil.HasValue, Is.True);
            Assert.That(tremere.Blood, Is.EqualTo(blood - 7.5f));
            var transform = server.System<SharedTransformSystem>();
            transform.SetCoordinates(caster, map.GridCoords.Offset(new Vector2(1.5f, 1.5f)));
            Invoke(entities, actions, caster, returnAction);
            Assert.That(tremere.ReturnSigil.HasValue, Is.False);
            Assert.That(tremere.Blood, Is.EqualTo(blood - 7.5f));
            Assert.That(transform.GetWorldPosition(caster), Is.EqualTo(new Vector2(0.5f, 0.5f)));

            var curse = Grant(entities, actions, caster, "VampireBloodDetonation", "ActionVampireBloodDetonation");
            Invoke(entities, actions, caster, curse, victim);
            Assert.That(entities.HasComponent<VampireCursedBloodComponent>(victim), Is.True);
            Hit(server.System<DamageableSystem>(), victim, caster, "Blunt", 3, withOrigin: false);
            Assert.That(entities.GetComponent<VampireCursedBloodComponent>(victim).Triggered, Is.False);
            Hit(server.System<DamageableSystem>(), victim, attacker, "Blunt", 4);
            Assert.That(entities.GetComponent<VampireCursedBloodComponent>(victim).Triggered, Is.True);
        });

        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(Damage(entities, victim, "Piercing"), Is.GreaterThan(25));
            Assert.That(Damage(entities, nearby, "Blunt"), Is.GreaterThan(10));
            Assert.That(Damage(entities, caster, "Blunt"), Is.Zero);
            Assert.That(entities.HasComponent<VampireCursedBloodComponent>(victim), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BrujahChallengeDisarmsAndLivingRamHitsTheBystander()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        var entities = server.EntMan;
        EntityUid victim = default;
        EntityUid bystander = default;

        await server.WaitAssertion(() =>
        {
            FillFloor(pair, map.GridCoords, map.Tile.Tile);
            var caster = SpawnClan(entities, map.GridCoords.Offset(new Vector2(0.5f, 0.5f)), "Brujah");
            victim = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(1.5f, 0.5f)));
            bystander = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(3.5f, 0.5f)));
            var knife = entities.SpawnAtPosition("KitchenKnife", map.GridCoords);
            var hands = server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(victim, knife), Is.True);
            var actions = server.System<SharedActionsSystem>();
            var challenge = Grant(entities, actions, caster, "VampireBloodChallenge", "ActionVampireBloodChallenge");
            Invoke(entities, actions, caster, challenge, victim);
            Assert.That(hands.IsHolding(victim, knife), Is.False);
            Hit(server.System<DamageableSystem>(), victim, caster, "Blunt", 10);
            Assert.That(Damage(entities, victim, "Blunt"), Is.EqualTo(13));

            var ram = Grant(entities, actions, caster, "VampireLivingRam", "ActionVampireLivingRam");
            Invoke(entities, actions, caster, ram, victim);
            Assert.That(entities.HasComponent<VampireRamPayloadComponent>(victim), Is.True);
        });

        await pair.RunTicksSync(16);
        await server.WaitAssertion(() =>
        {
            Assert.That(Damage(entities, victim, "Blunt"), Is.GreaterThan(13));
            Assert.That(Damage(entities, bystander, "Blunt"), Is.GreaterThan(0));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NosferatuDrivesVictimAwayAndEvadesOnlyTwoPhysicalHits()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        var entities = server.EntMan;
        EntityUid victim = default;

        await server.WaitAssertion(() =>
        {
            FillFloor(pair, map.GridCoords, map.Tile.Tile);
            var caster = SpawnClan(entities, map.GridCoords.Offset(new Vector2(0.5f, 0.5f)), "Nosferatu");
            victim = entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(1.5f, 0.5f)));
            var actions = server.System<SharedActionsSystem>();
            var reflex = Grant(entities, actions, caster, "VampireVeiledReflex", "ActionVampireVeiledReflex");
            Invoke(entities, actions, caster, reflex);
            var damage = server.System<DamageableSystem>();
            Hit(damage, caster, victim, "Heat", 5);
            Hit(damage, caster, victim, "Blunt", 10);
            Hit(damage, caster, victim, "Piercing", 10);
            Assert.That(Damage(entities, caster, "Blunt"), Is.Zero);
            Assert.That(Damage(entities, caster, "Piercing"), Is.Zero);
            Assert.That(Damage(entities, caster, "Heat"), Is.GreaterThan(0));
            Hit(damage, caster, victim, "Blunt", 10);
            Assert.That(Damage(entities, caster, "Blunt"), Is.GreaterThan(0));

            var dread = Grant(entities, actions, caster, "VampireDreadFlight", "ActionVampireDreadFlight");
            Invoke(entities, actions, caster, dread, victim);
            Assert.That(server.System<ActionBlockerSystem>().CanMove(victim), Is.False);
        });

        await pair.RunTicksSync(8);
        await server.WaitAssertion(() =>
            Assert.That(server.System<SharedTransformSystem>().GetWorldPosition(victim).X, Is.GreaterThan(1.8f)));
        await pair.RunTicksSync(70);
        await server.WaitAssertion(() => Assert.That(server.System<ActionBlockerSystem>().CanMove(victim), Is.True));
        await pair.CleanReturnAsync();
    }

    private static void FillFloor(TestPair pair, EntityCoordinates origin, Tile tile)
    {
        var maps = pair.Server.System<SharedMapSystem>();
        for (var x = -2; x <= 10; x++)
        for (var y = -2; y <= 7; y++)
                maps.SetTile(pair.TestMap.Grid.Owner, pair.TestMap.Grid.Comp, origin.Offset(new Vector2(x, y)), tile);
    }

    private static EntityUid SpawnClan(IEntityManager entities, EntityCoordinates position, ProtoId<VampireClanPrototype> clan)
    {
        var caster = entities.SpawnAtPosition("MobHuman", position);
        var vampire = entities.EnsureComponent<VampireComponent>(caster);
        var choose = new VampireChooseClanMessage(clan) { Actor = caster };
        entities.EventBus.RaiseLocalEvent(caster, (object) choose, broadcast: true);
        vampire.Blood = vampire.Profile.Capacity;
        return caster;
    }

    private static EntityUid Grant(IEntityManager entities, SharedActionsSystem actions, EntityUid caster,
        ProtoId<VampireLessonPrototype> lesson, EntProtoId prototype)
    {
        var action = actions.AddAction(caster, prototype);
        Assert.That(action.HasValue, Is.True);
        var uid = action.GetValueOrDefault();
        entities.GetComponent<VampireComponent>(caster).Learned.Add(lesson, uid);
        return uid;
    }

    private static void Invoke(IEntityManager entities, SharedActionsSystem actions, EntityUid caster, EntityUid action, EntityUid? target = null)
    {
        var invocation = actions.GetEvent(action);
        Assert.That(invocation, Is.Not.Null);
        invocation.Handled = false;
        invocation.Performer = caster;
        invocation.Action = (action, entities.GetComponent<ActionComponent>(action));
        if (invocation is VampireTargetInvocationEvent directed)
            directed.Target = target.GetValueOrDefault();
        entities.EventBus.RaiseLocalEvent(caster, (object) invocation, broadcast: true);
        Assert.That(invocation.Handled, Is.True, invocation.ToString());
    }

    private static double Damage(IEntityManager entities, EntityUid target, string kind) =>
        entities.GetComponent<DamageableComponent>(target).Damage.DamageDict[kind].Double();

    private static void Hit(DamageableSystem damage, EntityUid target, EntityUid attacker, string kind, int amount, bool withOrigin = true) =>
        damage.TryChangeDamage(target, new DamageSpecifier { DamageDict = { [kind] = amount } }, origin: withOrigin ? attacker : null);
}
