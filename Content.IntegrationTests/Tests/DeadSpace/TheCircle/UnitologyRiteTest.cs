// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Decals;
using Content.Server.DeadSpace.Necromorphs.Unitology;
using Content.Server.DeadSpace.Necromorphs.Unitology.Components;
using Content.Server.Mind;
using Content.Shared.DeadSpace.Necromorphs.Unitology;
using Content.Shared.DeadSpace.Necromorphs.Unitology.Components;
using Content.Shared.DeadSpace.TheCircle.Cardinal;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class UnitologyRiteTest
{
    [Test]
    public async Task TypedRiteInitiatesFighter()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var rites = server.System<UnitologyHeadSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var minds = server.System<MindSystem>();
            var cardinal = entities.SpawnEntity("MobHuman", coords);
            var fighter = entities.SpawnEntity("MobHuman", coords);
            var stranger = entities.SpawnEntity("MobHuman", coords);
            minds.TransferTo(minds.CreateMind(null), fighter);
            minds.TransferTo(minds.CreateMind(null), stranger);
            entities.EnsureComponent<CircleSquadComponent>(cardinal);
            entities.EnsureComponent<CircleSquadComponent>(fighter);
            entities.EnsureComponent<UnitologyHeadComponent>(cardinal);

            void Begin(EntityUid target)
            {
                entities.EventBus.RaiseLocalEvent(cardinal, new SelectTargetRecruitmentEvent { Performer = cardinal, Target = target });
            }

            Begin(fighter);
            Assert.That(entities.HasComponent<UnitologyRiteComponent>(cardinal), Is.False, "No candles and no pentagram.");

            for (var i = 0; i < 3; i++)
                entities.SpawnEntity("Candle", coords);

            Assert.That(server.System<DecalSystem>().TryAddDecal("rune2", new EntityCoordinates(map.Grid, Vector2.Zero), out _), Is.True);

            Begin(stranger);
            Assert.That(entities.HasComponent<UnitologyRiteComponent>(cardinal), Is.False, "The crew is not the cardinal's to recruit.");

            Begin(fighter);
            var rite = entities.GetComponent<UnitologyRiteComponent>(cardinal);
            rites.TypeLetter(cardinal, '#');
            Assert.That(rite.Typed, Is.Zero);

            foreach (var letter in rite.Phrase)
                rites.TypeLetter(cardinal, char.ToUpperInvariant(letter));

            Assert.That(rite.Typed, Is.EqualTo(rite.Phrase.Length));
            rites.Update(0f);
            Assert.That(entities.HasComponent<UnitologyComponent>(fighter), Is.False, "However fast it is typed, the rite takes time.");

            rite.MinEnd = TimeSpan.Zero;
            rites.Update(0f);
            Assert.Multiple(() =>
            {
                Assert.That(entities.HasComponent<UnitologyRiteComponent>(cardinal), Is.False);
                Assert.That(entities.HasComponent<UnitologyComponent>(fighter), Is.True);
                Assert.That(entities.HasComponent<ObeliskActivateAbilityComponent>(fighter), Is.True);
            });

            entities.DeleteEntity(cardinal);
            entities.DeleteEntity(fighter);
            entities.DeleteEntity(stranger);
        });

        await pair.CleanReturnAsync();
    }
}
