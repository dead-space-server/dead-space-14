// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Actions;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using System.Numerics;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking.Rules.Components;
using Content.Shared.Changeling.Components;
using Content.Shared.Changeling.Systems;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Doors.Components;
using Content.Shared.Prying.Systems;
using Content.Server.DeadSpace.Changeling;
using Content.Server.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Genetics;
using Content.Server.Mind;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Mind;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mindshield.Components;
using Content.Shared.StatusIcon;
using Content.Shared.Mind.Components;
using Content.Shared.Movement.Components;
using Content.Shared.SSDIndicator;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Stunnable;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

using static Content.IntegrationTests.Tests.DeadSpace.Changeling.ChangelingTestReserve;

namespace Content.IntegrationTests.Tests.DeadSpace.Changeling;

[TestFixture]
public sealed class ChromosomeTest
{
    private static void Command(IEntityManager em, EntityUid host, ChangelingGenomeCommand command, ChangelingForm gene)
    {
        em.EventBus.RaiseLocalEvent(host, new ChangelingGenomeMessage(command, gene)
        {
            Actor = host,
            UiKey = ChangelingEvolutionUi.Key,
        });
    }

    private static EntityUid Action(IEntityManager em, EntityUid host, string prototype) =>
        em.System<SharedActionsSystem>().GetActions(host).Single(a => em.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID == prototype);

    private static bool Target(IEntityManager em, EntityUid owner, EntityUid target, ChangelingPower power)
    {
        var cast = new ChangelingEntityPowerEvent { Performer = owner, Target = target, Power = power };
        em.EventBus.RaiseLocalEvent(owner, cast);
        return cast.Handled;
    }

