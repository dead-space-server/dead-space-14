// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Vampire;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stealth.Components;
using Content.Shared.StepTrigger.Components;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;
using FinishedDoAfter = Content.Shared.DoAfter.DoAfter;

namespace Content.IntegrationTests.Tests.DeadSpace.Vampire;

[TestFixture]
public sealed class VampireAdminTest
{
    private static readonly EntProtoId FamiliarAction = "ActionVampireFamiliar";

    [Test]
    public async Task MindlessThrallsUseSlotsAndCanReceiveATestMind()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var console = server.ResolveDependency<IConsoleHost>();

        await server.WaitAssertion(() =>
        {
            var body = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var vampire = entities.EnsureComponent<VampireComponent>(body);
            Assert.That(entities.GetComponent<VampireCombatComponent>(body).Elder, Is.EqualTo(entities.GetNetEntity(body)));
            entities.EventBus.RaiseLocalEvent(body, (object) new VampireChooseClanMessage("Nosferatu")
                { Actor = body }, broadcast: true);
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            var minds = server.System<SharedMindSystem>();
            var targets = Enumerable.Range(0, 6)
                .Select(_ => entities.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.5f, 0))))
                .ToArray();

            bool Complete(EntityUid target, VampireRite rite)
            {
                vampire.Blood = vampire.BloodCapacity;
                vampire.LastFedTarget = target;
                vampire.BindingExpires = now + TimeSpan.FromSeconds(90);
                var spell = new VampireRiteDoAfterEvent { Rite = rite };
                spell.DoAfter = new FinishedDoAfter(0,
                    new DoAfterArgs(entities, body, TimeSpan.Zero, spell, body, target: target), now);
                entities.EventBus.RaiseLocalEvent(body, (object) spell, broadcast: true);
                return spell.Handled;
            }

            vampire.LastFedTarget = targets[0];
            vampire.BindingExpires = now + TimeSpan.FromSeconds(90);
            var bind = new VampireRiteActionEvent { Performer = body, Target = targets[0], Rite = VampireRite.Bind };
            entities.EventBus.RaiseLocalEvent(body, (object) bind, broadcast: true);
            Assert.That(bind.Handled, Is.True);

            foreach (var target in targets.Take(5))
            {
                Assert.That(Complete(target, VampireRite.Bind), Is.True);
                Assert.That(minds.TryGetMind(target, out _, out _), Is.False);
                Assert.That(entities.GetComponent<VampireThrallIconComponent>(target).Elder, Is.EqualTo(entities.GetNetEntity(body)));
            }
            Assert.That(vampire.BoundBodies, Has.Count.EqualTo(5));
            Assert.That(Complete(targets[5], VampireRite.Bind), Is.False);

            console.ExecuteCommand($"vampire testmind {entities.GetNetEntity(targets[0])} Clown");
            Assert.That(minds.TryGetMind(targets[0], out var mind, out _), Is.True);
            Assert.That(server.System<Content.Server.Roles.Jobs.JobSystem>().MindHasJobWithId(mind, "Clown"), Is.True);
            Assert.That(vampire.BoundBodies, Has.Count.EqualTo(4));
            Assert.That(vampire.BoundMinds, Does.Contain(mind));
            Assert.That(Complete(targets[5], VampireRite.Bind), Is.False);
            Assert.That(Complete(targets[0], VampireRite.Embrace), Is.True);
            Assert.That(Complete(targets[5], VampireRite.Bind), Is.True);
            Assert.That(vampire.EmbraceRecoveryUntil, Is.GreaterThan(now));
            console.ExecuteCommand($"vampire recovery 0 {entities.GetNetEntity(body)}");
            Assert.That(vampire.EmbraceRecoveryUntil, Is.EqualTo(TimeSpan.Zero));

            Assert.That(Complete(targets[1], VampireRite.Embrace), Is.True);
            Assert.That(entities.GetComponent<VampireComponent>(targets[1]).Fledgling, Is.True);
            Assert.That(entities.GetComponent<VampireCombatComponent>(targets[1]).Elder, Is.EqualTo(entities.GetNetEntity(body)));
            Assert.That(entities.HasComponent<VampireThrallIconComponent>(targets[1]), Is.False);
            Assert.That(minds.TryGetMind(targets[1], out _, out _), Is.False);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminCommandsChangeClanAndUpdateResources()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var console = server.ResolveDependency<IConsoleHost>();

        await server.WaitAssertion(() =>
        {
            var body = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var vampire = entities.EnsureComponent<VampireComponent>(body);
            var net = entities.GetNetEntity(body);
            var session = server.PlayerMan.Sessions.Single();
            server.PlayerMan.SetAttachedEntity(session, body);

            console.GetSessionShell(session).ExecuteCommand("vampire clan Nosferatu");
            Assert.That(vampire.Clan, Is.EqualTo(VampireClan.Nosferatu));
            Assert.That(entities.HasComponent<NosferatuAppearanceComponent>(body), Is.True);

            console.ExecuteCommand($"vampire insight 40 {net}");
            entities.EventBus.RaiseLocalEvent(body, (object) new VampireLearnMessage("VampireObfuscate")
                { Actor = body }, broadcast: true);
            entities.EventBus.RaiseLocalEvent(body, (object) new VampireLearnMessage("VampireBloodMend")
                { Actor = body }, broadcast: true);
            var obsoleteAction = vampire.Learned["VampireObfuscate"].Value;
            var keptAction = vampire.Learned["VampireBloodMend"];
            console.ExecuteCommand($"vampire blood 100 {net}");
            Assert.That(vampire.Blood, Is.EqualTo(65));
            var existing = entities.EnsureComponent<ProtectedFromStepTriggersComponent>(body);
            var cast = new VampireObfuscateActionEvent { Performer = body };
            entities.EventBus.RaiseLocalEvent(body, (object) cast, broadcast: true);
            Assert.That(cast.Handled, Is.True);
            Assert.That(vampire.Blood, Is.EqualTo(57.5f));

            console.ExecuteCommand($"vampire clan Brujah {net}");
            Assert.That(entities.HasComponent<StealthComponent>(body), Is.False);
            Assert.That(entities.GetComponent<ProtectedFromStepTriggersComponent>(body), Is.SameAs(existing));
            Assert.That(vampire.Clan, Is.EqualTo(VampireClan.Brujah));
            Assert.That(entities.HasComponent<NosferatuAppearanceComponent>(body), Is.False);
            Assert.That(vampire.Learned.ContainsKey("VampireObfuscate"), Is.False);
            Assert.That(entities.GetComponent<ActionsComponent>(body).Actions, Does.Not.Contain(obsoleteAction));
            Assert.That(vampire.Learned["VampireBloodMend"], Is.EqualTo(keptAction));
            Assert.That(vampire.Blood, Is.EqualTo(45));

            console.ExecuteCommand($"vampire blood -20 {net}");
            console.ExecuteCommand($"vampire insight 100 {net}");
            var vitals = entities.GetComponent<VampireVitalsComponent>(body);
            Assert.That(vitals.Blood, Is.EqualTo(25));
            Assert.That(vitals.Insight, Is.EqualTo(123));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DeadFamiliarCanBePickedUpAndSurvivesAReplacementSummon()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var corpse = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            var body = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var vampire = entities.EnsureComponent<VampireComponent>(body);
            entities.EventBus.RaiseLocalEvent(body, (object) new VampireChooseClanMessage("Nosferatu")
                { Actor = body }, broadcast: true);
            var hands = server.System<SharedHandsSystem>();
            var actions = server.System<SharedActionsSystem>();
            var summon = actions.AddAction(body, FamiliarAction).Value;
            var spell = (VampireWorldInvocationEvent) actions.GetEvent(summon);
            spell.Target = map.GridCoords.Offset(new Vector2(0.5f, 0.5f));
            actions.PerformAction(body, (summon, entities.GetComponent<ActionComponent>(summon)), spell);
            Assert.That(spell.Handled, Is.True);
            corpse = vampire.Familiar.Value;
            Assert.That(entities.GetComponent<MetaDataComponent>(corpse).EntityName,
                Does.StartWith(Loc.GetString("ent-VampireFamiliarBat")));
            Assert.That(hands.CanPickupAnyHand(body, corpse), Is.False);

            server.System<MobStateSystem>().ChangeMobState(corpse, MobState.Dead);
            Assert.That(entities.HasComponent<ItemComponent>(corpse), Is.True);
            Assert.That(entities.HasComponent<TimedDespawnComponent>(corpse), Is.False);
            var pickup = new InteractHandEvent(body, corpse);
            entities.EventBus.RaiseLocalEvent(corpse, (object) pickup);
            Assert.That(pickup.Handled, Is.True);
            Assert.That(hands.IsHolding(body, corpse), Is.True);

            actions.PerformAction(body, (summon, entities.GetComponent<ActionComponent>(summon)), spell);
            Assert.That(spell.Handled, Is.True);
            Assert.That(vampire.Familiar, Is.Not.EqualTo(corpse));
        });

        await pair.RunTicksSync(3);
        await server.WaitAssertion(() => Assert.That(entities.EntityExists(corpse), Is.True));
        await pair.CleanReturnAsync();
    }
}
