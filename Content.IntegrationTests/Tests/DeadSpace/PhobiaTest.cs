// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Phobias;
using Content.Client.DeadSpace.Traits;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Traits;
using Content.Shared.Administration.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Phobias;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Preferences;
using Content.Shared.Storage.EntitySystems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace;

[TestOf(typeof(PhobiaSystem))]
public sealed class PhobiaTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [TestCase("ClothingMaskClown")]
    [TestCase("ClothingMaskMime")]
    [TestCase("ClothingMaskSadMime")]
    public async Task WornMasksTriggerCoulrophobia(string prototype)
    {
        var inventory = SEntMan.System<InventorySystem>();
        EntityUid wearer = default;
        EntityUid mask = default;
        await Server.WaitAssertion(() =>
        {
            var coords = SEntMan.GetCoordinates(TargetCoords);
            wearer = SEntMan.SpawnAtPosition(PlayerPrototype, coords);
            mask = SEntMan.SpawnAtPosition(prototype, coords);
            Assert.That(inventory.TryEquip(wearer, mask, "mask", force: true), Is.True);
        });
        await AssertEffect(null);
        await Server.WaitPost(() => GiveTraits("Coulrophobia"));
        await AssertEffect("Coulrophobia");
        await Server.WaitAssertion(() =>
            Assert.That(inventory.TryUnequip(wearer, "mask"), Is.True));
        await AssertEffect(null);
        await Server.WaitAssertion(() =>
            Assert.That(inventory.TryEquip(wearer, mask, "mask", force: true), Is.True));
        await AssertEffect(null);
    }

    [TestCase("ClothingMaskClown")]
    [TestCase("ClothingMaskMime")]
    [TestCase("ClothingMaskMimeSecurity")]
    public async Task LooseMasksStopWhenPickedUp(string prototype)
    {
        EntityUid mask = default;
        await Server.WaitPost(() =>
        {
            GiveTraits("Coulrophobia");
            mask = SEntMan.SpawnAtPosition(prototype, SEntMan.GetCoordinates(TargetCoords));
        });
        await AssertEffect("Coulrophobia", PhobiaVariant.LooseMask);
        await Server.WaitAssertion(() => Assert.That(HandSys.TryPickup(SPlayer, mask), Is.True));
        await AssertEffect(null);
    }

    [Test]
    public async Task StoredMasksAndOrdinaryMasksAreSafe()
    {
        await Server.WaitAssertion(() =>
        {
            GiveTraits("Coulrophobia");
            var coords = SEntMan.GetCoordinates(TargetCoords);
            var held = SEntMan.SpawnAtPosition("ClothingMaskClown", coords);
            var stored = SEntMan.SpawnAtPosition("ClothingMaskMime", coords);
            var bag = SEntMan.SpawnAtPosition("ClothingBackpack", coords);
            Assert.That(HandSys.TryPickup(SPlayer, held), Is.True);
            Assert.That(SEntMan.System<SharedStorageSystem>().Insert(bag, stored, out _), Is.True);
            SEntMan.SpawnAtPosition("ClothingMaskGas", coords);
        });
        await AssertEffect(null);
    }

    [Test]
    public async Task WhispersUseEveryLineBeforeRepeating()
    {
        await Client.WaitAssertion(() =>
        {
            var system = CEntMan.System<PhobiaSystem>();
            var phrases = Client.ResolveDependency<IPrototypeManager>().Index(PhobiaSystem.Thanatophobia).Phrases;
            Assert.That(phrases.Count, Is.GreaterThan(1));
            Assert.That(phrases, Is.Unique);

            var cycle = new LocId[phrases.Count];
            for (var round = 0; round < 3; round++)
            {
                var previous = cycle[^1];
                for (var i = 0; i < cycle.Length; i++)
                    cycle[i] = system.NextWhisper(phrases);

                Assert.That(cycle, Is.EquivalentTo(phrases));
                Assert.That(cycle[0], Is.Not.EqualTo(previous));
            }
        });
    }

    [Test]
    public async Task AllTraitsCoexistAndRevivalEndsWhisper()
    {
        var mobs = SEntMan.System<MobStateSystem>();
        EntityUid body = default;
        await Server.WaitAssertion(() =>
        {
            GiveTraits("Coulrophobia", "Thanatophobia", "Arachnophobia", "Colorblindness");
            Assert.That(SEntMan.HasComponent<ArachnophobiaComponent>(SPlayer), Is.True);
            Assert.That(SEntMan.HasComponent<CoulrophobiaComponent>(SPlayer), Is.True);
            Assert.That(SEntMan.HasComponent<ThanatophobiaComponent>(SPlayer), Is.True);
            body = SEntMan.SpawnAtPosition(PlayerPrototype, SEntMan.GetCoordinates(TargetCoords));
            InflictDamage(body, 120);
            Assert.That(mobs.IsCritical(body), Is.True);
        });
        await AssertEffect(null);
        await Server.WaitAssertion(() =>
        {
            InflictDamage(body, 180);
            Assert.That(mobs.IsDead(body), Is.True);
        });
        await AssertEffect("Thanatophobia");
        EntityUid clientBody = default;
        await Client.WaitAssertion(() =>
        {
            var overlays = Client.ResolveDependency<IOverlayManager>();
            Assert.That(overlays.HasOverlay<ColorblindnessOverlay>(), Is.True);
            var active = overlays.GetOverlay<PhobiaOverlay>();
            clientBody = active.Target;
            Assert.That(active.Effect.Sprite, Is.Null);
            var sprite = CEntMan.GetComponent<SpriteComponent>(clientBody);
            var turn = sprite[HumanoidVisualLayers.Head].DirOffset;
            Assert.That(turn, Is.Not.EqualTo(SpriteComponent.DirectionOffset.None));
            Assert.That(sprite[HumanoidVisualLayers.Eyes].DirOffset, Is.EqualTo(turn));
            Assert.That(sprite[HumanoidVisualLayers.Chest].DirOffset, Is.EqualTo(SpriteComponent.DirectionOffset.None));
        });
        await Server.WaitAssertion(() =>
        {
            SEntMan.System<RejuvenateSystem>().PerformRejuvenate(body);
            Assert.That(mobs.IsAlive(body), Is.True);
        });
        await AssertEffect(null);
        await Client.WaitAssertion(() =>
        {
            var sprite = CEntMan.GetComponent<SpriteComponent>(clientBody);
            Assert.That(sprite[HumanoidVisualLayers.Head].DirOffset, Is.EqualTo(SpriteComponent.DirectionOffset.None));
            Assert.That(sprite[HumanoidVisualLayers.Eyes].DirOffset, Is.EqualTo(SpriteComponent.DirectionOffset.None));
        });
        await Server.WaitPost(() => SEntMan.SpawnAtPosition("MobGiantSpider", SEntMan.GetCoordinates(TargetCoords)));
        await AssertEffect("Arachnophobia");
        await Server.WaitPost(() => SEntMan.RemoveComponent<ArachnophobiaComponent>(SPlayer));
        await AssertEffect(null);
    }

    [TestCase("MobArachnid", false)]
    [TestCase("MobGiantSpider", true)]
    [TestCase("MobSpiderSpace", true)]
    public async Task MildArachnophobiaIsBriefAndDoesNotBlockLiveSpiders(string prototype, bool dead)
    {
        await Server.WaitAssertion(() =>
        {
            GiveTraits("Arachnophobia");
            var target = SEntMan.SpawnAtPosition(prototype, SEntMan.GetCoordinates(TargetCoords));
            if (!dead)
                return;

            var mobs = SEntMan.System<MobStateSystem>();
            mobs.ChangeMobState(target, MobState.Dead);
            Assert.That(mobs.IsDead(target), Is.True);
        });
        await AssertEffect("Arachnophobia", PhobiaVariant.Mild);
        await RunSeconds(2);
        await AssertEffect(null);
        await Server.WaitPost(() => SEntMan.SpawnAtPosition("MobSpiderShiva", SEntMan.GetCoordinates(TargetCoords)));
        await AssertEffect("Arachnophobia");
    }

    [Test]
    public async Task LiveSpiderTakesPriorityAndChangingBodiesClearsSpiders()
    {
        EntityUid other = default;
        await Server.WaitPost(() =>
        {
            GiveTraits("Arachnophobia");
            var coords = SEntMan.GetCoordinates(TargetCoords);
            other = SEntMan.SpawnAtPosition("MobArachnid", coords);
            SEntMan.SpawnAtPosition("MobSpiderSpace", coords.Offset(new Vector2(1f, 0f)));
        });
        await AssertEffect("Arachnophobia");
        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession, other));
        await AssertEffect(null);
    }

    [Test]
    public async Task DeadMiceAndHumansDoNotTriggerArachnophobia()
    {
        await Server.WaitPost(() =>
        {
            GiveTraits("Arachnophobia", "Thanatophobia");
            var coords = SEntMan.GetCoordinates(TargetCoords);
            SEntMan.SpawnAtPosition(PlayerPrototype, coords);
            var mouse = SEntMan.SpawnAtPosition("MobMouse", coords);
            SEntMan.System<MobStateSystem>().ChangeMobState(mouse, MobState.Dead);
        });
        await AssertEffect(null);
    }

    [Test]
    public async Task EffectExpiresWhileClownRemainsInSight()
    {
        await Server.WaitAssertion(() =>
        {
            GiveTraits("Coulrophobia");
            var coords = SEntMan.GetCoordinates(TargetCoords);
            var clown = SEntMan.SpawnAtPosition(PlayerPrototype, coords);
            var mask = SEntMan.SpawnAtPosition("ClothingMaskClown", coords);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(clown, mask, "mask", force: true), Is.True);
        });
        await AssertEffect("Coulrophobia");
        await RunSeconds(4);
        await AssertEffect(null);
    }

    [Test]
    public async Task WallBlocksSightAndDeathEndsTheEffect()
    {
        EntityUid wall = default;
        await Server.WaitPost(() =>
        {
            GiveTraits("Arachnophobia");
            var coords = MapData.GridCoords.Offset(new Vector2(1.5f, 0.5f));
            wall = SEntMan.SpawnAtPosition("WallSolid", coords);
            SEntMan.SpawnAtPosition("MobGiantSpider", coords.Offset(new Vector2(1f, 0f)));
        });
        await AssertEffect(null);
        await Server.WaitPost(() => SEntMan.DeleteEntity(wall));
        await AssertEffect("Arachnophobia");
        await Server.WaitAssertion(() =>
        {
            InflictDamage(SPlayer, 300);
            Assert.That(SEntMan.System<MobStateSystem>().IsDead(SPlayer), Is.True);
        });
        await AssertEffect(null);
    }

    private void InflictDamage(EntityUid target, int amount)
    {
        SEntMan.System<DamageableSystem>().TryChangeDamage(target,
            new DamageSpecifier { DamageDict = { ["Blunt"] = amount } }, true);
    }

    private void GiveTraits(params string[] traits)
    {
        var profile = HumanoidCharacterProfile.DefaultWithSpecies();
        foreach (var trait in traits)
            profile = profile.WithTraitPreference(trait, ProtoMan);
        SEntMan.System<TraitSystem>().ApplyTraits(SPlayer, "Passenger", profile);
    }

    private async Task AssertEffect(string expected, PhobiaVariant variant = PhobiaVariant.Standard)
    {
        await RunSeconds(1);
        await Client.WaitAssertion(() =>
        {
            var overlays = Client.ResolveDependency<IOverlayManager>();
            var found = overlays.TryGetOverlay<PhobiaOverlay>(out var overlay);
            Assert.That(found ? overlay.Effect.ID : null, Is.EqualTo(expected));
            if (found)
            {
                Assert.That(overlay.Viewer, Is.EqualTo(CPlayer));
                Assert.That(overlay.Variant, Is.EqualTo(variant));
            }
        });
    }
}
