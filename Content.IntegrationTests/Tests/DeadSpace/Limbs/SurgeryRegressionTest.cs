// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Tag;
using Content.Shared.Stacks;
using Content.Shared.Rotation;
using Content.Server.DeadSpace.Psychiatry;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Server.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Body.Neurology;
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
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Species.Components;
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
using Content.Shared.Item.ItemToggle;
using Content.Shared.StatusEffectNew;
using Content.Shared.Storage;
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

    [Test]
    public void NeurosurgeryMapsEverySite()
    {
        foreach (var shape in System.Enum.GetValues<BrainShape>())
        {
            for (var i = 0; i < BrainMap.Count; i++)
                Assert.That(BrainMap.Locate(BrainMap.Center(i, shape), shape), Is.EqualTo(i), $"{shape} at {i}");
            Assert.That(BrainMap.Locate(new BrainPoint(0, 0), shape), Is.EqualTo(-1));
            if (shape == BrainShape.Processor)
            {
                Assert.That(BrainMap.Locate(new BrainPoint(128, 128), shape), Is.EqualTo(-1));
                Assert.That(BrainMap.Locate(new BrainPoint(16, 16), shape), Is.EqualTo(-1));
                Assert.That(BrainMap.Locate(new BrainPoint(239, 239), shape), Is.EqualTo(-1));
                for (var y = 0; y < 256; y += 4)
                for (var x = 0; x < 128; x += 2)
                {
                    var a = BrainMap.Locate(new BrainPoint((byte) x, (byte) y), shape);
                    var b = BrainMap.Locate(new BrainPoint((byte) (255 - x), (byte) y), shape);
                    Assert.That(b, Is.EqualTo(a == -1 ? -1 : a + BrainMap.Half));
                }
                continue;
            }

            for (var y = 16; y < 240; y++)
            {
                var left = BrainMap.Locate(new BrainPoint(127, (byte) y), shape);
                var right = BrainMap.Locate(new BrainPoint(128, (byte) y), shape);
                Assert.That(left, Is.InRange(0, BrainMap.Half - 1));
                Assert.That(right, Is.EqualTo(left + BrainMap.Half));
            }
        }
    }

    [Test]
    public async Task NeurosurgeryRelatedSpeciesShareBaseSectors()
    {
        await using var pair = await PoolManager.GetServerClient();
        var prototypes = pair.Server.ProtoMan;
        await pair.Server.WaitAssertion(() =>
        {
            foreach (var (species, parent) in new[] { ("Dwarf", "Human"), ("Tajaran", "Felinid"), ("Kobolt", "Reptilian") })
            {
                var layout = prototypes.Index<BrainLayoutPrototype>(species);
                var basis = prototypes.Index<BrainLayoutPrototype>(parent);
                Assert.That(layout.Order, Is.EqualTo(basis.Order), species);
                Assert.That(layout.Shape, Is.EqualTo(basis.Shape), species);
                Assert.That(layout.Crossed, Is.EqualTo(basis.Crossed), species);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DionaHasBrainNymphAndSlimeOnlyHasTorsoCore()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var body = entities.System<SharedBodySystem>();
            var neuro = entities.System<NeurologySystem>();
            var diona = entities.SpawnAtPosition("MobDiona", map.GridCoords);
            var slime = entities.SpawnAtPosition("MobSlimePerson", map.GridCoords);
            EntityUid Part(EntityUid patient, BodyPartType type) => body.GetBodyChildrenOfType(patient, type).Single().Id;

            var brain = body.GetPartOrgans(Part(diona, BodyPartType.Head)).Single().Id;
            Assert.That(entities.GetComponent<MetaDataComponent>(brain).EntityPrototype?.ID, Is.EqualTo("OrganDionaBrainNymph"));
            Assert.That(entities.GetComponent<NymphComponent>(brain).TransferMind, Is.True);
            Assert.That(neuro.Organ(diona), Is.EqualTo(brain));
            Assert.That(neuro.Tissue(diona)?.Shape, Is.EqualTo(BrainShape.Diona));

            Assert.That(body.GetPartOrgans(Part(slime, BodyPartType.Head)), Is.Empty);
            var core = body.GetPartOrgans(Part(slime, BodyPartType.Torso)).Single(o => entities.HasComponent<BrainComponent>(o.Id)).Id;
            Assert.That(entities.GetComponent<MetaDataComponent>(core).EntityPrototype?.ID, Is.EqualTo("SentientSlimeCore"));
            Assert.That(neuro.Organ(slime), Is.Null);
            Assert.That(neuro.Tissue(slime), Is.Null);
            Assert.That(entities.HasComponent<BrainTissueComponent>(core), Is.False);
            var eeg = entities.System<EncephalographSystem>();
            var scanner = entities.GetComponent<EncephalographComponent>(entities.SpawnAtPosition("HandheldEncephalograph", map.GridCoords));
            Assert.That(eeg.ConnectionError(slime, scanner), Is.EqualTo("neuro-no-signal"));
            Assert.That(eeg.ConnectionError(diona, scanner), Is.EqualTo("psychiatry-enceph-no-mesh"));

            var impact = new BrainImpactEvent(100f, true);
            entities.EventBus.RaiseLocalEvent(slime, ref impact);
            Assert.That(entities.HasComponent<CranialComponent>(slime), Is.False);
            var psych = entities.System<PsychiatrySystem>();
            entities.EnsureComponent<PsychiatryHeadTraumaComponent>(slime);
            Assert.That(psych.TryOnsetOrEscalate(slime, SchizophreniaStage.Latent, "slip"), Is.False);
            Assert.That(psych.TryInhalePsychogen(slime), Is.False);
            psych.ApplyNew(slime, SchizophreniaStage.Acute, true, "brain-rupture");
            Assert.That(entities.HasComponent<SchizophreniaComponent>(slime), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman", BrainShape.Cortex, "", true)]
    [TestCase("MobVulpkanin", BrainShape.Vulpkanin, "", true)]
    [TestCase("MobFelinid", BrainShape.Felinid, "", true)]
    [TestCase("MobDiona", BrainShape.Diona, "", true)]
    [TestCase("MobMoth", BrainShape.Moth, "", true)]
    [TestCase("MobVox", BrainShape.Vox, "", true)]
    [TestCase("MobPlaf", BrainShape.Shark, "", true)]
    [TestCase("MobArachnid", BrainShape.Arachnid, "", true)]
    [TestCase("MobXenomorph", BrainShape.Xenomorph, "", true)]
    [TestCase("MobDemon", BrainShape.Cortex, "Demon", true)]
    [TestCase("MobDwarf", BrainShape.Cortex, "Dwarf", true)]
    [TestCase("MobTajaran", BrainShape.Felinid, "Tajaran", true)]
    [TestCase("MobKobolt", BrainShape.Reptile, "Kobolt", true)]
    [TestCase("MobReptilian", BrainShape.Reptile, "", true)]
    [TestCase("MobIPC", BrainShape.Processor, "", false)]
    public async Task NeurosurgerySpecies(string prototype, BrainShape shape, string palette, bool crossed)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition(prototype, map.GridCoords);
            var neuro = entities.System<NeurologySystem>();
            var brain = neuro.Tissue(patient);
            Assert.That(brain, Is.Not.Null);
            Assert.That(brain.Shape, Is.EqualTo(shape));
            Assert.That(brain.Palette, Is.EqualTo(palette));
            Assert.That(brain.Crossed, Is.EqualTo(crossed));
            Assert.That(brain.Functions, Is.EquivalentTo(System.Enum.GetValues<BrainFunction>()));
            var index = System.Array.IndexOf(brain.Functions, BrainFunction.Vision);
            var head = entities.EnsureComponent<CranialComponent>(patient);
            neuro.Injure(brain, index, 3);
            neuro.Refresh(patient, head, brain);
            var effects = entities.GetComponent<NeurologicalComponent>(patient);
            Assert.That(effects.Severity(BrainFunction.Vision, !crossed), Is.EqualTo(3));
            Assert.That(effects.Severity(BrainFunction.Vision, crossed), Is.Zero);
            Assert.That(entities.HasComponent<SchizophreniaComponent>(patient), Is.False);
            var state = new EncephalographBoundUserInterfaceState(entities.GetNetEntity(patient), new(), false);
            entities.System<EncephalographSystem>().Sample(patient, state);
            Assert.That(state.Shape, Is.EqualTo(shape));
            Assert.That(state.Palette, Is.EqualTo(palette));
            Assert.That(state.Mesh, Is.False);
            Assert.That(state.Direct, Is.EqualTo(shape == BrainShape.Processor));
            var expected = shape == BrainShape.Processor ? (1 << BrainMap.Count) - 1 : 0;
            Assert.That(state.Coverage, Is.EqualTo(expected));
            Assert.That(neuro.Tissue(patient), Is.SameAs(brain));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task NeurosurgerySeatOrientation(bool raiseFirst)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            var seat = entities.GetComponent<SurgeryXrayTableComponent>(table);
            var visuals = entities.GetComponent<RotationVisualsComponent>(patient);
            var buckle = entities.System<SharedBuckleSystem>();
            if (raiseFirst)
                buckle.SetSurgeryPosition(table, seat.Raised = true);
            Assert.That(buckle.TryBuckle(patient, null, table, popup: false), Is.True);
            if (!raiseFirst)
                buckle.SetSurgeryPosition(table, seat.Raised = true);
            var pose = entities.GetComponent<TransformComponent>(patient);
            Assert.That(pose.LocalRotation.GetCardinalDir(), Is.EqualTo(Direction.West));
            Assert.That(visuals.HorizontalRotation, Is.EqualTo(Angle.Zero));
            buckle.SetSurgeryPosition(table, seat.Raised = false);
            Assert.That(pose.LocalRotation, Is.EqualTo(Angle.Zero));
            Assert.That(visuals.HorizontalRotation, Is.EqualTo(Angle.FromDegrees(-90)));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PositronicModuleRequiresOpeningTheTorsoOnAFlatTable()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobIPC", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            var buckle = entities.System<SharedBuckleSystem>();
            Assert.That(buckle.TryBuckle(patient, null, table, popup: false), Is.True);
            var seat = entities.GetComponent<SurgeryXrayTableComponent>(table);
            buckle.SetSurgeryPosition(table, seat.Raised = true);
            entities.EnsureComponent<SurgeryMannequinComponent>(patient);
            var surgery = entities.System<SurgerySystem>();
            var eeg = entities.System<EncephalographSystem>();
            var scope = entities.GetComponent<EncephalographComponent>(entities.SpawnAtPosition("HandheldOscilloscope", map.GridCoords));
            var scanner = entities.GetComponent<EncephalographComponent>(entities.SpawnAtPosition("HandheldEncephalograph", map.GridCoords));
            Assert.That(eeg.ConnectionError(patient, scope), Is.Null);
            Assert.That(eeg.ConnectionError(patient, scanner), Is.EqualTo("neuro-needs-scope"));
            Assert.That(eeg.ConnectionError(user, scope), Is.EqualTo("neuro-no-port"));
            Assert.That(eeg.ConnectionError(user, scanner), Is.EqualTo("psychiatry-enceph-no-mesh"));
            var state = new EncephalographBoundUserInterfaceState(entities.GetNetEntity(patient), new(), false);
            eeg.Sample(patient, state);
            Assert.That(state.Direct, Is.True);
            Assert.That(state.Mesh, Is.False);
            Assert.That(state.Positronic, Is.True);
            Assert.That(state.Coverage, Is.EqualTo((1 << BrainMap.Count) - 1));
            surgery.Queue(patient, user, "OpenTorso");
            Assert.That(entities.HasComponent<SurgerySiteComponent>(patient), Is.False);
            buckle.SetSurgeryPosition(table, seat.Raised = false);
            surgery.Queue(patient, user, "OpenTorso");
            var site = entities.GetComponent<SurgerySiteComponent>(patient);
            Perform(entities, patient, user, site, SurgeryVerbKind.Incise, "Screwdriver");
            Assert.That(surgery.ViewBrain(patient, site), Is.Null);
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Crowbar");
            var neuro = entities.System<NeurologySystem>();
            var brain = neuro.Tissue(patient);
            Assert.That(brain, Is.Not.Null);
            var head = entities.EnsureComponent<CranialComponent>(patient);
            neuro.Injure(brain, 5, 2);
            var view = surgery.ViewBrain(patient, site);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.Shape, Is.EqualTo(BrainShape.Processor));
            Assert.That(view.Damage[5], Is.EqualTo(2));
            Assert.That(view.Swelling, Is.All.EqualTo(0));
            Assert.That(view.Blood, Is.All.EqualTo(0));
            Assert.That(view.Bleeding, Is.Zero);
            Assert.That(view.Shorts, Is.EqualTo(BrainMap.Bit(5)));
            var hands = entities.System<SharedHandsSystem>();
            var tag = entities.System<TagSystem>();
            var gel = entities.SpawnAtPosition("NeuroRepair", map.GridCoords);
            var point = BrainMap.Center(5, brain.Shape);
            foreach (var id in new[] { "NeuroRepair", "NeuroPulse", "NeuroProbe", "NeuroElectrode", "NeuroForceps", "NeuroSeal", "NeuroDrain" })
            {
                var wrong = entities.SpawnAtPosition(id, map.GridCoords);
                Assert.That(hands.TryPickup(user, wrong), Is.True);
                Assert.That(surgery.MayTouch(patient, user, wrong, SurgeryStage.From(site)), Is.False, id);
                Assert.That(hands.TryDrop(user, wrong), Is.True);
            }

            Assert.That(surgery.TreatPoint(patient, user, gel, NeuroTool.Repair, brain, 5, point), Is.EqualTo("neuro-incompatible"));
            Assert.That(brain.Damage[5], Is.EqualTo(2));
            Assert.That(entities.EntityExists(gel), Is.True);
            var meter = entities.SpawnAtPosition("Multitool", map.GridCoords);
            var iron = entities.SpawnAtPosition("GizmoSolderingIron", map.GridCoords);
            var chip = entities.SpawnAtPosition("GizmoPartProcessor", map.GridCoords);
            var spool = entities.SpawnAtPosition("GizmoSolder10", map.GridCoords);
            var stack = entities.GetComponent<StackComponent>(spool);
            var count = stack.Count;
            var clip = entities.SpawnAtPosition("NeuroClip", map.GridCoords);
            var cutters = entities.SpawnAtPosition("Wirecutter", map.GridCoords);
            var debugger = entities.SpawnAtPosition("NeuroDebugger", map.GridCoords);
            var machineStage = SurgeryStage.From(site);
            void Touch(EntityUid item, int index, string expected)
            {
                var kind = NeuroTools.Identify(entities, tag, item);
                Assert.That(kind, Is.Not.Null);
                Assert.That(NeuroTools.Fits(kind.Value, BrainShape.Cortex), Is.False);
                Assert.That(surgery.TreatPoint(patient, user, item, kind.Value, brain, index,
                    BrainMap.Center(index, brain.Shape)), Is.EqualTo(expected));
                Assert.That(surgery.Exposed(patient, site), Is.True);
            }

            Assert.That(hands.TryPickup(user, meter), Is.True);
            Assert.That(surgery.MayTouch(patient, user, meter, machineStage), Is.True);
            Assert.That(hands.TryDrop(user, meter), Is.True);
            var mesh = entities.SpawnAtPosition("ClothingHeadNeuroMesh", map.GridCoords);
            Assert.That(entities.System<InventorySystem>().TryEquip(patient, mesh, "head", force: true), Is.True);
            Assert.That(eeg.ConnectionError(patient, scanner), Is.EqualTo("neuro-needs-scope"));
            Assert.That(eeg.ConnectionError(patient, scope), Is.EqualTo("neuro-needs-clip"));
            eeg.Sample(patient, state);
            Assert.That(state.Direct, Is.False);
            Assert.That(state.Mesh, Is.False);
            Assert.That(state.Coverage, Is.Zero);
            Assert.That(state.Heat, Is.Zero);
            Touch(clip, 5, "neuro-clip-attached");
            Assert.That(eeg.ConnectionError(patient, scope), Is.Null);
            eeg.Sample(patient, state);
            Assert.That(state.Coverage, Is.EqualTo(BrainMap.Bit(5)));
            Assert.That(state.Heat, Is.GreaterThan(0));
            Assert.That(state.Pressure, Is.Zero);
            Touch(cutters, 5, "neuro-clip-removed");
            Assert.That(eeg.ConnectionError(patient, scope), Is.EqualTo("neuro-needs-clip"));
            Assert.That(hands.TryDrop(user, clip), Is.True);
            Touch(iron, 5, "neuro-live");
            Touch(debugger, 5, "neuro-repair-first");
            Touch(meter, 5, "neuro-isolated");
            Assert.That(brain.Shorts, Is.Zero);
            Touch(meter, 5, "neuro-tested");
            Assert.That(head.Probe, Is.EqualTo(5));
            Assert.That(hands.TryPickup(user, iron), Is.True);
            var organ = neuro.Organ(patient).Value;
            string Step(int index, SolderStep step, double elapsed) => surgery.SolderPoint(user, iron, organ,
                machineStage, brain, BrainMap.Center(index, brain.Shape), step, TimeSpan.FromSeconds(elapsed));
            void Solder(int index)
            {
                Assert.That(Step(index, SolderStep.Heat, 0), Is.Null);
                Assert.That(Step(index, SolderStep.Feed, 0.6), Is.Null);
                Assert.That(Step(index, SolderStep.Lift, 1), Is.EqualTo("neuro-soldered"));
            }

            Assert.That(Step(5, SolderStep.Heat, 0), Is.EqualTo("neuro-need-solder"));
            Assert.That(hands.TryPickupAnyHand(user, spool), Is.True);
            Assert.That(Step(5, SolderStep.Lift, 1), Is.Null);
            Assert.That(Step(5, SolderStep.Heat, 0), Is.Null);
            Assert.That(Step(5, SolderStep.Feed, 0.1), Is.Null);
            Assert.That(Step(5, SolderStep.Lift, 0.5), Is.EqualTo("gizmo-solder-cold"));
            Assert.That(brain.Damage[5], Is.EqualTo(2));
            Assert.That(stack.Count, Is.EqualTo(count - 1));
            Assert.That(surgery.MayTouch(patient, user, iron, machineStage), Is.True);
            Solder(5);
            Assert.That(brain.Damage[5], Is.EqualTo(1));
            for (var k = 0; k < 301; k++)
                neuro.TickProcessor(brain);
            Assert.That(brain.Damage[5], Is.EqualTo(1));
            Solder(5);
            Touch(iron, 5, "neuro-missed");
            Assert.That(stack.Count, Is.EqualTo(count - 3));
            Assert.That(brain.Damage[5], Is.Zero);

            neuro.Injure(brain, 6, 1);
            for (var k = 0; k < 50; k++)
                neuro.TickProcessor(brain);
            Assert.That(brain.Hot, Is.EqualTo(BrainMap.Bit(6)));
            Touch(meter, 6, "neuro-isolated");
            Touch(iron, 6, "neuro-hot");
            for (var k = 0; k < 3; k++)
                neuro.TickProcessor(brain);
            Solder(6);
            neuro.Injure(brain, 4, 1);
            for (var k = 0; k < 90; k++)
                neuro.TickProcessor(brain);
            Assert.That(brain.Damage[4], Is.EqualTo(BrainMap.Destroyed));
            Assert.That(brain.Shorts, Is.Zero);
            Touch(meter, 4, "neuro-silent");
            Touch(iron, 4, "neuro-hot");
            for (var k = 0; k < 10; k++)
                neuro.TickProcessor(brain);
            Touch(chip, 4, "neuro-missed");
            Touch(iron, 4, "neuro-unsoldered");
            Assert.That(brain.EmptySockets, Is.EqualTo(BrainMap.Bit(4)));
            Touch(iron, 4, "neuro-need-chip");
            Touch(chip, 4, "neuro-chip-installed");
            Assert.That(brain.EmptySockets, Is.Zero);
            Solder(4);
            Assert.That(brain.Damage[4], Is.Zero);
            Assert.That(stack.Count, Is.EqualTo(count - 5));
            var psych = entities.System<PsychiatrySystem>();
            foreach (var stage in new[] { SchizophreniaStage.Incipient, SchizophreniaStage.Latent,
                         SchizophreniaStage.Simple, SchizophreniaStage.Acute })
            {
                psych.ApplyNew(patient, stage, false, "test", PsychiatryIllnessKind.Cyberpsychosis);
                var illness = entities.GetComponent<SchizophreniaComponent>(patient);
                Assert.That(illness.Stage, Is.EqualTo(stage));
                illness.Foci = BrainMap.Bit(5) | BrainMap.Bit(6);
                psych.ApplyClarityDose(patient, 45f);
                Assert.That(illness.CourseMetabolized, Is.Zero);
                Touch(debugger, 5, "neuro-debugged");
                Assert.That(illness.Foci, Is.EqualTo(BrainMap.Bit(6)));
                Touch(debugger, 6, "neuro-debugged");
                Assert.That(entities.HasComponent<SchizophreniaComponent>(patient), Is.False);
            }
            Assert.That(SurgeryStage.From(site), Is.EqualTo(machineStage));
            Assert.That(brain.Damage, Is.All.Zero);
            Assert.That(brain.Hot | brain.Shorts | brain.EmptySockets, Is.Zero);
            Assert.That(hands.TryDrop(user, iron), Is.True);
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Crowbar");
            Perform(entities, patient, user, site, SurgeryVerbKind.Cauterize, "Welder");
            Assert.That(site.Done, Is.True);
            Assert.That(surgery.ViewBrain(patient, site), Is.Null);
            Assert.That(eeg.ConnectionError(patient, scope), Is.Null);
            head.ProbeUntil = TimeSpan.Zero;
            neuro.Update(1f);
            foreach (var region in System.Enum.GetValues<PsychiatryBrainRegion>())
                state.Activity[region] = 1f;
            eeg.Sample(patient, state);
            Assert.That(state.Signals, Is.All.EqualTo(1f));
            Assert.That(state.Direct, Is.True);
            Assert.That(state.Coverage, Is.EqualTo((1 << BrainMap.Count) - 1));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NeuralGlovesUseRealSuppliesAndNeverOfferCircuitTools()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var surgery = entities.System<SurgerySystem>();
            var site = OpenHead(entities, patient, user, map.GridCoords);
            var gloves = entities.SpawnAtPosition("ClothingHandsSurgeryOmnitool", map.GridCoords);
            var tools = entities.System<SurgeryOmnitoolSystem>();
            var mode = entities.GetComponent<SurgeryOmnitoolComponent>(gloves);
            var storage = entities.GetComponent<StorageComponent>(gloves);
            Assert.That(entities.System<InventorySystem>().TryEquip(user, gloves, "gloves", silent: true), Is.True);
            Assert.That(entities.System<SharedInteractionSystem>().InteractionActivate(user, gloves, checkUseDelay: false), Is.True);
            Assert.That(tools.Active(user), Is.EqualTo(gloves));
            Assert.That(storage.StoredItems, Has.Count.EqualTo(5));
            tools.Prepare(user, SurgeryVerbKind.Retract, SurgeryVerbKind.Extract, brainField: true);
            var neuro = entities.System<NeurologySystem>();
            var brain = neuro.Tissue(patient);
            var head = entities.EnsureComponent<CranialComponent>(patient);
            head.Bleeding = BrainMap.Bit(1);
            head.Blood[1] = 45;
            neuro.Injure(brain, 1, BrainMap.Destroyed);
            neuro.Refresh(patient, head, brain);
            var psych = entities.System<PsychiatrySystem>();
            psych.ApplyNew(patient, SchizophreniaStage.Latent, false, "test");
            entities.GetComponent<SchizophreniaComponent>(patient).Foci = BrainMap.Bit(2);

            void Touch(NeuroTool tool, int index, string expected)
            {
                Assert.That(mode.Neural, Is.EqualTo(tool));
                Assert.That(NeuroTools.Fits(tool, BrainShape.Processor), Is.False);
                Assert.That(surgery.MayTouch(patient, user, gloves, SurgeryStage.From(site)), Is.True);
                var point = BrainMap.Center(index, brain.Shape);
                Assert.That(surgery.TreatPoint(patient, user, gloves, tool, brain, index, point), Is.EqualTo(expected));
            }
            Touch(NeuroTool.Electrode, 1, "neuro-attached");
            Touch(NeuroTool.Electrode, 8, "neuro-attached");
            Touch(NeuroTool.Electrode, 2, "neuro-omni-no-electrode");
            Assert.That(storage.StoredItems, Has.Count.EqualTo(3));
            tools.Switch(user);
            Touch(NeuroTool.Probe, 1, "neuro-silent");
            Touch(NeuroTool.Probe, 3, "neuro-probe");
            Assert.That(head.Probe, Is.EqualTo(3));
            Touch(NeuroTool.Probe, 2, "neuro-probe");
            Assert.That(head.Probe, Is.EqualTo(2));
            Assert.That(surgery.ViewBrain(patient, site).Contacts, Has.Length.EqualTo(2));
            tools.Switch(user);
            Touch(NeuroTool.Pulse, 2, "neuro-pulse");
            Assert.That(entities.HasComponent<SchizophreniaComponent>(patient), Is.False);
            tools.Switch(user);
            Touch(NeuroTool.Seal, 1, "neuro-treated");
            tools.Switch(user);
            Touch(NeuroTool.Drain, 1, "neuro-treated");
            Assert.That(head.Pressure, Is.Zero);
            tools.Switch(user);
            var tubes = storage.StoredItems.Keys.Select(item => entities.GetComponent<SurgeryNeuroGelComponent>(item)).ToArray();
            Assert.That(tubes.Sum(t => t.Uses), Is.EqualTo(30));
            for (var n = 0; n < 3; n++)
                Touch(NeuroTool.Repair, 1, "neuro-treated");
            Assert.That(brain.Damage[1], Is.Zero);
            Touch(NeuroTool.Repair, 1, "neuro-missed");
            Assert.That(tubes.Select(t => t.Uses), Is.EquivalentTo(new[] { 7, 10, 10 }));
            for (var n = 0; n < 27; n++)
            {
                neuro.Injure(brain, 1, 1);
                Touch(NeuroTool.Repair, 1, "neuro-treated");
            }
            Assert.That(tubes.Sum(t => t.Uses), Is.Zero);
            Touch(NeuroTool.Repair, 1, "neuro-omni-no-gel");
            tools.Switch(user);
            Touch(NeuroTool.Forceps, 1, "neuro-removed");
            Touch(NeuroTool.Forceps, 8, "neuro-removed");
            Assert.That(surgery.ViewBrain(patient, site).Contacts, Is.Empty);
            Assert.That(storage.StoredItems.Keys.Count(i => !entities.IsQueuedForDeletion(i)), Is.EqualTo(2));
            tools.Switch(user);
            Assert.That(mode.CanUse(SurgeryVerbKind.Retract), Is.True);
            tools.Switch(user);
            Assert.That(mode.CanUse(SurgeryVerbKind.Extract), Is.True);
            tools.Switch(user);
            Assert.That(mode.Neural, Is.EqualTo(NeuroTool.Electrode));
            tools.Prepare(user, machine: true, brainField: true);
            Assert.That(mode.Neural, Is.Null);
            Assert.That(mode.BrainField, Is.False);
            Assert.That(surgery.MayTouch(patient, user, gloves, SurgeryStage.From(site)), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman")]
    [TestCase("MobVulpkanin")]
    [TestCase("MobFelinid")]
    [TestCase("MobDiona")]
    [TestCase("MobMoth")]
    [TestCase("MobVox")]
    [TestCase("MobPlaf")]
    [TestCase("MobArachnid")]
    [TestCase("MobXenomorph")]
    [TestCase("MobDemon")]
    [TestCase("MobDwarf")]
    [TestCase("MobTajaran")]
    [TestCase("MobKobolt")]
    [TestCase("MobReptilian")]
    public async Task NeurosurgerySingleOpening(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition(prototype, map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            var buckle = entities.System<SharedBuckleSystem>();
            Assert.That(buckle.TryBuckle(patient, null, table, popup: false), Is.True);
            entities.GetComponent<SurgeryXrayTableComponent>(table).Raised = true;
            buckle.SetSurgeryPosition(table, true);
            var surgery = entities.System<SurgerySystem>();
            surgery.Queue(patient, user, "OpenTorso");
            Assert.That(entities.HasComponent<SurgerySiteComponent>(patient), Is.False);
            var plant = entities.GetComponent<LimbBodyComponent>(patient).Plant;
            var anesthesia = entities.System<SurgeryAnesthesiaSystem>();
            if (!anesthesia.IsAnesthetized(patient))
                Assert.That(entities.System<StatusEffectsSystem>().TrySetStatusEffectDuration(patient, "StatusEffectPainNumbness", null), Is.True);
            Assert.That(anesthesia.IsAnesthetized(patient), Is.True);
            var eeg = entities.System<EncephalographSystem>();
            var scanner = entities.GetComponent<EncephalographComponent>(entities.SpawnAtPosition("HandheldEncephalograph", map.GridCoords));
            var inventory = entities.System<InventorySystem>();
            var mesh = entities.SpawnAtPosition("ClothingHeadNeuroMesh", map.GridCoords);
            var psych = entities.System<PsychiatrySystem>();
            var neuro = entities.System<NeurologySystem>();
            var brain = neuro.Tissue(patient);
            Assert.That(brain, Is.Not.Null);
            void FullScan()
            {
                Assert.That(inventory.TryEquip(patient, mesh, "head", silent: true), Is.True);
                Assert.That(eeg.ConnectionError(patient, scanner), Is.Null);
                var scan = new EncephalographBoundUserInterfaceState(entities.GetNetEntity(patient), new(), false);
                foreach (var function in System.Enum.GetValues<PsychiatryBrainRegion>())
                    scan.Activity[function] = 1f;
                eeg.Sample(patient, scan);
                Assert.That(scan.Shape, Is.EqualTo(brain.Shape));
                Assert.That(scan.Coverage, Is.EqualTo((1 << BrainMap.Count) - 1));
                Assert.That(scan.Signals, Is.All.EqualTo(1f));
                Assert.That(inventory.TryUnequip(patient, "head", silent: true), Is.True);
                Assert.That(eeg.ConnectionError(patient, scanner), Is.EqualTo("psychiatry-enceph-no-mesh"));
            }

            foreach (var stage in new[] { SchizophreniaStage.Incipient, SchizophreniaStage.Latent,
                         SchizophreniaStage.Simple, SchizophreniaStage.Acute })
            {
                psych.ApplyNew(patient, stage, false, "test");
                Assert.That(entities.GetComponent<SchizophreniaComponent>(patient).Stage, Is.EqualTo(stage));
                var foci = entities.GetComponent<SchizophreniaComponent>(patient).Foci;
                psych.ApplyClarityDose(patient, 15f);
                if (stage >= SchizophreniaStage.Simple)
                {
                    psych.ApplyClarityDose(patient, 30f);
                    var persistent = entities.GetComponent<SchizophreniaComponent>(patient);
                    Assert.That(persistent.Stage, Is.EqualTo(stage));
                    Assert.That(persistent.Foci, Is.EqualTo(foci));
                    Assert.That(persistent.Relieved, Is.EqualTo(stage == SchizophreniaStage.Simple));
                    for (var i = 0; i < BrainMap.Count; i++)
                    {
                        if ((foci & BrainMap.Bit(i)) == 0)
                            continue;
                        var treat = new BrainTreatmentEvent(i, brain.Functions[i % BrainMap.Half]);
                        entities.EventBus.RaiseLocalEvent(patient, ref treat);
                        Assert.That(treat.Treated, Is.True);
                    }
                }
                Assert.That(entities.HasComponent<SchizophreniaComponent>(patient), Is.False);
            }

            psych.ApplyNew(patient, SchizophreniaStage.Latent, false, "test");
            var illness = entities.GetComponent<SchizophreniaComponent>(patient);
            illness.Foci = BrainMap.Bit(1) | BrainMap.Bit(8);
            FullScan();
            var opening = plant ? "OpenHeadPlant" : "OpenHead";
            surgery.Queue(patient, user, opening);
            var site = entities.GetComponent<SurgerySiteComponent>(patient);
            Assert.That(site.Queued, Is.EqualTo(opening));
            if (plant)
                Perform(entities, patient, user, site, SurgeryVerbKind.Chop, "SurgeryHatchet");
            else
                Perform(entities, patient, user, site, SurgeryVerbKind.Incise, "Scalpel");
            Assert.That(surgery.ViewBrain(patient, site), Is.Null);
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            if (!plant)
            {
                Perform(entities, patient, user, site, SurgeryVerbKind.SawBone, "Saw");
                Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            }
            Assert.That(surgery.Exposed(patient, site), Is.True);
            Assert.That(surgery.ViewBrain(patient, site)?.Shape, Is.EqualTo(brain.Shape));

            var head = entities.EnsureComponent<CranialComponent>(patient);
            head.Bleeding = BrainMap.Bit(1);
            head.Blood[1] = 45;
            head.Swelling[4] = 35;
            neuro.Injure(brain, 8, 1);
            neuro.Refresh(patient, head, brain);
            void Apply(NeuroTool tool, int index, string expected)
            {
                var item = entities.SpawnAtPosition($"Neuro{tool}", map.GridCoords);
                var point = BrainMap.Center(index, brain.Shape);
                Assert.That(BrainMap.Locate(point, brain.Shape), Is.EqualTo(index));
                Assert.That(surgery.TreatPoint(patient, user, item, tool, brain, index, point), Is.EqualTo(expected));
                Assert.That(surgery.Exposed(patient, site), Is.True);
            }

            var probe = entities.SpawnAtPosition("NeuroProbe", map.GridCoords);
            var grip = entities.System<SharedHandsSystem>();
            Assert.That(grip.TryPickup(user, probe), Is.True);
            Assert.That(surgery.MayTouch(patient, user, probe, SurgeryStage.From(site)), Is.True);
            void Stimulate(int index)
            {
                var stage = SurgeryStage.From(site);
                surgery.Contact(user, new NeuroContactMessage
                {
                    Patient = entities.GetNetEntity(patient), Tool = entities.GetNetEntity(probe),
                    Stage = stage, Point = BrainMap.Center(index, brain.Shape), Mode = NeuroTool.Probe,
                }, TimeSpan.Zero);
                Assert.That(site.Revision, Is.EqualTo(stage.Revision + 1));
                Assert.That(grip.GetActiveItem(user), Is.EqualTo(probe));
                Assert.That(surgery.MayTouch(patient, user, probe, SurgeryStage.From(site)), Is.True);
                Assert.That(head.Probe, Is.EqualTo(index));
                Assert.That(brain.Damage[index], Is.Zero);
            }
            Stimulate(2);
            Stimulate(3);
            Assert.That(surgery.ViewBrain(patient, site).Contacts, Is.Empty);
            Assert.That(brain.Damage[8], Is.EqualTo(1));
            Assert.That(grip.TryDrop(user, probe), Is.True);
            Assert.That(surgery.MayTouch(patient, user, probe, SurgeryStage.From(site)), Is.False);
            // Re-equipping a mesh must not bypass the individual cortical electrodes.
            Assert.That(inventory.TryEquip(patient, mesh, "head", silent: true), Is.True);
            Assert.That(eeg.ConnectionError(patient, scanner), Is.EqualTo("neuro-needs-electrode"));
            var state = new EncephalographBoundUserInterfaceState(entities.GetNetEntity(patient), new(), false);
            eeg.Sample(patient, state);
            Assert.That(state.Mesh, Is.False);
            Assert.That(state.Coverage, Is.Zero);
            Apply(NeuroTool.Electrode, 1, "neuro-attached");
            Assert.That(eeg.ConnectionError(patient, scanner), Is.Null);
            eeg.Sample(patient, state);
            Assert.That(state.Coverage, Is.EqualTo(BrainMap.Bit(1)));
            Apply(NeuroTool.Electrode, 8, "neuro-attached");
            eeg.Sample(patient, state);
            Assert.That(state.Coverage, Is.EqualTo(illness.Foci));
            Assert.That(inventory.TryUnequip(patient, "head", silent: true), Is.True);
            Assert.That(state.Pressure, Is.EqualTo(80));
            var gel = entities.SpawnAtPosition(plant ? "Retractor" : "SurgeryBoneGel", map.GridCoords);
            Assert.That(grip.TryPickup(user, gel), Is.True);
            var before = SurgeryStage.From(site);
            surgery.CurrentStep(patient, site, out var close, out var layer);
            Assert.That(close, Is.EqualTo(plant ? SurgeryVerbKind.Retract : SurgeryVerbKind.MendBone));
            surgery.Cut(user, new SurgeryCutMessage
            {
                Stage = before,
                Patient = entities.GetNetEntity(patient),
                Layer = (byte) layer,
                Verb = (byte) close,
                Progress = 1f,
            });
            Assert.That(SurgeryStage.From(site), Is.EqualTo(before));
            Assert.That(grip.TryDrop(user, gel), Is.True);
            var tube = entities.SpawnAtPosition("NeuroRepair", map.GridCoords);
            var doses = entities.GetComponent<SurgeryNeuroGelComponent>(tube);
            void Operate(NeuroTool mode, bool fail)
            {
                var item = mode == NeuroTool.Repair ? tube : entities.SpawnAtPosition($"Neuro{mode}", map.GridCoords);
                Assert.That(grip.TryPickup(user, item), Is.True);
                var siteStage = SurgeryStage.From(site);
                var point = BrainMap.Center(1, brain.Shape);
                var stroke = new NeuroStroke(mode, point);
                void Contact(NeuroMotion motion, double time, Vector2 offset = default)
                {
                    surgery.Contact(user, new NeuroContactMessage
                    {
                        Patient = entities.GetNetEntity(patient), Tool = entities.GetNetEntity(item),
                        Stage = siteStage, Point = point, Mode = mode, Motion = motion, Offset = offset,
                    }, TimeSpan.FromSeconds(time));
                }
                Contact(NeuroMotion.Touch, 0);
                Contact(NeuroMotion.Release, 0.8);
                Assert.That(SurgeryStage.From(site), Is.EqualTo(siteStage));
                Contact(NeuroMotion.Start, 1);
                var end = Vector2.Zero;
                if (!fail)
                {
                    for (var n = 1; n <= stroke.Steps; n++)
                    {
                        end = stroke.Target(n);
                        Contact(NeuroMotion.Pass, 1 + n * 0.15, end);
                    }
                }
                Contact(NeuroMotion.Release, fail ? 1.05 : 1.9, end);
                Assert.That(site.Revision, Is.EqualTo(siteStage.Revision + 1));
                Contact(NeuroMotion.Release, 2, end);
                Assert.That(site.Revision, Is.EqualTo(siteStage.Revision + 1));
                Assert.That(grip.TryDrop(user, item), Is.True);
            }
            Operate(NeuroTool.Seal, true);
            Assert.That(brain.Damage[1], Is.EqualTo(1));
            Assert.That(head.Bleeding, Is.EqualTo(BrainMap.Bit(1)));
            Operate(NeuroTool.Seal, false);
            Assert.That(head.Bleeding, Is.Zero);
            Operate(NeuroTool.Drain, false);
            Assert.That(head.Blood[1], Is.Zero);
            Assert.That(doses.Uses, Is.EqualTo(10));
            Operate(NeuroTool.Repair, true);
            Assert.That(brain.Damage[1], Is.EqualTo(1));
            Assert.That(head.Bleeding, Is.Zero);
            Assert.That(doses.Uses, Is.EqualTo(10));
            Operate(NeuroTool.Repair, false);
            Assert.That(brain.Damage[1], Is.Zero);
            Assert.That(doses.Uses, Is.EqualTo(9));
            Operate(NeuroTool.Repair, true);
            Assert.That(brain.Damage[1], Is.Zero);
            Assert.That(doses.Uses, Is.EqualTo(9));
            Apply(NeuroTool.Drain, 4, "neuro-treated");
            head.ProbeUntil = TimeSpan.Zero;
            neuro.Update(1f);
            Assert.That(head.Probe, Is.EqualTo(-1));
            Assert.That(brain.Damage[8], Is.EqualTo(1));
            Apply(NeuroTool.Repair, 8, "neuro-treated");
            Apply(NeuroTool.Pulse, 1, "neuro-pulse");
            Assert.That(illness.Foci, Is.EqualTo(BrainMap.Bit(8)));
            Apply(NeuroTool.Pulse, 8, "neuro-pulse");
            Assert.That(entities.HasComponent<SchizophreniaComponent>(patient), Is.False);
            Assert.That(head.Pressure, Is.Zero);
            Assert.That(brain.Damage[8], Is.Zero);
            foreach (var stage in new[] { SchizophreniaStage.Incipient, SchizophreniaStage.Latent,
                         SchizophreniaStage.Simple, SchizophreniaStage.Acute })
            {
                psych.ApplyNew(patient, stage, false, "test");
                var foci = entities.GetComponent<SchizophreniaComponent>(patient).Foci;
                Assert.That(foci, Is.Not.Zero);
                for (var i = 0; i < BrainMap.Count; i++)
                {
                    if ((foci & BrainMap.Bit(i)) != 0)
                        Apply(NeuroTool.Pulse, i, "neuro-pulse");
                }
                Assert.That(entities.HasComponent<SchizophreniaComponent>(patient), Is.False);
            }
            neuro.Injure(brain, 8, BrainMap.Destroyed);
            neuro.Refresh(patient, head, brain);
            Apply(NeuroTool.Probe, 8, "neuro-silent");
            var necrotic = new EncephalographBoundUserInterfaceState(entities.GetNetEntity(patient), new(), false);
            necrotic.Activity[(PsychiatryBrainRegion) brain.Functions[1]] = 1f;
            eeg.Sample(patient, necrotic);
            Assert.That(necrotic.Signals[8], Is.Zero);
            for (var n = 0; n < BrainMap.Destroyed; n++)
            {
                var damaged = BrainMap.Center(8, brain.Shape);
                Assert.That(surgery.TreatPoint(patient, user, tube, NeuroTool.Repair, brain, 8, damaged), Is.EqualTo("neuro-treated"));
            }
            Assert.That(brain.Damage[8], Is.Zero);
            Assert.That(doses.Uses, Is.EqualTo(6));
            Assert.That(entities.IsQueuedForDeletion(tube), Is.False);

            var functionLoss = entities.GetComponent<NeurologicalComponent>(patient);
            for (var index = 0; index < BrainMap.Count; index++)
            {
                neuro.Injure(brain, index, 1);
                neuro.Refresh(patient, head, brain);
                var function = brain.Functions[index % BrainMap.Half];
                var left = (index < BrainMap.Half) != brain.Crossed;
                Assert.That(functionLoss.Severity(function, left), Is.EqualTo(1));
                Assert.That(functionLoss.Severity(function, !left), Is.Zero);
                Apply(NeuroTool.Repair, index, "neuro-treated");
                Assert.That(functionLoss.Loss, Is.All.Zero);
            }

            Assert.That(grip.TryPickup(user, probe), Is.True);
            var monitor = entities.EnsureComponent<EncephalographSubjectComponent>(patient);
            var clock = server.ResolveDependency<Robust.Shared.Timing.IGameTiming>();
            foreach (var target in new[] { 1, 8 })
            {
                monitor.Activity.Clear();
                Stimulate(target);
                Assert.That(head.ProbeUntil - clock.CurTime, Is.EqualTo(TimeSpan.FromSeconds(2)));
                var sample = new EncephalographBoundUserInterfaceState(entities.GetNetEntity(patient), new(monitor.Activity), false);
                eeg.Sample(patient, sample);
                Assert.That(sample.Coverage, Is.EqualTo(BrainMap.Bit(1) | BrainMap.Bit(8)));
                Assert.That(sample.Signals[target], Is.EqualTo(1f));
                Assert.That(sample.Signals[target == 1 ? 8 : 1], Is.EqualTo(0.15f).Within(0.001f));
            }
            Assert.That(grip.TryDrop(user, probe), Is.True);
            var electrodes = entities.GetComponent<CorticalContactsComponent>(patient).Items.Keys.ToArray();
            Assert.That(electrodes, Has.Length.EqualTo(2));
            var forceps = entities.SpawnAtPosition("NeuroForceps", map.GridCoords);
            Assert.That(grip.TryPickup(user, forceps), Is.True);
            foreach (var index in new[] { 1, 8 })
            {
                surgery.Contact(user, new NeuroContactMessage
                {
                    Patient = entities.GetNetEntity(patient), Tool = entities.GetNetEntity(forceps),
                    Stage = SurgeryStage.From(site), Point = BrainMap.Center(index, brain.Shape), Mode = NeuroTool.Forceps,
                }, TimeSpan.Zero);
                Assert.That(surgery.ViewBrain(patient, site).Contacts, Has.Length.EqualTo(index == 1 ? 1 : 0));
            }
            var drops = electrodes.Select(item => entities.GetComponent<TransformComponent>(item).Coordinates).ToArray();
            Assert.That(drops.Select(drop => drop.EntityId), Is.All.EqualTo(map.GridCoords.EntityId));
            Assert.That(drops[0], Is.Not.EqualTo(drops[1]));
            Assert.That(grip.TryDrop(user, forceps), Is.True);
            if (plant)
            {
                Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
                Perform(entities, patient, user, site, SurgeryVerbKind.SealSap, "SurgeryDionaSap");
            }
            else
            {
                Perform(entities, patient, user, site, SurgeryVerbKind.MendBone, "SurgeryBoneGel");
                Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
                Perform(entities, patient, user, site, SurgeryVerbKind.Cauterize, "Cautery");
            }
            Assert.That(site.Done, Is.True);
            Assert.That(surgery.ViewBrain(patient, site), Is.Null);
            Assert.That(head.Bleeding, Is.Zero);
            Assert.That(head.Total, Is.Zero);
            Assert.That(brain.Damage, Is.All.Zero);
            head.ProbeUntil = TimeSpan.Zero;
            neuro.Update(1f);
            Assert.That(head.Probe, Is.EqualTo(-1));
            Assert.That(entities.HasComponent<NeurologicalComponent>(patient), Is.False);
            FullScan();
        });
        await pair.CleanReturnAsync();
    }

    internal static SurgerySiteComponent OpenHead(IEntityManager entities, EntityUid patient, EntityUid user, EntityCoordinates where)
    {
        var table = entities.SpawnAtPosition("OperatingTable", where);
        Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
        if (!entities.System<SurgeryAnesthesiaSystem>().IsAnesthetized(patient))
            Assert.That(entities.System<StatusEffectsSystem>().TrySetStatusEffectDuration(patient, "StatusEffectPainNumbness", null), Is.True);
        Assert.That(entities.System<SurgeryAnesthesiaSystem>().IsAnesthetized(patient), Is.True);
        var surgery = entities.System<SurgerySystem>();
        surgery.Queue(patient, user, "OpenHead");
        var site = entities.GetComponent<SurgerySiteComponent>(patient);
        Perform(entities, patient, user, site, SurgeryVerbKind.Incise, "Scalpel");
        Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
        Perform(entities, patient, user, site, SurgeryVerbKind.SawBone, "Saw");
        Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
        return site;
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
        if (id == "Welder")
            Assert.That(entities.System<ItemToggleSystem>().TryActivate(item, user), Is.True);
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
            Assert.That(system.BrainUncovered(patient, site), Is.False);
            Assert.That(system.ViewBrain(patient, site), Is.Null);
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

    [Test]
    public async Task StanchExposedBrainWithElectrodeInPlace()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var table = entities.SpawnAtPosition("OperatingTable", map.GridCoords);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            Assert.That(entities.System<StatusEffectsSystem>().TrySetStatusEffectDuration(patient, "StatusEffectPainNumbness", null), Is.True);
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            var organ = body.Organs[(int) LimbOrgan.Brain];
            organ.Damage = 20;
            organ.Ruptured = true;
            body.Organs[(int) LimbOrgan.Brain] = organ;
            var surgery = entities.System<SurgerySystem>();
            surgery.Queue(patient, user, "MendBrain");
            var site = entities.GetComponent<SurgerySiteComponent>(patient);
            Perform(entities, patient, user, site, SurgeryVerbKind.Incise, "Scalpel");
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            Perform(entities, patient, user, site, SurgeryVerbKind.SawBone, "Saw");
            Perform(entities, patient, user, site, SurgeryVerbKind.Retract, "Retractor");
            Perform(entities, patient, user, site, SurgeryVerbKind.Clamp, "Hemostat");
            var brain = entities.System<NeurologySystem>().Tissue(patient);
            var point = BrainMap.Center(2, brain.Shape);
            var lead = entities.SpawnAtPosition("NeuroElectrode", map.GridCoords);
            Assert.That(surgery.TreatPoint(patient, user, lead, NeuroTool.Electrode, brain, 2, point), Is.EqualTo("neuro-attached"));
            Assert.That(surgery.ViewBrain(patient, site).Contacts, Is.EqualTo(new[] { point }));
            Perform(entities, patient, user, site, SurgeryVerbKind.Stanch, "Cautery");
            Assert.That(body.Organs[(int) LimbOrgan.Brain].Ruptured, Is.False);
            Assert.That(surgery.ViewBrain(patient, site).Contacts, Is.EqualTo(new[] { point }));
            var forceps = entities.SpawnAtPosition("NeuroForceps", map.GridCoords);
            Assert.That(surgery.TreatPoint(patient, user, forceps, NeuroTool.Forceps, brain, 2, point), Is.EqualTo("neuro-removed"));
            Assert.That(surgery.ViewBrain(patient, site).Contacts, Is.Empty);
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