    [TestCase(ChangelingForm.Envy, ChangelingForm.Hunger)]
    [TestCase(ChangelingForm.Hunger, ChangelingForm.Envy)]
    public async Task ImplantAddsActionsAndPreservesTheExistingOnes(ChangelingForm first, ChangelingForm second)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var oldAction = EntityUid.Invalid;
        var mindId = EntityUid.Invalid;
        var original = first == ChangelingForm.Envy ? "ActionChangelingTransform" : "ActionChangelingDevour";
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            mindId = mind.Owner;
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, first);
            var genome = em.GetComponent<ChangelingGenomeComponent>(mind);
            oldAction = Action(em, host, original);
            Assert.That(em.GetComponent<ChangelingEvolutionComponent>(host).DrainAction, Is.Null);
            if (first == ChangelingForm.Envy)
            {
                var donor = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.9f, 0)));
                var sting = new Content.Shared.Changeling.Systems.ChangelingStingDnaEvent { Performer = host, Target = donor };
                em.EventBus.RaiseLocalEvent(host, sting);
                Assert.That(sting.Handled, Is.True);
                Assert.That(em.GetComponent<GenomeComponent>(donor).Active, Has.Count.EqualTo(2));
                Assert.That(server.System<Content.Shared.Changeling.Systems.SharedChangelingIdentitySystem>()
                    .HasIdentity(host, donor), Is.True);
            }
            Command(em, host, ChangelingGenomeCommand.Select, second);
            Assert.That(genome.Primary, Is.EqualTo(first));
            Assert.That(genome.Forms, Is.EquivalentTo(new[] { first }));
            SetReserve(em, host, 40);
            genome.Samples.Add(second);
            Command(em, host, ChangelingGenomeCommand.Implant, second);
            Assert.That(genome.Forms.Contains(second), Is.False);
        });
        await server.WaitRunTicks(ticks * 2);
        await server.WaitAssertion(() =>
        {
            var genome = em.GetComponent<ChangelingGenomeComponent>(mindId);
            Assert.That(genome.Forms, Is.EquivalentTo(new[] { first, second }));
            Assert.That(genome.Samples, Is.Empty);
            Assert.That(Reserve(em, host), Is.EqualTo(51).Within(0.1));
            Assert.That(Action(em, host, original), Is.EqualTo(oldAction));
            Assert.That(Action(em, host, "ActionChangelingTransform"), Is.Not.EqualTo(EntityUid.Invalid));
            Assert.That(Action(em, host, "ActionChangelingDevour"), Is.Not.EqualTo(EntityUid.Invalid));
            Assert.That(Action(em, host, "ActionChangelingQuickForm"), Is.Not.EqualTo(EntityUid.Invalid));
            Command(em, host, ChangelingGenomeCommand.Select, second);
            Command(em, host, ChangelingGenomeCommand.Implant, second);
            Assert.That(Reserve(em, host), Is.EqualTo(51).Within(0.1));
            Assert.That(genome.Primary, Is.EqualTo(first));
            var wheel = new ChangelingQuickFormActionEvent { Performer = host };
            em.EventBus.RaiseLocalEvent(host, wheel);
            Assert.That(wheel.Handled, Is.True);
            Assert.That(server.System<SharedUserInterfaceSystem>().TryGetUiState<ChangelingGenomeState>(host,
                ChangelingEvolutionUi.Quick, out var state), Is.True);
            Assert.That(state.Genes.Count(g => g.Open), Is.EqualTo(2));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman")]
    [TestCase("MobMonkey")]
    public async Task WormEatsACatThenOccupiesACorpse(string species)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var mind = EntityUid.Invalid;
        var worm = EntityUid.Invalid;
        var target = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            mind = minds.CreateMind(null, "ling").Owner;
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            var escape = new ChangelingEscapeActionEvent { Performer = host };
            em.EventBus.RaiseLocalEvent(host, escape);
            worm = em.GetComponent<MindComponent>(mind).OwnedEntity.Value;
            Assert.That(Reserve(em, worm), Is.Zero);
            Assert.That(Action(em, worm, "ActionChangelingStasisWeak"), Is.Not.EqualTo(EntityUid.Invalid));
            var states = server.System<Content.Shared.Mobs.Systems.MobStateSystem>();
            var cat = em.SpawnAtPosition("MobCat", map.GridCoords.Offset(new Vector2(0.9f, 0)));
            states.ChangeMobState(cat, Content.Shared.Mobs.MobState.Dead);
            Assert.That(Target(em, worm, cat, ChangelingPower.Eat), Is.True);
        });
        await server.WaitRunTicks(ticks * 5);
        await server.WaitAssertion(() =>
        {
            Assert.That(Reserve(em, worm), Is.EqualTo(26f));
            var states = server.System<Content.Shared.Mobs.Systems.MobStateSystem>();
            target = em.SpawnAtPosition(species, map.GridCoords.Offset(new Vector2(0.9f, 0)));
            states.ChangeMobState(target, Content.Shared.Mobs.MobState.Dead);
            Assert.That(Target(em, worm, target, ChangelingPower.Occupy), Is.False);
            SetReserve(em, worm, 60);
            Assert.That(Target(em, worm, target, ChangelingPower.Occupy), Is.True);
        });
        await server.WaitRunTicks(ticks * 5 + 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(target));
            Assert.That(server.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsAlive(target), Is.True);
            Assert.That(Reserve(em, target), Is.InRange(20f, 21f));
            Assert.That(em.GetComponent<ChangelingGenomeComponent>(mind).Forms, Does.Contain(ChangelingForm.Wrath));
            Assert.That(em.EntityExists(worm), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EnvyRemembersCommonAnimalsAndMasksOnlyTheHud()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Envy);
            var cat = em.SpawnAtPosition("MobCat", map.GridCoords);
            var lizard = em.SpawnAtPosition("MobLizard", map.GridCoords);
            server.System<Content.Shared.Mobs.Systems.MobStateSystem>().ChangeMobState(cat, Content.Shared.Mobs.MobState.Dead);
            Assert.That(Target(em, host, cat, ChangelingPower.RecordFauna), Is.True);
            Assert.That(Target(em, host, lizard, ChangelingPower.RecordFauna), Is.True);
            var real = em.GetComponent<Content.Shared.StatusIcon.Components.JobStatusComponent>(host).JobStatusIcon;
            void Mask(string icon) => em.EventBus.RaiseLocalEvent(host,
                new ChangelingGenomeMessage(ChangelingGenomeCommand.JobIcon, morph: icon)
                {
                    Actor = host,
                    UiKey = ChangelingEvolutionUi.Key,
                });
            Mask("JobIconCaptain");
            Assert.That(em.GetComponent<ChangelingJobMaskComponent>(host).Icon, Is.EqualTo("JobIconCaptain"));
            Mask("BadIcon");
            Assert.That(em.GetComponent<ChangelingJobMaskComponent>(host).Icon, Is.EqualTo("JobIconCaptain"));
            Assert.That(em.GetComponent<Content.Shared.StatusIcon.Components.JobStatusComponent>(host).JobStatusIcon, Is.EqualTo(real));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BroodFollowsAndTakesOrdersWithoutGrowingPastThree()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var host = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Hunger);
            Assert.That(Invoke(em, host, ChangelingPower.Brood), Is.True);
            Assert.That(Invoke(em, host, ChangelingPower.Brood), Is.False);
            var brood = em.GetComponent<ChangelingBroodComponent>(host);
            Assert.That(brood.Worms, Has.Count.EqualTo(3));
            var enemy = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(1f, 0)));
            var point = new Content.Shared.Pointing.AfterPointedAtEvent(enemy);
            em.EventBus.RaiseLocalEvent(host, ref point);
            Assert.That(brood.Target, Is.EqualTo(enemy));
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            var recall = new Content.Shared.Pointing.AfterPointedAtEvent(host);
            em.EventBus.RaiseLocalEvent(host, ref recall);
            Assert.That(em.GetComponent<ChangelingBroodComponent>(host).Target, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RecruitmentRechecksMindshieldAndBindsOnlyOneMind()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var victim = EntityUid.Invalid;
        var victimMind = EntityUid.Invalid;
        var ling = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            ling = minds.CreateMind(null, "ling").Owner;
            minds.TransferTo(ling, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Lust);
            victim = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(1f, 0)));
            victimMind = minds.CreateMind(null, "victim").Owner;
            minds.TransferTo(victimMind, victim);
            Assert.That(Target(em, host, victim, ChangelingPower.Recruit), Is.True);
            em.EnsureComponent<MindShieldComponent>(victim);
        });
        await server.WaitRunTicks(ticks * 5 + 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<ChangelingGenomeComponent>(ling).Thrall, Is.Null);
            em.RemoveComponent<MindShieldComponent>(victim);
            Assert.That(Target(em, host, victim, ChangelingPower.Recruit), Is.True);
        });
        await server.WaitRunTicks(ticks * 5 + 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<ChangelingGenomeComponent>(ling).Thrall, Is.EqualTo(victimMind));
            var other = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(-1f, 0)));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "other"), other);
            Assert.That(Target(em, host, other, ChangelingPower.Recruit), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellFollowsOwnerAndCocoonDoesNotHideTheMenu()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Greed);
            Assert.That(Invoke(em, host, ChangelingPower.Carapace), Is.True);
            var shell = em.GetComponent<ChangelingCarapaceComponent>(host);
            Assert.That(em.GetComponent<TransformComponent>(shell.Visual.Value).ParentUid, Is.EqualTo(host));
            var stamina = server.System<SharedStaminaSystem>();
            stamina.TakeStaminaDamage(host, 50f);
            Assert.That(Invoke(em, host, ChangelingPower.ShedShell), Is.True);
            Assert.That(stamina.GetStaminaDamage(host), Is.Zero);
            var stasis = server.System<RegenerativeStasisSystem>();
            var action = Action(em, host, "ActionChangelingStasis");
            stasis.EnterStasis(action, host);
            Assert.That(em.HasComponent<ChangelingCocoonedComponent>(host), Is.True);
            Assert.That(em.GetComponent<Content.Shared.Hands.Components.HandsComponent>(host).CanBeStripped, Is.True);
            stasis.ExitStasis(action, host);
            Assert.That(em.HasComponent<ChangelingCocoonedComponent>(host), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HeadlessWrathCanEscapeAndRegrowALivingBody()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var mind = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            mind = minds.CreateMind(null, "ling").Owner;
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            Assert.That(server.System<LimbWoundSystem>().Amputate(host, LimbZone.Head), Is.True);
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(host));
            server.System<Content.Shared.Mobs.Systems.MobStateSystem>().ChangeMobState(host, Content.Shared.Mobs.MobState.Dead);
            var escape = Action(em, host, "ActionChangelingEscape");
            server.System<SharedActionsSystem>().PerformAction(host, (escape, em.GetComponent<ActionComponent>(escape)), predicted: false);
            var worm = em.GetComponent<MindComponent>(mind).OwnedEntity.Value;
            Assert.That(em.GetComponent<ChangelingEvolutionComponent>(worm).Worm, Is.True);
            SetReserve(em, worm, 80);
            Command(em, worm, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
        });
        await server.WaitRunTicks(ticks * 5 + 6);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(host));
            Assert.That(server.System<LimbWoundSystem>().HasPart(host, LimbZone.Head), Is.True);
            Assert.That(server.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsAlive(host), Is.True);
            Assert.That(Reserve(em, host), Is.LessThan(1f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChitinAndShadowTrapHaveIndependentDurations()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var victim = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 5; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            var host = em.SpawnAtPosition("MobLing", Cell(0));
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
            genome.Primary = ChangelingForm.Wrath;
            genome.Forms.UnionWith([ChangelingForm.Wrath, ChangelingForm.Pride]);
            minds.TransferTo(mind, host);
            Assert.That(Invoke(em, host, ChangelingPower.FollowThrough), Is.True);
            var armor = em.GetComponent<ChangelingChitinComponent>(host);
            Assert.That(armor.End - server.ResolveDependency<IGameTiming>().CurTime, Is.EqualTo(System.TimeSpan.FromSeconds(50)));
            Assert.That(em.GetComponent<ActionComponent>(Action(em, host, "ActionChangelingFollowThrough")).UseDelay,
                Is.EqualTo(System.TimeSpan.FromSeconds(80)));
            Assert.That(em.HasComponent<ChangelingAbsoluteEyeComponent>(host), Is.False);
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowTrap), Is.False);
            var lamp = em.SpawnAtPosition(null, Cell(0).Offset(new Vector2(0, 3)));
            var source = em.EnsureComponent<Robust.Server.GameObjects.PointLightComponent>(lamp);
            var lights = server.System<SharedPointLightSystem>();
            lights.SetRadius(lamp, 5, source);
            lights.SetEnabled(lamp, true, source);
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowTrap), Is.True);
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowTrap), Is.False);
            victim = em.SpawnAtPosition("MobHuman", Cell(2));
        });
        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
            Assert.That(server.System<Content.Shared.StatusEffectNew.StatusEffectsSystem>()
                .HasStatusEffect(victim, Content.Shared.Movement.Systems.MovementModStatusSystem.TaserSlowdown), Is.True));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LastResortLeavesADeadBodyAsALivingWorm()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            var states = server.System<Content.Shared.Mobs.Systems.MobStateSystem>();
            states.ChangeMobState(host, Content.Shared.Mobs.MobState.Dead);
            Assert.That(states.IsDead(host), Is.True);
            var escape = Action(em, host, "ActionChangelingEscape");
            server.System<SharedActionsSystem>().PerformAction(host, (escape, em.GetComponent<ActionComponent>(escape)), predicted: false);
            var worm = mind.Comp.OwnedEntity.Value;
            Assert.That(em.GetComponent<ChangelingEvolutionComponent>(worm).Worm, Is.True);
            Assert.That(states.IsAlive(worm), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DrainSamplesTheSameCarrierWithoutTakingTheirIdentity()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var victim = EntityUid.Invalid;
        var mindId = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            mindId = minds.CreateMind(null, "ling").Owner;
            minds.TransferTo(mindId, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            Assert.That(Action(em, host, "ActionChangelingDrainGenome"), Is.Not.EqualTo(EntityUid.Invalid));
            victim = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.9f, 0)));
            var carrier = minds.CreateMind(null, "carrier");
            minds.TransferTo(carrier, victim);
            var genome = em.GetComponent<ChangelingGenomeComponent>(mindId);
            genome.Donors[carrier.Owner] = ChangelingForm.Envy;
            genome.DonorBodies[carrier.Owner] = victim;
            server.System<Content.Shared.Mobs.Systems.MobStateSystem>().ChangeMobState(victim, Content.Shared.Mobs.MobState.Dead);
            var drain = new ChangelingDrainGenomeEvent { Performer = host, Target = victim };
            em.EventBus.RaiseLocalEvent(host, drain);
            Assert.That(drain.Handled, Is.True);
            Assert.That(genome.Samples, Is.Empty);
        });
        await server.WaitRunTicks(ticks * 5 + 2);
        await server.WaitAssertion(() =>
        {
            var genome = em.GetComponent<ChangelingGenomeComponent>(mindId);
            Assert.That(genome.Samples, Does.Contain(ChangelingForm.Envy));
            var damage = em.GetComponent<Content.Shared.Damage.Components.DamageableComponent>(victim).Damage;
            Assert.That(damage.DamageDict["Caustic"].Float(), Is.EqualTo(50));
            Assert.That(damage.DamageDict["Cellular"].Float(), Is.EqualTo(25));
            Assert.That(server.System<SharedChangelingIdentitySystem>().HasIdentity(host, victim), Is.False);
            Command(em, host, ChangelingGenomeCommand.Implant, ChangelingForm.Envy);
        });
        await server.WaitRunTicks(ticks * 2);
        await server.WaitAssertion(() =>
            Assert.That(em.GetComponent<ChangelingEvolutionComponent>(host).DrainAction, Is.Null));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DrainRejectsConsciousCarriersBeforeAndDuringExtraction()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var victim = EntityUid.Invalid;
        var mindId = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            mindId = minds.CreateMind(null, "ling").Owner;
            minds.TransferTo(mindId, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            victim = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.9f, 0)));
            var carrier = minds.CreateMind(null, "carrier");
            minds.TransferTo(carrier, victim);
            var genome = em.GetComponent<ChangelingGenomeComponent>(mindId);
            genome.Donors[carrier.Owner] = ChangelingForm.Envy;
            genome.DonorBodies[carrier.Owner] = victim;
            server.System<Content.Shared.Mobs.Systems.MobStateSystem>().ChangeMobState(victim, Content.Shared.Mobs.MobState.Dead);
            var drain = new ChangelingDrainGenomeEvent { Performer = host, Target = victim };
            em.EventBus.RaiseLocalEvent(host, drain);
            Assert.That(drain.Handled, Is.True);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
            server.System<Content.Shared.Mobs.Systems.MobStateSystem>()
                .ChangeMobState(victim, Content.Shared.Mobs.MobState.Alive));
        await server.WaitRunTicks(ticks * 4 + 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsAlive(victim), Is.True);
            Assert.That(em.GetComponent<ChangelingGenomeComponent>(mindId).Samples, Is.Empty);
            var damage = em.GetComponent<Content.Shared.Damage.Components.DamageableComponent>(victim).Damage;
            Assert.That(damage.DamageDict.GetValueOrDefault("Caustic").Float(), Is.Zero);
            Assert.That(damage.DamageDict.GetValueOrDefault("Cellular").Float(), Is.Zero);
            var drain = new ChangelingDrainGenomeEvent { Performer = host, Target = victim };
            em.EventBus.RaiseLocalEvent(host, drain);
            Assert.That(drain.Handled, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SynergiesApplyOnlyToTheSelectedPair()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        var host = EntityUid.Invalid;
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x) => new(grid.Grid.Owner, x + 0.5f, 0.5f);
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 10; x++)
                em.System<SharedMapSystem>().SetTile(grid.Grid.Owner, grid.Grid.Comp, new Vector2i(x, 0), grid.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            var target = em.SpawnAtPosition("MobHuman", Cell(1));
            var minds = em.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
            genome.Primary = ChangelingForm.Pride;
            genome.Forms.UnionWith(System.Enum.GetValues<ChangelingForm>());
            minds.TransferTo(mind, host);
            void Select(ChangelingPair selection)
            {
                em.EventBus.RaiseLocalEvent(host, new ChangelingGenomeMessage(ChangelingGenomeCommand.Pair,
                    morph: selection.ToString()) { Actor = host, UiKey = ChangelingEvolutionUi.Key });
                Assert.That(genome.Profile.Pair, Is.EqualTo(selection));
            }

            SetReserve(em, host, 55);
            var hit = new Content.Shared.Weapons.Melee.Events.AttackedEvent(host, host, Cell(1));
            em.EventBus.RaiseLocalEvent(target, hit);
            Assert.That(Reserve(em, host), Is.EqualTo(55));
            Select(ChangelingPair.Feast);
            foreach (var invalid in new[] { "1", new string(' ', 81) + "Siren", "Siren, Bastion" })
            {
                em.EventBus.RaiseLocalEvent(host, new ChangelingGenomeMessage(ChangelingGenomeCommand.Pair,
                    morph: invalid) { Actor = host, UiKey = ChangelingEvolutionUi.Key });
                Assert.That(genome.Profile.Pair, Is.EqualTo(ChangelingPair.Feast));
            }
            em.EventBus.RaiseLocalEvent(target, hit);
            em.EventBus.RaiseLocalEvent(target, hit);
            Assert.That(Reserve(em, host), Is.EqualTo(58));
            Select(ChangelingPair.Siren);
            var lamp = em.SpawnAtPosition(null, Cell(0).Offset(new Vector2(0, 3)));
            var source = em.EnsureComponent<Robust.Server.GameObjects.PointLightComponent>(lamp);
            var lights = em.System<SharedPointLightSystem>();
            lights.SetRadius(lamp, 5, source);
            lights.SetEnabled(lamp, true, source);
            var shade = em.System<SharedChangelingShadowSystem>();
            Assert.That(shade.HasShadow<Robust.Server.GameObjects.PointLightComponent>(Cell(2)), Is.True);
            Assert.That(shade.CanReach<Robust.Server.GameObjects.PointLightComponent>(host, Cell(2), 7), Is.True);
            Assert.That(shade.CanReach<Robust.Server.GameObjects.PointLightComponent>(host, Cell(1), 5), Is.True);
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowEye), Is.True);
            Assert.That(Invoke(em, host, ChangelingPower.ViewEye), Is.True);
            var link = em.GetComponent<ChangelingCompelledComponent>(target);
            Assert.That(link.Source, Is.EqualTo(em.GetComponent<ChangelingRemoteEyeComponent>(host).Marker));
            Assert.That(link.Controller, Is.EqualTo(host));
            Assert.That(Invoke(em, host, ChangelingPower.ViewEye), Is.True);
            Select(ChangelingPair.Pit);
            Assert.That(Target(em, host, target, ChangelingPower.ShadowSnare), Is.True);
            Assert.That(em.GetComponent<TransformComponent>(target).Coordinates.X, Is.EqualTo(Cell(0).X));
            var check = new Content.Shared.Changeling.ShadowMealCheck(target);
            em.EventBus.RaiseLocalEvent(host, ref check);
            Assert.That(check.Allowed, Is.True);
            lights.SetEnabled(lamp, false, source);
            em.EventBus.RaiseLocalEvent(host, ref check);
            Assert.That(check.Allowed, Is.False);
            Select(ChangelingPair.Bastion);
            Assert.That(CastAt(em, host, Cell(10), ChangelingPower.Rush), Is.True);
        });
        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<ChangelingCarapaceComponent>(host), Is.True);
            Assert.That(em.GetComponent<TransformComponent>(host).Coordinates.X, Is.GreaterThan(9f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BrawlDoublesChaseWithoutHurtingTheirTarget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        await server.WaitAssertion(() =>
        {
            EntityCoordinates Cell(int x) => new(grid.Grid.Owner, x + 0.5f, 0.5f);
            em.System<SharedMapSystem>().SetTile(grid.Grid.Owner, grid.Grid.Comp, new Vector2i(1, 0), grid.Tile.Tile);
            var host = em.SpawnAtPosition("MobLing", Cell(0));
            var target = em.SpawnAtPosition("MobHuman", Cell(1));
            var minds = em.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
            genome.Primary = ChangelingForm.Wrath;
            genome.Forms.UnionWith([ChangelingForm.Wrath, ChangelingForm.Honk]);
            genome.Profile.Pair = ChangelingPair.Brawl;
            minds.TransferTo(mind, host);
            Assert.That(Invoke(em, host, ChangelingPower.HonkExit), Is.True);
            var copies = em.EntityQueryEnumerator<ChangelingHonkDoubleComponent>();
            var count = 0;
            while (copies.MoveNext(out _, out var copy))
            {
                if (copy.Brawler != host)
                    continue;
                Assert.That(copy.Heading, Is.EqualTo(Direction.East));
                count++;
            }
            Assert.That(count, Is.EqualTo(2));
            Assert.That(em.GetComponent<Content.Shared.Damage.Components.DamageableComponent>(target).TotalDamage.Float(), Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PairRequiresBothGenesAndLentFaceRestoresItsTarget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var user = Spawn("MobLing");
            var target = Spawn("MobHuman");
            var ipc = Spawn("MobIPC");
            var meta = em.System<MetaDataSystem>();
            meta.SetEntityName(user, "Mirror");
            meta.SetEntityName(target, "Witness");
            var minds = em.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
            var system = em.System<ChangelingEvolutionSystem>();
            genome.Primary = ChangelingForm.Envy;
            genome.Forms.Add(ChangelingForm.Envy);
            minds.TransferTo(mind, user);
            void SelectPair(ChangelingPair selection) =>
                system.ConfigurePair(user, genome, ChangelingGenomeCommand.Pair, selection.ToString());
            SelectPair(ChangelingPair.Masquerade);
            Assert.That(genome.Profile.Pair, Is.EqualTo(ChangelingPair.None));
            genome.Forms.Add(ChangelingForm.Lust);
            SelectPair(ChangelingPair.Masquerade);
            Assert.That(genome.Profile.Pair, Is.EqualTo(ChangelingPair.Masquerade));
            system.ConfigurePair(user, genome, ChangelingGenomeCommand.Face, "9999999");
            Assert.That(genome.Profile.Face, Is.Null);
            Assert.That(system.LendFace(user, genome, ipc), Is.False);
            Assert.That(system.LendFace(user, genome, target), Is.True);
            Assert.That(em.GetComponent<MetaDataComponent>(target).EntityName, Is.EqualTo("Mirror"));
            Assert.That(system.LendFace(user, genome, target), Is.False);
            em.RemoveComponent<ChangelingLentFaceComponent>(target);
            Assert.That(em.GetComponent<MetaDataComponent>(target).EntityName, Is.EqualTo("Witness"));
            genome.Forms.UnionWith(System.Enum.GetValues<ChangelingForm>());
            foreach (var selection in System.Enum.GetValues<ChangelingPair>())
            {
                SelectPair(selection);
                Assert.That(genome.Profile.Pair, Is.EqualTo(selection));
            }
            Assert.That(ChangelingPairs.Available((ChangelingPair) 255, genome.Forms), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EveryGeneCoexistsAndAllUltimatesShareOneClock()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var em = server.EntMan;
        var host = EntityUid.Invalid;
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
            genome.Primary = ChangelingForm.Wrath;
            genome.Forms.UnionWith(System.Enum.GetValues<ChangelingForm>());
            minds.TransferTo(mind, host);
            var skills = server.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<ChangelingFormPrototype>()
                .SelectMany(ChangelingSkills.Abilities).ToArray();
            Assert.That(skills.Distinct().Count(), Is.EqualTo(60));
            foreach (var id in skills)
                Assert.That(Action(em, host, id.Id), Is.Not.EqualTo(EntityUid.Invalid), id.Id);
            var armor = Action(em, host, "ActionChangelingAbsoluteShield");
            var actions = server.System<SharedActionsSystem>();
            actions.PerformAction(host, (armor, em.GetComponent<ActionComponent>(armor)), predicted: false);
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            Assert.That(genome.UltimateReady, Is.EqualTo(now + ChangelingSkills.Recovery));
            Assert.That(Reserve(em, host), Is.EqualTo(72));
            Assert.That(em.HasComponent<ChangelingDiamondComponent>(host));
            var ultimates = skills.Where(id => ChangelingSkills.UltimateCost(id.Id) > 0).ToArray();
            Assert.That(ultimates.Length, Is.EqualTo(8));
            foreach (var id in ultimates)
            {
                var timer = em.GetComponent<ActionComponent>(Action(em, host, id.Id)).Cooldown;
                Assert.That(timer?.End, Is.EqualTo(genome.UltimateReady), id.Id);
            }
            SetReserve(em, host, 100);
            var eye = new ChangelingInstantPowerEvent { Performer = host, Power = ChangelingPower.Eye };
            em.EventBus.RaiseLocalEvent(host, eye);
            Assert.That(eye.Handled, Is.False);
            Assert.That(Reserve(em, host), Is.EqualTo(100));
        });
        await server.WaitRunTicks(ticks * 8);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<ChangelingDiamondComponent>(host), Is.False);
            Assert.That(em.HasComponent<ChangelingCarapaceComponent>(host), Is.False);
            Assert.That(em.GetComponent<ActionComponent>(Action(em, host, "ActionChangelingAbsoluteEye")).Cooldown, Is.Not.Null);
        });
        await pair.CleanReturnAsync();
    }

    private static IEnumerable<Control> Tree(Control root)
    {
        yield return root;
        foreach (var child in root.Children)
        foreach (var item in Tree(child))
            yield return item;
    }

    [TestCase(0, 0)]
    [TestCase(25, 0)]
    [TestCase(25, 1)]
    [TestCase(25, 30)]
    public async Task WormRegrowthThroughHotbarRespectsCriticalStateAndInterruptions(int injury, int interruption)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var worm = EntityUid.Invalid;
        var mind = EntityUid.Invalid;
        void Hit(int amount)
        {
            var damage = new DamageSpecifier();
            damage.DamageDict.Add("Blunt", amount);
            server.System<DamageableSystem>().TryChangeDamage(worm, damage, ignoreResistances: true);
        }

        await server.WaitAssertion(() =>
        {
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<Content.Server.GameTicking.GameTicker>().PlayerJoinGame(player, silent: true);
            var atmosphere = new float[Atmospherics.AdjustedNumberOfGases];
            atmosphere[(int) Gas.Oxygen] = 21.824779f;
            atmosphere[(int) Gas.Nitrogen] = 82.10312f;
            server.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, new GasMixture(atmosphere, Atmospherics.T20C));
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            mind = minds.CreateMind(player.UserId, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            var escape = new ChangelingEscapeActionEvent { Performer = host };
            em.EventBus.RaiseLocalEvent(host, escape);
            Assert.That(escape.Handled, Is.True);
            worm = em.GetComponent<MindComponent>(mind).OwnedEntity.Value;
            if (injury > 0)
                Hit(injury);
            Assert.That(server.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsCritical(worm), Is.EqualTo(injury > 0));
            Assert.That(Reserve(em, worm), Is.Zero);
            SetReserve(em, worm, 79);
            Command(em, worm, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            Assert.That(em.HasComponent<Content.Shared.DoAfter.ActiveDoAfterComponent>(worm), Is.False);
            SetReserve(em, worm, 100);
        });
        await pair.RunTicksSync(16);
        await client.WaitAssertion(() =>
        {
            var actions = client.System<Content.Client.Actions.ActionsSystem>();
            var action = actions.GetClientActions().Single(a =>
                client.EntMan.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID == "ActionChangelingWormGenome");
            actions.TriggerAction(action);
        });
        await pair.RunTicksSync(12);
        await server.WaitAssertion(() =>
            Assert.That(server.System<SharedUserInterfaceSystem>().IsUiOpen(worm, ChangelingEvolutionUi.Key), Is.True));
        await client.WaitAssertion(() =>
        {
            var ui = client.ResolveDependency<IUserInterfaceManager>();
            var text = Robust.Shared.Localization.Loc.GetString("changeling-genome-grow");
            var grow = Tree(ui.RootControl).OfType<Robust.Client.UserInterface.Controls.Button>().Single(b => b.Text == text);
            Assert.That(grow.Disabled, Is.False);
            if (grow.Size.X == 0)
            {
                var size = new Vector2(220, 32);
                grow.Measure(size);
                grow.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
            }
            Content.IntegrationTests.Tests.DeadSpace.Genetics.GeneticsWindowTest.Click(grow);
        });
        await pair.RunTicksSync(6);
        await server.WaitAssertion(() =>
        {
            var action = em.GetComponent<Content.Shared.DoAfter.DoAfterComponent>(worm).DoAfters.Values
                .Single(x => x.Args.Event is ChangelingGenomeDoAfterEvent);
            Assert.That(action.Args.Delay.TotalSeconds, Is.EqualTo(injury > 0 ? 10 : 5).Within(0.01));
            if (interruption > 0)
                Hit(interruption);
        });
        await pair.RunTicksSync(ticks * (injury > 0 ? 10 : 5) + 10);
        await server.WaitAssertion(() =>
        {
            var body = em.GetComponent<MindComponent>(mind).OwnedEntity;
            if (interruption == 0)
            {
                Assert.That(body, Is.EqualTo(host));
                Assert.That(server.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsAlive(host), Is.True);
                Assert.That(Reserve(em, host), Is.InRange(20f, 35f));
            }
            else
            {
                Assert.That(body, Is.Not.EqualTo(host));
                Assert.That(server.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsDead(worm), Is.EqualTo(interruption >= 25));
                Assert.That(Reserve(em, worm), Is.EqualTo(100f));
                Assert.That(em.HasComponent<Content.Shared.DoAfter.ActiveDoAfterComponent>(worm), Is.False);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ClientOpensBothAbilityRingsWithoutSwitchingBody()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        var host = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<Content.Server.GameTicking.GameTicker>().PlayerJoinGame(player, silent: true);
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(player.UserId, "ling");
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
            genome.Primary = ChangelingForm.Greed;
            genome.Forms.UnionWith(new[] { ChangelingForm.Greed, ChangelingForm.Lust });
            genome.Samples.Add(ChangelingForm.Wrath);
            em.RemoveComponent<Content.Server.Atmos.Components.BarotraumaComponent>(host);
            minds.TransferTo(mind, host);
        });
        await pair.RunTicksSync(16);
        await server.WaitAssertion(() =>
        {
            var shell = new ChangelingInstantPowerEvent { Performer = host, Power = ChangelingPower.Carapace };
            em.EventBus.RaiseLocalEvent(host, shell);
            Assert.That(shell.Handled, Is.True);
            Assert.That(server.System<SharedStunSystem>().TryUpdateStunDuration(host, System.TimeSpan.FromSeconds(3)), Is.True);
        });
        await pair.RunTicksSync(6);
        await client.WaitAssertion(() =>
        {
            var actions = client.System<Content.Client.Actions.ActionsSystem>();
            var wheel = actions.GetClientActions().Single(a =>
                client.EntMan.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID == "ActionChangelingQuickForm");
            actions.TriggerAction(wheel);
        });
        await pair.RunTicksSync(18);
        await server.WaitAssertion(() =>
        {
            var ui = server.System<SharedUserInterfaceSystem>();
            Assert.That(ui.IsUiOpen(host, ChangelingEvolutionUi.Quick), Is.True);
            Assert.That(ui.TryOpenUi(host, ChangelingEvolutionUi.Key, host), Is.False);
            var other = em.SpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(ui.TryOpenUi(host, ChangelingEvolutionUi.Quick, other), Is.False);
        });
        await client.WaitAssertion(() =>
        {
            var ui = client.ResolveDependency<IUserInterfaceManager>();
            var wheel = Tree(ui.RootControl).OfType<SimpleRadialMenu>().Single();
            var branches = Tree(wheel).OfType<RadialMenuButton>().Where(b => b.TargetLayer != null).ToArray();
            Assert.That(branches.Length, Is.EqualTo(2));
            Assert.That(branches.Select(branch => branch.TargetLayer.ChildCount), Is.EquivalentTo(new[] { 7, 8 }));
            var skill = Tree(wheel).OfType<RadialMenuButton>().First(button => button.ToolTip?.Contains("110") == true);
            Assert.That(skill.TooltipSupplier, Is.Not.Null);
            var card = skill.TooltipSupplier!(skill);
            Assert.That(card, Is.Not.Null);
            Assert.That(card.MinWidth, Is.EqualTo(card.MaxWidth));
            Assert.That(Tree(card).All(control => control.MouseFilter == Control.MouseFilterMode.Ignore), Is.True);
            Assert.That(Tree(wheel).OfType<Content.Client.DeadSpace.Changeling.ChangelingClock>()
                .Count(clock => clock.Skill != null), Is.EqualTo(15));
            wheel.Close();
            var shed = client.System<Content.Client.Actions.ActionsSystem>().GetClientActions().Single(a =>
                client.EntMan.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID == "ActionChangelingShedShell");
            ui.GetUIController<ActionUIController>().TriggerOwnedAction(shed.Owner);
        });
        await pair.RunTicksSync(16);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<ChangelingCarapaceComponent>(host), Is.False);
            Assert.That(em.HasComponent<StunnedComponent>(host), Is.False);
        });
        await client.WaitAssertion(() =>
        {
            var ui = client.ResolveDependency<IUserInterfaceManager>();
            var shield = client.System<Content.Client.Actions.ActionsSystem>().GetClientActions().Single(a =>
                client.EntMan.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID == "ActionChangelingAbsoluteShield");
            ui.GetUIController<ActionUIController>().TriggerOwnedAction(shield.Owner);
        });
        await pair.RunTicksSync(16);
        await client.WaitAssertion(() => Assert.That(HasCoating(), Is.True));
        await server.WaitAssertion(() => Command(em, host, ChangelingGenomeCommand.Implant, ChangelingForm.Wrath));
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        await pair.RunTicksSync(2 * ticks);
        await client.WaitAssertion(() =>
        {
            Assert.That(HasCoating(), Is.True);
            var actions = client.System<Content.Client.Actions.ActionsSystem>().GetClientActions();
            var clocks = actions.Where(a => ChangelingSkills.UltimateCost(
                client.EntMan.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID) > 0).Select(a => a.Comp.Cooldown).ToArray();
            Assert.That(clocks.Length, Is.EqualTo(3));
            Assert.That(clocks.All(c => c != null && c.Value.End == clocks[0].Value.End), Is.True);
        });
        await pair.RunTicksSync(6 * ticks);
        await client.WaitAssertion(() => Assert.That(HasCoating(), Is.False));
        await pair.CleanReturnAsync();

        bool HasCoating()
        {
            var pawn = client.ResolveDependency<Robust.Client.Player.IPlayerManager>().LocalEntity!.Value;
            return client.System<SpriteSystem>().HasPostShader(client.EntMan.GetComponent<SpriteComponent>(pawn), "changeling-diamond");
        }

    }

    [Test]
    public async Task BraceCancelsARealStunBeforeItExpires()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var host = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Sloth);
            Assert.That(server.System<SharedStunSystem>().TryUpdateStunDuration(host, System.TimeSpan.FromSeconds(4)), Is.True);
            Assert.That(em.HasComponent<StunnedComponent>(host));
            var brace = Action(em, host, "ActionChangelingBrace");
            server.System<SharedActionsSystem>().PerformAction(host, (brace, em.GetComponent<ActionComponent>(brace)), predicted: false);
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() => Assert.That(em.HasComponent<StunnedComponent>(host), Is.False));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TripStunsAndRestoresSidestep()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var target = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.8f, 0)));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            Assert.That(Target(em, host, target, ChangelingPower.Compel), Is.False);
            var step = Action(em, host, "ActionChangelingSidestep");
            server.System<SharedActionsSystem>().SetCooldown(step, System.TimeSpan.FromSeconds(7));
            Assert.That(Target(em, host, target, ChangelingPower.Feint), Is.True);
            Assert.That(em.HasComponent<StunnedComponent>(target), Is.True);
            Assert.That(em.HasComponent<KnockedDownComponent>(target), Is.True);
            Assert.That(em.GetComponent<ActionComponent>(step).Cooldown, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SuggestionMovesTargetAndBreaksOnDamage()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var host = EntityUid.Invalid;
        var victim = EntityUid.Invalid;
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        await server.WaitAssertion(() =>
        {
            var gravity = em.EnsureComponent<Content.Shared.Gravity.GravityComponent>(map.Grid);
            server.System<Content.Server.Gravity.GravitySystem>().EnableGravity(map.Grid, gravity);
            var atmosphere = new float[Atmospherics.AdjustedNumberOfGases];
            atmosphere[(int) Gas.Oxygen] = 21.824779f;
            atmosphere[(int) Gas.Nitrogen] = 82.10312f;
            server.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, new GasMixture(atmosphere, Atmospherics.T20C));
            for (var x = -1; x <= 6; x++)
            for (var y = -1; y <= 1; y++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Lust);
            var position = new EntityCoordinates(map.Grid.Owner, 4.5f, 0.5f);
            victim = em.SpawnAtPosition("MobHuman", position);
            em.RemoveComponent<Content.Server.Atmos.Components.BarotraumaComponent>(victim);
            var item = em.SpawnAtPosition("ResearchIDCard", position);
            var hands = server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickup(victim, item));
            Assert.That(Target(em, host, victim, ChangelingPower.DisarmMind), Is.False);
            var ipc = em.SpawnAtPosition("MobIPC", new EntityCoordinates(map.Grid.Owner, 1.5f, 0.5f));
            var held = em.SpawnAtPosition("ResearchIDCard", map.GridCoords);
            Assert.That(hands.TryPickup(ipc, held), Is.True);
            Assert.That(Target(em, host, ipc, ChangelingPower.Compel), Is.False);
            Assert.That(em.HasComponent<ChangelingCompelledComponent>(ipc), Is.False);
            Assert.That(Target(em, host, ipc, ChangelingPower.DisarmMind), Is.False);
            Assert.That(hands.IsHolding(ipc, held), Is.True);
            em.DeleteEntity(ipc);
            var shielded = em.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid.Owner, 2.5f, 1.5f));
            em.EnsureComponent<MindShieldComponent>(shielded);
            Assert.That(Target(em, host, shielded, ChangelingPower.Compel), Is.False);
            Assert.That(Target(em, host, victim, ChangelingPower.Compel), Is.True);
            Assert.That(em.GetComponent<ChangelingCompelledComponent>(victim).Until,
                Is.EqualTo(server.ResolveDependency<IGameTiming>().CurTime + System.TimeSpan.FromSeconds(8)));
            Assert.That(Target(em, host, victim, ChangelingPower.DisarmMind), Is.True);
            Assert.That(hands.IsHolding(victim, item), Is.False);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            var xform = server.System<SharedTransformSystem>();
            var damage = em.GetComponent<Content.Shared.Damage.Components.DamageableComponent>(victim);
            Assert.That(em.HasComponent<ChangelingCompelledComponent>(victim), Is.True,
                $"Target {xform.GetWorldPosition(victim)}, owner {xform.GetWorldPosition(host)}, damage {damage.TotalDamage}");
            Assert.That(Vector2.Distance(xform.GetWorldPosition(victim), xform.GetWorldPosition(host)), Is.LessThan(3.9f));
            var hit = new DamageSpecifier();
            hit.DamageDict.Add("Blunt", 2);
            server.System<DamageableSystem>().TryChangeDamage(victim, hit);
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() => Assert.That(em.HasComponent<ChangelingCompelledComponent>(victim), Is.False));
        await pair.CleanReturnAsync();
    }

    private static bool CastAt(IEntityManager em, EntityUid owner, EntityCoordinates point, ChangelingPower power)
    {
        var cast = new ChangelingWorldPowerEvent { Performer = owner, Target = point, Power = power };
        em.EventBus.RaiseLocalEvent(owner, cast);
        return cast.Handled;
    }

    private static bool Invoke(IEntityManager em, EntityUid owner, ChangelingPower power)
    {
        var cast = new ChangelingInstantPowerEvent { Performer = owner, Power = power };
        em.EventBus.RaiseLocalEvent(owner, cast);
        return cast.Handled;
    }

    [Test]
    public async Task SeparateBodiesUseSeparateGenesAndNearbyCrewBeforeVials()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var donors = Enumerable.Range(0, 6).Select(_ => em.SpawnAtPosition("MobHuman", map.GridCoords)).ToArray();
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Hunger);
            var genome = em.GetComponent<ChangelingGenomeComponent>(mind);
            Assert.That(genome.DonorBodies.Values, Is.EquivalentTo(donors));
            SetReserve(em, host, 97);
            var other = em.SpawnAtPosition("MobLing", map.GridCoords);
            minds.TransferTo(mind, other);
            Assert.That(Reserve(em, other), Is.EqualTo(100));
            Assert.That(genome.Forms, Is.Empty);
            Assert.That(genome.Primary, Is.Null);
            Command(em, other, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            Assert.That(genome.Forms, Is.EquivalentTo(new[] { ChangelingForm.Wrath }));
            minds.TransferTo(mind, host);
            Assert.That(Reserve(em, host), Is.EqualTo(97));
            Assert.That(genome.Forms, Is.EquivalentTo(new[] { ChangelingForm.Hunger }));
            Assert.That(Action(em, host, "ActionChangelingDevour"), Is.Not.EqualTo(EntityUid.Invalid));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SameStandInsReceiveDifferentSetsOfGenesAcrossAssignments()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { ServerSeed = 771, Dirty = true });
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var donors = Enumerable.Range(1, 6)
                .Select(x => em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(x, 0))))
                .ToArray();
            var system = server.System<ChangelingEvolutionSystem>();
            var minds = server.System<MindSystem>();
            var assignments = new HashSet<string>();
            for (var i = 0; i < 4; i++)
            {
                var host = em.SpawnAtPosition("MobLing", map.GridCoords);
                var mind = minds.CreateMind(null, "ling");
                minds.TransferTo(mind, host);
                Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Hunger);
                var genes = donors.Select(donor => system.GetLoci(donor)[mind.Owner]).ToArray();
                Assert.That(genes.Distinct().Count(), Is.EqualTo(6));
                Assert.That(genes, Does.Not.Contain(ChangelingForm.Hunger));
                assignments.Add(string.Join(",", genes));
            }
            Assert.That(assignments.Count, Is.GreaterThan(1));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task MissingCarrierTransfersOnlyItsUncollectedGene(bool cryo)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var original = EntityUid.Invalid;
        var spare = EntityUid.Invalid;
        var owner = EntityUid.Invalid;
        var expected = new Dictionary<EntityUid, ChangelingForm>();
        await server.WaitAssertion(() =>
        {
            var donors = Enumerable.Range(0, 6).Select(_ => em.SpawnAtPosition("MobHuman", map.GridCoords)).ToArray();
            original = donors[0];
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "carrier"), original);
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var mind = minds.CreateMind(null, "ling");
            owner = mind.Owner;
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Hunger);
            var system = server.System<ChangelingEvolutionSystem>();
            foreach (var donor in donors)
                expected.Add(donor, system.GetLoci(donor)[owner]);
            spare = em.SpawnAtPosition("MobHuman", map.GridCoords);
            if (cryo)
            {
                var chamber = em.SpawnAtPosition("CryogenicSleepUnit", map.GridCoords);
                var containers = server.System<SharedContainerSystem>();
                Assert.That(containers.TryGetContainer(chamber, em.GetComponent<CryostorageComponent>(chamber).ContainerId, out var slot), Is.True);
                Assert.That(containers.Insert(original, slot), Is.True);
                Assert.That(em.HasComponent<CryostorageContainedComponent>(original), Is.True);
            }
            else
                em.DeleteEntity(original);
        });
        await server.WaitRunTicks(ticks * 2 + 2);
        await server.WaitAssertion(() =>
        {
            var system = server.System<ChangelingEvolutionSystem>();
            if (cryo)
            {
                Assert.That(em.EntityExists(original), Is.True);
                Assert.That(system.GetLoci(original), Is.Empty);
            }
            Assert.That(system.GetLoci(spare)[owner], Is.EqualTo(expected[original]));
            foreach (var (body, gene) in expected)
                if (body != original)
                    Assert.That(system.GetLoci(body)[owner], Is.EqualTo(gene));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DragonReturnsOnHotbarAndHasSeparateReentryCooldown()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var mind = EntityUid.Invalid;
        void Morph() => em.EventBus.RaiseLocalEvent(host,
            new ChangelingGenomeMessage(ChangelingGenomeCommand.Morph, morph: "MobDragon")
            {
                Actor = host,
                UiKey = ChangelingEvolutionUi.Key,
            });
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            mind = minds.CreateMind(null, "dragon");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Envy);
            em.GetComponent<ChangelingGenomeComponent>(mind).Dragon = true;
            SetReserve(em, host, 100);
            Morph();
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            var dragon = em.GetComponent<MindComponent>(mind).OwnedEntity.Value;
            Assert.That(em.GetComponent<ChangelingEvolutionComponent>(dragon).Dragon, Is.True);
            var button = Action(em, dragon, "ActionChangelingReturnBody");
            server.System<SharedActionsSystem>().PerformAction(dragon, (button, em.GetComponent<ActionComponent>(button)), predicted: false);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(host));
            var genome = em.GetComponent<ChangelingGenomeComponent>(mind);
            var remaining = genome.Profile.DragonReady - server.ResolveDependency<IGameTiming>().CurTime;
            Assert.That(remaining.TotalSeconds, Is.InRange(179d, 180d));
            Assert.That(em.GetComponent<ChangelingVitalsComponent>(host).Animals.Single(x => x.Id == "MobDragon").ReadyAt,
                Is.EqualTo(genome.Profile.DragonReady));
            Morph();
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(host));
            em.GetComponent<ChangelingGenomeComponent>(mind).Profile.DragonReady = System.TimeSpan.Zero;
            Morph();
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            var dragon = em.GetComponent<MindComponent>(mind).OwnedEntity.Value;
            Assert.That(em.GetComponent<ChangelingEvolutionComponent>(dragon).Dragon, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobMouse")]
    [TestCase("MobCorgiMouse")]
    public async Task LearnedMouseIsAvailableFromTransformAction(string mouseId)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var mindId = EntityUid.Invalid;
        var host = EntityUid.Invalid;
        var uniform = EntityUid.Invalid;
        var held = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            uniform = em.SpawnAtPosition("ClothingUniformJumpsuitColorGrey", map.GridCoords);
            held = em.SpawnAtPosition("Crowbar", map.GridCoords);
            Assert.That(server.System<Content.Shared.Inventory.InventorySystem>().TryEquip(host, uniform, "jumpsuit", force: true));
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(host, held));
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            mindId = mind.Owner;
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Envy);
            var mouse = em.SpawnAtPosition(mouseId, map.GridCoords);
            Assert.That(Target(em, host, mouse, ChangelingPower.RecordFauna), Is.True);
            var vitals = em.GetComponent<ChangelingVitalsComponent>(host);
            Assert.That(vitals.Animals.Any(entry => entry.Id == mouseId), Is.True);
            em.EventBus.RaiseLocalEvent(host, new ChangelingGenomeMessage(ChangelingGenomeCommand.Morph, morph: mouseId)
            {
                Actor = host,
                UiKey = Content.Shared.Changeling.Systems.ChangelingTransformUiKey.Key,
            });
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            var animal = em.GetComponent<MindComponent>(mindId).OwnedEntity.Value;
            Assert.That(em.GetComponent<MetaDataComponent>(animal).EntityPrototype?.ID, Is.EqualTo(mouseId));
            Assert.That(Reserve(em, animal), Is.EqualTo(92).Within(0.2));
            CheckGear();
            var action = Action(em, animal, "ActionChangelingReturnBody");
            server.System<SharedActionsSystem>().PerformAction(animal, (action, em.GetComponent<ActionComponent>(action)), predicted: false);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mindId).OwnedEntity, Is.EqualTo(host));
            Assert.That(Reserve(em, host), Is.EqualTo(92.6f).Within(0.15));
            CheckGear();
        });
        await pair.CleanReturnAsync();

        void CheckGear()
        {
            Assert.That(server.System<Content.Shared.Inventory.InventorySystem>().TryGetSlotEntity(host, "jumpsuit", out var equipped));
            Assert.That(equipped, Is.EqualTo(uniform));
            Assert.That(server.System<SharedHandsSystem>().IsHolding(host, held));
        }
    }

    [Test]
    public async Task HonkDoublesCopyBadgeAndRunWithoutFollowingTheirOwner()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x, int y) => new(map.Grid.Owner, x + 0.5f, y + 0.5f);
        var host = EntityUid.Invalid;
        var mime = EntityUid.Invalid;
        var runners = new List<EntityUid>();
        await server.WaitAssertion(() =>
        {
            var gravity = em.EnsureComponent<Content.Shared.Gravity.GravityComponent>(map.Grid);
            server.System<Content.Server.Gravity.GravitySystem>().EnableGravity(map.Grid, gravity);
            var atmosphere = new float[Atmospherics.AdjustedNumberOfGases];
            atmosphere[(int) Gas.Oxygen] = 21.824779f;
            atmosphere[(int) Gas.Nitrogen] = 82.10312f;
            server.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, new GasMixture(atmosphere, Atmospherics.T20C));
            for (var x = -4; x <= 4; x++)
            for (var y = -4; y <= 4; y++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);

            host = em.SpawnAtPosition("MobLing", Cell(0, 0));
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Sloth);
            em.GetComponent<ChangelingGenomeComponent>(mind).Forms.Add(ChangelingForm.Honk);
            var job = em.GetComponent<JobStatusComponent>(host);
            job.JobStatusIcon = "JobIconCaptain";
            Assert.That(CastAt(em, host, Cell(2, 2), ChangelingPower.MimeDouble), Is.True);
            Assert.That(Invoke(em, host, ChangelingPower.HonkExit), Is.True);

            var query = em.EntityQueryEnumerator<ChangelingHonkDoubleComponent>();
            while (query.MoveNext(out var copy, out var clone))
            {
                var mirror = em.GetComponent<Content.Shared.DeadSpace.Wizard.Runes.RuneMirrorImageComponent>(copy);
                Assert.That(mirror.Source, Is.EqualTo(host));
                Assert.That(mirror.ShowEquipment, Is.True);
                Assert.That(em.HasComponent<SSDIndicatorComponent>(copy), Is.False);
                Assert.That(em.HasComponent<MindExaminableComponent>(copy), Is.False);
                Assert.That(em.GetComponent<JobStatusComponent>(copy).JobStatusIcon, Is.EqualTo(job.JobStatusIcon));
                if (clone.Heading == null)
                    mime = copy;
                else
                    runners.Add(copy);
            }
            Assert.That(mime.IsValid(), Is.True);
            Assert.That(runners, Has.Count.EqualTo(2));
            Assert.That(em.GetComponent<ChangelingHonkDoubleComponent>(runners[0]).Heading,
                Is.Not.EqualTo(em.GetComponent<ChangelingHonkDoubleComponent>(runners[1]).Heading));
        });
        await server.WaitRunTicks(ticks / 2);
        await server.WaitAssertion(() =>
        {
            foreach (var copy in runners)
            {
                Assert.That(em.GetComponent<InputMoverComponent>(copy).HasDirectionalMovement, Is.True);
                var position = em.GetComponent<TransformComponent>(copy).Coordinates.Position;
                Assert.That(Vector2.Distance(position, Cell(0, 0).Position), Is.GreaterThan(0.7f));
            }
            Assert.That(em.GetComponent<InputMoverComponent>(mime).HasDirectionalMovement, Is.False);
            Assert.That(em.GetComponent<TransformComponent>(mime).Coordinates.Position, Is.EqualTo(Cell(2, 2).Position));
            var damage = server.System<DamageableSystem>();
            var air = new DamageSpecifier();
            air.DamageDict.Add("Asphyxiation", 1);
            damage.TryChangeDamage(runners[0], air, ignoreResistances: true, interruptsDoAfters: false);
            var strike = new DamageSpecifier();
            strike.DamageDict.Add("Slash", 5);
            damage.TryChangeDamage(runners[1], strike, ignoreResistances: true, origin: host);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(runners[0]), Is.True);
            Assert.That(em.EntityExists(runners[1]), Is.False);
            Assert.That(em.EntityExists(mime), Is.True);
        });
        await server.WaitRunTicks(ticks * 4);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(mime), Is.False);
            Assert.That(runners.Any(id => em.EntityExists(id)), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BeamRechargesAndAccumulatesRegenerationOnTheRightBody()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var host = EntityUid.Invalid;
        var captor = EntityUid.Invalid;
        var behind = EntityUid.Invalid;
        var victims = new List<(EntityUid Body, EntityUid Mind)>();
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 8; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            var minds = server.System<MindSystem>();
            host = em.SpawnAtPosition("MobLing", Cell(0));
            captor = minds.CreateMind(null, "ling");
            minds.TransferTo(captor, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Hunger);
            for (var i = 1; i <= 2; i++)
            {
                var body = em.SpawnAtPosition("MobHuman", Cell(2 * i));
                var mind = minds.CreateMind(null, $"guest{i}");
                minds.TransferTo(mind, body);
                victims.Add((body, mind));
            }
            em.SpawnAtPosition("WallSolid", Cell(6));
            behind = em.SpawnAtPosition("MobHuman", Cell(7));
            Assert.That(CastAt(em, host, Cell(5), ChangelingPower.Beam), Is.True);
        });
        await server.WaitRunTicks(3 * ticks);
        await server.WaitAssertion(() =>
        {
            var genome = em.GetComponent<ChangelingGenomeComponent>(captor);
            Assert.That(genome.BeamMeals, Is.EqualTo(2));
            Assert.That(em.EntityExists(behind), Is.True);
            foreach (var (body, mind) in victims)
            {
                Assert.That(em.EntityExists(body), Is.False);
                var voice = em.GetComponent<MindComponent>(mind).OwnedEntity;
                Assert.That(voice, Is.Not.Null);
                Assert.That(em.GetComponent<AbsorbedVoiceComponent>(voice.Value).Captor, Is.EqualTo(captor));
            }
            genome.UltimateReady = TimeSpan.Zero;
            Assert.That(CastAt(em, host, Cell(5), ChangelingPower.Beam), Is.False);
            SetReserve(em, host, 20);
        });
        await server.WaitRunTicks(6 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(Reserve(em, host), Is.EqualTo(29).Within(0.2));
            foreach (var (_, mind) in victims)
                Assert.That(em.HasComponent<AbsorbedVoiceComponent>(em.GetComponent<MindComponent>(mind).OwnedEntity), Is.True);

            var minds = server.System<MindSystem>();
            var other = em.SpawnAtPosition("MobLing", Cell(8));
            minds.TransferTo(captor, other);
            var genome = em.GetComponent<ChangelingGenomeComponent>(captor);
            Assert.That(genome.BeamMeals, Is.Zero);
            minds.TransferTo(captor, host);
            Assert.That(genome.BeamMeals, Is.EqualTo(2));
            Assert.That(CastAt(em, host, Cell(5), ChangelingPower.Beam), Is.False);
            var beam = em.GetComponent<ActionComponent>(Action(em, host, "ActionChangelingBeam"));
            Assert.That(beam.Cooldown.Value.End, Is.EqualTo(genome.Profile.BeamReady));
            Assert.That(beam.Cooldown.Value.End - beam.Cooldown.Value.Start, Is.EqualTo(System.TimeSpan.FromMinutes(15)));
            var target = em.SpawnAtPosition("MobHuman", Cell(3));
            var third = minds.CreateMind(null, "third");
            minds.TransferTo(third, target);
            SetReserve(em, host, 50);
            Assert.That(CastAt(em, host, Cell(5), ChangelingPower.Beam), Is.False);
            genome.Profile.BeamReady = server.ResolveDependency<IGameTiming>().CurTime;
            Assert.That(CastAt(em, host, Cell(5), ChangelingPower.Beam), Is.True);
        });
        await server.WaitRunTicks(3 * ticks);
        await server.WaitAssertion(() =>
        {
            var genome = em.GetComponent<ChangelingGenomeComponent>(captor);
            Assert.That(genome.BeamMeals, Is.EqualTo(3));
            Assert.That(em.GetComponent<ChangelingVitalsComponent>(host).BeamMeals, Is.EqualTo(3));
            Assert.That(genome.UltimateReady, Is.LessThan(genome.Profile.BeamReady));
            Assert.That(Reserve(em, host), Is.GreaterThanOrEqualTo(42));
        });
        await pair.CleanReturnAsync();
    }

    [TestPrototypes]
    private const string BoltedDoor = """
        - type: entity
          parent: Airlock
          id: TestChangelingBoltedAirlock
          components:
          - type: DoorBolt
            boltsDown: true
        """;

    [Test]
    public async Task EnvySpoofsTheMindshieldOnSecurityHudWithoutGrantingProtection()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        NetEntity netHost = default;
        await server.WaitAssertion(() =>
        {
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<Content.Server.GameTicking.GameTicker>().PlayerJoinGame(player, silent: true);
            var minds = server.System<MindSystem>();
            var viewer = em.SpawnAtPosition("MobHuman", map.GridCoords);
            minds.TransferTo(minds.CreateMind(player.UserId, "security"), viewer);
            var glasses = em.SpawnAtPosition("ClothingEyesHudSecurity", map.GridCoords);
            Assert.That(server.System<Content.Shared.Inventory.InventorySystem>().TryEquip(viewer, glasses, "eyes", force: true), Is.True);
            host = em.SpawnAtPosition("MobLing", map.GridCoords.Offset(new Vector2(0.7f, 0)));
            netHost = em.GetNetEntity(host);
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Envy);
        });
        await pair.RunTicksSync(18);
        void CheckHud(bool enabled)
        {
            var target = client.EntMan.GetEntity(netHost);
            Assert.That(client.System<Content.Client.Overlays.ShowMindShieldIconsSystem>().IsActive, Is.True);
            Assert.That(client.EntMan.HasComponent<StatusIconComponent>(target), Is.True);
            Assert.That(client.EntMan.GetComponent<FakeMindShieldComponent>(target).IsEnabled, Is.EqualTo(enabled));
            var system = client.System<Content.Client.StatusIcon.StatusIconSystem>();
            var icons = system.GetStatusIcons(target);
            var meta = client.EntMan.GetComponent<MetaDataComponent>(target);
            Assert.That(icons.OfType<SecurityIconPrototype>().Count(icon => icon.ID == "MindShieldIcon" &&
                system.IsVisible((target, meta), icon)), Is.EqualTo(enabled ? 1 : 0));
        }

        void Toggle(bool enabled)
        {
            var uid = Action(em, host, "ActionChangelingFakeMindshieldToggle");
            var action = em.GetComponent<ActionComponent>(uid);
            server.System<SharedActionsSystem>().PerformAction(host, (uid, action), predicted: false);
            Assert.That(action.Toggled, Is.EqualTo(enabled));
            Assert.That(action.BackgroundOn, Is.Not.Null);
            Assert.That(em.GetComponent<FakeMindShieldComponent>(host).IsEnabled, Is.EqualTo(enabled));
            Assert.That(em.HasComponent<MindShieldComponent>(host), Is.False);
        }

        await client.WaitAssertion(() => CheckHud(false));
        await server.WaitAssertion(() => Toggle(true));
        await pair.RunTicksSync(ticks + 3);
        await client.WaitAssertion(() => CheckHud(true));
        await server.WaitAssertion(() => Toggle(false));
        await pair.RunTicksSync(12);
        await client.WaitAssertion(() => CheckHud(false));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IpcCannotBecomeChangelingOrDonateIdentityEvenWithAdminRoleAssignment()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        var ipc = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<Content.Server.GameTicking.GameTicker>().PlayerJoinGame(player, silent: true);
            ipc = em.SpawnAtPosition("MobIPC", map.GridCoords);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(player.UserId, "ipc"), ipc);
        });
        await pair.RunTicksSync(16);
        await server.WaitAssertion(() =>
        {
            Assert.That(player.AttachedEntity, Is.EqualTo(ipc));
            var selection = server.System<AntagSelectionSystem>();
            selection.ForceMakeAntag<ChangelingRuleComponent>(player, "Changeling");
            var rule = em.SpawnAtPosition("Changeling", map.GridCoords);
            var roles = em.GetComponent<AntagSelectionComponent>(rule);
            Assert.That(selection.IsEntityValid(ipc, roles.Definitions[0]), Is.False);
            selection.MakeAntag((rule, roles), player, roles.Definitions[0]);
            Assert.That(roles.AssignedSessions, Does.Not.Contain(player));
            Assert.That(em.HasComponent<ChangelingEvolutionComponent>(ipc), Is.False);
            Assert.That(em.HasComponent<ChangelingIdentityComponent>(ipc), Is.False);
            var genetics = server.System<GeneticsSystem>();
            var trait = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(new ProtoId<GeneticTraitPrototype>("GeneticsDarksight"));
            genetics.TrackGraft(ipc);
            genetics.AlignChangelingGenome(ipc, "Envy");
            Assert.That(genetics.Introduce(ipc, [trait]), Is.False);
            Assert.That(genetics.DescribeSpecimen(ipc), Is.Null);
            Assert.That(genetics.ReadGenome(ipc, includeLineage: true), Is.Null);
            Assert.That(em.HasComponent<GenomeComponent>(ipc), Is.False);
            var host = em.SpawnAtPosition("MobLing", map.GridCoords.Offset(new Vector2(0.7f, 0)));
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Envy);
            var genome = em.GetComponent<ChangelingGenomeComponent>(mind);
            Assert.That(genome.DonorBodies.Values.Contains(ipc), Is.False);
            Assert.That(server.System<ChangelingEvolutionSystem>().GetLoci(ipc), Is.Empty);
            Assert.That(Target(em, host, ipc, ChangelingPower.InspectLocus), Is.False);
            var sting = new ChangelingStingDnaEvent { Performer = host, Target = ipc };
            em.EventBus.RaiseLocalEvent(host, sting);
            Assert.That(sting.Handled, Is.False);
            var identities = server.System<SharedChangelingIdentitySystem>();
            Assert.That(identities.GrantIdentity(host, ipc), Is.Null);
            Assert.That(identities.HasIdentity(host, ipc), Is.False);
            var devour = server.System<ChangelingDevourSystem>();
            Assert.That(devour.CanDevour(host, ipc, checkDead: false, checkProtected: false, showPopup: false), Is.False);
            Assert.That(devour.DevourByBeam(host, ipc), Is.False);
            Assert.That(em.EntityExists(ipc), Is.True);
            em.QueueDeleteEntity(rule);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MonsterCanPryOrdinaryAirlockButBoltsStopIt()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var door = EntityUid.Invalid;
        var bolted = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = -1; x <= 1; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            var beast = em.SpawnAtPosition("MobChangelingMonstrosity", new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f));
            door = em.SpawnAtPosition("Airlock", new EntityCoordinates(map.Grid.Owner, 1.5f, 0.5f));
            bolted = em.SpawnAtPosition("TestChangelingBoltedAirlock", new EntityCoordinates(map.Grid.Owner, -0.5f, 0.5f));
            var system = server.System<PryingSystem>();
            system.TryPry(bolted, beast, out var denied, beast);
            Assert.That(denied, Is.Null);
            Assert.That(system.TryPry(door, beast, out var started, beast), Is.True);
            Assert.That(started, Is.Not.Null);
        });
        await server.WaitRunTicks(ticks * 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<DoorComponent>(door).State, Is.AnyOf(DoorState.Open, DoorState.Opening));
            Assert.That(em.GetComponent<DoorComponent>(bolted).State, Is.EqualTo(DoorState.Closed));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task DebrisFliesWithoutLooseItemsAndStopsOnWalls(bool wall)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var player = pair.Player!;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var host = EntityUid.Invalid;
        var victim = EntityUid.Invalid;
        var rock = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 8; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<Content.Server.GameTicking.GameTicker>().PlayerJoinGame(player, silent: true);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            em.RemoveComponent<Content.Server.Atmos.Components.BarotraumaComponent>(host);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(player.UserId, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Sloth);
            victim = em.SpawnAtPosition("MobHuman", Cell(5));
            if (wall)
                em.SpawnAtPosition("WallSolid", Cell(3));
        });
        await pair.RunTicksSync(16);
        await server.WaitAssertion(() =>
        {
            Assert.That(CastAt(em, host, Cell(8), ChangelingPower.HurlDebris), Is.True);
            Assert.That(em.EntityQueryEnumerator<ChangelingDebrisComponent>().MoveNext(out rock, out _), Is.True);
            Assert.That(em.HasComponent<StunnedComponent>(victim), Is.False);
        });
        await pair.RunTicksSync(ticks * 2 / 3);
        await client.WaitAssertion(() =>
        {
            var effects = client.EntMan.EntityQueryEnumerator<SpriteComponent, MetaDataComponent>();
            var animated = false;
            while (effects.MoveNext(out var uid, out _, out var meta))
            {
                if (meta.EntityPrototype?.ID != "ChangelingWallDebris")
                    continue;
                animated |= client.System<AnimationPlayerSystem>().HasRunningAnimation(uid, "impact-effect");
            }
            Assert.That(animated, Is.True);
        });
        await pair.RunTicksSync(ticks / 3);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(rock), Is.False);
            Assert.That(em.HasComponent<StunnedComponent>(victim), Is.EqualTo(!wall));
            Assert.That(em.HasComponent<KnockedDownComponent>(victim), Is.EqualTo(!wall));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MachineFrame")]
    [TestCase("UnfinishedMachineFrame")]
    [TestCase("MachineFrameDestroyed")]
    [TestCase("ComputerFrame")]
    [TestCase("SubstationBasic")]
    [TestCase("TableReinforced")]
    [TestCase("TableReinforcedGlass")]
    [TestCase("ReinforcedWindow")]
    [TestCase("BlastDoor")]
    public async Task RushClearsObstacleAndContinues(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var host = EntityUid.Invalid;
        var obstacle = EntityUid.Invalid;
        var after = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 10; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Sloth);
            obstacle = em.SpawnAtPosition(prototype, Cell(3));
            after = em.SpawnAtPosition("Table", Cell(6));
            Assert.That(CastAt(em, host, Cell(10), ChangelingPower.Rush), Is.True);
        });
        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(obstacle), Is.False, prototype);
            Assert.That(em.EntityExists(after), Is.False, prototype);
            Assert.That(em.GetComponent<TransformComponent>(host).Coordinates.X, Is.GreaterThan(9f), prototype);
            Assert.That(em.HasComponent<StunnedComponent>(host), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("WallReinforced")]
    [TestCase("WallReinforcedRust")]
    [TestCase("WallReinforcedChitin")]
    [TestCase("WallReinforcedDiagonal")]
    public async Task RushBreaksObstaclesUntilReinforcedWall(string barrier)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var solid = EntityUid.Invalid;
        var reinforced = EntityUid.Invalid;
        var airlock = EntityUid.Invalid;
        var table = EntityUid.Invalid;
        var frame = EntityUid.Invalid;
        var pane = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 10; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Sloth);
            solid = em.SpawnAtPosition("WallSolid", Cell(2));
            airlock = em.SpawnAtPosition("Airlock", Cell(4));
            table = em.SpawnAtPosition("TableReinforced", Cell(6));
            pane = em.SpawnAtPosition("Window", Cell(7));
            frame = em.SpawnAtPosition("MachineFrame", Cell(8));
            reinforced = em.SpawnAtPosition(barrier, Cell(9));
            var breach = Action(em, host, "ActionChangelingBreach");
            Assert.That(em.GetComponent<ActionComponent>(breach).UseDelay, Is.EqualTo(System.TimeSpan.FromSeconds(16)));
            var rush = Action(em, host, "ActionChangelingRush");
            Assert.That(server.System<SharedActionsSystem>().ValidateWorldTarget(host, Cell(10),
                (rush, em.GetComponent<WorldTargetActionComponent>(rush))), Is.True);
            Assert.That(CastAt(em, host, Cell(10), ChangelingPower.Rush), Is.True);
        });
        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(solid), Is.False);
            Assert.That(em.EntityExists(airlock), Is.False);
            Assert.That(em.EntityExists(table), Is.False);
            Assert.That(em.EntityExists(pane), Is.False);
            Assert.That(em.EntityExists(frame), Is.False);
            Assert.That(em.EntityExists(reinforced), Is.True);
            Assert.That(em.HasComponent<StunnedComponent>(host), Is.True);
            Assert.That(em.GetComponent<TransformComponent>(host).Coordinates.X, Is.InRange(8f, 8.99f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RemoteEyeUsesNightVisionWhileKeepingWallOcclusion()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var host = EntityUid.Invalid;
        NetEntity netHost = default;
        await server.WaitAssertion(() =>
        {
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<Content.Server.GameTicking.GameTicker>().PlayerJoinGame(player, silent: true);
            for (var x = 0; x <= 5; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            netHost = em.GetNetEntity(host);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(player.UserId, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Pride);
            var lamp = em.SpawnAtPosition(null, Cell(0).Offset(new Vector2(0, 3)));
            var source = em.EnsureComponent<Robust.Server.GameObjects.PointLightComponent>(lamp);
            var lights = server.System<SharedPointLightSystem>();
            lights.SetRadius(lamp, 5, source);
            lights.SetEnabled(lamp, true, source);
            em.SpawnAtPosition("WallSolid", Cell(3));
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowEye), Is.True);
        });
        await pair.RunTicksSync(16);

        void CheckView(bool remote)
        {
            var viewer = client.EntMan.GetEntity(netHost);
            var eye = client.EntMan.GetComponent<EyeComponent>(viewer);
            var nightVision = client.System<Content.Client.DeadSpace.NightVision.NightVisionSystem>();
            nightVision.FrameUpdate(0.016f);
            Assert.That(eye.DrawLight && eye.DrawFov, Is.True);
            Assert.That(client.EntMan.HasComponent<ChangelingEyeMarkerComponent>(eye.Target), Is.EqualTo(remote));
            var overlays = client.ResolveDependency<Robust.Client.Graphics.IOverlayManager>();
            Assert.That(overlays.TryGetOverlay<Content.Client.DeadSpace.NightVision.NightVisionOverlay>(out var overlay), Is.True);
            Assert.That(overlay.IsRunning(), Is.EqualTo(remote));
            Assert.That(client.ResolveDependency<Robust.Client.Graphics.ILightManager>().DrawLighting, Is.EqualTo(!remote));
        }

        await client.WaitAssertion(() => CheckView(false));
        foreach (var remote in new[] { true, false, true })
        {
            await server.WaitAssertion(() => Assert.That(Invoke(em, host, ChangelingPower.ViewEye), Is.True));
            await pair.RunTicksSync(12);
            await client.WaitAssertion(() => CheckView(remote));
        }

        await server.WaitAssertion(() => em.DeleteEntity(em.GetComponent<ChangelingRemoteEyeComponent>(host).Marker));
        await pair.RunTicksSync(server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate) / 2 + 5);
        await client.WaitAssertion(() => CheckView(false));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShadowEyeWaitsForToggleAndWatchDetectsMultipleMobs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var marker = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 6; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Pride);
            var lamp = em.SpawnAtPosition(null, Cell(0).Offset(new Vector2(0, 3)));
            var source = em.EnsureComponent<Robust.Server.GameObjects.PointLightComponent>(lamp);
            var lights = server.System<SharedPointLightSystem>();
            lights.SetRadius(lamp, 5, source);
            lights.SetEnabled(lamp, true, source);
            var eye = em.GetComponent<EyeComponent>(host);
            Assert.That(eye.DrawLight, Is.True);
            var previous = eye.Target;
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowEye), Is.True);
            marker = em.GetComponent<ChangelingRemoteEyeComponent>(host).Marker;
            Assert.That(eye.Target, Is.EqualTo(previous));
            Assert.That(Invoke(em, host, ChangelingPower.ViewEye), Is.True);
            Assert.That(eye.Target, Is.EqualTo(marker));
            Assert.That(eye.DrawLight, Is.True);
            Assert.That(eye.DrawFov, Is.True);
            Assert.That(Invoke(em, host, ChangelingPower.ViewEye), Is.True);
            Assert.That(eye.Target, Is.EqualTo(previous));
            Assert.That(eye.DrawLight, Is.True);
            Assert.That(CastAt(em, host, Cell(2), ChangelingPower.ShadowWatch), Is.True);
            em.SpawnAtPosition("MobHuman", Cell(3));
            em.SpawnAtPosition("MobHuman", Cell(5));
        });
        await server.WaitRunTicks(ticks / 2);
        await server.WaitAssertion(() => Assert.That(em.GetComponent<ChangelingVitalsComponent>(host).Watched.Length, Is.EqualTo(2)));
        await server.WaitRunTicks(5 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(marker), Is.True);
            Assert.That(Invoke(em, host, ChangelingPower.ViewEye), Is.True);
            var damage = new DamageSpecifier();
            damage.DamageDict.Add("Blunt", 15);
            server.System<DamageableSystem>().TryChangeDamage(marker, damage, ignoreResistances: true);
        });
        await server.WaitRunTicks(ticks / 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(marker), Is.False);
            Assert.That(em.GetComponent<EyeComponent>(host).DrawLight, Is.True);
            Assert.That(em.HasComponent<ChangelingRemoteEyeComponent>(host), Is.False);
            Assert.That(em.GetComponent<EyeComponent>(host).Target, Is.Not.EqualTo(marker));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SealWoundsTreatsRuptureButDoesNotRegrowAnOrgan()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Greed);
            var limbs = em.GetComponent<LimbBodyComponent>(host);
            var organs = server.System<LimbWoundSystem>();
            organs.ApplyOrganEdit(host, LimbOrgan.Liver, new LimbOrganEdit { Damage = 32, SetRuptured = true, Ruptured = true });
            organs.ApplyOrganEdit(host, LimbOrgan.Stomach, new LimbOrganEdit { SetMissing = true, Missing = true });
            Assert.That(Invoke(em, host, ChangelingPower.SealWounds), Is.True);
            Assert.That(limbs.Organs[(int) LimbOrgan.Liver].Ruptured, Is.False);
            Assert.That(limbs.Organs[(int) LimbOrgan.Liver].Damage, Is.EqualTo(10).Within(0.1));
            Assert.That(limbs.Organs[(int) LimbOrgan.Stomach].Missing, Is.True);
            Assert.That(Reserve(em, host), Is.EqualTo(93));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ScentTracksWoundsAndSpitLandsBeforeExpiring()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        var host = EntityUid.Invalid;
        var blob = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x <= 6; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            host = em.SpawnAtPosition("MobLing", Cell(0));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Hunger);
            var victim = em.SpawnAtPosition("MobHuman", Cell(6));
            em.SpawnAtPosition("WallSolid", Cell(5));
            var damage = new DamageSpecifier();
            damage.DamageDict.Add("Slash", 8);
            server.System<DamageableSystem>().TryChangeDamage(victim, damage, ignoreResistances: true);
            Assert.That(Invoke(em, host, ChangelingPower.Sniff), Is.True);
            Assert.That(em.GetComponent<ChangelingVitalsComponent>(host).Prey.Length, Is.EqualTo(1));
            Assert.That(CastAt(em, host, Cell(4), ChangelingPower.Spit), Is.True);
            var query = em.EntityQueryEnumerator<ChangelingResinComponent>();
            Assert.That(query.MoveNext(out blob, out _), Is.True);
            Assert.That(em.HasComponent<ChangelingStickyPuddleComponent>(blob), Is.False);
        });
        await server.WaitRunTicks(ticks / 4);
        await server.WaitAssertion(() =>
            Assert.That(em.GetComponent<TransformComponent>(blob).Coordinates.X, Is.InRange(1f, 4f)));
        await server.WaitRunTicks(ticks / 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(blob), Is.False);
            var puddles = em.EntityQueryEnumerator<ChangelingStickyPuddleComponent>();
            Assert.That(puddles.MoveNext(out blob, out var sticky), Is.True);
            Assert.That(sticky.Source, Is.EqualTo(host));
            Assert.That(em.HasComponent<Content.Shared.Fluids.Components.PuddleComponent>(blob), Is.True);
            var solutions = server.System<Content.Shared.Chemistry.EntitySystems.SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(blob, "puddle", out _, out var liquid), Is.True);
            const string resin = "ChangelingResin";
            Assert.That(liquid.ContainsReagent(resin, null), Is.True);
            Assert.That(em.GetComponent<TransformComponent>(blob).Coordinates.X, Is.EqualTo(4.5f).Within(0.1));
        });
        await server.WaitRunTicks(ticks * 10);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.EntityExists(blob), Is.False);
            Assert.That(em.GetComponent<ChangelingVitalsComponent>(host).Prey, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StompStunsNearbyTargetsButRespectsWalls()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        await server.WaitAssertion(() =>
        {
            for (var x = -2; x <= 2; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
            var host = em.SpawnAtPosition("MobLing", Cell(0));
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Sloth);
            var near = em.SpawnAtPosition("MobHuman", Cell(-1));
            em.SpawnAtPosition("WallSolid", Cell(1));
            var behind = em.SpawnAtPosition("MobHuman", Cell(2));
            Assert.That(Invoke(em, host, ChangelingPower.Stomp), Is.True);
            Assert.That(em.HasComponent<StunnedComponent>(near), Is.True);
            Assert.That(em.HasComponent<StunnedComponent>(behind), Is.False);
            Assert.That(em.HasComponent<StunnedComponent>(host), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminSamplesAndPowersShareTheRegeneratingPool()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, host);
            var crew = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var single = em.SpawnAtPosition("ChangelingTestGeneHunger", map.GridCoords);
            Assert.That(Use(crew, single), Is.False);
            Assert.That(Use(host, single), Is.True);
            var genome = em.GetComponent<ChangelingGenomeComponent>(mind);
            Assert.That(genome.Primary, Is.EqualTo(ChangelingForm.Hunger));
            Assert.That(genome.Forms.Count, Is.EqualTo(1));
            Assert.That(Use(host, em.SpawnAtPosition("ChangelingTestGeneAll", map.GridCoords)), Is.True);
            Assert.That(genome.Forms, Is.EquivalentTo(System.Enum.GetValues<ChangelingForm>()));
            foreach (var form in System.Enum.GetValues<ChangelingForm>())
                Assert.That(Use(host, em.SpawnAtPosition("ChangelingTestGene" + form, map.GridCoords)), Is.False);
            Assert.That(Reserve(em, host), Is.EqualTo(100));
            var actions = server.System<SharedActionsSystem>();
            var sniff = Action(em, host, "ActionChangelingSniff");
            var shield = Action(em, host, "ActionChangelingAbsoluteShield");
            actions.PerformAction(host, (sniff, em.GetComponent<ActionComponent>(sniff)), predicted: false);
            Assert.That(Reserve(em, host), Is.EqualTo(95));
            actions.PerformAction(host, (shield, em.GetComponent<ActionComponent>(shield)), predicted: false);
            Assert.That(Reserve(em, host), Is.EqualTo(67));
        });
        await server.WaitRunTicks(ticks * 2);
        await server.WaitAssertion(() => Assert.That(Reserve(em, host), Is.EqualTo(68).Within(0.1)));
        await pair.CleanReturnAsync();

        bool Use(EntityUid user, EntityUid dose)
        {
            var use = new Content.Shared.Interaction.Events.UseInHandEvent(user);
            em.EventBus.RaiseLocalEvent(dose, use);
            return use.Handled;
        }
    }

    [Test]
    public async Task MonsterCanRevertFromTheHotbarWithoutRegainingSpentBiomass()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var host = EntityUid.Invalid;
        var mindId = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            mindId = mind.Owner;
            minds.TransferTo(mind, host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Envy);
            Assert.That(Invoke(em, host, ChangelingPower.Monster), Is.True);
            var monster = mind.Comp.OwnedEntity.Value;
            Assert.That(Reserve(em, monster), Is.EqualTo(68));
            SetReserve(em, monster, 15);
            var action = Action(em, monster, "ActionChangelingReturnBody");
            server.System<SharedActionsSystem>().PerformAction(monster,
                (action, em.GetComponent<ActionComponent>(action)), predicted: false);
        });
        await server.WaitRunTicks(ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mindId).OwnedEntity, Is.EqualTo(host));
            Assert.That(Reserve(em, host), Is.EqualTo(15.5f).Within(0.1f));
            Assert.That(Action(em, host, "ActionChangelingTrueBody"), Is.Not.EqualTo(EntityUid.Invalid));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HamstringRestrictsMovementForFourSeconds()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var victim = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(null, "ling"), host);
            Command(em, host, ChangelingGenomeCommand.Select, ChangelingForm.Wrath);
            victim = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.9f, 0)));
            Assert.That(Target(em, host, victim, ChangelingPower.Hamstring));
        });
        await server.WaitRunTicks(ticks * 3);
        await server.WaitAssertion(() => Assert.That(Slowed(), Is.True));
        await server.WaitRunTicks(ticks + ticks / 2);
        await server.WaitAssertion(() => Assert.That(Slowed(), Is.False));
        await pair.CleanReturnAsync();

        bool Slowed() => server.System<Content.Shared.StatusEffectNew.StatusEffectsSystem>()
            .HasStatusEffect(victim, Content.Shared.Movement.Systems.MovementModStatusSystem.TaserSlowdown);
    }
}
