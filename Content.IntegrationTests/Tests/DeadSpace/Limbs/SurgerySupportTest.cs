// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.DeadSpace.Surgery;
using Content.Server.Lathe;
using Content.Server.Power.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Construction.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Materials;
using Content.Shared.Medical;
using Content.Shared.Mobs.Systems;
using Content.Shared.PowerCell;
using Content.Shared.Paper;
using Content.Shared.Research.Prototypes;
using Content.Shared.Roles;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.VendingMachines;
using Content.Shared.Storage;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Limbs;

[TestFixture]
public sealed class SurgerySupportTest
{
    private static readonly ProtoId<StartingGearPrototype> Psychologist = "PsychologistGear";
    private static readonly ProtoId<VendingMachineInventoryPrototype> Robotics = "RoboticsInventory";
    private static readonly string[] NeuralTools =
    [
        "NeuroElectrode", "NeuroForceps", "NeuroProbe", "NeuroPulse", "NeuroSeal",
        "NeuroDrain", "NeuroRepair", "HandheldEncephalograph", "ClothingHeadNeuroMesh",
    ];

    [TestCase("ClothingBackpackDuffelSurgeryFilled", 17)]
    [TestCase("ClothingBackpackDuffelSyndicateFilledMedical", 9)]
    [TestCase("CrateMedicalSurgery", 17)]
    public async Task SurgicalSuppliesContainAnIntactNeurosurgeryKit(string prototype, int expected)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var bag = entities.SpawnAtPosition(prototype, map.GridCoords);
            string Id(EntityUid uid) => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype.ID;
            var contents = prototype == "CrateMedicalSurgery"
                ? entities.System<SharedContainerSystem>().GetContainer(bag, "entity_storage").ContainedEntities.ToArray()
                : entities.GetComponent<StorageComponent>(bag).StoredItems.Keys.ToArray();
            Assert.That(contents, Has.Length.EqualTo(expected));
            var kit = contents.Single(uid => Id(uid) == "NeurosurgeryKitFilled");
            var tools = entities.GetComponent<StorageComponent>(kit).StoredItems.Keys.Select(Id).ToArray();
            Assert.That(tools, Is.EquivalentTo(NeuralTools.Concat(new[] { "NeuroElectrode", "NeuroRepair", "NeuroRepair" })));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PsychiatryAndRoboticsReceiveTheirManualsAndDiagnosticGear()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var gear = prototypes.Index(Psychologist).Storage["back"];
            var items = gear.Select(item => item.Id).ToArray();
            Assert.That(items, Does.Contain("BookNeurosurgery"));
            Assert.That(items, Does.Contain("HandheldOscilloscope"));
            Assert.That(items, Does.Not.Contain("NeuroDebugger"));
            var pack = entities.SpawnAtPosition("ClothingBackpackMedical", map.GridCoords);
            var storage = entities.System<SharedStorageSystem>();
            foreach (var id in gear)
            {
                var item = entities.SpawnAtPosition(id, map.GridCoords);
                Assert.That(storage.Insert(pack, item, out _), Is.True, id.Id);
            }
            var robotics = prototypes.Index(Robotics).StartingInventory;
            Assert.That(robotics["BookPositronicDiagnostics"], Is.Positive);
            Assert.That(robotics["HandheldOscilloscope"], Is.Positive);
            foreach (var id in new[] { "BookNeurosurgery", "BookPositronicDiagnostics" })
            {
                var book = entities.SpawnAtPosition(id, map.GridCoords);
                var paper = entities.GetComponent<PaperComponent>(book);
                Assert.That(paper.EditingDisabled, Is.True);
                Assert.That(paper.Content.Length, Is.InRange(1500, paper.ContentSize));
                Assert.That(paper.Content, Does.Contain("[bold]").And.Contain("[/bold]"));
                if (id == "BookPositronicDiagnostics")
                    Assert.That(paper.Content, Does.Contain("CH1").And.Contain("CH7"));
            }
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MedicalTechFab")]
    [TestCase("MedicalTechFabTaipan")]
    public async Task MedicalTechFabPrintsNeuralTools(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var fab = entities.SpawnAtPosition(prototype, map.GridCoords);
            var lathe = entities.System<LatheSystem>();
            var materials = entities.System<SharedMaterialStorageSystem>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            entities.GetComponent<ApcPowerReceiverComponent>(fab).Powered = true;
            Assert.That(lathe.TryGetAvailableRecipes(fab, out var available), Is.True);
            foreach (var id in new[] { "HandheldOscilloscope", "NeuroClip", "NeuroDebugger" })
                Assert.That(available.Any(entry => entry.Id == id), Is.False, id);
            foreach (var id in NeuralTools.Concat(new[] { "NeurosurgeryKit", "MemoryCardSet", "InkblotCardSet" }))
            {
                Assert.That(available.Any(entry => entry.Id == id), Is.True, id);
                var recipe = prototypes.Index<LatheRecipePrototype>(id);
                Assert.That(recipe.Result?.Id, Is.EqualTo(id));
                Assert.That(recipe.Materials, Is.Not.Empty);
                foreach (var (material, amount) in recipe.Materials)
                    Assert.That(materials.TryChangeMaterialAmount(fab, material.Id, amount), Is.True, id);
                Assert.That(lathe.TryAddToQueue(fab, recipe, 1), Is.True, id);
                Assert.That(lathe.TryStartProducing(fab), Is.True, id);
                lathe.FinishProducing(fab);
                var item = entities.AllEntities<MetaDataComponent>().Single(meta => meta.Comp.EntityPrototype?.ID == id).Owner;
                if (id is "MemoryCardSet" or "InkblotCardSet")
                    Assert.That(entities.GetComponent<StorageComponent>(item).StoredItems, Has.Count.EqualTo(16));
                if (id == "NeurosurgeryKit")
                    Assert.That(entities.GetComponent<StorageComponent>(item).StoredItems, Is.Empty);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ParamedicLockerIncludesChargedPocketDevices()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var locker = entities.SpawnAtPosition("LockerParamedicFilled", map.GridCoords);
            var contents = entities.System<SharedContainerSystem>().GetContainer(locker, "entity_storage").ContainedEntities;
            var cells = entities.System<PowerCellSystem>();
            EntityUid Find(string id) =>
                contents.Single(uid => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == id);

            var ventilator = Find("SurgeryPortableVentilator");
            var unit = entities.GetComponent<SurgerySupportUnitComponent>(ventilator);
            Assert.That(cells.GetRemainingUses(ventilator, unit.CellPerSecond), Is.EqualTo(160));
            Assert.That(cells.HasActivatableCharge(Find("SurgeryPocketDefibrillator")), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("SurgerySupportLungs")]
    [TestCase("SurgerySupportHeart")]
    [TestCase("SurgerySupportKidneys")]
    public async Task MedicalTechFabPrintsSupportFlatpack(string machine)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var fab = entities.SpawnAtPosition("MedicalTechFab", origin);
            var lathe = entities.System<LatheSystem>();
            var recipe = server.ResolveDependency<IPrototypeManager>().Index<LatheRecipePrototype>(machine + "Flatpack");
            Assert.That(lathe.TryGetAvailableRecipes(fab, out var recipes), Is.True);
            Assert.That(recipes.Any(id => id.Id == recipe.ID), Is.True);
            Assert.That(recipe.Materials, Is.Not.Empty);
            Assert.That(lathe.TryAddToQueue(fab, recipe, 1), Is.False);
            var materials = entities.System<SharedMaterialStorageSystem>();
            foreach (var (material, amount) in recipe.Materials)
                Assert.That(materials.TryChangeMaterialAmount(fab, material.Id, amount), Is.True);
            entities.GetComponent<ApcPowerReceiverComponent>(fab).Powered = true;
            Assert.That(lathe.TryAddToQueue(fab, recipe, 1), Is.True);
            Assert.That(lathe.TryStartProducing(fab), Is.True);
            lathe.FinishProducing(fab);
            var box = entities.AllEntities<FlatpackComponent>().Single(p =>
                entities.GetComponent<MetaDataComponent>(p.Owner).EntityPrototype?.ID == recipe.ID).Owner;
            var user = entities.SpawnAtPosition("MobHuman", origin);
            var tool = entities.SpawnAtPosition("Multitool", origin);
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(user, tool), Is.True);
            var interaction = entities.System<SharedInteractionSystem>();
            Assert.That(interaction.InteractUsing(user, tool, box, origin), Is.True);
            Assert.That(entities.AllEntities<SurgerySupportUnitComponent>(), Is.Empty);
            var tile = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, tile, map.Tile.Tile);
            entities.System<SharedTransformSystem>().SetCoordinates(box, tile);
            Assert.That(interaction.InteractUsing(user, tool, box, tile), Is.True);
            var device = entities.AllEntities<SurgerySupportUnitComponent>().Single();
            Assert.That(entities.GetComponent<MetaDataComponent>(device.Owner).EntityPrototype?.ID, Is.EqualTo(machine));
            Assert.That(device.Comp.Patient, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman", "Blood")]
    [TestCase("MobArachnid", "CopperBlood")]
    public async Task DialysisUsesChemistryAndKeepsBlood(string species, string bloodType)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var adjacent = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, adjacent, map.Tile.Tile);
            var patient = entities.SpawnAtPosition(species, where);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var device = entities.SpawnAtPosition("SurgerySupportKidneys", adjacent);
            var unit = entities.GetComponent<SurgerySupportUnitComponent>(device);
            var system = entities.System<SurgerySupportSystem>();
            var slots = entities.System<ItemSlotsSystem>();
            var chemistry = entities.System<SharedSolutionContainerSystem>();
            var interaction = entities.System<SharedInteractionSystem>();
            entities.GetComponent<ApcPowerReceiverComponent>(device).Powered = true;
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Null);
            var filter = entities.SpawnAtPosition("SurgeryDialysisFilter", where);
            var part = entities.GetComponent<SurgeryDialysisFilterComponent>(filter);
            var wrong = entities.SpawnAtPosition("SurgeryOxygenator", where);
            Assert.That(slots.TryInsert(device, "dialysisFilter", wrong, null), Is.False);
            var hands = entities.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(doctor, filter), Is.True);
            Assert.That(interaction.InteractUsing(doctor, filter, device, adjacent), Is.True);
            Assert.That(slots.TryGetSlot(device, "dialysisFilter", out var installed), Is.True);
            Assert.That(installed.Item, Is.EqualTo(filter));
            Assert.That(chemistry.TryGetSolution(device, "tank", out var tank, out var supply), Is.True);
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Null);
            chemistry.TryAddReagent(tank.Value, "Water", 1);
            chemistry.TryAddReagent(tank.Value, "SurgeryDialysate", 4);
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Null);
            chemistry.RemoveAllSolution(tank.Value);

            var beaker = entities.SpawnAtPosition("Beaker", where);
            Assert.That(hands.TryPickupAnyHand(doctor, beaker), Is.True);
            Assert.That(chemistry.TryGetDrainableSolution(beaker, out var source, out var mix), Is.True);
            chemistry.TryAddReagent(source.Value, "Saline", 4);
            chemistry.TryAddReagent(source.Value, "SodiumCarbonate", 1);
            Assert.That(mix.GetTotalPrototypeQuantity("SurgeryDialysate").Float(), Is.EqualTo(5f));
            Assert.That(interaction.InteractUsing(doctor, beaker, device, adjacent), Is.True);
            Assert.That(supply.GetTotalPrototypeQuantity("SurgeryDialysate").Float(), Is.EqualTo(5f));
            Assert.That(hands.TryDrop(doctor, beaker), Is.True);
            var stream = entities.GetComponent<BloodstreamComponent>(patient);
            Assert.That(chemistry.TryGetSolution(patient, stream.BloodSolutionName, out var container, out var blood), Is.True);
            var original = blood.GetTotalPrototypeQuantity(bloodType);
            Assert.That(original.Float(), Is.Positive);
            chemistry.TryAddReagent(container.Value, "Bicaridine", 10);
            chemistry.TryAddReagent(container.Value, "Toxin", 10);
            chemistry.TryAddReagent(container.Value, "GraftCellsHuman", 1);
            chemistry.TryAddReagent(container.Value, "Oxygen", 1);
            var gas = blood.GetTotalPrototypeQuantity("Oxygen");
            var cells = blood.GetTotalPrototypeQuantity("GraftCellsHuman");
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Not.Null);
            Assert.That(interaction.InteractUsing(doctor, unit.Line.Value, patient, where), Is.True);
            Assert.That(unit.Patient, Is.EqualTo(patient));
            system.Service((device, unit), patient, false);
            Assert.That(part.Processed.Float(), Is.Zero);
            system.Service((device, unit), patient, true);
            Assert.That(part.Processed.Float(), Is.EqualTo(2f));
            Assert.That(supply.Volume.Float(), Is.EqualTo(4.75f));
            Assert.That(blood.GetTotalPrototypeQuantity(bloodType), Is.EqualTo(original));
            Assert.That(blood.GetTotalPrototypeQuantity("GraftCellsHuman"), Is.EqualTo(cells));
            Assert.That(blood.GetTotalPrototypeQuantity("Oxygen"), Is.EqualTo(gas));
            Assert.That(blood.GetTotalPrototypeQuantity("Toxin").Float(), Is.EqualTo(9.5f).Within(0.01));
            Assert.That(blood.GetTotalPrototypeQuantity("Bicaridine").Float(), Is.EqualTo(9.5f).Within(0.01));

            Assert.That(slots.TryEject(device, "dialysisFilter", null, out var removed), Is.True);
            Assert.That(removed, Is.EqualTo(filter));
            system.Service((device, unit), patient, false);
            Assert.That(unit.Patient, Is.Null);
            Assert.That(entities.HasComponent<SurgerySupportComponent>(patient), Is.False);
            Assert.That(slots.TryInsert(device, "dialysisFilter", filter, null), Is.True);
            Assert.That(part.Processed.Float(), Is.EqualTo(2f));
            part.Processed = part.Capacity - 2;
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Not.Null);
            Assert.That(interaction.InteractUsing(doctor, unit.Line.Value, patient, where), Is.True);
            var before = blood.Volume.Float();
            system.Service((device, unit), patient, true);
            Assert.That(before - blood.Volume.Float(), Is.EqualTo(0.5f).Within(0.02));
            Assert.That(part.Processed, Is.EqualTo(part.Capacity));
            Assert.That(unit.Patient, Is.Null);
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Null);
            Assert.That(supply.Volume.Float(), Is.EqualTo(4.5f));
            Assert.That(slots.TryEject(device, "dialysisFilter", null, out _), Is.True);
            var fresh = entities.SpawnAtPosition("SurgeryDialysisFilter", where);
            Assert.That(slots.TryInsert(device, "dialysisFilter", fresh, null), Is.True);
            chemistry.RemoveAllSolution(tank.Value);
            chemistry.TryAddReagent(tank.Value, "SurgeryDialysate", FixedPoint2.New(0.25f));
            var otherDoctor = entities.SpawnAtPosition("MobHuman", where);
            system.ToggleLine((device, unit), otherDoctor);
            Assert.That(unit.Line, Is.Not.Null);
            Assert.That(interaction.InteractUsing(otherDoctor, unit.Line.Value, patient, where), Is.True);
            system.Service((device, unit), patient, true);
            Assert.That(supply.Volume.Float(), Is.Zero);
            Assert.That(unit.Patient, Is.Null);
            Assert.That(entities.HasComponent<SurgerySupportComponent>(patient), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OxygenatorBacksUpVentilatorAndLeavesPumpRunning()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var adjacent = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            var other = new EntityCoordinates(map.Grid, -0.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, adjacent, map.Tile.Tile);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, other, map.Tile.Tile);
            var patient = entities.SpawnAtPosition("MobHuman", where);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var table = entities.SpawnAtPosition("OperatingTable", where);
            Assert.That(entities.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            var device = entities.SpawnAtPosition("SurgerySupportHeart", adjacent);
            var pump = entities.GetComponent<SurgerySupportUnitComponent>(device);
            var system = entities.System<SurgerySupportSystem>();
            var slots = entities.System<ItemSlotsSystem>();
            var chemistry = entities.System<SharedSolutionContainerSystem>();
            var interaction = entities.System<SharedInteractionSystem>();
            var port = entities.System<SurgeryLimbPort>();
            entities.GetComponent<ApcPowerReceiverComponent>(device).Powered = true;
            Assert.That(chemistry.TryGetSolution(device, "tank", out var tank, out var reserve), Is.True);
            chemistry.TryAddReagent(tank.Value, "CopperBlood", 20);
            system.ToggleLine((device, pump), doctor);
            var line = pump.Line.Value;
            var needle = entities.GetComponent<SurgerySupportLineComponent>(line);
            Assert.That(system.AttachLine((line, needle), doctor, patient), Is.False);
            Assert.That(reserve.Volume.Float(), Is.EqualTo(20f));
            chemistry.RemoveAllSolution(tank.Value);
            chemistry.TryAddReagent(tank.Value, "Blood", 20);
            Assert.That(system.AttachLine((line, needle), doctor, patient), Is.True);
            var support = entities.GetComponent<SurgerySupportComponent>(patient);
            Assert.That(support.Supported, Is.EqualTo(LimbOrganMask.Heart));
            var oxygenator = entities.SpawnAtPosition("SurgeryOxygenator", where);
            var nitrogen = entities.SpawnAtPosition("EmergencyNitrogenTankFilled", where);
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(doctor, oxygenator), Is.True);
            Assert.That(interaction.InteractUsing(doctor, oxygenator, device, adjacent), Is.True);
            Assert.That(slots.TryInsert(device, "oxygenTank", nitrogen, null), Is.True);
            system.Service((device, pump), patient, true);
            Assert.That(support.Supported, Is.EqualTo(LimbOrganMask.Heart));
            Assert.That(slots.TryEject(device, "oxygenTank", null, out _), Is.True);
            var cylinder = entities.SpawnAtPosition("EmergencyOxygenTankFilled", where);
            var gas = entities.GetComponent<GasTankComponent>(cylinder);
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(doctor, cylinder), Is.True);
            Assert.That(interaction.InteractUsing(doctor, cylinder, device, adjacent), Is.True);
            system.Service((device, pump), patient, false);
            Assert.That(support.Supported, Is.EqualTo(LimbOrganMask.Heart | LimbOrganMask.Lungs));
            var ventilator = entities.SpawnAtPosition("SurgerySupportLungs", other);
            var vent = entities.GetComponent<SurgerySupportUnitComponent>(ventilator);
            entities.GetComponent<ApcPowerReceiverComponent>(ventilator).Powered = true;
            var ventCylinder = entities.SpawnAtPosition("OxygenTankFilled", where);
            Assert.That(slots.TryInsert(ventilator, "oxygenTank", ventCylinder, null), Is.True);
            system.ToggleLine((ventilator, vent), doctor);
            Assert.That(interaction.InteractUsing(doctor, vent.Line.Value, patient, where), Is.True);
            Assert.That(vent.Patient, Is.EqualTo(patient));
            var moles = gas.Air.TotalMoles;
            var injury = new DamageSpecifier();
            injury.DamageDict["Asphyxiation"] = 20;
            entities.System<DamageableSystem>().TryChangeDamage(patient, injury, true, false);
            var damage = entities.GetComponent<DamageableComponent>(patient);
            system.Service((device, pump), patient, true);
            system.Service((ventilator, vent), patient, true);
            Assert.That(damage.Damage.DamageDict["Asphyxiation"].Float(), Is.EqualTo(19f));
            Assert.That(gas.Air.TotalMoles, Is.EqualTo(moles));
            system.Disconnect((ventilator, vent));
            Assert.That(support.Supported, Is.EqualTo(LimbOrganMask.Heart | LimbOrganMask.Lungs));
            var respirator = entities.GetComponent<RespiratorComponent>(patient);
            var room = new InhaleLocationEvent(null, respirator);
            entities.EventBus.RaiseLocalEvent(patient, ref room);
            Assert.That(room.ExternallyVentilated, Is.False);
            Assert.That(room.Gas, Is.Null);
            Assert.That(port.TryTakeOrgan(patient, LimbOrgan.Heart, new SurgeryResult(), null), Is.True);
            Assert.That(port.TryTakeOrgan(patient, LimbOrgan.Lungs, new SurgeryResult(), null), Is.True);
            var mobs = entities.System<MobStateSystem>();
            Assert.That(mobs.IsDead(patient), Is.False);
            entities.System<RespiratorSystem>().UpdateSaturation(patient, -respirator.Saturation, respirator);
            system.Service((device, pump), patient, true);
            Assert.That(respirator.Saturation, Is.EqualTo(2f));
            Assert.That(gas.Air.TotalMoles, Is.LessThan(moles));
            Assert.That(damage.Damage.DamageDict["Asphyxiation"].Float(), Is.EqualTo(18f));
            entities.System<GasTankSystem>().RemoveAir((cylinder, gas), gas.Air.TotalMoles);
            system.Service((device, pump), patient, true);
            Assert.That(support.Supported, Is.EqualTo(LimbOrganMask.Heart));
            Assert.That(pump.Patient, Is.EqualTo(patient));
            Assert.That(mobs.IsDead(patient), Is.False);
            system.Disconnect((device, pump));
            Assert.That(mobs.IsDead(patient), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman", "EmergencyOxygenTankFilled", "EmergencyNitrogenTankFilled")]
    [TestCase("MobVox", "EmergencyNitrogenTankFilled", "EmergencyOxygenTankFilled")]
    public async Task PocketVentilatorUsesMatchingTankAndSmallCell(string species, string right, string wrong)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var patient = entities.SpawnAtPosition(species, where);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var device = entities.SpawnAtPosition("SurgeryPortableVentilatorEmpty", where);
            var unit = entities.GetComponent<SurgerySupportUnitComponent>(device);
            var system = entities.System<SurgerySupportSystem>();
            var slots = entities.System<ItemSlotsSystem>();
            var cells = entities.System<PowerCellSystem>();
            var appearance = entities.System<SharedAppearanceSystem>();
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(doctor, device), Is.True);
            Assert.That(cells.HasBattery(device), Is.False);
            Assert.That(slots.TryInsert(device, "cell_slot", entities.SpawnAtPosition("PowerCellMedium", where), null), Is.False);
            Assert.That(slots.TryInsert(device, "cell_slot", entities.SpawnAtPosition("PowerCellSmall", where), null), Is.True);
            Assert.That(cells.GetRemainingUses(device, unit.CellPerSecond), Is.EqualTo(160));
            Assert.That(slots.TryInsert(device, "oxygenTank", entities.SpawnAtPosition("OxygenTankFilled", where), null), Is.False);
            Assert.That(slots.TryInsert(device, "oxygenTank", entities.SpawnAtPosition("ExtendedEmergencyOxygenTankFilled", where), null), Is.False);
            system.ToggleLine((device, unit), doctor);
            Assert.That(unit.Line, Is.Null);
            Assert.That(slots.TryInsert(device, "oxygenTank", entities.SpawnAtPosition(wrong, where), null), Is.True);
            Assert.That(entities.System<SharedInteractionSystem>().UseInHandInteraction(doctor, device), Is.True);
            Assert.That(unit.Line, Is.Not.Null);
            var mask = unit.Line.Value;
            var line = entities.GetComponent<SurgerySupportLineComponent>(mask);
            Assert.That(system.AttachLine((mask, line), doctor, patient), Is.False);
            Assert.That(unit.Patient, Is.Null);
            Assert.That(slots.TryEject(device, "oxygenTank", null, out _), Is.True);
            var tank = entities.SpawnAtPosition(right, where);
            Assert.That(slots.TryInsert(device, "oxygenTank", tank, null), Is.True);
            Assert.That(system.AttachLine((mask, line), doctor, patient), Is.True);
            var gas = entities.GetComponent<GasTankComponent>(tank);
            var initial = gas.Air.TotalMoles;
            var respirator = entities.GetComponent<RespiratorComponent>(patient);
            var breathing = entities.System<RespiratorSystem>();
            breathing.UpdateSaturation(patient, -respirator.Saturation, respirator);
            Assert.That(breathing.CanMetabolizeInhaledAir(patient), Is.True);
            breathing.Inhale(patient);
            Assert.That(respirator.Saturation, Is.Zero);
            Assert.That(appearance.TryGetData<string>(device, SurgerySupportVisuals.Display, out var display), Is.True);
            Assert.That(display, Is.EqualTo("Running"));
            var damage = entities.GetComponent<DamageableComponent>(patient);
            var injury = new DamageSpecifier();
            injury.DamageDict["Asphyxiation"] = 20;
            entities.System<DamageableSystem>().TryChangeDamage(patient, injury, true, false);
            system.Service((device, unit), patient, false);
            Assert.That(gas.Air.TotalMoles, Is.EqualTo(initial));
            system.Service((device, unit), patient, true);
            Assert.That(respirator.Saturation, Is.Positive);
            Assert.That(damage.Damage.DamageDict["Asphyxiation"].Float(), Is.EqualTo(19f));
            Assert.That(initial - gas.Air.TotalMoles, Is.EqualTo(0.0015f).Within(0.00001f));
            for (var i = 1; i < 159; i++)
                system.Service((device, unit), patient, true);
            Assert.That(unit.Patient, Is.EqualTo(patient));
            Assert.That(cells.GetRemainingUses(device, unit.CellPerSecond), Is.EqualTo(1));
            Assert.That(appearance.TryGetData<int>(device, SurgerySupportVisuals.Reserve, out var level), Is.True);
            Assert.That(level, Is.EqualTo(1));
            system.Service((device, unit), patient, true);
            Assert.That(unit.Patient, Is.Null);
            Assert.That(cells.GetRemainingUses(device, unit.CellPerSecond), Is.Zero);
            Assert.That(gas.Air.TotalMoles, Is.Positive);
            Assert.That(appearance.TryGetData<string>(device, SurgerySupportVisuals.Display, out display), Is.True);
            Assert.That(display, Is.EqualTo("Off"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PocketDefibrillatorDeliversLastShock()
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var patient = entities.SpawnAtPosition("MobHuman", where);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var device = entities.SpawnAtPosition("SurgeryPocketDefibrillator", where);
            var other = entities.SpawnAtPosition("Beaker", where);
            var cells = entities.System<PowerCellSystem>();
            var hands = entities.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(doctor, device), Is.True);
            Assert.That(hands.TryPickupAnyHand(doctor, other), Is.True);
            var damage = entities.GetComponent<DamageableComponent>(patient);
            var injury = new DamageSpecifier();
            injury.DamageDict["Asphyxiation"] = 60;
            entities.System<DamageableSystem>().TryChangeDamage(patient, injury, true, false);
            Assert.That(entities.System<ItemToggleSystem>().TryActivate(device, doctor), Is.True);
            var defib = entities.System<SharedDefibrillatorSystem>();
            Assert.That(defib.CanZap(device, patient, doctor), Is.True);
            defib.Zap(device, patient, doctor);
            Assert.That(damage.Damage.DamageDict["Asphyxiation"].Float(), Is.EqualTo(20f));
            Assert.That(cells.HasActivatableCharge(device), Is.False);
            Assert.That(defib.CanZap(device, patient, doctor), Is.False);
            var printed = entities.SpawnAtPosition("SurgeryPocketDefibrillatorEmpty", where);
            Assert.That(cells.HasBattery(printed), Is.False);
            Assert.That(entities.System<ItemSlotsSystem>().TryInsert(printed, "cell_slot",
                entities.SpawnAtPosition("PowerCellMedium", where), null), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("SurgerySupportHeart")]
    [TestCase("SurgerySupportKidneys")]
    [TestCase("SurgerySupportLungs")]
    public async Task StationaryDisplayTracksFloorPower(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        var entities = server.EntMan;
        EntityUid machine = default;
        EntityUid apc = default;
        await server.WaitAssertion(() =>
        {
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var wire = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, wire, map.Tile.Tile);
            machine = entities.SpawnAtPosition(prototype, where);
            apc = entities.SpawnAtPosition("APCBasic", wire);
            entities.SpawnAtPosition("CableApcExtension", wire);
            entities.SpawnAtPosition("CableApcExtension", where);
        });
        server.RunTicks(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<ApcPowerReceiverComponent>(machine).Powered, Is.True);
            Assert.That(entities.System<SharedAppearanceSystem>().TryGetData<string>(machine,
                SurgerySupportVisuals.Display, out var state), Is.True);
            Assert.That(state, Is.EqualTo("Idle"));
            entities.DeleteEntity(apc);
        });
        server.RunTicks(15);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<ApcPowerReceiverComponent>(machine).Powered, Is.False);
            Assert.That(entities.System<SharedAppearanceSystem>().TryGetData<string>(machine,
                SurgerySupportVisuals.Display, out var state), Is.True);
            Assert.That(state, Is.EqualTo("Off"));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman", "OxygenTankFilled", "NitrogenTankFilled")]
    [TestCase("MobVox", "NitrogenTankFilled", "OxygenTankFilled")]
    public async Task StationaryVentilatorChecksGasAndStopsOnEjection(string species, string right, string wrong)
    {
        await using var pair = await PoolManager.GetServerClient();
        var map = await pair.CreateTestMap();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var where = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var patient = entities.SpawnAtPosition(species, where);
            var doctor = entities.SpawnAtPosition("MobHuman", where);
            var device = entities.SpawnAtPosition("SurgerySupportLungs", where);
            var unit = entities.GetComponent<SurgerySupportUnitComponent>(device);
            var system = entities.System<SurgerySupportSystem>();
            var slots = entities.System<ItemSlotsSystem>();
            entities.GetComponent<ApcPowerReceiverComponent>(device).Powered = true;
            var cylinder = entities.SpawnAtPosition(wrong, where);
            Assert.That(slots.TryInsert(device, "oxygenTank", cylinder, null), Is.True);
            system.ToggleLine((device, unit), doctor);
            var mask = unit.Line.Value;
            var line = entities.GetComponent<SurgerySupportLineComponent>(mask);
            Assert.That(system.AttachLine((mask, line), doctor, patient), Is.False);
            Assert.That(slots.TryEject(device, "oxygenTank", null, out _), Is.True);
            var supply = entities.SpawnAtPosition(right, where);
            Assert.That(slots.TryInsert(device, "oxygenTank", supply, null), Is.True);
            Assert.That(system.AttachLine((mask, line), doctor, patient), Is.True);
            var personal = entities.SpawnAtPosition(right, where);
            var personalGas = entities.GetComponent<GasTankComponent>(personal);
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(patient, personal), Is.True);
            Assert.That(entities.System<GasTankSystem>().ConnectToInternals((personal, personalGas), patient), Is.True);
            var stock = personalGas.Air.TotalMoles;
            var respirator = entities.GetComponent<RespiratorComponent>(patient);
            var inhale = new InhaleLocationEvent(null, respirator);
            entities.EventBus.RaiseLocalEvent(patient, ref inhale);
            Assert.That(inhale.ExternallyVentilated, Is.True);
            Assert.That(inhale.Gas, Is.SameAs(entities.GetComponent<GasTankComponent>(supply).Air));
            entities.System<RespiratorSystem>().Inhale(patient);
            Assert.That(personalGas.Air.TotalMoles, Is.EqualTo(stock));
            Assert.That(slots.TryEject(device, "oxygenTank", null, out _), Is.True);
            Assert.That(unit.Patient, Is.Null);
            Assert.That(entities.HasComponent<SurgerySupportComponent>(patient), Is.False);
            Assert.That(entities.HasComponent<SurgerySupportHoseComponent>(device), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
