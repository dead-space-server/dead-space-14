// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.CustomizableHumanoidSpawner;
using Content.Server.DeadSpace.Lavaland;
using Content.Server.Mind;
using Content.Shared.Alert;
using Content.Shared.Chat;
using Content.Shared.Clothing.Components;
using Content.Shared.DeadSpace.Blink;
using Content.Shared.DeadSpace.CustomizableHumanoidSpawner;
using Content.Shared.Inventory;
using Content.Shared.Storage;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.TheCircle;

[TestFixture]
public sealed class CircleStartingGearTest
{
    private const string LightArmor = "ClothingOuterArmorUnitologyLight";

    [TestCase("CustomizableSpawnerCircleCommander", LightArmor, true, false)]
    [TestCase("CustomizableSpawnerCircleHeavy", "ClothingOuterArmorUnitologyHeavy", true, false)]
    [TestCase("CustomizableSpawnerCircleLightDash", LightArmor, false, true)]
    [TestCase("CustomizableSpawnerCircleLightTeleport", LightArmor, false, true)]
    [TestCase("CustomizableSpawnerCircleEngineer", "ClothingOuterArmorUnitologyEngineer", false, false)]
    [TestCase("CustomizableSpawnerCircleMedicMend", null, false, false)]
    [TestCase("CustomizableSpawnerCircleGeist", "ClothingOuterHardsuitUnitologyGeist", false, false)]
    [TestCase("CustomizableSpawnerCircleLegionSurvival", "ClothingOuterHardsuitUnitologyLegion", false, false)]
    [TestCase("CustomizableSpawnerCircleMorLeap", null, false, false)]
    public async Task FighterLandsWithItsGear(string spawnerId, string suit, bool revolver, bool blink)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var session = server.PlayerMan.Sessions.Single();
            var spawner = entities.SpawnEntity(spawnerId, map.GridCoords);
            entities.GetComponent<CustomizableHumanoidSpawnerComponent>(spawner).ForceRandom = true;
            server.System<MindSystem>().ControlMob(session.UserId, spawner);
            var fighter = session.AttachedEntity!.Value;
            var inventory = server.System<InventorySystem>();

            inventory.TryGetSlotEntity(fighter, "outerClothing", out var armor);
            Assert.That(armor == null ? null : entities.GetComponent<MetaDataComponent>(armor.Value).EntityPrototype?.ID, Is.EqualTo(suit));

            // Every starting armour carries a helmet that fits its wearer.
            if (suit?.StartsWith("ClothingOuterArmorUnitology") == true)
            {
                var helmet = entities.GetComponent<ToggleableClothingComponent>(armor!.Value).ClothingUid;
                Assert.That(helmet, Is.Not.Null);
                Assert.That(inventory.CanEquip(fighter, helmet!.Value, "head", out _));
            }

            Assert.That(server.System<LavalandWeatherSystem>().IsWeatherImmune(fighter, entities.GetComponent<TransformComponent>(fighter)), Is.True);

            Assert.That(inventory.TryGetSlotEntity(fighter, "back", out var bag));
            var guns = entities.GetComponent<StorageComponent>(bag!.Value).Container.ContainedEntities
                .Count(item => entities.GetComponent<MetaDataComponent>(item).EntityPrototype?.ID == "WeaponRevolverRSh12");
            Assert.That(guns, Is.EqualTo(revolver ? 1 : 0));

            Assert.That(entities.HasComponent<BlinkItemComponent>(fighter), Is.EqualTo(blink));

            // The scream is a necromorph's, whatever the body.
            server.System<SharedChatSystem>().TryEmoteWithoutChat(fighter, "Scream");
            var collections = server.ProtoMan;
            var screams = new[] { "NecroScreams", "NecroScreamsWoman", "NecroScreamsOther" }
                .SelectMany(id => collections.Index<SoundCollectionPrototype>(id).PickFiles)
                .Select(path => path.ToString())
                .ToHashSet();
            var played = entities.EntityQuery<AudioComponent>().Count(audio => screams.Contains(audio.FileName));
            Assert.That(played, Is.EqualTo(1));
            Assert.That(server.System<AlertsSystem>().IsShowingAlert(fighter, "BlinkCooldown"), Is.EqualTo(blink));
        });

        await pair.CleanReturnAsync();
    }
}
