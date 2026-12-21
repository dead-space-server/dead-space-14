// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Client.Alerts;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Item;
using Robust.Shared.Analyzers;
using Robust.Shared.GameObjects;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticsSpriteTest
{
    [Test]
    public async Task PressureAndAbsorptionAlertsResolveRepeatedlyWithoutMixingIcons()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        await client.WaitAssertion(() =>
        {
            var alerts = client.System<ClientAlertsSystem>();
            var sprites = client.System<SpriteSystem>();
            var cache = client.ResolveDependency<IResourceCache>();
            for (var pass = 0; pass < 2; pass++)
            {
                Check("LowPressure", "/Textures/Interface/Alerts/pressure.rsi", "lowpressure1", "lowpressure2");
                Check("VenusAbsorption", "_DeadSpace/Venus/actions.rsi", "swallow");
                Check("HighPressure", "/Textures/Interface/Alerts/pressure.rsi", "highpressure1", "highpressure2");
            }

            void Check(string id, string path, params string[] states)
            {
                Assert.That(alerts.TryGet(id, out var alert), Is.True, id);
                Assert.That(alert!.Icons, Has.Count.EqualTo(states.Length), id);
                var rsi = cache.GetResource<RSIResource>(new ResPath("/Textures") / new ResPath(path)).RSI;
                for (var i = 0; i < states.Length; i++)
                {
                    Assert.That(alert.Icons[i], Is.TypeOf<SpriteSpecifier.Rsi>(), id);
                    var icon = (SpriteSpecifier.Rsi) alert.Icons[i];
                    Assert.That(icon.RsiPath, Is.EqualTo(new ResPath(path)), id);
                    Assert.That(icon.RsiState, Is.EqualTo(states[i]), id);
                    Assert.That(rsi.TryGetState(icon.RsiState, out _), Is.True, id);
                    Assert.DoesNotThrow(() => sprites.Frame0(icon));
                }
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PottedMotherMatchesFlowerOnFloorAndInBothHands()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        await client.WaitAssertion(() =>
        {
            var em = client.EntMan;
            var sprites = client.System<SpriteSystem>();
            var mother = em.Spawn("MobVenusMother");
            var flower = em.Spawn("PottedPlant10");
            var holder = em.Spawn("MobHuman");
            var button = em.Spawn("ActionVenusDisguise");
            var layer = sprites.LayerMapGet(mother, "flower");
            var state = sprites.LayerGetRsiState(flower, 0).ToString();
            var rsi = sprites.LayerGetEffectiveRsi(flower, 0);
            Assert.That(rsi, Is.Not.Null);
            Assert.That(sprites.LayerGetEffectiveRsi(mother, layer), Is.SameAs(rsi));
            Assert.That(sprites.LayerGetRsiState(mother, layer).ToString(), Is.EqualTo(state));
            var icon = (SpriteSpecifier.Rsi) em.GetComponent<ActionComponent>(button).Icon;
            Assert.That(icon.RsiState, Is.EqualTo(state));
            em.EnsureComponent<ItemComponent>(mother);
            em.GetComponent<VenusMotherComponent>(mother).Potted = true;
            var update = new AfterAutoHandleStateEvent();
            em.EventBus.RaiseLocalEvent(mother, ref update);
            foreach (var hand in new[] { HandLocation.Left, HandLocation.Right })
            {
                var disguised = new GetInhandVisualsEvent(holder, hand);
                var expected = new GetInhandVisualsEvent(holder, hand);
                em.EventBus.RaiseLocalEvent(mother, disguised);
                em.EventBus.RaiseLocalEvent(flower, expected);
                var (_, stock) = expected.Layers.Single();
                var (_, actual) = disguised.Layers.Single();
                Assert.That(actual.RsiPath, Is.EqualTo(stock.RsiPath));
                Assert.That(actual.State, Is.EqualTo(stock.State));
            }
            foreach (var uid in new[] { mother, flower, holder, button })
                em.DeleteEntity(uid);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GeneticsActionsAndHandheldSpritesLoad()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var sprites = client.System<SpriteSystem>();
        var entities = client.EntMan;

        await client.WaitAssertion(() =>
        {
            var cache = client.ResolveDependency<IResourceCache>();
            var textures = new ResPath("/Textures");
            var actions = new ResPath("_DeadSpace/Genetics/actions.rsi");
            var rsi = cache.GetResource<RSIResource>(textures / actions).RSI;
            var states = new HashSet<string>();
            foreach (var name in new[] { "Light", "Discharge", "Kinesis", "Sonar", "Pocket", "Stopwatch", "Repair", "Filter" })
            {
                var action = entities.Spawn($"ActionGenetics{name}");
                var icon = entities.GetComponent<ActionComponent>(action).Icon;
                Assert.That(icon, Is.TypeOf<SpriteSpecifier.Rsi>(), name);
                var sprite = (SpriteSpecifier.Rsi) icon!;
                Assert.That(sprite.RsiPath, Is.EqualTo(actions), name);
                Assert.That(states.Add(sprite.RsiState), Is.True, $"{name} reuses another action's icon.");
                Assert.That(rsi.TryGetState(sprite.RsiState, out _), Is.True, name);
                Assert.DoesNotThrow(() => sprites.Frame0(sprite));
                entities.DeleteEntity(action);
            }

            var holder = entities.Spawn("MobHuman");
            CheckItem("GeneticsSignalTransmitter", "_DeadSpace/Genetics/activator.rsi", "activator");
            CheckItem("ArmBlade", "Objects/Weapons/Melee/armblade.rsi", "icon");
            entities.DeleteEntity(holder);

            void CheckItem(string prototype, string path, string state)
            {
                var item = entities.Spawn(prototype);
                var expected = cache.GetResource<RSIResource>(textures / path).RSI;
                Assert.That(entities.GetComponent<SpriteComponent>(item).BaseRSI, Is.SameAs(expected), prototype);
                Assert.That(sprites.LayerGetRsiState(item, 0).ToString(), Is.EqualTo(state), prototype);
                foreach (var hand in new[] { HandLocation.Left, HandLocation.Right })
                {
                    var visuals = new GetInhandVisualsEvent(holder, hand);
                    entities.EventBus.RaiseLocalEvent(item, visuals);
                    var (_, layer) = visuals.Layers.Single();
                    Assert.That(layer.RsiPath, Is.EqualTo(expected.Path.ToString()), prototype);
                    Assert.That(layer.State, Is.EqualTo($"inhand-{hand.ToString().ToLowerInvariant()}"), prototype);
                }

                entities.DeleteEntity(item);
            }
        });

        await pair.CleanReturnAsync();
    }
}
