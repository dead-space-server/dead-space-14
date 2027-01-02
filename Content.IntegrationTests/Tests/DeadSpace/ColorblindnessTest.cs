// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Traits;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Traits;
using Content.Shared.DeadSpace.Traits;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace;

[TestOf(typeof(ColorblindnessSystem))]
public sealed class ColorblindnessTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task GlassesCorrectOnlyTheirWearer()
    {
        var inventory = SEntMan.System<InventorySystem>();
        EntityUid glasses = default;
        EntityUid other = default;

        await AssertFilter(false);
        await Server.WaitAssertion(() =>
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies().WithTraitPreference("Colorblindness", ProtoMan);
            SEntMan.System<TraitSystem>().ApplyTraits(SPlayer, "Passenger", profile);
            Assert.That(SEntMan.HasComponent<ColorblindnessComponent>(SPlayer), Is.True);
            Assert.That(HandSys.TryGetActiveItem((SPlayer, Hands), out var item), Is.True);
            glasses = item.Value;
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(glasses).EntityPrototype.ID,
                Is.EqualTo("ClothingEyesGlassesColorCorrection"));
        });
        await AssertFilter(true);

        await Server.WaitAssertion(() =>
            Assert.That(inventory.TryEquip(SPlayer, glasses, "eyes"), Is.True));
        await AssertFilter(false);

        await Server.WaitAssertion(() =>
        {
            Assert.That(inventory.TryUnequip(SPlayer, "eyes"), Is.True);
            other = SEntMan.SpawnAtPosition(PlayerPrototype, SEntMan.GetCoordinates(PlayerCoords));
            Assert.That(inventory.TryEquip(other, glasses, "eyes"), Is.True);
        });
        await AssertFilter(true);

        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession, other));
        await AssertFilter(true);

        await Server.WaitAssertion(() =>
            Assert.That(inventory.TryUnequip(other, "eyes"), Is.True));
        await AssertFilter(false);

        await Server.WaitAssertion(() =>
            Assert.That(inventory.TryEquip(other, glasses, "pocket1", force: true), Is.True));
        await AssertFilter(false);

        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession, SPlayer));
        await AssertFilter(true);

        await Server.WaitAssertion(() =>
        {
            var ordinary = SEntMan.SpawnAtPosition("ClothingEyesGlasses", SEntMan.GetCoordinates(PlayerCoords));
            Assert.That(inventory.TryEquip(SPlayer, ordinary, "eyes"), Is.True);
        });
        await AssertFilter(true);

        await Server.WaitPost(() => SEntMan.RemoveComponent<ColorblindnessComponent>(SPlayer));
        await AssertFilter(false);
    }

    [TestCase("MobHamster", "equipped-EYES-hamster")]
    [TestCase("MobCorgiIan", "corgi-equipped-EYES-dog")]
    [TestCase("MobCorgiLisa", "corgi-equipped-EYES-dog")]
    [TestCase("MobCorgiIanOld", "corgi-equipped-EYES-dog")]
    [TestCase("MobMukhtar", "equipped-EYES-dog")]
    public async Task GlassesUsePetSprite(string wearer, string expectedState)
    {
        await SpawnTarget(wearer);
        var glasses = await Spawn("ClothingEyesGlassesColorCorrection");
        await Server.WaitAssertion(() =>
        {
            var inventory = SEntMan.System<InventorySystem>();
            Assert.That(inventory.TryEquip(STarget.Value, SEntMan.GetEntity(glasses), "eyes"), Is.True);
        });
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            var sprite = CEntMan.GetComponent<SpriteComponent>(CTarget.Value);
            var layer = sprite["eyes-0"];
            Assert.That(layer.RsiState.Name, Is.EqualTo(expectedState));
            Assert.That(layer.Color, Is.EqualTo(Color.FromHex("#FF91BA")));
        });
    }

    private async Task AssertFilter(bool expected)
    {
        await RunTicks(5);
        await Client.WaitAssertion(() =>
            Assert.That(Client.ResolveDependency<IOverlayManager>().HasOverlay<ColorblindnessOverlay>(),
                Is.EqualTo(expected)));
    }
}
