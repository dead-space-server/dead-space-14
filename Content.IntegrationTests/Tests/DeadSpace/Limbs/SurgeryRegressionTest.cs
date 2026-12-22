// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Surgery;
using Content.Server.Decals;
using Content.Server.DeadSpace.Body.Limbs;
using Content.Server.DeadSpace.Surgery;
using Content.Server.Temperature.Systems;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Part;
using Content.Shared.Movement.Components;
using Content.Shared.Standing;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.OrganPrinter;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.EntityEffects;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Systems;
using Content.Shared.Traits.Assorted;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Limbs;

[TestFixture]
public sealed class SurgeryRegressionTest
{
    private static readonly ProtoId<SurgerySterilePrototype> Sterile = "Default";
    private static readonly ProtoId<SurgeryOperationPrototype> Attach = "AttachHead";
    private static readonly ProtoId<SurgeryOperationPrototype> Amputate = "AmputateHead";
    private static readonly ProtoId<ReagentPrototype> OpporozidoneId = "Opporozidone";

    [TestCase(0, false, false, false, false)]
    [TestCase(1, false, false, false, false)]
    [TestCase(0, true, false, false, false)]
    [TestCase(0, false, true, false, false)]
    [TestCase(2, false, false, false, true)]
    [TestCase(1, true, false, false, true)]
    [TestCase(1, false, true, false, true)]
    [TestCase(0, true, true, false, true)]
    [TestCase(3, false, false, false, true)]
    [TestCase(0, false, false, true, true)]
    [TestCase(1, false, false, true, true)]
    [TestCase(0, true, false, true, true)]
    public void PickerShowsChoicesAndBleeding(int organs, bool item, bool shard, bool stanch, bool visible)
    {
        Assert.That(SurgeryField.NeedsPicker(organs, item, shard, stanch), Is.EqualTo(visible));
    }

    [TestCase(960, 540, 500, 140)]
    [TestCase(960, 540, 255, 0)]
    [TestCase(640, 480, 380, 212)]
    [TestCase(512, 360, 215, 25)]
    public void HintAvoidsPicker(int width, int height, int left, int top)
    {
        var view = new Vector2(width, height);
        var picker = UIBox2.FromDimensions(new Vector2(left, top), new Vector2(260, 268));
        var size = new Vector2(342, 48);
        var at = SurgeryHint.PositionNear(new Vector2(left - 195, top + 6), size, view, picker);
        var hint = UIBox2.FromDimensions(at, size);
        Assert.That(UIBox2.FromDimensions(Vector2.Zero, view).Encloses(hint), Is.True);
        Assert.That(hint.Intersects(picker), Is.False);
    }

