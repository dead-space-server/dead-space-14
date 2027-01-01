// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Server.Anomaly;
using Content.Server.DeadSpace.Anomaly;
using Content.Server.DeadSpace.Research;
using Content.Server.DeadSpace.Research.Components;
using Content.Shared.Anomaly.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Anomaly;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Research.Prototypes;
using Content.Shared.Singularity.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Research;

[TestFixture]
public sealed class ResearchReworkTest
{
    private static readonly EntProtoId ReactiveArmor = "ClothingOuterReactiveArmor";
    private static readonly EntProtoId ParticleGun = "WeaponPistolCHIMP";
    private static readonly EntProtoId ParticleEmitter = "MachineAPE";

    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  parent: ClothingOuterReactiveArmor
  id: ResearchReworkTestArmor
  components:
  - type: ReactiveArmor
    chance: 1
";

    /// <summary>Матрицы решают только на консоли теоретических расчётов.</summary>
    [Test]
    public async Task OnlyMosaicConsoleSolvesMatrices()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var factory = server.ResolveDependency<IComponentFactory>();
            var consoles = server.ProtoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(p => !p.Abstract && p.TryGetComponent<ResearchMosaicConsoleComponent>(out _, factory))
                .Select(p => p.ID);
            Assert.That(consoles, Is.EquivalentTo(new[] { "ComputerResearchMosaic" }));
        });
        await pair.CleanReturnAsync();
    }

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
                var names = AnomalyParticles.Types.Select(type => AnomalyParticles.GetName(type)).ToHashSet();
                Assert.That(names, Has.Count.EqualTo(20), "Комбинации повторяются");

                foreach (var type in AnomalyParticles.Types)
                {
                    Assert.That(AnomalyParticles.TryGetCombo(type, out var combo));
                    // Порядок частиц не важен.
                    Assert.That(AnomalyParticles.TryGetType(Enumerable.Reverse(combo), out var found) && found == type, type.ToString());
                }

                // У каждой комбинации есть снаряд и на М.А.Р.Т.Ы.Х., и на М.А.К.А.К.
                var factory = server.ResolveDependency<IComponentFactory>();
                server.ProtoMan.Index(ParticleGun)
                    .TryGetComponent<BatteryWeaponFireModesComponent>(out var gun, factory);
                server.ProtoMan.Index(ParticleEmitter).TryGetComponent<EmitterComponent>(out var ape, factory);
                foreach (var shots in new[] { gun!.FireModes.Select(mode => mode.Prototype.Id), ape!.SelectableTypes.Select(id => id.Id) })
                {
                    var types = shots.Select(id =>
                    {
                        server.ProtoMan.Index<EntityPrototype>(id).TryGetComponent<AnomalousParticleComponent>(out var particle, factory);
                        return particle!.ParticleType;
                    });
                    Assert.That(types, Is.EquivalentTo(AnomalyParticles.Types));
                }

                foreach (var effect in AnomalyParticles.Effects)
                {
                    Assert.That(loc.HasString(AnomalyParticles.GetLocKey(effect)), effect.ToString());
                    Assert.That(loc.HasString($"{AnomalyParticles.GetLocKey(effect)}-observed"), effect.ToString());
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
            Assert.That(server.ProtoMan.Index(ReactiveArmor)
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

    /// <summary>Технологическое ядро разряжает вещи нападающего, а жидкостное сбивает его с ног.</summary>
    [Test]
    [TestCase("AnomalyCoreTech")]
    [TestCase("AnomalyCoreLiquid")]
    public async Task ReactiveArmorAffectsAttacker(string coreId)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            var battery = server.System<SharedBatterySystem>();
            var hands = server.System<SharedHandsSystem>();

            // Оба на одной плитке, другой на тестовой карте нет.
            var wearer = entMan.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, 0.1f, 0.5f));
            var attacker = entMan.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, 0.9f, 0.5f));
            var wearerCell = entMan.SpawnEntity("PowerCellMedium", map.GridCoords);
            var attackerCell = entMan.SpawnEntity("PowerCellMedium", map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(wearer, wearerCell, checkActionBlocker: false));
            Assert.That(hands.TryPickupAnyHand(attacker, attackerCell, checkActionBlocker: false));

            var armor = entMan.SpawnEntity("ResearchReworkTestArmor", map.GridCoords);
            var core = entMan.SpawnEntity(coreId, map.GridCoords);
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(armor, "core_slot", core, null));
            Assert.That(server.System<InventorySystem>().TryEquip(wearer, armor, "outerClothing", silent: true, force: true));

            var damage = new DamageSpecifier { DamageDict = { ["Blunt"] = 10 } };
            server.System<DamageableSystem>().TryChangeDamage(wearer, damage, origin: attacker);

            var tech = coreId == "AnomalyCoreTech";
            Assert.Multiple(() =>
            {
                Assert.That(battery.GetCharge(attackerCell) <= 0f, Is.EqualTo(tech));
                Assert.That(battery.GetCharge(wearerCell), Is.GreaterThan(0f));
                Assert.That(entMan.HasComponent<KnockedDownComponent>(attacker), Is.EqualTo(!tech));
                Assert.That(entMan.HasComponent<KnockedDownComponent>(wearer), Is.False);
            });
        });
        await pair.CleanReturnAsync();
    }

    /// <summary>Заражённых изучают как обычные аномалии, после излечения профиль пропадает.</summary>
    [Test]
    public async Task InfectedHostsHaveParticleProfile()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            var anomalies = server.System<AnomalySystem>();
            var factory = server.ResolveDependency<IComponentFactory>();
            Assert.Multiple(() =>
            {
                foreach (var proto in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
                {
                    if (proto.Abstract || !proto.TryGetComponent<InnerBodyAnomalyInjectorComponent>(out var injector, factory))
                        continue;

                    var host = entMan.SpawnEntity("MobHuman", map.GridCoords);
                    entMan.AddComponents(host, injector.InjectionComponents);
                    Assert.That(entMan.GetComponentOrNull<AnomalyParticleProfileComponent>(host)?.Effects.Count,
                        Is.EqualTo(AnomalyParticles.Types.Length), proto.ID);
                    Assert.That(entMan.GetComponentOrNull<AnomalyResearchFieldComponent>(host)?.Fields.Count,
                        Is.GreaterThan(0), proto.ID);
                    Assert.That(entMan.HasComponent<AnomalyResonanceComponent>(host), proto.ID);

                    anomalies.EndAnomaly(host);
                    Assert.That(entMan.HasComponent<AnomalyParticleProfileComponent>(host), Is.False, proto.ID);
                }
            });
        });
        await pair.CleanReturnAsync();
    }

    /// <summary>Резонирующая пирокластическая аномалия роняет сгустки.</summary>
    [Test]
    public async Task ResonanceDropsShards()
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
            resonance.Toggle(anomaly);
            Assert.That(comp.Active);
        });
        await pair.RunSeconds(21);
        await server.WaitAssertion(() =>
        {
            Assert.That(comp.Active);
            Assert.That(server.EntMan.Count<PyroclasticShardComponent>(), Is.GreaterThan(0));
            resonance.Toggle(anomaly);
            Assert.That(comp.Active, Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
