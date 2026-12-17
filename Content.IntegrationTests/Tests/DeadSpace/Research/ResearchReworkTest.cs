// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Server.DeadSpace.Anomaly;
using Content.Server.DeadSpace.Research;
using Content.Server.DeadSpace.Research.Components;
using Content.Shared.Anomaly.Components;
using Content.Shared.DeadSpace.Anomaly;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Research;

[TestFixture]
public sealed class ResearchReworkTest
{
    /// <summary>Генератор бросает исключение, если решения нет, поэтому хватает самой генерации.</summary>
    [Test]
    public async Task EveryTechnologyHasMatrix()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var generator = server.System<MatrixGeneratorSystem>();
            Assert.Multiple(() =>
            {
                foreach (var tech in server.ProtoMan.EnumeratePrototypes<TechnologyPrototype>())
                {
                    MosaicBoard board = null;
                    Assert.DoesNotThrow(() => board = generator.Generate(tech), tech.ID);
                    if (board == null)
                        continue;

                    var cells = board.GetCells();
                    Assert.That(board.Endpoints, Has.Count.GreaterThanOrEqualTo(2), tech.ID);
                    Assert.That(board.Endpoints.All(e => cells.Contains(e.Pos)), tech.ID);
                }
            });
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SolvedOnlyWhenRelatedChainConnectsEndpoints()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var mosaic = server.System<SharedResearchMosaicSystem>();
            var board = new MosaicBoard
            {
                Endpoints =
                {
                    new MosaicEndpoint { Pos = new Vector2i(-1, 0), Field = "FieldEnergy" },
                    new MosaicEndpoint { Pos = new Vector2i(1, 0), Field = "FieldMatter" },
                },
            };
            var placed = board.Endpoints.ToDictionary(e => e.Pos, e => e.Field);
            Assert.That(mosaic.IsSolved(board, placed), Is.False);

            placed[Vector2i.Zero] = "FieldTime";
            Assert.That(mosaic.IsSolved(board, placed), Is.False);

            placed[Vector2i.Zero] = "FieldThermodynamics";
            Assert.That(mosaic.IsSolved(board, placed), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ServerStoresAndSpendsData()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var data = server.System<ResearchDataSystem>();
            var uid = server.EntMan.SpawnEntity("ResearchAndDevelopmentServer", map.GridCoords);
            ProtoId<ResearchFieldPrototype> field = "FieldPlasma";
            Assert.That(server.EntMan.HasComponent<ResearchDataStorageComponent>(uid));
            Assert.That(data.AddData(uid, field, 10), "В новом сервере должны быть диски со свободным местом.");
            Assert.That(data.TrySpend(uid, field, 11), Is.False);
            Assert.That(data.TrySpend(uid, field, 4), Is.True);
            Assert.That(data.GetAvailable(uid).GetValueOrDefault(field), Is.EqualTo(6));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HiddenTechnologiesAreReachable()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var revealed = server.ProtoMan.EnumeratePrototypes<ReverseEngineeringPrototype>()
                .Where(p => p.Technology != null)
                .Select(p => p.Technology.Value.Id)
                .ToHashSet();
            var hidden = server.ProtoMan.EnumeratePrototypes<TechnologyPrototype>()
                .Where(t => t.Hidden && t.ID.StartsWith("Trophy"))
                .Select(t => t.ID);
            Assert.That(hidden, Is.SubsetOf(revealed));
        });
        await pair.CleanReturnAsync();
    }

    /// <summary>Каждой частице достаётся ровно одно последствие, и у всех есть перевод.</summary>
    [Test]
    public async Task ParticlesMatchEffects()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var loc = server.ResolveDependency<ILocalizationManager>();
            Assert.That(AnomalyParticles.Types, Has.Length.EqualTo(AnomalyParticles.Effects.Length));
            Assert.Multiple(() =>
            {
                foreach (var type in AnomalyParticles.Types)
                {
                    Assert.That(loc.HasString(AnomalyParticles.GetLocKey(type)), type.ToString());
                }

                foreach (var effect in AnomalyParticles.Effects)
                {
                    Assert.That(loc.HasString(AnomalyParticles.GetLocKey(effect)), effect.ToString());
                    Assert.That(loc.HasString($"{AnomalyParticles.GetLocKey(effect)}-popup"), effect.ToString());
                }
            });
        });
        await pair.CleanReturnAsync();
    }

    /// <summary>У каждой изучаемой аномалии есть резонанс, а у её ядер - ответ реактивной брони.</summary>
    [Test]
    public async Task EveryAnomalyHasResonanceAndCoreReaction()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var loc = server.ResolveDependency<ILocalizationManager>();
            var factory = server.ResolveDependency<IComponentFactory>();
            Assert.That(server.ProtoMan.Index<EntityPrototype>("ClothingOuterReactiveArmor")
                .TryGetComponent<ReactiveArmorComponent>(out var armor, factory));
            var cores = armor!.Reactions.SelectMany(r => r.Cores).ToHashSet();
            Assert.Multiple(() =>
            {
                foreach (var proto in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
                {
                    if (proto.Abstract || !proto.TryGetComponent<AnomalyParticleProfileComponent>(out _, factory) ||
                        !proto.TryGetComponent<AnomalyComponent>(out var anomaly, factory))
                    {
                        continue;
                    }

                    Assert.That(proto.TryGetComponent<AnomalyResonanceComponent>(out var resonance, factory), proto.ID);
                    Assert.That(resonance != null && loc.HasString(resonance.Description), proto.ID);
                    Assert.That(anomaly!.CorePrototype is { } core && cores.Contains(core.Id), proto.ID);
                    Assert.That(anomaly.CoreInertPrototype is { } inert && cores.Contains(inert.Id), proto.ID);
                }
            });
        });
        await pair.CleanReturnAsync();
    }

    /// <summary>Резонанс роняет сгустки, идёт отведённое время и кончается.</summary>
    [Test]
    public async Task ResonanceWorksAndEnds()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var resonance = server.System<AnomalyResonanceSystem>();
        EntityUid anomaly = default;
        AnomalyResonanceComponent comp = null;
        await server.WaitAssertion(() =>
        {
            anomaly = server.EntMan.SpawnEntity("AnomalyPyroclastic", map.GridCoords);
            comp = server.EntMan.GetComponent<AnomalyResonanceComponent>(anomaly);
            comp.Duration = TimeSpan.FromSeconds(3);
            comp.Interval = TimeSpan.FromSeconds(1);
            resonance.Activate(anomaly);
            Assert.That(resonance.IsActive((anomaly, comp)));
        });
        await pair.RunSeconds(4);
        await server.WaitAssertion(() =>
        {
            Assert.That(resonance.IsActive((anomaly, comp)), Is.False);
            Assert.That(server.EntMan.Count<PyroclasticShardComponent>(), Is.GreaterThan(0));
        });
        await pair.CleanReturnAsync();
    }
}