    [TestCase("MobHuman", LimbOrgan.Brain, "OrganHumanBrain")]
    [TestCase("MobSlimePerson", LimbOrgan.Core, "SentientSlimeCore")]
    public async Task JarPausesDecayOfRemovedOrgan(string species, LimbOrgan kind, string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition(species, map.GridCoords);
            var jar = entities.SpawnAtPosition("BrainJar", map.GridCoords);
            var slots = entities.System<ItemSlotsSystem>();
            var port = entities.System<SurgeryLimbPort>();
            Assert.That(port.TryTakeOrgan(patient, kind, new SurgeryResult(), null), Is.True);
            var organ = entities.AllEntities<LimbFreshComponent>().Single(e =>
                entities.GetComponent<MetaDataComponent>(e.Owner).EntityPrototype?.ID == prototype);
            var freshness = entities.System<LimbFreshSystem>();
            freshness.Update(15f);
            var remaining = organ.Comp.Left;
            Assert.That(remaining, Is.GreaterThan(0f).And.LessThan(organ.Comp.Total));
            Assert.That(slots.TryInsert(jar, "brain", organ.Owner, null), Is.True);
            freshness.Update(organ.Comp.Total * 2f);
            Assert.That(organ.Comp.Left, Is.EqualTo(remaining));
            Assert.That(organ.Comp.Spent, Is.False);
            Assert.That(slots.TryEject(jar, "brain", null, out var item), Is.True);
            Assert.That(item, Is.EqualTo(organ.Owner));
            freshness.Update(1f);
            Assert.That(organ.Comp.Left, Is.EqualTo(remaining - 1f));
            freshness.Update(remaining);
            Assert.That(organ.Comp.Spent, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(LimbZone.Head)]
    [TestCase(LimbZone.ArmLeft)]
    [TestCase(LimbZone.ArmRight)]
    [TestCase(LimbZone.HandLeft)]
    [TestCase(LimbZone.HandRight)]
    [TestCase(LimbZone.LegLeft)]
    [TestCase(LimbZone.LegRight)]
    [TestCase(LimbZone.FootLeft)]
    [TestCase(LimbZone.FootRight)]
    public async Task DetachedMachinePartsDoNotDecay(LimbZone zone)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobIPC", map.GridCoords);
            var wounds = entities.System<LimbWoundSystem>();
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            Assert.That(wounds.Amputate(patient, zone), Is.True);
            var part = entities.AllEntities<BodyPartComponent>().Single(e =>
                e.Comp.Body == null && wounds.PartFits(zone, e.Owner)).Owner;
            Assert.That(entities.HasComponent<LimbFreshComponent>(part), Is.False);
            entities.System<LimbFreshSystem>().Update(3600f);
            Assert.That(wounds.TryReattach(patient, zone, part, false), Is.True);
            var state = body.Zones[LimbWoundRules.Index(zone)];
            Assert.That(state.Atrophied, Is.False);
            Assert.That(state.Health, Is.EqualTo(LimbWoundRules.HealthFor(zone, body)));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MachineDoesNotAccumulateBrainDecayAfterDeath()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobIPC", map.GridCoords);
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            var wounds = entities.System<LimbWoundSystem>();
            wounds.KillByLimbs(patient);
            Assert.That(body.Died, Is.Not.Null);
            entities.System<SurgeryOrganFreshSystem>().Update(3600f);
            Assert.That(body.Decay, Is.Zero);
            Assert.That(body.Organs[(int) LimbOrgan.Brain].Ruptured, Is.False);
            Assert.That(entities.HasComponent<UnrevivableComponent>(patient), Is.False);
            Assert.That(wounds.Amputate(patient, LimbZone.Head), Is.True);
            var head = entities.AllEntities<BodyPartComponent>().Single(e =>
                e.Comp.Body == null && e.Comp.PartType == BodyPartType.Head);
            Assert.That(entities.HasComponent<LimbFreshComponent>(head.Owner), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void MissingEyeObscuresItsOwnHalfOnly()
    {
        var viewport = new UIBox2(40, 10, 1240, 710);
        Assert.That(SurgeryMedicalOverlaySystem.ObscuredHalf(viewport, SurgeryEye.Left), Is.EqualTo(new UIBox2(640, 10, 1240, 710)));
        Assert.That(SurgeryMedicalOverlaySystem.ObscuredHalf(viewport, SurgeryEye.Right), Is.EqualTo(new UIBox2(40, 10, 640, 710)));
        Assert.That(SurgeryMedicalOverlaySystem.ObscuredHalf(viewport, SurgeryEye.Both), Is.Null);
        Assert.That(LimbWoundRules.Vision(1, 0), Is.Zero);
        Assert.That(LimbWoundRules.Vision(2, 0), Is.EqualTo(9));
        var eyes = new UIBox2(13, 6, 18, 8);
        Assert.That(SurgeryField.EyeArea(eyes, "EyeRight").Right, Is.LessThan(eyes.Center.X));
        Assert.That(SurgeryField.EyeArea(eyes, "EyeLeft").Left, Is.GreaterThan(eyes.Center.X));
    }

    [Test]
    public void SeveredRegionsCannotKeepAnOpenCavity()
    {
        foreach (var zone in Enum.GetValues<LimbZone>())
        {
            if (!LimbWoundRules.IsBody(zone))
                continue;

            var limbs = new LimbBodyComponent();
            var injury = limbs.Zones[(int) zone];
            injury.Severed = true;
            limbs.Zones[(int) zone] = injury;
            Assert.That(SurgeryClientSystem.MissingRegion(limbs, zone), Is.True, zone.ToString());
            if (LimbWoundRules.TryCarried(zone, out var distal))
                Assert.That(SurgeryClientSystem.MissingRegion(limbs, distal), Is.True, distal.ToString());
            if (zone != LimbZone.Head)
                continue;
            Assert.That(SurgeryClientSystem.MissingRegion(limbs, LimbZone.Eyes), Is.True);
            Assert.That(SurgeryClientSystem.MissingRegion(limbs, LimbZone.Mouth), Is.True);
        }
    }

    [Test]
    public void SurgeryFitsTheSprite()
    {
        var head = new UIBox2(11, 3, 20, 10);
        Assert.That(SurgeryField.Fit(LimbZone.Head, head).Bottom, Is.LessThan(6f));
        var chest = new UIBox2(10, 10, 21, 24);
        Assert.That(SurgeryField.Fit(LimbZone.Torso, chest).Bottom,
            Is.LessThanOrEqualTo(SurgeryField.Fit(LimbZone.Groin, chest).Top));

        foreach (var zone in new[] { LimbZone.HandLeft, LimbZone.FootRight, LimbZone.ArmLeft, LimbZone.LegRight })
        foreach (var part in new[] { new UIBox2(4, 17, 11, 23), new UIBox2(7, 18, 11, 22), new UIBox2(16, 29, 22, 32) })
        {
            var field = SurgeryField.Fit(zone, part);
            Assert.That(part.Contains(field.TopLeft) && part.Contains(field.BottomRight), Is.True);
        }
    }

    [Test]
    public void FieldFollowsTurnedAndMirroredBodies()
    {
        var field = new SurgeryField();
        var origin = new Vector2(17f, -6f);
        foreach (var scale in new[] { 0.5f, 1f, 2f })
        foreach (var angle in new[] { 0f, MathF.PI / 2f, -MathF.PI / 2f, 0.63f })
        foreach (var mirror in new[] { -1, 1 })
        {
            var rotation = Matrix3x2.CreateRotation(angle);
            var across = Vector2.Transform(new Vector2(0.25f * mirror, 0f), rotation) * scale;
            var down = Vector2.Transform(new Vector2(0f, -0.18f), rotation) * scale;
            field.Project(origin, origin + across, origin + down);
            var heart = origin + across * 0.50f + down * 0.40f;
            Assert.That(field.Contains(heart), Is.True);
            Assert.That(Vector2.Distance(field.Local(heart), new Vector2(120f, 80f)), Is.LessThan(0.01f));
            Assert.That(field.Contains(origin + across * 1.15f), Is.False);
        }

        field.Hide();
        Assert.That(field.Contains(origin), Is.False);
    }

    [Test]
    public async Task MedicalHudTogglesSanitation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var hud = entities.SpawnAtPosition("ClothingEyesHudMedical", where);
            var inventory = entities.System<InventorySystem>();
            Assert.That(inventory.TryEquip(doctor, hud, "eyes", silent: true, force: true), Is.True);
            var action = entities.GetComponent<SurgerySanitationSensorComponent>(hud).Action.Value;
            var component = entities.GetComponent<ActionComponent>(action);
            Assert.That(component.AttachedEntity, Is.EqualTo(doctor));
            Assert.That(component.Toggled, Is.True);
            var view = entities.GetComponent<SurgerySanitationViewComponent>(doctor);
            var sanitation = entities.System<SurgerySanitationSystem>();
            sanitation.RefreshView(doctor, view);
            Assert.That(view.Grid, Is.EqualTo(map.Grid.Owner));
            Assert.That(view.Total, Is.Zero);
            var actions = entities.System<SharedActionsSystem>();
            actions.PerformAction(doctor, (action, component), predicted: false);
            Assert.That(entities.HasComponent<SurgerySanitationViewComponent>(doctor), Is.False);
            Assert.That(component.Toggled, Is.False);
            actions.PerformAction(doctor, (action, component), predicted: false);
            Assert.That(entities.HasComponent<SurgerySanitationViewComponent>(doctor), Is.True);
            Assert.That(inventory.TryUnequip(doctor, "eyes", silent: true, force: true), Is.True);
            Assert.That(entities.HasComponent<SurgerySanitationViewComponent>(doctor), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SanitationSharesTheTableSampleAndIgnoresContainedTrash()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var adjacent = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            var behind = new EntityCoordinates(map.Grid, 2.5f, 0.5f);
            var maps = server.System<SharedMapSystem>();
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, adjacent, map.Tile.Tile);
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, behind, map.Tile.Tile);
            var table = entities.SpawnAtPosition("OperatingTable", where);
            var patient = entities.SpawnAtPosition("MobHuman", where);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var sanitation = entities.System<SurgerySanitationSystem>();
            var rules = server.ResolveDependency<IPrototypeManager>().Index(Sterile);
            var inventory = entities.System<InventorySystem>();
            void Dress(EntityUid uid)
            {
                foreach (var (slot, item) in new[] { ("gloves", "ClothingHandsGlovesLatex"), ("head", "ClothingHeadHatSurgcapBlue"), ("mask", "ClothingMaskSterile") })
                    Assert.That(inventory.TryEquip(uid, entities.SpawnAtPosition(item, where), slot, silent: true, force: true), Is.True);
            }

            Dress(doctor);
            var sample = sanitation.Sample(table, rules);
            float Refresh()
            {
                sample.Expires = TimeSpan.Zero;
                return sanitation.Exposure(doctor, patient, rules, null);
            }

            Assert.That(sample.Total, Is.Zero);
            var scalpel = entities.SpawnAtPosition("Scalpel", where);
            var shiv = entities.SpawnAtPosition("ScalpelShiv", where);
            Assert.That(sanitation.Exposure(doctor, patient, rules, scalpel), Is.Zero);
            Assert.That(sanitation.Exposure(doctor, patient, rules, shiv), Is.EqualTo(rules.Improvised));
            Assert.That(Refresh(), Is.EqualTo(rules.Clutter));
            entities.DeleteEntity(shiv);
            Assert.That(Refresh(), Is.Zero);
            var toolbox = entities.SpawnAtPosition("ToolboxMechanical", adjacent);
            var clutter = Refresh();
            Assert.That(clutter, Is.Positive);
            var animal = entities.SpawnAtPosition("MobCat", adjacent);
            Assert.That(Refresh(), Is.GreaterThan(clutter));
            entities.DeleteEntity(toolbox);
            entities.DeleteEntity(animal);
            Assert.That(Refresh(), Is.Zero);
            var trash = entities.SpawnAtPosition("TrashBananaPeel", adjacent);
            Assert.That(sanitation.Exposure(doctor, patient, rules, null), Is.Zero);
            Assert.That(Refresh(), Is.Positive);
            var center = SurgerySanitationViewComponent.Center;
            Assert.That(sample.Levels[center + 1], Is.GreaterThan(sample.Levels[center]));
            var view = entities.EnsureComponent<SurgerySanitationViewComponent>(doctor);
            sanitation.RefreshView(doctor, view);
            Assert.That(view.Levels, Is.SameAs(sample.Levels));
            Assert.That(view.Total, Is.Positive);
            var site = entities.EnsureComponent<SurgerySiteComponent>(patient);
            entities.System<SurgeryInfectionSystem>().Contaminate(doctor, patient, site, SurgeryVerbKind.Incise, true, scalpel);
            Assert.That(site.Germs, Is.Positive);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(doctor, trash), Is.True);
            Assert.That(Refresh(), Is.Zero);
            var visitor = entities.SpawnAtPosition("MobHuman", adjacent);
            Assert.That(Refresh(), Is.Positive);
            Dress(visitor);
            Assert.That(Refresh(), Is.Zero);
            entities.SpawnAtPosition("Puddle", where);
            Assert.That(Refresh(), Is.EqualTo(rules.Puddle));
            entities.SpawnAtPosition("TrashBananaPeel", behind);
            Assert.That(Refresh(), Is.GreaterThan(rules.Puddle));
            entities.SpawnAtPosition("WallSolid", adjacent);
            Assert.That(Refresh(), Is.EqualTo(rules.Puddle));
            Assert.That(sample.Levels[center + 2], Is.EqualTo(byte.MaxValue));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OrganTargetsMoveWithThePatient()
    {
        await using var pair = await PoolManager.GetServerClient();
        await pair.Client.WaitAssertion(() =>
        {
            var field = new SurgeryField { Alive = true };
            byte picked = 255;
            field.Picked += organ => picked = organ;
            var origin = new Vector2(4, -2);
            var right = new Vector2(0, -0.22f);
            var down = new Vector2(-0.25f, 0);
            field.Project(origin, origin + right, origin + down);
            var heart = (byte) LimbOrgan.Heart;
            var kidneys = (byte) LimbOrgan.Kidneys;
            var brain = (byte) LimbOrgan.Brain;
            byte[] organs = [heart, kidneys, brain];
            field.Show(organs, [], 255, true, false, LimbZone.Torso, "Human");
            field.Update(origin + right * 0.34f + down * 0.45f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(255));
            field.Update(origin + right * 0.5f + down * 0.4f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(heart));
            field.Show(organs, [], 255, true, false, LimbZone.Groin, "Human");
            field.Update(origin + right * 0.34f + down * 0.45f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(kidneys));
            field.Show(organs, [], 255, true, false, LimbZone.Head, "Human");
            field.Update(origin + right * 0.5f + down * 0.42f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(brain));
            picked = 255;
            field.Show([heart], [kidneys, brain], 255, true, false, LimbZone.Torso, "Human");
            field.Update(origin + right * 0.05f + down * 0.05f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(heart));
            picked = 255;
            field.Bleed(1);
            field.Update(origin + right * 0.5f + down * 0.4f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(255));
            field.StopBleed();
            field.Show(organs, [], 255, true, false, LimbZone.HandRight, "Human");
            picked = 255;
            field.Update(origin + right * 0.5f + down * 0.4f, true, true, true, 0.1f);
            Assert.That(picked, Is.EqualTo(255));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task WornToolsRespectHandsAndMaterials(bool unequip)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        EntityUid user = default;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var gloves = entities.SpawnAtPosition("ClothingHandsSurgeryOmnitool", map.GridCoords);
            var inv = entities.System<InventorySystem>();
            var hands = entities.System<SharedHandsSystem>();
            var tools = entities.System<SurgeryOmnitoolSystem>();
            var mode = entities.GetComponent<SurgeryOmnitoolComponent>(gloves);
            var interaction = entities.System<SharedInteractionSystem>();
            Assert.That(hands.TryPickup(user, gloves), Is.True);
            Assert.That(interaction.UseInHandInteraction(user, gloves), Is.True);
            Assert.That(inv.TryGetSlotEntity(user, "gloves", out var worn) && worn == gloves, Is.True);
            Assert.That(tools.Active(user), Is.Null);
            var item = entities.SpawnAtPosition("SurgeryMarker", map.GridCoords);
            Assert.That(hands.TryPickup(user, item), Is.True);
            Assert.That(interaction.InteractionActivate(user, gloves, checkUseDelay: false), Is.True);
            Assert.That(mode.Enabled, Is.False);
            Assert.That(hands.GetActiveItem(user), Is.EqualTo(item));
            Assert.That(hands.TryGetEmptyHand(user, out var free), Is.True);
            hands.SetActiveHand(user, free);
            Assert.That(interaction.InteractionActivate(user, gloves, checkUseDelay: false), Is.True);
            Assert.That(mode.Enabled, Is.False);
            Assert.That(hands.GetEmptyHandCount(user), Is.EqualTo(1));
            Assert.That(hands.TryDrop(user, item), Is.True);
            Assert.That(interaction.InteractionActivate(user, gloves, checkUseDelay: false), Is.True);
            Assert.That(tools.Active(user), Is.EqualTo(gloves));
            Assert.That(hands.GetEmptyHandCount(user), Is.Zero);
            Assert.That(hands.TryPickupAnyHand(user, item), Is.False);
            foreach (var hand in hands.EnumerateHeld(user))
                Assert.That(entities.GetComponent<VirtualItemComponent>(hand).BlockingEntity, Is.EqualTo(gloves));
            tools.Prepare(user, SurgeryVerbKind.Clamp, SurgeryVerbKind.Retract);
            Assert.That(mode.CanUse(SurgeryVerbKind.Clamp), Is.True);
            Assert.That(interaction.AltInteract(user, gloves), Is.True);
            Assert.That(mode.CanUse(SurgeryVerbKind.Retract), Is.True);
            Assert.That(mode.CanUse(SurgeryVerbKind.Clamp), Is.False);
            tools.Prepare(user, SurgeryVerbKind.MendBone);
            Assert.That(mode.CanUse(SurgeryVerbKind.MendBone), Is.False);
            Assert.That(mode.CanSwitch, Is.False);
            var sterile = server.ResolveDependency<IPrototypeManager>().Index(Sterile);
            Assert.That(sterile.Gloves, Does.Contain("ClothingHandsSurgeryOmnitool"));
            if (unequip)
                Assert.That(inv.TryUnequip(user, "gloves", silent: true, force: true), Is.True);
            else
                Assert.That(hands.TryDrop(user), Is.True);
            Assert.That(mode.Enabled, Is.False);
            Assert.That(tools.Active(user), Is.Null);
        });
        server.RunTicks(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<SharedHandsSystem>().GetEmptyHandCount(user), Is.EqualTo(2));
            Assert.That(server.EntMan.AllEntities<SurgeryOmnitoolHandComponent>(), Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SanitationTracksSpillsAndWashableFloorDirt()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var adjacent = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            var tile = new EntityCoordinates(map.Grid, 1f, 0f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, adjacent, map.Tile.Tile);
            var table = entities.SpawnAtPosition("OperatingTable", where);
            var sanitation = entities.System<SurgerySanitationSystem>();
            var rules = server.ResolveDependency<IPrototypeManager>().Index(Sterile);
            var sample = sanitation.Sample(table, rules);
            float Refresh()
            {
                sample.Expires = TimeSpan.Zero;
                return sanitation.Sample(table, rules).Total;
            }

            var decals = entities.System<DecalSystem>();
            Assert.That(decals.TryAddDecal("Dirt", tile, out _, cleanable: false), Is.True);
            Assert.That(Refresh(), Is.Zero);
            Assert.That(decals.TryAddDecal("DirtLight", tile, out var first, cleanable: true), Is.True);
            var dirt = Refresh();
            Assert.That(dirt, Is.Positive);
            Assert.That(sample.Levels[SurgerySanitationViewComponent.Center + 1], Is.Positive);
            Assert.That(decals.TryAddDecal("DirtHeavy", tile, out var second, cleanable: true), Is.True);
            Assert.That(Refresh(), Is.EqualTo(dirt));
            var blood = entities.SpawnAtPosition("PuddleBlood", adjacent);
            Assert.That(Refresh(), Is.GreaterThan(dirt));
            Assert.That(decals.RemoveDecal(map.Grid.Owner, first), Is.True);
            Assert.That(decals.RemoveDecal(map.Grid.Owner, second), Is.True);
            Assert.That(Refresh(), Is.EqualTo(rules.Puddle * 0.8f).Within(0.001f));
            entities.DeleteEntity(blood);
            Assert.That(Refresh(), Is.Zero);
            Assert.That(sample.Levels[SurgerySanitationViewComponent.Center + 1], Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BrainJarAndPrintableTails()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var jar = entities.SpawnAtPosition("BrainJar", map.GridCoords);
            var brain = entities.SpawnAtPosition("OrganHumanBrain", map.GridCoords);
            var heart = entities.SpawnAtPosition("OrganHumanHeart", map.GridCoords);
            var slots = entities.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(jar, "brain", heart, null), Is.False);
            entities.System<SurgeryOrganFreshSystem>().MakeFresh(brain, 0.25f);
            var fresh = entities.GetComponent<LimbFreshComponent>(brain);
            var left = fresh.Left;
            Assert.That(slots.TryInsert(jar, "brain", brain, null), Is.True);
            entities.System<LimbFreshSystem>().Update(3f);
            Assert.That(fresh.Left, Is.EqualTo(left));
            Assert.That(slots.TryEject(jar, "brain", null, out var ejected), Is.True);
            Assert.That(ejected, Is.EqualTo(brain));
            entities.System<LimbFreshSystem>().Update(3f);
            Assert.That(fresh.Left, Is.LessThan(left));
            var printer = entities.SpawnAtPosition("OrganPrinter", map.GridCoords);
            var tails = entities.GetComponent<OrganPrinterComponent>(printer).Entries
                .Where(e => e.Product.Id.StartsWith("SurgeryAppendageTail")).ToArray();
            Assert.That(tails.Length, Is.EqualTo(4));
            foreach (var tail in tails)
            {
                var appendage = entities.SpawnAtPosition(tail.Product, map.GridCoords);
                Assert.That(entities.HasComponent<SurgeryAppendageComponent>(appendage), Is.True);
            }
        });
        await pair.CleanReturnAsync();
    }

    private static EntityEffect Opporozidone(IPrototypeManager prototypes)
    {
        var reagent = prototypes.Index(OpporozidoneId);
        Assert.That(reagent.WorksOnTheDead, Is.True);
        return reagent.Metabolisms["Medicine"].Effects.Single();
    }

    [Test]
    public async Task OpporozidoneReversesBrainDecayOnlyInColdCorpses()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var limbs = entities.GetComponent<LimbBodyComponent>(patient);
            var fresh = entities.System<SurgeryOrganFreshSystem>();
            var effects = entities.System<SharedEntityEffectsSystem>();
            var temperature = entities.System<TemperatureSystem>();
            var effect = Opporozidone(server.ProtoMan);
            var brain = (int) LimbOrgan.Brain;

            temperature.ForceChangeTemperature(patient, 140f);
            Assert.That(effects.TryApplyEffect(patient, effect), Is.False);
            temperature.ForceChangeTemperature(patient, 310f);
            entities.System<LimbWoundSystem>().KillByLimbs(patient);
            fresh.Update(600f);
            Assert.That(limbs.Organs[brain].Ruptured, Is.True);
            Assert.That(entities.HasComponent<UnrevivableComponent>(patient), Is.True);
            Assert.That(effects.TryApplyEffect(patient, effect), Is.False);
            Assert.That(SurgeryRot.Brain(limbs), Is.EqualTo(1f));

            temperature.ForceChangeTemperature(patient, 140f);
            var age = limbs.Decay;
            Assert.That(effects.TryApplyEffect(patient, effect, 0.5f), Is.True);
            Assert.That(limbs.Decay, Is.EqualTo(age - 10f).Within(0.01f));
            Assert.That(SurgeryRot.Brain(limbs), Is.EqualTo(590f / 600f).Within(0.001f));
            Assert.That(limbs.Organs[brain].Ruptured, Is.False);
            Assert.That(entities.HasComponent<UnrevivableComponent>(patient), Is.False);
            for (var i = 0; i < 30; i++)
                Assert.That(effects.TryApplyEffect(patient, effect), Is.True);

            Assert.That(limbs.Decay, Is.Zero);
            Assert.That(limbs.Organs[brain].Damage, Is.Zero);
            Assert.That(limbs.Died, Is.Not.Null);
            fresh.Update(2f);
            Assert.That(SurgeryRot.Brain(limbs), Is.LessThan(0.01f));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(8f, false)]
    [TestCase(LimbOrganRules.Rupture, true)]
    public async Task OpporozidoneKeepsBrainInjuryAndOtherRevivalBlocks(float injury, bool ruptured)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var limbs = entities.GetComponent<LimbBodyComponent>(patient);
            var wounds = entities.System<LimbWoundSystem>();
            var fresh = entities.System<SurgeryOrganFreshSystem>();
            var effect = Opporozidone(server.ProtoMan);
            wounds.ApplyOrganEdit(patient, LimbOrgan.Brain, new LimbOrganEdit
            {
                Damage = injury,
                SetRuptured = true,
                Ruptured = ruptured,
            });
            wounds.KillByLimbs(patient);
            fresh.Update(300f);
            Assert.That(limbs.Organs[(int) LimbOrgan.Brain].Damage, Is.AtLeast(20f));
            var block = entities.EnsureComponent<UnrevivableComponent>(patient);
            block.ReasonMessage = "another-reason";
            entities.System<TemperatureSystem>().ForceChangeTemperature(patient, 140f);
            Assert.That(entities.System<SharedEntityEffectsSystem>().TryApplyEffect(patient, effect, 20f), Is.True);
            Assert.That(limbs.Organs[(int) LimbOrgan.Brain].Damage, Is.EqualTo(injury).Within(0.001f));
            Assert.That(limbs.Organs[(int) LimbOrgan.Brain].Ruptured, Is.EqualTo(ruptured));
            Assert.That(entities.GetComponent<UnrevivableComponent>(patient), Is.SameAs(block));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OpporozidoneTreatsTransplantedBrainSeparatelyFromBody()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var limbs = entities.GetComponent<LimbBodyComponent>(patient);
            var port = entities.System<SurgeryLimbPort>();
            var fresh = entities.System<SurgeryOrganFreshSystem>();
            var effects = entities.System<SharedEntityEffectsSystem>();
            var effect = Opporozidone(server.ProtoMan);
            var result = new SurgeryResult();
            Assert.That(port.TryTakeOrgan(patient, LimbOrgan.Brain, result, null), Is.True);
            limbs.Decay = 900f;
            fresh.MarkRotten(patient);
            entities.System<TemperatureSystem>().ForceChangeTemperature(patient, 140f);
            Assert.That(effects.TryApplyEffect(patient, effect), Is.True);
            Assert.That(entities.HasComponent<UnrevivableComponent>(patient), Is.True);
            Assert.That(limbs.Organs[(int) LimbOrgan.Brain].Missing, Is.True);

            var brain = entities.SpawnAtPosition("OrganHumanBrain", map.GridCoords);
            fresh.MakeFresh(brain, 0.25f);
            Assert.That(port.TryPlaceOrgan(patient, LimbOrgan.Brain, brain, result, null, out _), Is.True);
            Assert.That(effects.TryApplyEffect(patient, effect), Is.True);
            Assert.That(limbs.Decay, Is.EqualTo(860f));
            Assert.That(limbs.BrainDecay, Is.EqualTo(130f).Within(0.01f));
            Assert.That(SurgeryRot.Brain(limbs), Is.EqualTo(130f / 600f).Within(0.001f));
            Assert.That(port.TryTakeOrgan(patient, LimbOrgan.Brain, result, null), Is.True);
            Assert.That(fresh.Spoil(brain), Is.EqualTo(130f / 600f).Within(0.001f));
            Assert.That(port.TryPlaceOrgan(patient, LimbOrgan.Brain, brain, result, null, out _), Is.True);
            Assert.That(effects.TryApplyEffect(patient, effect, 7f), Is.True);
            Assert.That(limbs.BrainDecay, Is.Zero);
            Assert.That(SurgeryRot.Brain(limbs), Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BrainKeepsItsOwnDecayInAnOldBody()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var limbs = entities.GetComponent<LimbBodyComponent>(patient);
            var port = entities.System<SurgeryLimbPort>();
            var fresh = entities.System<SurgeryOrganFreshSystem>();
            var result = new SurgeryResult();
            Assert.That(port.TryTakeOrgan(patient, LimbOrgan.Brain, result, null), Is.True);
            limbs.Decay = 900f;
            fresh.MarkRotten(patient);
            var brain = entities.SpawnAtPosition("OrganHumanBrain", map.GridCoords);
            fresh.MakeFresh(brain, 0.25f);
            Assert.That(port.TryPlaceOrgan(patient, LimbOrgan.Brain, brain, result, null, out _), Is.True);
            fresh.Update(3f);
            Assert.That(limbs.Decay, Is.AtLeast(900f));
            Assert.That(entities.HasComponent<UnrevivableComponent>(patient), Is.False);
            Assert.That(port.TryTakeOrgan(patient, LimbOrgan.Brain, result, null), Is.True);
            Assert.That(fresh.Spoil(brain), Is.InRange(0.249f, 0.27f));
            var unrelated = entities.EnsureComponent<UnrevivableComponent>(patient);
            unrelated.ReasonMessage = "another-reason";
            Assert.That(port.TryPlaceOrgan(patient, LimbOrgan.Brain, brain, result, null, out _), Is.True);
            Assert.That(entities.GetComponent<UnrevivableComponent>(patient), Is.SameAs(unrelated));
        });
        await pair.CleanReturnAsync();
    }

    private static void Perform(IEntityManager entities, EntityUid patient, EntityUid user,
        SurgerySiteComponent site, SurgeryVerbKind expected, string id)
    {
        var system = entities.System<SurgerySystem>();
        var hands = entities.System<SharedHandsSystem>();
        system.CurrentStep(patient, site, out var verb, out var layer);
        Assert.That(verb, Is.EqualTo(expected), $"{site.Queued} at {site.Step}, closing {site.CloseStep}");
        var item = entities.SpawnAtPosition(id, entities.GetComponent<TransformComponent>(user).Coordinates);
        Assert.That(hands.TryPickup(user, item), Is.True);
        var stage = SurgeryStage.From(site);
        system.Cut(user, new SurgeryCutMessage
        {
            Stage = stage,
            Patient = entities.GetNetEntity(patient),
            Layer = (byte) layer,
            Verb = (byte) verb,
            Progress = 1f,
        });
        Assert.That(SurgeryStage.From(site), Is.Not.EqualTo(stage), $"{verb} did not advance");
        if (hands.TryGetActiveItem(user, out var held))
            Assert.That(hands.TryDrop(user, held.Value), Is.True);
    }

    [Test]
    public async Task StandingAndSeatedDwarvesCannotBeOperatedOn()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var patient = entities.SpawnAtPosition("MobDwarf", map.GridCoords);
            var chair = entities.SpawnAtPosition("Chair", map.GridCoords);
            var system = entities.System<SurgerySystem>();
            Assert.That(system.CanOperate(patient), Is.False);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, chair, popup: false), Is.True);
            Assert.That(system.CanOperate(patient), Is.False);
            system.Queue(patient, user, "OpenTorso");
            Assert.That(entities.HasComponent<SurgerySiteComponent>(patient), Is.False);
            var lying = entities.SpawnAtPosition("MobDwarf", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(lying, null, table, popup: false), Is.True);
            Assert.That(system.CanOperate(lying), Is.True);
            entities.EnsureComponent<SleepingComponent>(lying);
            var anesthesia = entities.System<SurgeryAnesthesiaSystem>();
            Assert.That(anesthesia.IsAnesthetized(lying), Is.False);
            anesthesia.Flinch(lying, true, null, LimbZone.Torso);
            Assert.That(entities.HasComponent<SleepingComponent>(lying), Is.True);
            anesthesia.Flinch(lying, false, null, LimbZone.Torso);
            Assert.That(entities.HasComponent<SleepingComponent>(lying), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SlimeCoreCanBeSealed()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobSlimePerson", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            var wounds = entities.System<LimbWoundSystem>();
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            Assert.That(wounds.ApplyOrganEdit(patient, LimbOrgan.Core,
                new LimbOrganEdit { SetDamage = true, Damage = 60f, SetRuptured = true, Ruptured = true }), Is.True);
            Assert.That(body.Soft, Is.True);
            Assert.That(entities.HasComponent<LimbActiveComponent>(patient), Is.True);
            wounds.Update(1f);
            var damage = entities.GetComponent<DamageableComponent>(patient);
            Assert.That(damage.Damage.DamageDict["Asphyxiation"].Float(), Is.GreaterThan(0f));
            var system = entities.System<SurgerySystem>();
            system.Queue(patient, user, "MendCoreSlime");
            var site = entities.GetComponent<SurgerySiteComponent>(patient);
            Assert.That(SurgeryConditions.MindTorn(body.Organs, site.Zone, body.Present), Is.True);
            Perform(entities, patient, user, site, SurgeryVerbKind.Incise, "Scalpel");
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            Perform(entities, patient, user, site, SurgeryVerbKind.Clamp, "Hemostat");
            Perform(entities, patient, user, site, SurgeryVerbKind.MendBone, "SurgerySlimeGel");
            Assert.That(body.Organs[(int) LimbOrgan.Core].Ruptured, Is.False);
            Assert.That(body.Organs[(int) LimbOrgan.Core].Damage, Is.Zero);
            Perform(entities, patient, user, site, SurgeryVerbKind.MendBone, "SurgerySlimeGel");
            Assert.That(site.Done, Is.True);
            var air = damage.Damage.DamageDict["Asphyxiation"];
            wounds.Update(1f);
            Assert.That(damage.Damage.DamageDict["Asphyxiation"], Is.EqualTo(air));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task SlimeRecoversSpeedWithBothLegs(bool regrow)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobSlimePerson", map.GridCoords);
            var movement = entities.GetComponent<MovementSpeedModifierComponent>(patient);
            var walk = movement.CurrentWalkSpeed;
            var sprint = movement.CurrentSprintSpeed;
            var wounds = entities.System<LimbWoundSystem>();
            Assert.That(wounds.Amputate(patient, LimbZone.LegLeft), Is.True);
            Assert.That(wounds.Amputate(patient, LimbZone.LegRight), Is.True);
            Assert.That(movement.CurrentSprintSpeed, Is.LessThan(sprint));
            foreach (var zone in new[] { LimbZone.LegRight, LimbZone.LegLeft })
            {
                if (regrow)
                {
                    Assert.That(wounds.TryRegrowZone(patient, zone), Is.True);
                    continue;
                }

                var side = zone == LimbZone.LegLeft ? BodyPartSymmetry.Left : BodyPartSymmetry.Right;
                var leg = entities.AllEntities<BodyPartComponent>().Single(p =>
                    p.Comp.PartType == BodyPartType.Leg && p.Comp.Symmetry == side && p.Comp.Body == null);
                Assert.That(wounds.TryReattach(patient, zone, leg.Owner, false), Is.True);
                Assert.That(entities.HasComponent<SurgerySlimeDissolveComponent>(leg.Owner), Is.False);
            }

            entities.System<SurgerySlimeDissolveSystem>().Update(90f);
            entities.System<StandingStateSystem>().Stand(patient);
            Assert.That(movement.CurrentWalkSpeed, Is.EqualTo(walk).Within(0.001f));
            Assert.That(movement.CurrentSprintSpeed, Is.EqualTo(sprint).Within(0.001f));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task FractureAndBleedingOnTheTable(bool organInjury)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobSurgeryMannequin", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            var site = entities.EnsureComponent<SurgerySiteComponent>(patient);
            site.Zone = LimbZone.Torso;
            site.Queued = "MendFracture";
            site.Layers =
            [
                new SurgeryLayerState { Kind = SurgeryLayerKind.Skin },
                new SurgeryLayerState { Kind = SurgeryLayerKind.Bone },
                new SurgeryLayerState { Kind = SurgeryLayerKind.Cavity },
            ];
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            var i = LimbWoundRules.Index(site.Zone);
            var injury = body.Zones[i];
            injury.Bleed = 5f;
            injury.Bone = LimbWoundRules.BreakBone + 1f;
            body.Zones[i] = injury;
            if (organInjury)
            {
                var heart = body.Organs[(int) LimbOrgan.Heart];
                heart.Damage = 20f;
                body.Organs[(int) LimbOrgan.Heart] = heart;
            }

            Perform(entities, patient, user, site, SurgeryVerbKind.Incise, "Scalpel");
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            if (organInjury)
            {
                Perform(entities, patient, user, site, SurgeryVerbKind.SawBone, "Saw");
                Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
                Perform(entities, patient, user, site, SurgeryVerbKind.Clamp, "Hemostat");
                Perform(entities, patient, user, site, SurgeryVerbKind.Stanch, "Cautery");
                Assert.That(body.Organs[(int) LimbOrgan.Heart].Damage, Is.Zero);
            }

            Perform(entities, patient, user, site, SurgeryVerbKind.MendBone, "SurgeryBoneGel");
            if (!organInjury)
                Perform(entities, patient, user, site, SurgeryVerbKind.Stanch, "Cautery");
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            Perform(entities, patient, user, site, SurgeryVerbKind.Cauterize, "Cautery");
            Assert.That(site.Done, Is.True);
            Assert.That(body.Zones[i].Bleed, Is.Zero);
            Assert.That(body.Zones[i].Bone, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OneIncisionForCombinedInjuries()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var system = entities.System<SurgerySystem>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var site = entities.EnsureComponent<SurgerySiteComponent>(patient);
            site.Zone = LimbZone.Torso;
            site.Layers =
            [
                new SurgeryLayerState { Kind = SurgeryLayerKind.Skin, Integrity = 0f, Retracted = true },
                new SurgeryLayerState { Kind = SurgeryLayerKind.Bone, Integrity = 0f, Retracted = true },
                new SurgeryLayerState { Kind = SurgeryLayerKind.Cavity, Integrity = 0f, Retracted = true },
            ];
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            var i = LimbWoundRules.Index(site.Zone);
            var injury = body.Zones[i];
            injury.Bleed = 5f;
            injury.Bone = LimbWoundRules.BreakBone + 1f;
            body.Zones[i] = injury;
            var heart = body.Organs[(int) LimbOrgan.Heart];
            heart.Damage = 20f;
            body.Organs[(int) LimbOrgan.Heart] = heart;

            bool Complete(string id)
            {
                var operation = prototypes.Index<SurgeryOperationPrototype>(id);
                site.Queued = id;
                site.Step = operation.Steps.Count;
                return system.FollowCare(patient, user, site, operation, null);
            }

            Assert.That(Complete("OpenTorso"), Is.True);
            Assert.That(site.Queued, Is.EqualTo("MendOrgans"));
            Assert.That(site.Step, Is.EqualTo(4));
            heart.Damage = 0f;
            body.Organs[(int) LimbOrgan.Heart] = heart;
            injury.Bleed = 0f;
            body.Zones[i] = injury;
            Assert.That(Complete("MendOrgans"), Is.True);
            Assert.That(site.Queued, Is.EqualTo("MendFracture"));
            Assert.That(site.Step, Is.EqualTo(2));
            injury.Bone = 0f;
            injury.Bleed = 4f;
            body.Zones[i] = injury;
            site.Layers[1] = new SurgeryLayerState { Kind = SurgeryLayerKind.Bone, Integrity = 1f };
            SurgeryProcedure.Conceal(site.Layers, 1);
            Assert.That(Complete("MendFracture"), Is.True);
            Assert.That(site.Queued, Is.EqualTo("SealBleed"));
            Assert.That(site.Step, Is.EqualTo(2));
            Assert.That(site.Layers[0].Retracted, Is.True);
            Assert.That(site.Layers[1].Retracted, Is.False);
            Assert.That(Complete("SealBleed"), Is.False);
            site.Part = "EyeLeft";
            Assert.That(Complete("OpenTorso"), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HeadLossIsFatalWithoutExcessBloodloss()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var wounds = entities.System<LimbWoundSystem>();
            Assert.That(wounds.Amputate(patient, LimbZone.Head), Is.True);
            Assert.That(entities.System<MobStateSystem>().IsDead(patient), Is.True);
            var damage = entities.GetComponent<DamageableComponent>(patient).Damage;
            Assert.That(damage.DamageDict["Bloodloss"].Float(), Is.EqualTo(20f));
            var head = entities.AllEntities<BodyPartComponent>().Single(p => p.Comp.PartType == BodyPartType.Head && p.Comp.Body == null);
            Assert.That(wounds.TryReattach(patient, LimbZone.Head, head.Owner, false), Is.True);
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var attach = prototypes.Index(Attach);
            Assert.That(attach.Steps.Last().Verb, Is.EqualTo(SurgeryVerbKind.MendBone));
            Assert.That(SurgeryProcedure.NeedsFixation(attach, attach.Steps.Count - 1), Is.True);
            Assert.That(attach.InheritClose, Is.False);
            Assert.That(prototypes.Index(Amputate).Close.Last().Optional, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HeatAndColdAccumulateAndShareOneGraftBudget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var limbs = entities.GetComponent<LimbBodyComponent>(patient);
            var damage = entities.System<DamageableSystem>();
            var thermal = new DamageSpecifier();
            thermal.DamageDict["Cold"] = 25;
            thermal.DamageDict["Heat"] = 5;
            thermal.DamageDict["Blunt"] = 1;
            for (var i = 1; i <= 4; i++)
            {
                damage.ChangeDamage(patient, thermal);
                Assert.That(limbs.Zones[(int) LimbZone.Torso].Skin, Is.EqualTo(30f * i).Within(0.01f));
            }

            Assert.That(LimbWoundRules.BurnDegree(limbs.Zones[(int) LimbZone.Torso].Skin), Is.EqualTo(4));
            Assert.That(limbs.Zones[(int) LimbZone.Head].Skin, Is.AtLeast(LimbTuning.BurnSecond));
            entities.System<SurgerySystem>().TreatBurn(patient, LimbZone.Torso);
            entities.System<SurgeryLimbPort>().Apply(patient, LimbZone.Torso, null,
                new SurgeryResult { ClearSkinBare = true }, null);
            var actual = entities.GetComponent<DamageableComponent>(patient).Damage.DamageDict;
            Assert.That(actual["Blunt"].Float(), Is.EqualTo(4f));
            var healed = 75f * damage.UniversalAllHealModifier;
            Assert.That((actual["Heat"] + actual["Cold"]).Float(), Is.EqualTo(120f - healed).Within(0.01f));
            Assert.That(actual["Cold"].Float(), Is.EqualTo(actual["Heat"].Float() * 5).Within(0.02f));
            Assert.That(limbs.Zones[(int) LimbZone.Torso].Skin, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void SameVerbInAnotherStepOrOperationIsStale()
    {
        var site = new SurgerySiteComponent { Zone = LimbZone.Head, Part = "EyeLeft", Queued = "TakeEye" };
        var first = SurgeryStage.From(site);
        site.Step++;
        Assert.That(SurgeryStage.From(site), Is.Not.EqualTo(first));
        site.Step--;
        site.Part = "EyeRight";
        Assert.That(SurgeryStage.From(site), Is.Not.EqualTo(first));
        site.Part = first.Part;
        site.Revision++;
        Assert.That(SurgeryStage.From(site), Is.Not.EqualTo(first));
    }
}
