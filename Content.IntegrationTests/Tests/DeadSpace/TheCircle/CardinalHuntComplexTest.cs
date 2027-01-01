// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.DeadSpace.TheCircle.Cardinal;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class CardinalHuntComplexTest
{
    [Test]
    public async Task HuntPointsToTheNearestComplex()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.Sessions.Single();

        EntityUid cardinal = default;
        await server.WaitPost(() =>
        {
            cardinal = entities.SpawnEntity("MobHuman", map.MapCoords);
            entities.AddComponent<CardinalScreamComponent>(cardinal).ChoiceExpires = TimeSpan.MaxValue;
            server.PlayerMan.SetAttachedEntity(session, cardinal);

            foreach (var y in new[] { 200f, 150f })
            {
                entities.AddComponent<LavalandComplexComponent>(
                    entities.SpawnEntity(null, new MapCoordinates(new Vector2(0f, y), map.MapId)));
            }
        });
        await pair.RunTicksSync(10);

        await client.WaitPost(() => client.EntMan.EntityNetManager.SendSystemNetworkMessage(
            new CardinalScreamChoiceEvent(entities.GetNetEntity(cardinal), CardinalScreamKind.Hunt)));
        await pair.RunTicksSync(20);

        Vector2? Shown() => client.EntMan.GetComponent<CardinalHuntComponent>(client.AttachedEntity!.Value).Complex;
        await client.WaitAssertion(() => Assert.That(Shown(), Is.EqualTo(new Vector2(0f, 150f))));

        // No arrow to a place on another map.
        await server.WaitPost(() =>
        {
            entities.System<SharedMapSystem>().CreateMap(out var other);
            entities.System<SharedTransformSystem>().SetMapCoordinates(cardinal, new MapCoordinates(Vector2.Zero, other));
        });
        await pair.RunSeconds(1);
        await client.WaitAssertion(() => Assert.That(Shown(), Is.Null));

        await pair.CleanReturnAsync();
    }
}
