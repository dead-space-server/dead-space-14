// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Genetics;
using Content.Server.GameTicking;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Server.StationEvents.Components;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Anomaly.Components;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.Humanoid;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticStationEventTest
{
    [Test]
    public async Task GameRulesOnlyAffectTargetAndReleaseTheirOwnEffects()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var other = await pair.CreateTestMap();
        var empty = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var ticker = server.System<GameTicker>();
            var genetics = server.System<GeneticsSystem>();
            var station = em.Spawn("TestStation", MapCoordinates.Nullspace);
            server.System<StationSystem>().AddGridToStation(station, grid.Grid);
            em.AddComponent<StationEventEligibleComponent>(station);
            var vacant = em.Spawn("TestStation", MapCoordinates.Nullspace);
            server.System<StationSystem>().AddGridToStation(vacant, empty.Grid);
            em.AddComponent<StationEventEligibleComponent>(vacant);
            var events = server.System<GeneticStationEventSystem>();
            Assert.That(events.Available(GeneticIncident.Echo), Is.False);
            var human = em.SpawnAtPosition("MobHuman", grid.GridCoords);
            var outside = em.SpawnAtPosition("MobHuman", other.GridCoords);
            var pet = em.SpawnAtPosition("MobCorgi", grid.GridCoords);
            var look = em.GetComponent<HumanoidAppearanceComponent>(human);
            look.Age = 55;
            var speech = em.EnsureComponent<LanguageComponent>(pet);
            speech.KnownLanguages.Remove("GeneralLanguage");
            speech.CantSpeakLanguages.Remove("GeneralLanguage");
            genetics.GetSequenceLayout(human);
            var genome = em.GetComponent<GenomeComponent>(human);
            var lab = em.SpawnAtPosition("GeneticsConsole", grid.GridCoords);
            var bench = em.GetComponent<GeneticsWorkbenchComponent>(lab);
            var anomaly = em.SpawnAtPosition(null, grid.GridCoords);
            var exposure = new AnomalyPulseEvent(anomaly, 0.1f, 1f, 1f);
            em.EventBus.RaiseLocalEvent(anomaly, ref exposure, true);
            em.EventBus.RaiseLocalEvent(anomaly, ref exposure, true);
            Assert.That(genome.Traces.Count, Is.EqualTo(1));
            Assert.That(genome.Identified, Is.Empty);
            var request = new GeneticsMessage(0, GeneticsAction.PrintTrace, "GeneticsPhaseSkin") { Actor = human };
            Assert.That(genetics.PrintTrace((lab, bench), human, request), Is.EqualTo("genetics-record-unavailable"));
            genetics.IdentifyTrace((lab, bench), genome);
            genetics.IdentifyTrace((lab, bench), genome);
            Assert.That(genome.Identified.Count, Is.EqualTo(1));
            Assert.That(em.GetComponent<GeneticsResearchComponent>(station).Achievements.Count, Is.EqualTo(1));
            Assert.That(genetics.PrintTrace((lab, bench), human, request), Is.EqualTo("genetics-sample-ready"));
            Assert.That(bench.Syringes, Is.EqualTo(2));
            genome.Active.Add("GeneticsFastTwitch");
            genome.Phenotypes.Add("GeneticsFastTwitch");
            foreach (var kind in System.Enum.GetValues<GeneticIncident>())
            {
                var id = "Genetic" + kind;
                Assert.That(events.Available(kind), Is.True, id);
                var rule = ticker.AddGameRule(id);
                var stationEvent = em.GetComponent<StationEventComponent>(rule);
                Assert.That(stationEvent.EarliestStart, Is.Zero, id);
                Assert.That(em.GetComponent<GeneticStationEventComponent>(rule).Incident, Is.EqualTo(kind));
                Assert.That(em.HasComponent<GeneticExposureComponent>(human), Is.False);
                Assert.That(em.HasComponent<GeneticExposureComponent>(pet), Is.False);
                Assert.That(events.Available(GeneticIncident.Echo), Is.False);
                var router = server.System<Content.Server.DeadSpace.CentComm.GameRuleStationSystem>();
                router.EnsureEventTarget(rule);
                Assert.That(router.GetTargetStation(rule), Is.EqualTo(station));
                ticker.StartGameRule(rule);
                Assert.That(ticker.IsGameRuleActive(rule), Is.True, id);
                Assert.That(stationEvent.EndTime, Is.Not.Null);
                var target = kind == GeneticIncident.PetEvolution ? pet : human;
                Assert.That(em.GetComponent<GeneticExposureComponent>(target).Source, Is.EqualTo(rule));
                Assert.That(em.HasComponent<GeneticExposureComponent>(outside), Is.False);
                Assert.That(server.System<GeneticStationEventSystem>().Available(GeneticIncident.Echo), Is.False);
                var phenotype = em.GetComponent<GeneticPhenotypeComponent>(target);
                switch (kind)
                {
                    case GeneticIncident.Rejuvenation:
                        Assert.That(look.Age, Is.EqualTo(40));
                        break;
                    case GeneticIncident.Inversion:
                        Assert.That(phenotype.Sprint, Is.LessThan(1f));
                        break;
                    case GeneticIncident.Degradation:
                        Assert.That(phenotype.Sprint, Is.InRange(1.01f, 1.2f));
                        break;
                    case GeneticIncident.PetEvolution:
                        Assert.That(speech.CantSpeakLanguages.Contains("GeneralLanguage"), Is.True);
                        break;
                    case GeneticIncident.Echo:
                        Assert.That(phenotype.SkinTint.A, Is.GreaterThan(0));
                        break;
                }
                if (kind == GeneticIncident.Echo)
                {
                    genetics.ClearIncident(target, vacant);
                    Assert.That(em.HasComponent<GeneticExposureComponent>(target), Is.True);
                    genetics.ClearIncident(target, rule);
                    Assert.That(em.HasComponent<GeneticExposureComponent>(target), Is.False);
                }
                ticker.EndGameRule(rule);
                Assert.That(em.HasComponent<GeneticExposureComponent>(target), Is.False);
                Assert.That(look.Age, Is.EqualTo(55));
                Assert.That(speech.KnownLanguages.Contains("GeneralLanguage"), Is.False);
                Assert.That(genome.Active.Contains("GeneticsFastTwitch"), Is.True);
            }
        });
        await pair.CleanReturnAsync();
    }
}
