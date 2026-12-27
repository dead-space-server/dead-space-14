// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using Content.Server.DeadSpace.Genetics;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Nutrition;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticRegulationTest
{
    [Test]
    public async Task ManualAndHiddenModesRequireValidSettingsAndKeepTheGene()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var patient = Spawn("MobHuman");
            var lab = Spawn("GeneticsConsole");
            var workbench = em.GetComponent<GeneticsWorkbenchComponent>(lab);
            var system = em.System<GeneticsSystem>();
            const string id = "GeneticsAlienHand";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);
            var manual = GeneCircuit.Default with { Driver = GeneDriver.Manual };
            Assert.That((manual with { Decay = 2 }).IsValid, Is.False);
            Assert.That((GeneCircuit.Default with { Hidden = true }).IsValid, Is.False);
            Assert.That(system.Introduce(patient, [gene], circuits: [manual]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Phenotypes.Contains(id), Is.False);
            var button = genome.SwitchActions[id];
            var actions = em.System<SharedActionsSystem>();
            foreach (var active in new[] { true, false })
            {
                actions.ClearCooldown(button);
                actions.PerformAction(patient, (button, em.GetComponent<ActionComponent>(button)), predicted: false);
                Assert.That(genome.Phenotypes.Contains(id), Is.EqualTo(active));
            }
            var hidden = Spawn("MobHuman");
            var circuit = GeneCircuit.Default with { Driver = GeneDriver.Trauma, Decay = 1, Hidden = true };
            Assert.That(system.Introduce(hidden, [gene], circuits: [circuit]), Is.True);
            var other = em.GetComponent<GenomeComponent>(hidden);
            Assert.That(GeneticsSystem.Concealed(other, workbench.Public, hidden, id), Is.True);
            Assert.That(system.ExamineRegulation((lab, workbench), hidden), Is.EqualTo("genetics-reg-found"));
            Assert.That(GeneticsSystem.Concealed(other, workbench.Public, hidden, id), Is.False);
            Assert.That(other.Active.Contains(id), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TrialExpiresAndMixedOrLongCoursesCarryMoreRisk()
    {
        Assert.That(GeneticsSystem.TrialRisk(1, 1, 15), Is.EqualTo((0f, 0f)));
        Assert.That(GeneticsSystem.TrialRisk(1, 1, 20).Permanent, Is.GreaterThan(0f));
        Assert.That(GeneticsSystem.TrialRisk(2, 1, 5).Permanent, Is.GreaterThan(0f));
        Assert.That(GeneticsSystem.TrialRisk(2, 2, 5).Negative,
            Is.GreaterThan(GeneticsSystem.TrialRisk(2, 1, 5).Negative));

        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var system = em.System<GeneticsSystem>();
            const string id = "GeneticsFastTwitch";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);
            var circuit = GeneCircuit.Default with { Driver = GeneDriver.Water, Decay = 2 };
            Assert.That(system.Introduce(patient, [gene], circuits: [circuit]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            system.ApplyTrial(patient, genome, id, 5);
            Assert.That(genome.Phenotypes.Contains(id), Is.False);
            var drink = new IngestingEvent(patient, new Solution("Water", 5), false);
            em.EventBus.RaiseLocalEvent(patient, ref drink);
            Assert.That(genome.Phenotypes.Contains(id), Is.True);
            system.TickTrials(patient, genome, genome.Temporary[id]);
            Assert.That(genome.Active.Contains(id), Is.False);
            Assert.That(genome.Phenotypes.Contains(id), Is.False);
            Assert.That(genome.Circuits.ContainsKey(id), Is.False);
            var sample = new GeneticBloodData { Specimen = system.DescribeSpecimen(patient) };
            Assert.That(system.IsNativeCell("GraftCellsHuman", sample), Is.True);
            Assert.That(system.IsNativeCell("GraftCellsFeline", sample), Is.False);
            Assert.That(system.IsNativeCell("Water", sample), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(GeneDriver.Water, "Water")]
    [TestCase(GeneDriver.Coffee, "Coffee")]
    [TestCase(GeneDriver.Alcohol, "Beer")]
    public async Task HiddenGeneOnlyReactsToMatchingDrink(GeneDriver driver, string drink)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var meal = em.SpawnAtPosition("DrinkWaterBottleFull", grid.GridCoords);
            const string id = "GeneticsAlienHand";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);
            var circuit = GeneCircuit.Default with { Driver = driver, Hidden = true, Decay = 2 };
            Assert.That(em.System<GeneticsSystem>().Introduce(patient, [gene], circuits: [circuit]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            var food = new IngestingEvent(meal, new Solution("Nutriment", 5), false);
            em.EventBus.RaiseLocalEvent(patient, ref food);
            Assert.That(genome.Phenotypes.Contains(id) || genome.ObservedCircuits.Contains(id), Is.False);
            var sip = new IngestingEvent(meal, new Solution(drink, 5), false);
            em.EventBus.RaiseLocalEvent(patient, ref sip);
            Assert.That(genome.Phenotypes.Contains(id) && genome.ObservedCircuits.Contains(id), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async Task OnlyClosedGeneticEyelidsPreventTemporaryBlindness(bool hasGene, bool covered)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        var patient = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            if (hasGene)
            {
                const string eyelids = "GeneticsFlashShield";
                var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(eyelids);
                Assert.That(em.System<GeneticsSystem>().Introduce(patient, [gene]), Is.True);
                if (covered)
                {
                    var action = em.GetComponent<GenomeComponent>(patient).Actions[gene.Action.Value].Value;
                    em.System<SharedActionsSystem>().PerformAction(patient, (action, em.GetComponent<ActionComponent>(action)), predicted: false);
                }
                Assert.That(em.GetComponent<GeneticSightComponent>(patient).Covered, Is.EqualTo(covered));
            }
            em.AddComponent<TemporaryBlindnessComponent>(patient);
            Assert.That(em.GetComponent<BlindableComponent>(patient).IsBlind, Is.EqualTo(!covered));
        });
        await pair.RunTicksSync(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<TemporaryBlindnessComponent>(patient), Is.EqualTo(!covered));
            Assert.That(em.GetComponent<BlindableComponent>(patient).IsBlind, Is.EqualTo(!covered));
            if (!covered)
            {
                em.RemoveComponent<TemporaryBlindnessComponent>(patient);
                Assert.That(em.GetComponent<BlindableComponent>(patient).IsBlind, Is.False);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EyelidsSwitchWeldingProtectionAndReduceGlare()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var system = em.System<GeneticsSystem>();
            var proto = server.ResolveDependency<IPrototypeManager>();
            const string eyelids = "GeneticsFlashShield";
            const string photophobia = "GeneticsPhotophobia";
            var lids = proto.Index<GeneticTraitPrototype>(eyelids);
            var bright = proto.Index<GeneticTraitPrototype>(photophobia);
            Assert.That(system.Introduce(patient, [lids, bright]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            var sight = em.GetComponent<GeneticSightComponent>(patient);
            system.ExposeEyes(patient, genome, 1f);
            Assert.That(sight.Glare, Is.EqualTo(1));
            var action = genome.Actions[lids.Action.Value].Value;
            var actions = em.System<SharedActionsSystem>();
            actions.PerformAction(patient, (action, em.GetComponent<ActionComponent>(action)), predicted: false);
            Assert.That(sight.Covered, Is.True);
            var check = new GetEyeProtectionEvent();
            em.EventBus.RaiseLocalEvent(patient, check);
            Assert.That(check.Protection, Is.GreaterThan(TimeSpan.Zero));
            system.ExposeEyes(patient, genome, 1f);
            Assert.That(sight.Glare, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RogueHandKeepsItsSideWhenPickingUpAndDropping()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var pencil = em.SpawnAtPosition("Pen", grid.GridCoords);
            var system = em.System<GeneticsSystem>();
            const string alien = "GeneticsAlienHand";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(alien);
            Assert.That(system.Introduce(patient, [gene]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            var hands = em.System<SharedHandsSystem>();
            Assert.That(system.MoveRogueHand(patient, genome), Is.True);
            var hand = genome.RogueHand;
            Assert.That(hands.IsHolding(patient, pencil), Is.True);
            Assert.That(system.MoveRogueHand(patient, genome), Is.True);
            Assert.That(genome.RogueHand, Is.EqualTo(hand));
            Assert.That(hands.IsHolding(patient, pencil), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
