// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.DeadSpace.Lavaland;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace.Lavaland;

[TestFixture]
public sealed class SnowyardMechanicsTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task OpenedChestMimicBitesTheLeg()
    {
        await SpawnTarget("MobLavalandChestMimic");
        await Server.WaitAssertion(() =>
        {
            var mimic = STarget!.Value;
            var limbs = SEntMan.GetComponent<LimbBodyComponent>(SPlayer);
            var wounds = SEntMan.System<LimbWoundSystem>();
            float Legs() => wounds.LedgerFor(limbs.Zones[LimbWoundRules.Index(LimbZone.LegLeft)], "Piercing") +
                            wounds.LedgerFor(limbs.Zones[LimbWoundRules.Index(LimbZone.LegRight)], "Piercing");
            var before = Legs();

            SEntMan.EventBus.RaiseLocalEvent(mimic, new InteractHandEvent(SPlayer, mimic));

            Assert.That(Legs(), Is.GreaterThan(before));
            Assert.That(SEntMan.GetComponent<DamageableComponent>(SPlayer).TotalDamage.Float(), Is.GreaterThan(0f));
            Assert.That(SEntMan.GetComponent<LavalandChestMimicComponent>(mimic).State, Is.EqualTo(LavalandChestMimicState.Open));

            // Awake, it does not come to life once more.
            var bitten = Legs();
            SEntMan.EventBus.RaiseLocalEvent(mimic, new InteractHandEvent(SPlayer, mimic));
            Assert.That(Legs(), Is.EqualTo(bitten));
        });
    }

    [Test]
    public async Task FedLeporidIsTamed()
    {
        await SpawnTarget("MobLavalandLeporid");
        await Server.WaitAssertion(() =>
        {
            var mob = STarget!.Value;
            var leporid = SEntMan.GetComponent<LavalandLeporidComponent>(mob);
            var xform = SEntMan.GetComponent<TransformComponent>(mob);
            for (var i = 0; i < 5; i++)
            {
                Assert.That(SEntMan.HasComponent<LavalandTamedComponent>(mob), Is.False);
                leporid.NextFeed = TimeSpan.Zero;
                var meat = SEntMan.SpawnEntity("FoodMeat", xform.Coordinates);
                SEntMan.EventBus.RaiseLocalEvent(mob, new InteractUsingEvent(SPlayer, meat, mob, xform.Coordinates));
            }

            // Fully fed, it waits to be stroked.
            Assert.That(SEntMan.HasComponent<LavalandTamedComponent>(mob), Is.False);
            SEntMan.EventBus.RaiseLocalEvent(mob, new InteractHandEvent(SPlayer, mob));
            Assert.That(SEntMan.GetComponent<LavalandTamedComponent>(mob).Tamer, Is.EqualTo(SPlayer));
        });
    }

    [Test]
    public async Task BeatenLeporidIsNotWonBackByHealing()
    {
        await SpawnTarget("MobLavalandLeporid");
        await Server.WaitAssertion(() =>
        {
            var mob = STarget!.Value;
            var trust = SEntMan.GetComponent<LavalandLeporidComponent>(mob).Trust;
            var damageable = SEntMan.System<DamageableSystem>();
            var blow = new DamageSpecifier { DamageDict = { ["Blunt"] = 10 } };

            // One blow makes an enemy, however much it trusted, and an enemy stays one.
            trust[SPlayer] = 50f;
            damageable.TryChangeDamage(mob, blow, true, origin: SPlayer);
            var beaten = trust[SPlayer];
            Assert.That(beaten, Is.LessThan(0f));
            damageable.TryChangeDamage(mob, -blow, true, origin: SPlayer);
            Assert.That(trust[SPlayer], Is.EqualTo(beaten));
        });
    }

    [Test]
    public async Task SpecialCoreGrowsIntoTheUserOnce()
    {
        await SpawnTarget("LavalandLegionCoreSpecial");
        await Server.WaitAssertion(() =>
        {
            var core = STarget!.Value;
            SEntMan.EventBus.RaiseLocalEvent(core, new UseInHandEvent(SPlayer));
            SEntMan.EventBus.RaiseLocalEvent(core, new UseInHandEvent(SPlayer));

            var implants = SEntMan.GetComponent<ImplantedComponent>(SPlayer).ImplantContainer.ContainedEntities;
            Assert.That(implants.Count(SEntMan.HasComponent<LavalandRegenerativeCoreComponent>), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task RadioNoiseGrowsWithDistanceFromTheRelay()
    {
        await Server.WaitAssertion(() =>
        {
            var relays = SEntMan.System<LavalandTelecomRelaySystem>();
            var relay = new LavalandTelecomRelayComponent();
            var xform = SEntMan.GetComponent<TransformComponent>(SPlayer);
            var map = xform.MapUid!.Value;
            var position = SEntMan.System<SharedTransformSystem>().GetWorldPosition(xform);

            int Level(float distance, EntityUid lavaland) => relays.GetNoiseLevel(
                new LavalandRadioLink(relay, position + new Vector2(distance, 0f), lavaland, MapId.Nullspace), xform);

            Assert.That(Level(relay.ClearRange - 1f, map), Is.Zero);
            Assert.That(Level(relay.ClearRange + 10f, map), Is.EqualTo(1));
            Assert.That(Level(relay.MaxRange * 2f, map), Is.EqualTo(LavalandTelecomRelaySystem.NoiseLevels));
            // Whoever is not on the relay's lavaland hears no interference of their own.
            Assert.That(Level(relay.MaxRange, SPlayer), Is.Zero);
        });
    }
}
