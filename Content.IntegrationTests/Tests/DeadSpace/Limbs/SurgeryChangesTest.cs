// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Forensics.Components;
using Content.Server.DeadSpace.Surgery;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Power.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Power;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace.Limbs;

[TestFixture]
public sealed class SurgeryChangesTest
{
    [Test]
    public async Task AttackRateFollowsActiveHand()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var human = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var hands = entities.System<SharedHandsSystem>();
            var held = entities.GetComponent<HandsComponent>(human);
            var melee = entities.System<SharedMeleeWeaponSystem>();
            var normal = melee.GetAttackRate(human, human);
            entities.System<LimbWoundSystem>().ApplyEdit(human, LimbZone.ArmLeft,
                new LimbEdit { SetBone = true, Bone = LimbWoundRules.BreakBone });
            hands.SetActiveHand((human, held), held.Hands.First(h => h.Value.Location == HandLocation.Left).Key);
            Assert.That(melee.GetAttackRate(human, human), Is.LessThan(normal));
            hands.SetActiveHand((human, held), held.Hands.First(h => h.Value.Location == HandLocation.Right).Key);
            Assert.That(melee.GetAttackRate(human, human), Is.EqualTo(normal));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ResetKeepsTheMannequinAndInstructor()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var dummy = entities.SpawnAtPosition("MobSurgeryMannequin", map.GridCoords);
            var teacher = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var exam = entities.GetComponent<SurgeryMannequinComponent>(dummy);
            exam.Examiner = teacher;
            SurgeryMannequinSystem.RecordMistake(exam, 2);
            var wounds = entities.System<LimbWoundSystem>();
            wounds.ApplyEdit(dummy, LimbZone.ArmLeft, new LimbEdit { SetBone = true, Bone = LimbWoundRules.BreakBone });
            Assert.That(exam.Mistakes, Is.EqualTo(2));
            entities.System<SurgeryMannequinSystem>().ResetTraining((dummy, exam));
            Assert.That(exam.Mistakes, Is.Zero);
            Assert.That(exam.Examiner, Is.EqualTo(teacher));
            Assert.That(entities.GetComponent<LimbBodyComponent>(dummy).Zones[LimbWoundRules.Index(LimbZone.ArmLeft)].Bone, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SingleEyesAndPair()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = map.GridCoords;
            var human = entities.SpawnAtPosition("MobHuman", where);
            var port = entities.System<SurgeryLimbPort>();
            var limbs = entities.GetComponent<LimbBodyComponent>(human);
            var result = new SurgeryResult();
            EntityUid Find(SurgeryEye side)
            {
                var query = entities.EntityQueryEnumerator<SurgeryEyesComponent, OrganComponent>();
                while (query.MoveNext(out var uid, out var item, out _))
                {
                    if (item.Present == side)
                        return uid;
                }

                return default;
            }

            Assert.That(port.TryTakeOrgan(human, LimbOrgan.Eyes, result, null, "EyeLeft"), Is.True);
            Assert.That(limbs.EyesGone, Is.EqualTo(1));
            Assert.That(port.TryTakeOrgan(human, LimbOrgan.Eyes, result, null, "EyeLeft"), Is.False);
            var left = Find(SurgeryEye.Left);
            Assert.That(left, Is.Not.EqualTo(default(EntityUid)));
            Assert.That(port.TryTakeOrgan(human, LimbOrgan.Eyes, result, null, "EyeRight"), Is.True);
            Assert.That(limbs.EyesGone, Is.EqualTo(2));
            var right = Find(SurgeryEye.Right);
            Assert.That(port.TryPlaceOrgan(human, LimbOrgan.Eyes, right, result, null, out _, "EyeLeft"), Is.False);
            Assert.That(port.TryPlaceOrgan(human, LimbOrgan.Eyes, left, result, null, out _, "EyeLeft"), Is.True);
            Assert.That(limbs.EyesGone, Is.EqualTo(1));
            Assert.That(port.TryPlaceOrgan(human, LimbOrgan.Eyes, right, result, null, out _, "EyeRight"), Is.True);
            Assert.That(limbs.EyesGone, Is.Zero);
            Assert.That(port.TryTakeOrgan(human, LimbOrgan.Eyes, result, null), Is.True);
            Assert.That(limbs.EyesGone, Is.EqualTo(2));
            Assert.That(port.TryPlaceOrgan(human, LimbOrgan.Eyes, Find(SurgeryEye.Both), result, null, out _), Is.True);
            Assert.That(limbs.EyesGone, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DeadPlafOnOperatingTableGetsResuscitationMessage()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var table = entities.SpawnAtPosition("OperatingTable", where);
            var patient = entities.SpawnAtPosition("MobPlaf", where);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var damage = new DamageSpecifier();
            damage.DamageDict["Asphyxiation"] = 500;
            entities.System<DamageableSystem>().TryChangeDamage(patient, damage, true, false);
            Assert.That(entities.System<MobStateSystem>().IsDead(patient), Is.True);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            entities.System<SurgerySystem>().Queue(patient, doctor, "OpenTorso");
            Assert.That(entities.GetComponent<SurgerySiteComponent>(patient).Queued, Is.EqualTo("OpenTorso"));
            var support = entities.System<SurgerySupportSystem>();
            foreach (var id in new[] { "SurgerySupportHeart", "SurgerySupportLungs", "SurgerySupportKidneys", "SurgeryPortableVentilator" })
            {
                var device = entities.SpawnAtPosition(id, where);
                var unit = entities.GetComponent<SurgerySupportUnitComponent>(device);
                Assert.That(support.PatientIssue((device, unit), patient), Is.EqualTo("ds-support-patient-dead"), id);
                entities.DeleteEntity(device);
            }
            Assert.That(entities.HasComponent<SurgerySupportComponent>(patient), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman", false)]
    [TestCase("MobPlaf", false)]
    [TestCase("MobHuman", true)]
    [TestCase("MobPlaf", true)]
    public async Task HeartBypassDisconnection(string species, bool replaceHeart)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var adjacent = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, adjacent, map.Tile.Tile);
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var human = entities.SpawnAtPosition(species, where);
            var table = entities.SpawnAtPosition("OperatingTable", where);
            var device = entities.SpawnAtPosition("SurgerySupportHeart", adjacent);
            var heart = entities.GetComponent<SurgerySupportUnitComponent>(device);
            var system = entities.System<SurgerySupportSystem>();
            var port = entities.System<SurgeryLimbPort>();
            var mobs = entities.System<MobStateSystem>();
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var power = entities.GetComponent<ApcPowerReceiverComponent>(device);
            power.Powered = false;
            system.ToggleLine((device, heart), doctor);
            Assert.That(heart.Line, Is.Null);
            power.Powered = true;
            system.ToggleLine((device, heart), doctor);
            Assert.That(entities.System<SharedHandsSystem>().TryDrop(doctor, heart.Line.Value), Is.True);
            Assert.That(heart.Line, Is.Null);
            Assert.That(entities.HasComponent<SurgerySupportHoseComponent>(device), Is.False);
            system.ToggleLine((device, heart), doctor);
            var hose = entities.GetComponent<SurgerySupportHoseComponent>(device);
            Assert.That(hose.Target, Is.EqualTo(doctor));
            Assert.That(hose.Connected, Is.False);
            var needle = heart.Line.Value;
            var line = entities.GetComponent<SurgerySupportLineComponent>(needle);
            Assert.That(system.PatientIssue((device, heart), human), Is.EqualTo("ds-support-table-required"));
            Assert.That(system.AttachLine((needle, line), doctor, human), Is.False);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(human, null, table, popup: false), Is.True);
            entities.System<SurgerySystem>().Queue(human, doctor, "OpenTorso");
            Assert.That(entities.GetComponent<SurgerySiteComponent>(human).Queued, Is.EqualTo("OpenTorso"));
            Assert.That(system.AttachLine((needle, line), doctor, human), Is.False);
            var solutions = entities.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(device, "tank", out var tank, out var reserve), Is.True);
            var pack = entities.SpawnAtPosition("Bloodpack", where);
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(doctor, pack), Is.True);
            Assert.That(entities.System<SharedInteractionSystem>().InteractUsing(doctor, pack, device, adjacent), Is.True);
            Assert.That(reserve.GetTotalPrototypeQuantity("DonorBlood").Float(), Is.EqualTo(20f));
            Assert.That(system.AttachLine((needle, line), doctor, human), Is.True);
            Assert.That(reserve.Volume.Float(), Is.Zero);
            Assert.That(hose.Target, Is.EqualTo(human));
            Assert.That(hose.Connected, Is.True);
            var organ = entities.System<SharedBodySystem>().GetBodyOrgans(human)
                .Single(x => SurgeryOrganKindComponent.Matches(entities, x.Id, "Heart", false)).Id;
            Assert.That(port.TryTakeOrgan(human, LimbOrgan.Heart, new SurgeryResult(), null), Is.True);
            var limbs = entities.System<LimbWoundSystem>();
            for (var i = 0; i < 5; i++)
            {
                system.Service((device, heart), human, true);
                limbs.RecheckLife(human);
                Assert.That(mobs.IsDead(human), Is.False);
            }
            if (replaceHeart)
            {
                Assert.That(port.TryPlaceOrgan(human, LimbOrgan.Heart, organ, new SurgeryResult(), doctor, out _), Is.True);
                system.Disconnect((device, heart));
                limbs.RecheckLife(human);
                Assert.That(entities.HasComponent<SurgerySupportComponent>(human), Is.False);
                Assert.That(mobs.IsDead(human), Is.False);
                return;
            }
            Assert.That(mobs.IsDead(human), Is.False);
            power.Powered = false;
            var off = new PowerChangedEvent(false, 0);
            entities.EventBus.RaiseLocalEvent(device, ref off);
            Assert.That(entities.HasComponent<SurgerySupportHoseComponent>(device), Is.False);
            Assert.That(entities.HasComponent<SurgerySupportComponent>(human), Is.False);
            Assert.That(mobs.IsDead(human), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true, "MobHuman")]
    [TestCase(false, "MobHuman")]
    [TestCase(true, "MobPlaf")]
    public async Task VentilatorAndDialysisSupportCriticalPatient(bool onTable, string species)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var patient = entities.SpawnAtPosition(species, where);
            var buckles = entities.System<SharedBuckleSystem>();
            if (onTable)
            {
                var table = entities.SpawnAtPosition("OperatingTable", where);
                Assert.That(buckles.TryBuckle(patient, null, table, popup: false), Is.True);
            }

            var injury = new DamageSpecifier();
            injury.DamageDict["Asphyxiation"] = entities.System<MobThresholdSystem>()
                .GetThresholdForState(patient, MobState.Critical);
            injury.DamageDict["Poison"] = 8;
            entities.System<DamageableSystem>().TryChangeDamage(patient, injury, true, false);
            Assert.That(entities.System<MobStateSystem>().IsCritical(patient), Is.True);
            var interaction = entities.System<SharedInteractionSystem>();
            var operatorUid = entities.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid, 0.5f, 1.5f));
            if (onTable)
            {
                entities.System<SurgerySystem>().Queue(patient, operatorUid, "OpenTorso");
                Assert.That(entities.GetComponent<SurgerySiteComponent>(patient).Queued, Is.EqualTo("OpenTorso"));
            }
            SurgerySupportUnitComponent Attach(string prototype, float x, out EntityUid device)
            {
                var location = new EntityCoordinates(map.Grid, x, 0.5f);
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, location, map.Tile.Tile);
                device = entities.SpawnAtPosition(prototype, location);
                var unit = entities.GetComponent<SurgerySupportUnitComponent>(device);
                entities.GetComponent<ApcPowerReceiverComponent>(device).Powered = true;
                if (unit.Organ == LimbOrganMask.Lungs)
                {
                    var cylinder = entities.SpawnAtPosition("OxygenTankFilled", where);
                    Assert.That(entities.System<ItemSlotsSystem>().TryInsert(device, "oxygenTank", cylinder, null), Is.True);
                }
                if (unit.Organ == LimbOrganMask.Kidneys)
                {
                    var filter = entities.SpawnAtPosition("SurgeryDialysisFilter", where);
                    Assert.That(entities.System<ItemSlotsSystem>().TryInsert(device, "dialysisFilter", filter, null), Is.True);
                    var solutions = entities.System<SharedSolutionContainerSystem>();
                    Assert.That(solutions.TryGetSolution(device, "tank", out var tank), Is.True);
                    solutions.TryAddReagent(tank.Value, "SurgeryDialysate", 5);
                }
                Assert.That(interaction.InteractionActivate(operatorUid, device), Is.True);
                Assert.That(unit.Line, Is.Not.Null);
                var line = unit.Line.Value;
                Assert.That(interaction.InteractUsing(operatorUid, line, patient, where), Is.True);
                Assert.That(unit.Patient, Is.EqualTo(patient));
                Assert.That(entities.GetComponent<SurgerySupportHoseComponent>(device).Target, Is.EqualTo(patient));
                if (unit.Organ == LimbOrganMask.Lungs)
                {
                    Assert.That(entities.System<InventorySystem>().TryGetSlotEntity(patient, "mask", out var worn), Is.True);
                    Assert.That(worn, Is.EqualTo(line));
                }
                return unit;
            }

            var ventilator = Attach("SurgerySupportLungs", 1.5f, out var ventUid);
            var dialysis = Attach("SurgerySupportKidneys", -0.5f, out var dialysisUid);
            var mask = entities.GetComponent<SurgerySupportComponent>(patient).Supported;
            Assert.That(mask, Is.EqualTo(LimbOrganMask.Lungs | LimbOrganMask.Kidneys));
            var organs = new LimbOrganState[LimbOrganRules.Count];
            organs[(int) LimbOrgan.Lungs].Ruptured = true;
            organs[(int) LimbOrgan.Kidneys].Ruptured = true;
            Assert.That(LimbOrganRules.Tick(organs, mask).Asphyxiation, Is.Zero);
            Assert.That(LimbOrganRules.Tick(organs, mask).Poison, Is.Zero);
            var damage = entities.GetComponent<DamageableComponent>(patient);
            var air = damage.Damage.DamageDict["Asphyxiation"].Float();
            var respirator = entities.GetComponent<RespiratorComponent>(patient);
            entities.System<RespiratorSystem>().UpdateSaturation(patient, -respirator.Saturation, respirator);
            var poison = damage.Damage.DamageDict["Poison"].Float();
            var support = entities.System<SurgerySupportSystem>();
            support.Service((ventUid, ventilator), patient, true);
            Assert.That(respirator.Saturation, Is.Positive);
            Assert.That(damage.Damage.DamageDict["Asphyxiation"].Float(), Is.EqualTo(air - 2f));
            Assert.That(damage.Damage.DamageDict["Poison"].Float(), Is.EqualTo(poison));
            support.Service((dialysisUid, dialysis), patient, true);
            Assert.That(damage.Damage.DamageDict["Poison"].Float(), Is.EqualTo(poison - 0.25f));
            Assert.That(entities.System<InventorySystem>().TryUnequip(patient, "mask", silent: true, force: true), Is.True);
            Assert.That(ventilator.Patient, Is.Null);
            Assert.That(entities.GetComponent<SurgerySupportComponent>(patient).Supported, Is.EqualTo(LimbOrganMask.Kidneys));
            if (onTable)
                buckles.Unbuckle(patient, null);
            else
                entities.DeleteEntity(dialysisUid);
            Assert.That(ventilator.Patient, Is.Null);
            Assert.That(dialysis.Patient, Is.Null);
            Assert.That(entities.HasComponent<SurgerySupportComponent>(patient), Is.False);
            Assert.That(LimbOrganRules.Tick(organs).Asphyxiation, Is.Positive);
            Assert.That(LimbOrganRules.Tick(organs).Poison, Is.Positive);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("Human", LimbZone.HandRight, BodyPartSymmetry.Right)]
    [TestCase("Vulpkanin", LimbZone.HandLeft, BodyPartSymmetry.Left)]
    [TestCase("Human", LimbZone.HandRight, BodyPartSymmetry.Right, true)]
    public async Task CatchAndReattachOriginalHand(string species, LimbZone zone, BodyPartSymmetry side, bool loose = false)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        EntityUid animated = default;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = map.GridCoords;
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var patient = entities.SpawnAtPosition("Mob" + species, where);
            var wounds = entities.System<LimbWoundSystem>();
            var body = entities.GetComponent<LimbBodyComponent>(patient);
            var inventory = entities.System<InventorySystem>();
            var gloves = entities.SpawnAtPosition("ClothingHandsGlovesLatex", where);
            var donorPrint = entities.GetComponent<FingerprintComponent>(patient).Fingerprint;
            Assert.That(wounds.Amputate(patient, zone), Is.True);
            Assert.That(LimbWearSystem.Missing(body, SlotFlags.GLOVES), Is.False);
            Assert.That(inventory.TryEquip(patient, gloves, "gloves", silent: true, force: false), Is.True);
            EntityUid part = default;
            var query = entities.EntityQueryEnumerator<BodyPartComponent>();
            while (query.MoveNext(out var uid, out var limb))
            {
                if (limb.Body == null && limb.PartType == BodyPartType.Hand && limb.Symmetry == side)
                    part = uid;
            }

            Assert.That(part, Is.Not.EqualTo(default(EntityUid)));
            Assert.That(entities.GetComponent<DonorPrintComponent>(part).Print, Is.EqualTo(donorPrint));
            var crawl = entities.System<SurgeryCrawlingHandSystem>();
            var vessel = entities.SpawnAtPosition("Beaker", where);
            var hands = entities.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(doctor, vessel), Is.True);
            var solutions = entities.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetDrainableSolution(vessel, out var solution, out _), Is.True);
            Assert.That(crawl.Animate(part, doctor, vessel), Is.Null);
            solutions.TryAddReagent(solution.Value, "Cognizine", 5);
            var living = crawl.Animate(part, doctor, vessel);
            Assert.That(living, Is.Not.Null);
            var mob = entities.GetComponent<SurgeryCrawlingHandComponent>(living.Value);
            Assert.That(mob.Original, Is.EqualTo(part));
            var donor = entities.GetComponent<LimbFleshComponent>(part);
            var appearance = entities.GetComponent<SurgeryHandAppearanceComponent>(living.Value);
            Assert.That(appearance.Species, Is.EqualTo(species));
            Assert.That(appearance.Skin, Is.EqualTo(LimbSpeciesRules.Look(donor.Bare, donor.Skin)));
            Assert.That(appearance.Left, Is.EqualTo(side == BodyPartSymmetry.Left));
            Assert.That(hands.TryPickupAnyHand(living.Value, entities.SpawnAtPosition("FireAxe", where)), Is.False);
            animated = living.Value;
            if (loose)
                Assert.That(entities.System<SharedContainerSystem>().TryRemoveFromContainer(part), Is.True);
            crawl.Release((animated, mob), null);
            Assert.That(mob.Original, Is.Null);
            Assert.That(wounds.TryReattach(patient, zone, part, false), Is.True);
            Assert.That(wounds.Amputate(patient, LimbZone.HandRight), Is.True);
            Assert.That(wounds.Amputate(patient, LimbZone.HandLeft), Is.True);
            Assert.That(LimbWearSystem.Missing(body, SlotFlags.GLOVES), Is.True);
            Assert.That(inventory.TryGetSlotEntity(patient, "gloves", out _), Is.False);
        });
        server.RunTicks(2);
        await server.WaitAssertion(() => Assert.That(server.EntMan.EntityExists(animated), Is.False));
        await pair.CleanReturnAsync();
    }
}
