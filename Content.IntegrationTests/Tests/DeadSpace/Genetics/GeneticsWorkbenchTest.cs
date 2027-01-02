// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Content.Client.DeadSpace.Genetics;
using Content.Client.Overlays;
using Content.Server.Power.Components;
using Content.Server.DeadSpace.OrganPrinter;
using Content.Server.Materials;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DeadSpace.OrganPrinter;
using Content.Server.DeadSpace.Changeling;
using Content.Server.DeadSpace.Genetics;
using Content.Server.DeadSpace.Surgery;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Ghost;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mind;
using Content.Server.NPC.Systems;
using Content.Server.Polymorph.Components;
using Content.Server.Weapons.Melee;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Changeling.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Events;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.DoAfter;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Emag.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics.Components;
using Content.Shared.Ghost;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Mind;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.RatKing;
using Content.Shared.Roles;
using Content.Shared.Screech;
using Content.Shared.Sprite;
using Content.Shared.Tag;
using Content.Shared.Flash.Components;
using Robust.Shared.Enums;
using Robust.Server.GameObjects;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticsWorkbenchTest
{
    private static readonly ProtoId<TagPrototype> InstantDoAfters = "InstantDoAfters";
    private static readonly ProtoId<GeneticTraitPrototype> Myofibril = "GeneticsMyofibril";

    [TestCase(true)]
    [TestCase(false)]
    public async Task LockedChamberReleasesItsPatientOnDamage(bool destroyed)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var chamber = em.SpawnAtPosition("GeneticsWorkbench", map.GridCoords);
            var patient = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var containers = em.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(chamber, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot), Is.True);
            em.GetComponent<GeneticsChamberComponent>(chamber).Locked = true;
            var movement = new Content.Shared.Movement.Events.ContainerRelayMovementEntityEvent(patient);
            em.EventBus.RaiseLocalEvent(chamber, ref movement);
            Assert.That(slot.Contains(patient), Is.True);
            if (destroyed)
                em.EventBus.RaiseLocalEvent(chamber, new Content.Shared.Destructible.DestructionEventArgs());
            else
                em.EventBus.RaiseLocalEvent(chamber, new Content.Shared.Destructible.BreakageEventArgs());
            Assert.That(slot.Contains(patient), Is.False);
            em.DeleteEntity(chamber);
            Assert.That(em.EntityExists(patient), Is.True);
            Assert.That(em.GetComponent<TransformComponent>(patient).MapID, Is.EqualTo(map.MapCoords.MapId));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MutagenAccumulatesInMonkeyAndPreservesMindAtOneHundred()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var mind = EntityUid.Invalid;
        var monkey = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            monkey = em.SpawnAtPosition("MobMonkey", map.GridCoords);
            var minds = em.System<MindSystem>();
            mind = minds.CreateMind(null, "primate").Owner;
            minds.TransferTo(mind, monkey);
            var solutions = em.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetInjectableSolution(monkey, out var stream, out _), Is.True);
            Assert.That(solutions.TryAddReagent(stream.Value, "UnstableMutagen", 50), Is.True);
            solutions.RemoveReagent(stream.Value, "UnstableMutagen", 5);
            Assert.That(solutions.TryAddReagent(stream.Value, "UnstableMutagen", 49), Is.True);
            Assert.That(em.GetComponent<GeneticPrimateComponent>(monkey).Dose.Int(), Is.EqualTo(99));
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(mind).OwnedEntity, Is.EqualTo(monkey));
            var solutions = em.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetInjectableSolution(monkey, out var stream, out _), Is.True);
            Assert.That(solutions.TryAddReagent(stream.Value, "UnstableMutagen", 1), Is.True);
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            var body = em.GetComponent<MindComponent>(mind).OwnedEntity.Value;
            Assert.That(em.GetComponent<MetaDataComponent>(body).EntityPrototype.ID, Is.EqualTo("MobHuman"));
            Assert.That(em.EntityExists(monkey), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NativeLimbsReturnAndLastHeadIsVital()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var body = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var genome = em.EnsureComponent<GenomeComponent>(body);
            var system = em.System<GeneticsSystem>();
            var appearance = em.GetComponent<HumanoidAppearanceComponent>(body);
            system.ApplyAnatomy(body, genome, new GenomeAnatomy(4, 4, 3));
            system.ApplyAnatomy(body, genome, new GenomeAnatomy(0, 0, 1));
            Assert.That(appearance.PermanentlyHidden, Does.Contain(HumanoidVisualLayers.RArm));
            Assert.That(appearance.PermanentlyHidden, Does.Contain(HumanoidVisualLayers.LFoot));
            system.ApplyAnatomy(body, genome, new GenomeAnatomy(2, 2, 1));
            Assert.That(appearance.PermanentlyHidden, Does.Not.Contain(HumanoidVisualLayers.RArm));
            Assert.That(appearance.PermanentlyHidden, Does.Not.Contain(HumanoidVisualLayers.LFoot));
            Assert.That(genome.SuspendedParts, Is.Empty);
            Assert.That(em.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsAlive(body), Is.True);
            system.ApplyAnatomy(body, genome, new GenomeAnatomy(2, 2, 0));
            Assert.That(em.System<Content.Shared.Mobs.Systems.MobStateSystem>().IsDead(body), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SyndicatIsNotAFormOrARecipientEvenWithAnOldDose()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var genetics = entities.System<GeneticsSystem>();
            var syndicat = entities.SpawnAtPosition("MobCatSyndy", map.GridCoords);
            var cat = entities.SpawnAtPosition("MobCatSpace", map.GridCoords);
            var scientist = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var human = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var syringe = entities.SpawnAtPosition("GeneticsFormSyringe", map.GridCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, syringe), Is.True);
            Assert.That(genetics.AnimalForm(syndicat), Is.Null);
            Assert.That(genetics.AnimalForm(cat)?.ID, Is.EqualTo("MobCatSpace"));
            var forms = server.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<GeneticFormPrototype>();
            Assert.That(forms.Any(form => form.Animal.Id == "MobCatSyndy"), Is.False);
            var dose = entities.GetComponent<GeneticDoseComponent>(syringe);
            dose.Form = ("MobHuman", "Human");
            Assert.That(Inject(syndicat), Is.False);
            dose.Form = ("MobCatSyndy", null);
            Assert.That(Inject(human), Is.False);
            Assert.That(dose.Used, Is.False);

            bool Inject(EntityUid target)
            {
                var ev = new AfterInteractEvent(scientist, syringe, target, new EntityCoordinates(target, Vector2.Zero), canReach: true);
                entities.EventBus.RaiseLocalEvent(syringe, ev);
                return ev.Handled;
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SharpEyeRecognizesWeaponsAndKeepsNativeScopes()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var adaptations = entities.System<GeneticAdaptationSystem>();
            var scope = adaptations.GetSharpEyeScope<Content.Server.Movement.Components.EyeCursorOffsetComponent>();
            Assert.That(scope?.MaxOffset, Is.EqualTo(7f));
            var pistol = entities.SpawnAtPosition("WeaponPistolMk58", map.GridCoords);
            var laser = entities.SpawnAtPosition("WeaponLaserSvalinn", map.GridCoords);
            var sniper = entities.SpawnAtPosition("WeaponSniperHristov", map.GridCoords);
            var waterPistol = entities.SpawnAtPosition("WeaponWaterPistol", map.GridCoords);
            var toy = entities.SpawnAtPosition("WeaponRifleFoam", map.GridCoords);
            var syringeLauncher = entities.SpawnAtPosition("LauncherSyringe", map.GridCoords);
            var tesla = entities.SpawnAtPosition("WeaponTeslaGun", map.GridCoords);
            var disabler = entities.SpawnAtPosition("WeaponDisabler", map.GridCoords);

            Assert.That(adaptations.CanUseSharpEye(pistol), Is.True);
            Assert.That(adaptations.CanUseSharpEye(laser), Is.True);
            Assert.That(adaptations.CanUseSharpEye(sniper), Is.False);
            Assert.That(adaptations.CanUseSharpEye(waterPistol), Is.False);
            Assert.That(adaptations.CanUseSharpEye(toy), Is.False);
            Assert.That(adaptations.CanUseSharpEye(syringeLauncher), Is.False);
            Assert.That(adaptations.CanUseSharpEye(tesla), Is.False);
            Assert.That(adaptations.CanUseSharpEye(disabler), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PrintedTailCanBeAdaptedOnlyOnceForTheSamePatient()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            var machine = entities.SpawnAtPosition("GeneticIncubator", map.GridCoords);
            entities.RemoveComponent<ApcPowerReceiverComponent>(machine);
            Assert.That(server.System<SharedTransformSystem>().AnchorEntity(machine), Is.True);
            server.System<DeviceLinkSystem>().LinkDefaults(null, console, machine);
            var patient = entities.SpawnAtPosition("MobVulpkanin", map.GridCoords);
            var containers = server.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot!), Is.True);
            var hands = server.System<SharedHandsSystem>();
            var scientist = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(hands.TryPickup(scientist, entities.SpawnAtPosition("ResearchIDCard", map.GridCoords)), Is.True);
            var materials = server.System<MaterialStorageSystem>();
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", 4), Is.True);
            var tail = entities.SpawnAtPosition("SurgeryAppendageTailVulp", map.GridCoords);
            var grafts = server.System<SurgeryGraftSystem>();
            grafts.MarkPrinted(tail, "Vulpkanin");
            Assert.That(hands.TryPickupAnyHand(scientist, tail), Is.True);
            for (var i = 0; i < 2; i++)
            {
                var use = new InteractUsingEvent(scientist, tail, console, new EntityCoordinates(console, Vector2.Zero));
                entities.EventBus.RaiseLocalEvent(console, use);
                Assert.That(use.Handled, Is.True);
                Assert.That(grafts.Adapted(patient, tail), Is.True);
                Assert.That(grafts.Adapted(scientist, tail), Is.False);
                Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(2));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OrganPrinterKeepsItsOwnInterfaceAndBiomassSeparateFromTheIncubator()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            var printer = Spawn("OrganPrinter");
            var console = Spawn("GeneticsConsole");
            var user = Spawn("MobHuman");
            var system = server.System<OrganPrinterSystem>();
            var ui = entities.System<UserInterfaceSystem>();
            var materials = server.System<MaterialStorageSystem>();
            var transform = server.System<SharedTransformSystem>();
            entities.RemoveComponent<ApcPowerReceiverComponent>(printer);
            transform.AnchorEntity(printer);

            Assert.That(entities.HasComponent<GeneticsIncubatorLinkComponent>(printer), Is.False);
            Assert.That(ui.TryOpenUi(printer, OrganPrinterUiKey.Key, user), Is.True);
            Assert.That(materials.TryChangeMaterialAmount(printer, "Biomass", 10), Is.True);
            Assert.That(system.Reserve(console, 7, null), Is.EqualTo("genetics-incubator-missing"));
            Assert.That(materials.GetMaterialAmount(printer, "Biomass"), Is.EqualTo(10));

            OrganPrinterUpdateState State()
            {
                Assert.That(ui.TryGetUiState<OrganPrinterUpdateState>(printer, OrganPrinterUiKey.Key, out var state), Is.True);
                return state;
            }
            Assert.That(State().Products.Any(entry => entry.Product.Id == "OrganHumanHeart"), Is.True);
            Assert.That(State().Products.Any(entry => entry.Product.Id.StartsWith("SurgeryAppendageTail")), Is.False);
            void Print(EntityUid target, string id, OrganSpeciesGroup group)
            {
                var message = new OrganPrinterPrintMessage(id, group) { Actor = user, UiKey = OrganPrinterUiKey.Key };
                entities.EventBus.RaiseLocalEvent(target, message);
            }

            Print(printer, "SurgeryAppendageTailVulp", OrganSpeciesGroup.Canine);
            Assert.That(State().Printing, Is.False);
            Print(printer, "OrganHumanHeart", OrganSpeciesGroup.Humanoid);
            Assert.That(State().Printing, Is.True);
            Assert.That(State().Biomass, Is.EqualTo(4));
            var cycle = entities.GetComponent<OrganPrinterComponent>(printer);
            cycle.PrintEndTime = TimeSpan.Zero;
            system.Update(0f);
            Assert.That(State().Printing, Is.False);
            var results = entities.EntityQueryEnumerator<MetaDataComponent>();
            var found = false;
            while (results.MoveNext(out var uid, out var meta))
            {
                if (meta.EntityPrototype?.ID == "OrganHumanHeart" && transform.GetMapCoordinates(uid).MapId == map.MapId &&
                    server.System<SurgeryGraftSystem>().TryOrigin(uid, out var origin, out _, out _) && origin == "Human")
                    found = true;
            }
            Assert.That(found, Is.True);
            var eject = new OrganPrinterEjectMessage { Actor = user, UiKey = OrganPrinterUiKey.Key };
            entities.EventBus.RaiseLocalEvent(printer, eject);
            Assert.That(State().Biomass, Is.Zero);

            var incubator = Spawn("GeneticIncubator");
            entities.RemoveComponent<ApcPowerReceiverComponent>(incubator);
            transform.AnchorEntity(incubator);
            Assert.That(ui.HasUi(incubator, OrganPrinterUiKey.Key), Is.False);
            Assert.That(materials.TryChangeMaterialAmount(incubator, "Biomass", 10), Is.True);
            Print(incubator, "OrganHumanHeart", OrganSpeciesGroup.Humanoid);
            Assert.That(materials.GetMaterialAmount(incubator, "Biomass"), Is.EqualTo(10));
            Assert.That(system.Reserve(console, 7, null), Is.Null);
            Assert.That(materials.GetMaterialAmount(incubator, "Biomass"), Is.EqualTo(3));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("OrganHumanHeart", OrganSpeciesGroup.Humanoid, "Human", 6, 6)]
    [TestCase("OrganAnimalHeart", OrganSpeciesGroup.Canine, "Vulpkanin", 6, 6)]
    [TestCase("LeftArmHuman", OrganSpeciesGroup.Humanoid, "Human", 8, 20)]
    [TestCase("RightFootHuman", OrganSpeciesGroup.Humanoid, "Human", 5, 12)]
    [TestCase("SurgeryAppendageTailLizard", OrganSpeciesGroup.Reptilian, "Reptilian", 5, 12)]
    [TestCase("SurgeryAppendageTailKobolt", OrganSpeciesGroup.Kobolt, "Kobolt", 5, 12)]
    [TestCase("SurgeryAppendageTailVulp", OrganSpeciesGroup.Canine, "Vulpkanin", 5, 12)]
    [TestCase("SurgeryAppendageTailFelinid", OrganSpeciesGroup.Felinid, "Felinid", 5, 12)]
    [TestCase("SurgeryAppendageTailTajaran", OrganSpeciesGroup.Feline, "Tajaran", 5, 12)]
    [TestCase("SurgeryAppendageTailVox", OrganSpeciesGroup.Vox, "Vox", 5, 12)]
    [TestCase("SurgeryAppendageTailShark", OrganSpeciesGroup.Shark, "Shark", 5, 12)]
    [TestCase("SurgeryAppendageTailArkan", OrganSpeciesGroup.Demon, "Demon", 5, 12)]
    [TestCase("SurgeryAppendageTailXeno", OrganSpeciesGroup.Xenomorph, "Xenomorph", 5, 12)]
    public async Task ConsoleOrdersOnlyFromItsLinkedIncubator(string product, OrganSpeciesGroup group,
        string species, int cost, int duration)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var console = entities.SpawnAtPosition("GeneticsConsole", map.GridCoords);
            var machine = entities.SpawnAtPosition("GeneticIncubator", map.GridCoords);
            var other = entities.SpawnAtPosition("GeneticIncubator", map.GridCoords);
            var transform = server.System<SharedTransformSystem>();
            foreach (var id in new[] { console, machine, other })
            {
                entities.RemoveComponent<ApcPowerReceiverComponent>(id);
                transform.AnchorEntity(id);
            }
            Assert.That(entities.HasComponent<Content.Shared.UserInterface.ActivatableUIComponent>(machine), Is.False);
            var scientist = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var card = entities.SpawnAtPosition("ResearchIDCard", map.GridCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, card), Is.True);
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(console, GeneticsUiKey.Laboratory, scientist), Is.True);
            var materials = server.System<MaterialStorageSystem>();
            var printer = entities.GetComponent<OrganPrinterComponent>(machine);
            var devices = server.System<DeviceLinkSystem>();
            Assert.That(materials.TryChangeMaterialAmount(other, "Biomass", 90), Is.True);
            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(console, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Order(GeneticsAction action, GeneticsTissue? tissue = null, int? revision = null)
            {
                entities.EventBus.RaiseLocalEvent(console, new GeneticsMessage(revision ?? State().Revision, action,
                    tissue: tissue) { Actor = scientist, UiKey = GeneticsUiKey.Laboratory });
            }

            var request = new GeneticsTissue(product, group);
            Order(GeneticsAction.GrowTissue, request);
            Assert.That(State().Incubator, Is.Null);
            devices.LinkDefaults(null, console, machine);
            Assert.That(State().Incubator!.Value.Catalogue, Is.EqualTo("GeneticIncubator"));
            Assert.That(State().Patient, Is.Null);
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", cost - 1), Is.True);
            Order(GeneticsAction.GrowTissue, request);
            Assert.That(printer.PrintingProduct, Is.Null);
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", 21), Is.True);
            Order(GeneticsAction.GrowTissue, new GeneticsTissue("OrganHumanBrain", OrganSpeciesGroup.Humanoid));
            Order(GeneticsAction.GrowTissue, new GeneticsTissue("OrganHumanHeart", OrganSpeciesGroup.Canine));
            Order(GeneticsAction.GrowTissue, new GeneticsTissue("SurgeryAppendageTailVulp", OrganSpeciesGroup.Humanoid));
            Order(GeneticsAction.GrowTissue, new GeneticsTissue("SurgeryAppendageTail", group));
            Assert.That(printer.PrintingProduct, Is.Null);
            transform.Unanchor(machine);
            Order(GeneticsAction.GrowTissue, request);
            Order(GeneticsAction.EjectBiomass);
            Assert.That(printer.PrintingProduct, Is.Null);
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(cost + 20));
            Assert.That(transform.AnchorEntity(machine), Is.True);
            var revision = State().Revision;
            Order(GeneticsAction.GrowTissue, request);
            Assert.That(State().Incubator!.Value.Product, Is.EqualTo(product));
            Assert.That(State().Incubator!.Value.Seconds, Is.EqualTo(duration));
            Assert.That(State().Incubator!.Value.Duration, Is.EqualTo(TimeSpan.FromSeconds(duration)));
            Assert.That(State().Incubator!.Value.EndsAt, Is.EqualTo(printer.PrintEndTime));
            Order(GeneticsAction.GrowTissue, request);
            Order(GeneticsAction.EjectBiomass);
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(20));
            printer.PrintEndTime = TimeSpan.Zero;
            server.System<OrganPrinterSystem>().Update(0f);
            Assert.That(State().Incubator!.Value.Busy, Is.False);
            Order(GeneticsAction.GrowTissue, request, revision);
            Assert.That(printer.PrintingProduct, Is.Null);
            var items = entities.EntityQueryEnumerator<MetaDataComponent>();
            var found = 0;
            while (items.MoveNext(out var uid, out var meta))
            {
                if (meta.EntityPrototype?.ID != product || transform.GetMapCoordinates(uid).MapId != map.MapId ||
                    !server.System<SurgeryGraftSystem>().TryOrigin(uid, out var origin, out _, out _))
                    continue;
                Assert.That(origin, Is.EqualTo(species));
                if (product.StartsWith("SurgeryAppendageTail", StringComparison.Ordinal))
                {
                    var tail = entities.GetComponent<SurgeryAppendageComponent>(uid);
                    Assert.That(tail.Appendage, Is.EqualTo("Tail"));
                    Assert.That(tail.Markings, Is.Not.Empty);
                    var surgery = server.ResolveDependency<IPrototypeManager>().Index<SurgeryAppendagePrototype>(tail.Appendage);
                    Assert.That(surgery.Items[species].Id, Is.EqualTo(product));
                }
                found++;
            }
            Assert.That(found, Is.EqualTo(1));
            if (product == "OrganHumanHeart")
            {
                entities.EnsureComponent<GeneticCatalystComponent>(machine);
                Order(GeneticsAction.GrowTissue, request);
                var accelerated = State().Incubator!.Value;
                Assert.That(accelerated.Duration, Is.EqualTo(TimeSpan.FromSeconds(4.5)));
                Assert.That(accelerated.Catalyst, Is.False);
                Assert.That(accelerated.Seconds, Is.EqualTo(5));
                printer.PrintEndTime = TimeSpan.Zero;
                server.System<OrganPrinterSystem>().Update(0f);
            }
            Order(GeneticsAction.EjectBiomass);
            Assert.That(State().Incubator!.Value.Biomass, Is.Zero);
            Assert.That(materials.GetMaterialAmount(other, "Biomass"), Is.EqualTo(90));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public async Task AbsorbedPersonalityReturnsThroughANewBrainUnlessReleased(bool larva, bool leaveDuringGrowth, bool dead)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            var lab = entities.GetComponent<GeneticsWorkbenchComponent>(console);
            var scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var card = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, card), Is.True);
            var host = entities.Spawn("MobLing", map.MapCoords);
            var minds = entities.System<MindSystem>();
            var captor = minds.CreateMind(null, "ling");
            minds.TransferTo(captor, host);
            var genome = entities.EnsureComponent<ChangelingGenomeComponent>(captor);
            genome.Primary = ChangelingForm.Hunger;
            genome.Forms.Add(ChangelingForm.Hunger);
            var voices = entities.System<AbsorbedVoiceSystem>();

            Entity<MindComponent> Swallow(string name)
            {
                var meal = entities.Spawn("MobHuman", map.MapCoords);
                var mind = minds.CreateMind(null, name);
                minds.TransferTo(mind, meal);
                entities.System<MobStateSystem>().ChangeMobState(meal, MobState.Dead);
                voices.Remember(captor, genome, meal);
                entities.DeleteEntity(meal);
                return mind;
            }

            var first = Swallow("first");
            var second = Swallow("second");
            var third = Swallow("third");
            if (larva)
            {
                host = entities.SpawnAtPosition("MobChangelingWorm", map.GridCoords);
                minds.TransferTo(captor, host);
            }

            if (dead)
            {
                entities.EnsureComponent<GenomeComponent>(host).SequenceLayoutSeed = Guid.Empty;
                entities.System<MobStateSystem>().ChangeMobState(host, MobState.Dead);
            }

            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(host, slot!), Is.True);
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(console, GeneticsUiKey.Laboratory, scientist), Is.True);

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(console, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            var genetics = entities.System<GeneticsSystem>();
            var layout = genetics.GetSequenceLayout(host);
            var address = Enumerable.Range(0, layout.Length).Single(i =>
                layout[i].Trait?.Morphogenic == true && State().Segments[i].StartsWith("82"));
            Assert.That(State().VoiceAddress, Is.EqualTo(address));

            void Send(GeneticsAction action, int number = 0)
            {
                var extract = action == GeneticsAction.ExtractVoice;
                entities.EventBus.RaiseLocalEvent(console, new GeneticsMessage(State().Revision, action,
                    dose: number, segment: address, digit: 0, reverse: extract, resonance: extract,
                    pulseRequest: Guid.NewGuid())
                {
                    Actor = scientist,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }

            lab.ResonanceCharges = 1;
            Send(GeneticsAction.ExtractVoice, 1);
            Assert.That(lab.BufferedVoice, Is.Null);
            Assert.That(lab.ResonanceCharges, Is.EqualTo(1));
            Send(GeneticsAction.PulseSegment);
            Assert.That(State().Voices, Is.Not.Null, State().Status.Id);
            Assert.That(State().Voices!.Value.Numbers, Is.EqualTo(new[] { 1, 2, 3 }));
            var quit = new LeaveAbsorbedVoiceEvent { Performer = first.Comp.OwnedEntity!.Value };
            entities.EventBus.RaiseLocalEvent(quit.Performer, quit);
            Assert.That(quit.Handled, Is.True);
            Assert.That(State().Voices!.Value.Numbers, Is.EqualTo(new[] { 2, 3 }));
            Send(GeneticsAction.ExtractVoice, 1);
            Assert.That(lab.ResonanceCharges, Is.EqualTo(1));
            lab.ResonanceCharges = 0;
            Send(GeneticsAction.ExtractVoice, 2);
            Assert.That(lab.BufferedVoice, Is.Null);
            lab.ResonanceCharges = 1;
            Send(GeneticsAction.ExtractVoice, 2);
            Assert.That(lab.ResonanceCharges, Is.Zero);
            Assert.That(lab.BufferedVoice, Is.EqualTo(second.Comp.OwnedEntity));
            Assert.That(State().Voices!.Value.Address, Is.EqualTo(-1));
            Assert.That(containers.RemoveEntity(capsule, host), Is.True);
            Assert.That(State().Voices!.Value.Numbers, Is.EqualTo(new[] { 2 }));

            var machine = entities.SpawnAtPosition("GeneticIncubator", map.GridCoords);
            entities.RemoveComponent<ApcPowerReceiverComponent>(machine);
            server.System<SharedTransformSystem>().AnchorEntity(machine);
            var unused = entities.SpawnAtPosition("GeneticIncubator", map.GridCoords);
            entities.RemoveComponent<ApcPowerReceiverComponent>(unused);
            server.System<SharedTransformSystem>().AnchorEntity(unused);
            var devices = server.System<DeviceLinkSystem>();
            var send = GeneticsSystem.IncubatorSender.Id;
            var receive = GeneticsSystem.IncubatorReceiver.Id;
            Assert.That(server.System<MaterialStorageSystem>().TryChangeMaterialAmount(unused, "Biomass", 90), Is.True);
            Assert.That(State().Incubator, Is.Null);
            Send(GeneticsAction.GrowVoiceBrain);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-incubator-unlinked"));
            devices.LinkDefaults(null, console, machine);
            Assert.That(State().Incubator, Is.Not.Null);
            Assert.That(State().Incubator!.Value.Online, Is.True);
            Assert.That(lab.ChamberEntity, Is.EqualTo(capsule));
            Assert.That(devices.ToggleLink(null, console, unused, send, receive), Is.False);
            var alternative = SpawnDevices(entities, map.MapCoords);
            Assert.That(devices.ToggleLink(null, alternative.Console, machine, send, receive), Is.False);
            Assert.That(devices.ToggleLink(null, console, machine, send, receive), Is.True);
            Assert.That(State().Incubator, Is.Null);
            Assert.That(State().Voices!.Value.Numbers, Is.EqualTo(new[] { 2 }));
            devices.LinkDefaults(null, console, machine);
            Send(GeneticsAction.GrowVoiceBrain);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-incubator-short"));
            var materials = server.System<MaterialStorageSystem>();
            Assert.That(materials.TryChangeMaterialAmount(machine, "Biomass", 60), Is.True);
            server.System<SharedTransformSystem>().Unanchor(machine);
            Send(GeneticsAction.GrowVoiceBrain);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-incubator-offline"));
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(60));
            Assert.That(materials.GetMaterialAmount(unused, "Biomass"), Is.EqualTo(90));
            Assert.That(server.System<SharedTransformSystem>().AnchorEntity(machine), Is.True);
            Send(GeneticsAction.GrowVoiceBrain);
            Assert.That(State().Voices!.Value.Printing, Is.True);
            Assert.That(State().Incubator!.Value.Busy, Is.True);
            Assert.That(State().Incubator!.Value.Biomass, Is.EqualTo(30));
            Assert.That(materials.GetMaterialAmount(unused, "Biomass"), Is.EqualTo(90));
            Send(GeneticsAction.GrowVoiceBrain);
            Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(30));
            if (leaveDuringGrowth)
            {
                var leave = new LeaveAbsorbedVoiceEvent { Performer = second.Comp.OwnedEntity!.Value };
                entities.EventBus.RaiseLocalEvent(leave.Performer, leave);
                Assert.That(leave.Handled, Is.True);
                Assert.That(State().Voices, Is.Null);
                Assert.That(lab.BufferedVoice, Is.Null);
                Assert.That(entities.GetComponent<OrganPrinterComponent>(machine).PrintingProduct, Is.Null);
                Send(GeneticsAction.GrowVoiceBrain);
                Assert.That(materials.GetMaterialAmount(machine, "Biomass"), Is.EqualTo(30));
                Assert.That(entities.HasComponent<GhostComponent>(second.Comp.OwnedEntity), Is.True);
                Assert.That(entities.HasComponent<AbsorbedVoiceComponent>(third.Comp.OwnedEntity), Is.True);
                return;
            }

            entities.GetComponent<OrganPrinterComponent>(machine).PrintEndTime = TimeSpan.Zero;
            server.System<OrganPrinterSystem>().Update(0f);
            var brain = second.Comp.OwnedEntity!.Value;
            Assert.That(entities.HasComponent<BrainComponent>(brain), Is.True);
            Assert.That(State().Voices, Is.Null);
            var bodies = entities.System<SharedBodySystem>();
            var recipient = entities.Spawn("MobHuman", map.MapCoords);
            var old = bodies.GetBodyOrgans(recipient).Single(p => entities.HasComponent<BrainComponent>(p.Id));
            Assert.That(bodies.RemoveOrgan(old.Id), Is.True);
            var head = bodies.GetBodyChildrenOfType(recipient, BodyPartType.Head).Single();
            Assert.That(bodies.InsertOrgan(head.Id, brain, "brain"), Is.True);
            Assert.That(second.Comp.OwnedEntity, Is.EqualTo(recipient));
            Assert.That(entities.HasComponent<AbsorbedVoiceComponent>(third.Comp.OwnedEntity), Is.True);
            Assert.That(captor.Comp.OwnedEntity, Is.EqualTo(host));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task IsolatedChangelingGeneSurvivesReleaseAndCanFillSeveralSyringes(bool larva)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        GeneticsState beforePulse = null;
        GeneticsState learned = null;
        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            var donor = entities.Spawn("MobLing", map.MapCoords);
            var minds = entities.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, donor);
            var operatorUid = entities.Spawn("MobLing", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            entities.System<TagSystem>().AddTag(operatorUid, InstantDoAfters);
            var card = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(operatorUid, card), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(donor, slot!), Is.True);

            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(console, GeneticsUiKey.Laboratory, operatorUid), Is.True);
            var lab = entities.GetComponent<GeneticsWorkbenchComponent>(console);

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(console, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Send(GeneticsAction action, string trait = null, int buffer = 0, int segment = -1)
            {
                entities.EventBus.RaiseLocalEvent(console, new GeneticsMessage(State().Revision, action, trait,
                    buffer: buffer, transfer: GenomeTransfer.Structural, segment: segment, digit: 0, strength: 4, focus: GeneticsBeamMode.Focused)
                {
                    Actor = operatorUid,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }

            var genetics = entities.System<GeneticsSystem>();
            var layout = genetics.GetSequenceLayout(donor);
            var special = Enumerable.Range(0, layout.Length).Where(i => layout[i].Trait?.Morphogenic == true).ToArray();
            Assert.That(special.Select(i => layout[i].Trait!.ID),
                Is.EquivalentTo(TransferableSkills.Select(pair => pair[0])));
            var address = special.Single(i => State().Segments[i].StartsWith("82"));
            var skill = layout[address].Trait!.ID;
            var code = State().Segments[address];
            Assert.That(entities.GetComponent<GeneticMorphogenicSourceComponent>(mind).Trait, Is.EqualTo(skill));
            Assert.That(State().Isolated, Is.Null);
            Send(GeneticsAction.ScanGenome);
            Assert.That(lab.Records[0].Genes.Keys.Any(id => id.Id == skill), Is.False);
            Send(GeneticsAction.ScanGenome, skill, 1);
            Assert.That(lab.Records[1], Is.Null);
            Send(GeneticsAction.PulseSegment, skill, segment: special.First(i => i != address));
            Assert.That(State().Isolated, Is.Null);
            Assert.That(containers.RemoveEntity(capsule, donor), Is.True);
            var control = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(containers.Insert(control, slot!), Is.True);
            Assert.That(State().Segments[address], Is.Not.EqualTo(code));
            Send(GeneticsAction.PulseSegment, skill, segment: address);
            Assert.That(State().Segments[address], Is.Not.EqualTo(code));
            Assert.That(State().Isolated, Is.Null);
            Assert.That(containers.RemoveEntity(capsule, control), Is.True);

            var replacement = entities.SpawnAtPosition(larva ? "MobChangelingWorm" : "MobLing", map.GridCoords);
            minds.TransferTo(mind, replacement);
            Assert.That(containers.Insert(replacement, slot!), Is.True);
            Assert.That(State().Segments[address], Is.EqualTo(code));
            beforePulse = State();
            Send(GeneticsAction.PulseSegment, segment: address);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-isolated"));
            Assert.That(State().Pulse?.Locus, Is.EqualTo(skill));
            Assert.That(State().Segments[address], Is.EqualTo(code));
            learned = State();
            Assert.That(learned.Isolated, Is.EqualTo(skill));
            Send(GeneticsAction.ScanGenome, skill, 1);
            Assert.That(lab.Records[1].Isolated, Is.EqualTo(skill));
            Assert.That(containers.RemoveEntity(capsule, replacement), Is.True);
            Assert.That(State().Isolated, Is.Null);
            Send(GeneticsAction.PrintGenomeGraft, buffer: 1);
            lab.NextPrint = TimeSpan.Zero;
            Send(GeneticsAction.PrintGenomeGraft, buffer: 1);
            Assert.That(entities.EntityQuery<GeneticDoseComponent>().Count(dose =>
                dose.GenomeGraft?.Record.Isolated == skill), Is.EqualTo(2));
            Assert.That(State().Syringes, Is.EqualTo(1));
            lab.NextPrint = TimeSpan.Zero;
            Send(GeneticsAction.ExportGenome, buffer: 1);
            Assert.That(entities.EntityQuery<GenomeCassetteComponent>().Single().Record!.Isolated, Is.EqualTo(skill));
        });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            window.UpdateState(beforePulse);
            window.UpdateState(learned);
            var tabs = window.FindControl<Robust.Client.UserInterface.Controls.TabContainer>("Views");
            Assert.That(tabs.CurrentTab, Is.Zero);
            var rail = window.FindControl<Robust.Client.UserInterface.Controls.BoxContainer>("WorkspaceRail");
            Assert.That(Enumerable.Range(0, rail.ChildCount).Count(i => rail.GetChild(i).Visible), Is.EqualTo(3));
            Assert.That(rail.GetChild(3).Visible, Is.False);
            Assert.That(window.FindControl<GenomeDeckButton>("IsolateButton").Visible, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GenomeDiskBoxContainsSixBlanks()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var box = entities.SpawnAtPosition("BoxGeneticsDisks", map.GridCoords);
            Assert.That(entities.System<SharedContainerSystem>().TryGetContainer(box, "storagebase", out var disks), Is.True);
            Assert.That(disks.ContainedEntities, Has.Count.EqualTo(6));
            foreach (var disk in disks.ContainedEntities)
                Assert.That(entities.GetComponent<GenomeCassetteComponent>(disk).Record, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PrintedTrialPreservesDormantTriggerAndExpiresAfterInjection()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var (console, _) = SpawnDevices(entities, map.MapCoords);
            var lab = entities.GetComponent<GeneticsWorkbenchComponent>(console);
            lab.Syringes = 1;
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var donor = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var scientist = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var system = entities.System<GeneticsSystem>();
            const string id = "GeneticsFastTwitch";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);
            var circuit = GeneCircuit.Default with { Driver = GeneDriver.Water, Decay = 2 };
            Assert.That(system.Introduce(donor, [gene], circuits: [circuit]), Is.True);
            var message = new GeneticsMessage(0, GeneticsAction.PrintTemporary, id, dose: 5)
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            };
            Assert.That(system.ManageBank((console, lab), message, donor), Is.EqualTo("genetics-sample-ready"));
            var doses = entities.EntityQueryEnumerator<GeneticDoseComponent>();
            Assert.That(doses.MoveNext(out var syringe, out var dose), Is.True);
            Assert.That(dose.TemporaryMinutes, Is.EqualTo(5));
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, syringe), Is.True);
            var use = new AfterInteractEvent(scientist, syringe, patient,
                new EntityCoordinates(patient, Vector2.Zero), canReach: true);
            entities.EventBus.RaiseLocalEvent(syringe, use);
            Assert.That(dose.Used, Is.True);
            var genome = entities.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Circuits[id], Is.EqualTo(circuit));
            Assert.That(genome.Phenotypes.Contains(id), Is.False);
            var drink = new Content.Shared.Nutrition.IngestingEvent(patient,
                new Content.Shared.Chemistry.Components.Solution("Water", 5), false);
            entities.EventBus.RaiseLocalEvent(patient, ref drink);
            Assert.That(genome.Phenotypes.Contains(id), Is.True);
            system.TickTrials(patient, genome, genome.Temporary[id]);
            Assert.That(genome.Phenotypes.Contains(id), Is.False);
            Assert.That(genome.Active.Contains(id), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FailedMorphogenicTransferConsumesDoseAndBypassesBuffer()
    {
        Assert.That(GeneticsSystem.MorphogenicRisk(0, 0, 30), Is.EqualTo(25));
        Assert.That(GeneticsSystem.MorphogenicRisk(30, 12, 30), Is.EqualTo(37));
        Assert.That(GeneticsSystem.MorphogenicRisk(75, 12, 30), Is.EqualTo(50));
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var patient = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var scientist = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var syringe = entities.SpawnAtPosition("GeneticsInjector", map.GridCoords);
            var dose = entities.GetComponent<GeneticDoseComponent>(syringe);
            dose.Traits = ["GeneticsMorphogenicScreech"];
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, syringe), Is.True);
            entities.System<GeneticsSystem>().ApplyGeneticBuffer(patient);
            var genome = entities.GetComponent<GenomeComponent>(patient);
            server.ResolveDependency<IRobustRandom>().SetSeed(1);
            var use = new AfterInteractEvent(scientist, syringe, patient,
                new EntityCoordinates(patient, Vector2.Zero), canReach: true);
            entities.EventBus.RaiseLocalEvent(syringe, use);
            Assert.That(dose.Used, Is.True);
            Assert.That(genome.MorphogenicConversion, Is.True);
            Assert.That(genome.ConversionAt, Is.Not.Null);
            Assert.That(genome.Active.Contains("GeneticsMorphogenicScreech"), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    private static readonly string[][] TransferableSkills =
    [
        ["GeneticsMorphogenicBlade", "ActionRetractableItemArmBlade"],
        ["GeneticsMorphogenicScreech", "ActionChangelingScreech"],
        ["GeneticsMorphogenicCarapace", "ActionGeneticsCarapace"],
        ["GeneticsMorphogenicTendonThread", "ActionChangelingTendonThread"],
        ["GeneticsMorphogenicStomp", "ActionChangelingStomp"],
    ];

    [TestCaseSource(nameof(TransferableSkills))]
    public async Task IsolatedSkillWorksOnTwoHumansWithoutAForm(string trait, string ability)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var actions = entities.System<SharedActionsSystem>();
            var hands = entities.System<SharedHandsSystem>();
            var scientist = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var first = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var second = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var incompatible = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            actions.AddAction(incompatible, ability, incompatible);

            var dose = MakeDose();
            Inject(dose, incompatible);
            Assert.That(entities.GetComponent<GeneticDoseComponent>(dose).Used, Is.False);
            Assert.That(entities.GetComponent<GenomeComponent>(incompatible).Active.Contains(trait), Is.False);
            Inject(dose, first);
            Assert.That(entities.GetComponent<GeneticDoseComponent>(dose).Used, Is.True);
            CheckSkill(first);
            var next = MakeDose();
            Inject(next, first);
            Assert.That(entities.GetComponent<GeneticDoseComponent>(next).Used, Is.False);
            Inject(next, second);
            Assert.That(entities.GetComponent<GeneticDoseComponent>(next).Used, Is.True);
            CheckSkill(second);

            EntityUid MakeDose()
            {
                var syringe = entities.SpawnAtPosition("GeneticsInjector", map.GridCoords);
                entities.GetComponent<GeneticDoseComponent>(syringe).Traits = [trait];
                Assert.That(hands.TryPickupAnyHand(scientist, syringe), Is.True);
                return syringe;
            }

            void Inject(EntityUid syringe, EntityUid target)
            {
                entities.System<GeneticsSystem>().GetSequenceLayout(target);
                server.ResolveDependency<IRobustRandom>().SetSeed(0);
                var use = new AfterInteractEvent(scientist, syringe, target,
                    new EntityCoordinates(target, Vector2.Zero), canReach: true);
                entities.EventBus.RaiseLocalEvent(syringe, use);
                Assert.That(use.Handled, Is.True);
            }

            void CheckSkill(EntityUid patient)
            {
                Assert.That(entities.HasComponent<Content.Shared.DeadSpace.Changeling.ChangelingEvolutionComponent>(patient), Is.False);
                Assert.That(entities.GetComponent<GenomeComponent>(patient).Phenotypes.Contains(trait), Is.True);
                var action = actions.GetActions(patient).Single(x =>
                    entities.GetComponent<MetaDataComponent>(x.Owner).EntityPrototype?.ID == ability);
                Assert.That(entities.HasComponent<ActionRequireSatiationComponent>(action.Owner), Is.False);
                var waves = entities.EntityQuery<ScreechShockWaveComponent>().Count();
                var genome = entities.GetComponent<GenomeComponent>(patient);
                var strain = genome.Strain;
                var origin = map.GridCoords;
                var inner = EntityUid.Invalid;
                var distance = 0.7f;
                if (ability == "ActionChangelingStomp")
                {
                    origin = origin.Offset(new Vector2(patient == first ? 6f : -6f, 0f));
                    server.System<SharedTransformSystem>().SetCoordinates(patient, origin);
                    inner = entities.SpawnAtPosition("MobHuman", origin.Offset(new Vector2(0.7f, 0f)));
                    distance = 3.5f;
                }
                var nearby = entities.SpawnAtPosition("MobHuman", origin.Offset(new Vector2(distance, 0f)));
                var ev = actions.GetEvent(action.Owner);
                if (ev is EntityTargetActionEvent targeted)
                {
                    targeted.Target = patient;
                    actions.PerformAction(patient, action, targeted);
                    Assert.That(targeted.Handled, Is.False);
                    Assert.That(genome.Strain, Is.EqualTo(strain));
                    targeted.Target = nearby;
                }

                actions.PerformAction(patient, action, ev);
                var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(trait);
                Assert.That(genome.Strain, Is.EqualTo(strain + gene.AbilityStrain));
                switch (ability)
                {
                    case "ActionRetractableItemArmBlade":
                        Assert.That(hands.EnumerateHeld(patient).Select(item =>
                            entities.GetComponent<MetaDataComponent>(item).EntityPrototype?.ID), Does.Contain("ArmBlade"));
                        break;
                    case "ActionChangelingScreech":
                        Assert.That(entities.EntityQuery<ScreechShockWaveComponent>().Count(), Is.EqualTo(waves + 1));
                        break;
                    case "ActionGeneticsCarapace":
                        var shell = entities.GetComponent<ChangelingCarapaceComponent>(patient);
                        Assert.That(shell.Shield, Is.False);
                        Assert.That(shell.Visual, Is.Not.Null);
                        Assert.That(entities.GetComponent<MovementSpeedModifierComponent>(patient).WalkSpeedModifier,
                            Is.LessThan(1f));
                        break;
                    case "ActionChangelingTendonThread":
                    case "ActionChangelingStomp":
                        var statuses = entities.System<StatusEffectsSystem>();
                        Assert.That(statuses.HasStatusEffect(nearby, MovementModStatusSystem.TaserSlowdown), Is.True);
                        Assert.That(entities.GetComponent<MovementSpeedModifierComponent>(nearby).WalkSpeedModifier,
                            Is.EqualTo(ability == "ActionChangelingStomp" ? 0.48f : 0.62f).Within(0.001f));
                        if (ability == "ActionChangelingStomp")
                        {
                            Assert.That(entities.HasComponent<Content.Shared.Stunnable.StunnedComponent>(inner), Is.True);
                            Assert.That(entities.HasComponent<Content.Shared.Stunnable.StunnedComponent>(nearby), Is.False);
                            Assert.That(statuses.HasStatusEffect(inner, MovementModStatusSystem.TaserSlowdown), Is.True);
                            server.System<SharedTransformSystem>().SetCoordinates(patient, map.GridCoords);
                        }
                        break;
                    default:
                        Assert.Fail(ability);
                        break;
                }
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ConsoleRequiresItsOwnLinkedChamberAndLosesControlWhenUnlinked()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            var (otherConsole, otherCapsule) = SpawnDevices(entities, map.MapCoords);
            var subject = entities.Spawn("MobMonkey", map.MapCoords);
            var scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            var card = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, card), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(subject, slot!), Is.True);

            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(capsule, GeneticsUiKey.Laboratory, scientist), Is.False);
            Assert.That(ui.TryOpenUi(console, GeneticsUiKey.Laboratory, scientist), Is.True);
            Assert.That(ui.TryGetUiState<GeneticsState>(console, GeneticsUiKey.Laboratory, out var linked), Is.True);
            Assert.That(linked!.Patient, Is.Not.Null);

            var signal = entities.System<DeviceLinkSystem>();
            var output = GeneticsSystem.ChamberSender.Id;
            var input = GeneticsSystem.ChamberReceiver.Id;
            Assert.That(signal.ToggleLink(null, console, otherCapsule, output, input), Is.False);
            Assert.That(signal.ToggleLink(null, console, capsule, output, input), Is.True);
            Assert.That(signal.ToggleLink(null, otherConsole, capsule, output, input), Is.False);
            Assert.That(ui.TryGetUiState<GeneticsState>(console, GeneticsUiKey.Laboratory, out var disconnected), Is.True);
            Assert.That(disconnected!.Status.Id, Is.EqualTo("genetics-chamber-unlinked"));
            Assert.That(disconnected.Patient, Is.Null);

            entities.EventBus.RaiseLocalEvent(console, new GeneticsMessage(disconnected.Revision, GeneticsAction.Eject)
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
            Assert.That(((ContainerSlot) slot!).ContainedEntity, Is.EqualTo(subject));
            signal.LinkDefaults(null, console, capsule);
            Assert.That(ui.TryGetUiState<GeneticsState>(console, GeneticsUiKey.Laboratory, out var restored), Is.True);
            Assert.That(restored!.Specimen, Is.EqualTo(entities.GetNetEntity(subject)));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SlimeMorphotypeAndStructuralLociTransferIndependently()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            const string hydrogel = "GeneticsSlimeHydrogel";
            const string morphogenesis = "GeneticsSlimeMorphogenesis";
            var (lab, capsule) = SpawnDevices(entities, map.MapCoords);
            var donor = entities.Spawn("MobSlimePerson", map.MapCoords);
            var monkey = entities.Spawn("MobMonkey", map.MapCoords);
            var scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            var access = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            foreach (var id in new[] { "MobIPC", "MobSuperSoldier", "MobSkeletonPerson", "MobGingerbread" })
            {
                var excluded = entities.Spawn(id, map.MapCoords);
                Assert.That(containers.Insert(excluded, slot!), Is.False, id);
                entities.System<GeneticsSystem>().ApplyGeneticBuffer(excluded);
                Assert.That(entities.HasComponent<GenomeComponent>(excluded), Is.False, id);
            }
            Assert.That(containers.Insert(donor, slot!), Is.True);
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            var genome = entities.GetComponent<GenomeComponent>(donor);
            Assert.That(State().Vitals.Value.Blood, Is.Null);
            Assert.That(genome.Active.Contains(hydrogel), Is.True);
            Assert.That(genome.Phenotypes.Contains(hydrogel), Is.True);

            Send(GeneticsAction.ScanGenome);
            Assert.That(containers.RemoveEntity(capsule, donor), Is.True);
            Assert.That(containers.Insert(monkey, slot!), Is.True);
            var barcode = State().Barcode;
            Send(GeneticsAction.RewriteGenome, GenomeTransfer.Structural);
            Assert.That(((ContainerSlot) slot!).ContainedEntity, Is.EqualTo(monkey));
            var recipient = entities.GetComponent<GenomeComponent>(monkey);
            Assert.That(recipient.Phenotypes.Contains(hydrogel), Is.True);
            Assert.That(recipient.Active.Contains(morphogenesis), Is.False);

            Send(GeneticsAction.RewriteGenome, GenomeTransfer.Appearance);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-record-species"));
            Send(GeneticsAction.ToggleLock);
            Assert.That(State().Locked, Is.True);
            Assert.That(containers.RemoveEntity(capsule, monkey), Is.False);
            Send(GeneticsAction.RewriteGenome, GenomeTransfer.Species);
            Assert.That(State().Locked, Is.True);
            Send(GeneticsAction.ToggleLock);
            Assert.That(State().Locked, Is.False);
            var transformed = ((ContainerSlot) slot).ContainedEntity;
            Assert.That(transformed, Is.Not.Null.And.Not.EqualTo(monkey));
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(transformed!.Value).Species.Id, Is.EqualTo("SlimePerson"));
            Assert.That(entities.GetComponent<GenomeComponent>(transformed.Value).Phenotypes.Contains(morphogenesis), Is.True);
            Assert.That(State().Barcode, Is.EqualTo(barcode));

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Send(GeneticsAction action, GenomeTransfer transfer = GenomeTransfer.Species)
            {
                entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, action, transfer: transfer)
                {
                    Actor = scientist,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false, "MobHuman", "Human", "FoodMeatHuman", "Blood", "burst")]
    [TestCase(true, "MobHuman", "Human", "FoodMeatHuman", "Blood", "burst")]
    [TestCase(true, "MobReptilian", "Reptilian", "FoodMeatLizard", "Blood", "burst")]
    [TestCase(true, "MobDiona", "Diona", "FoodMeatPlant", "Sap", "sap")]
    [TestCase(true, "MobSlimePerson", "SlimePerson", "FoodMeatSlime", "Slime", "gel")]
    public async Task GeneticBufferDefersConversionAndBothOutcomesKeepTheMind(bool infector, string mob,
        string species, string meat, string fluid, string burstState)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var tickRate = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var timing = server.ResolveDependency<IGameTiming>();
        var subject = EntityUid.Invalid;
        var mindId = EntityUid.Invalid;
        var conversionTicks = 0;
        var organs = Array.Empty<EntityUid>();
        await server.WaitAssertion(() =>
        {
            var maps = entities.System<SharedMapSystem>();
            maps.SetTile(map.Grid, map.Grid.Comp, new Vector2i(1, 0), map.Tile.Tile);
            var capsule = entities.SpawnAttachedTo("GeneticsWorkbench", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            var onFloor = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            subject = entities.SpawnAttachedTo(mob, onFloor);
            organs = entities.System<SharedBodySystem>().GetBodyOrgans(subject).Select(organ => organ.Id).ToArray();
            Assert.That(organs, Is.Not.Empty);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var chamber), Is.True);
            Assert.That(containers.Insert(subject, chamber!), Is.True);
            Assert.That(containers.RemoveEntity(capsule, subject), Is.True);
            entities.System<SharedTransformSystem>().SetCoordinates(subject, onFloor);
            var mind = entities.System<MindSystem>();
            mindId = mind.CreateMind(null, "Subject").Owner;
            mind.TransferTo(mindId, subject);
            var dose = new Solution();
            dose.AddReagent(new ReagentId("GeneticToleranceBuffer", null), 1);
            Assert.That(entities.System<BloodstreamSystem>().TryAddToBloodstream(subject, dose), Is.True);
        });

        await server.WaitRunTicks(5 * tickRate);
        await server.WaitAssertion(() =>
        {
            var genome = entities.GetComponent<GenomeComponent>(subject);
            Assert.That(genome.BufferUntil - timing.CurTime, Is.GreaterThan(TimeSpan.FromMinutes(9.8)));
            var original = genome.BufferUntil;
            entities.System<GeneticsSystem>().ApplyGeneticBuffer(subject);
            Assert.That(genome.BufferUntil, Is.EqualTo(original));
            genome.Load = genome.Tolerance + 30;
        });

        await server.WaitRunTicks(2 * tickRate);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<GeneticConversionVisualComponent>(subject), Is.False);
            var genome = entities.GetComponent<GenomeComponent>(subject);
            genome.BufferUntil = timing.CurTime;
            genome.Load = genome.Tolerance + 42;
        });

        await server.WaitRunTicks(2 * tickRate);
        await server.WaitAssertion(() =>
        {
            var visual = entities.GetComponent<GeneticConversionVisualComponent>(subject);
            Assert.That(visual.GrowthProfile, Is.EqualTo(species.ToLowerInvariant()));
            Assert.That(visual.EndsAt - visual.StartsAt, Is.EqualTo(TimeSpan.FromSeconds(8)));
            visual.Infector = infector;
            conversionTicks = (int) Math.Ceiling(((visual.EndsAt - timing.CurTime).TotalSeconds + 0.3) * tickRate);
        });

        await server.WaitRunTicks(conversionTicks);
        await server.WaitAssertion(() =>
        {
            var current = entities.GetComponent<MindComponent>(mindId).OwnedEntity;
            Assert.That(current, Is.Not.Null);
            Assert.That(entities.HasComponent<NecromorfComponent>(current!.Value), Is.True);
            Assert.That(entities.System<SharedRoleSystem>().MindHasRole<GeneticsNecromorphRoleComponent>(mindId), Is.True);
            if (infector)
            {
                Assert.That(current, Is.Not.EqualTo(subject));
                Assert.That(entities.GetComponent<MetaDataComponent>(current.Value).EntityPrototype?.ID, Is.EqualTo("MobNecromorfInfector"));
                var burst = entities.EntityQuery<GeneticFormEffectComponent, GeneticsAnimationComponent>()
                    .Single(entry => entry.Item1.Patient == current).Item2;
                Assert.That(burst.State, Is.EqualTo(burstState));
                var reveal = entities.GetComponent<GeneticFormVisualComponent>(current.Value);
                Assert.That(reveal.RevealAt, Is.GreaterThan(burst.StartedAt));
                var fragments = entities.EntityQuery<GeneticsAnimationComponent, MetaDataComponent>()
                    .Single(entry => entry.Item2.EntityPrototype?.ID == "GeneticsInfectorFragments").Item1;
                Assert.That(fragments.State, Is.EqualTo(burst.State));
                Assert.That(fragments.StartedAt, Is.EqualTo(burst.StartedAt));
            }
            else
                Assert.That(current, Is.EqualTo(subject));
        });

        await server.WaitRunTicks(2 * tickRate);
        await server.WaitAssertion(() =>
        {
            var meatDrops = entities.EntityQuery<MetaDataComponent>().Count(metadata => metadata.EntityPrototype?.ID == meat);
            var puddles = entities.System<PuddleSystem>();
            if (!infector)
            {
                Assert.That(meatDrops, Is.Zero);
                Assert.That(puddles.TryGetPuddle(map.Tile, out _), Is.False);
                return;
            }

            Assert.That(entities.EntityExists(subject), Is.False);
            Assert.That(entities.EntityQuery<GeneticFormEffectComponent>(), Is.Empty);
            Assert.That(entities.EntityQuery<MetaDataComponent>().Any(metadata =>
                metadata.EntityPrototype?.ID == "GeneticsInfectorFragments"), Is.False);
            Assert.That(meatDrops, Is.EqualTo(5));

            var containers = entities.System<SharedContainerSystem>();
            var grafts = entities.System<SurgeryGraftSystem>();
            foreach (var organ in organs)
            {
                Assert.That(entities.EntityExists(organ), Is.True);
                Assert.That(containers.IsEntityInContainer(organ), Is.False);
                Assert.That(grafts.TryOrigin(organ, out var origin, out _, out _), Is.True);
                Assert.That(origin, Is.EqualTo(species));
            }

            Assert.That(puddles.TryGetPuddle(map.Tile, out var puddle), Is.True);
            Assert.That(entities.System<SharedSolutionContainerSystem>().TryGetSolution(puddle, "puddle", out _, out var contents), Is.True);
            Assert.That(contents!.GetTotalPrototypeQuantity(fluid).Float(), Is.GreaterThan(0f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ExtraEquipmentAndArmorFollowThePartThatWasHit()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = new MapCoordinates(Vector2.Zero, map.MapId);
            var shooterAt = new MapCoordinates(new Vector2(0, -0.5f), map.MapId);
            var shooter = entities.Spawn("MobHuman", shooterAt);
            var gun = entities.Spawn("WeaponRifleAsVal", shooterAt);
            var target = entities.Spawn("MobHuman", at);
            var helmet = entities.Spawn("ClothingHeadHelmetHardsuitDeathsquad", at);
            var gloves = entities.Spawn("ClothingHandsGlovesColorBlack", at);
            var genome = entities.AddComponent<GenomeComponent>(target);
            var genetics = entities.System<GeneticsSystem>();
            var wounds = entities.System<LimbWoundSystem>();
            var inventory = entities.System<InventorySystem>();
            var thresholds = entities.System<MobThresholdSystem>();
            var before = thresholds.GetThresholdForState(target, MobState.Dead);
            genetics.ApplyAnatomy(target, genome, new GenomeAnatomy(6, 6, 2));
            Assert.That(thresholds.GetThresholdForState(target, MobState.Dead).Float(), Is.EqualTo(before.Float() + 105));

            var glovesSlot = new GeneticEquipmentSlot("gloves", 0).Name;
            var shoesSlot = new GeneticEquipmentSlot("shoes", 0).Name;
            var secondHelmet = new GeneticEquipmentSlot("head", 0).Name;
            Assert.That(inventory.TryGetSlot(target, glovesSlot, out _), Is.True);
            Assert.That(inventory.TryGetSlot(target, shoesSlot, out _), Is.True);
            Assert.That(inventory.TryGetSlot(target, secondHelmet, out _), Is.True);
            Assert.That(inventory.TryGetSlot(target, new GeneticEquipmentSlot("gloves", 1).Name, out _), Is.False);
            Assert.That(inventory.TryGetSlot(target, new GeneticEquipmentSlot("shoes", 1).Name, out _), Is.False);
            Assert.That(inventory.TryEquip(target, gloves, glovesSlot, silent: true, force: true), Is.True);
            Assert.That(inventory.TryEquip(target, helmet, "head", silent: true, force: true), Is.True);

            entities.EnsureComponent<LimbAimComponent>(shooter);
            wounds.SetAiming(shooter, true);
            wounds.SetTarget(shooter, LimbZone.Head);
            var original = SampleHeads();
            Assert.That(original.Extra, Is.GreaterThan(original.Primary));
            Assert.That(inventory.TryUnequip(target, "head", silent: true, force: true), Is.True);
            Assert.That(inventory.TryEquip(target, helmet, secondHelmet, silent: true, force: true), Is.True);
            var swapped = SampleHeads();
            Assert.That(swapped.Primary, Is.EqualTo(original.Extra).Within(0.1));
            Assert.That(swapped.Extra, Is.EqualTo(original.Primary).Within(0.1));

            var bodyParts = entities.GetComponent<GeneticPhenotypeComponent>(target);
            var extraHead = bodyParts.SecondaryHeads.Single();
            Assert.That(entities.GetComponent<LimbPartWoundComponent>(extraHead).State.HitPierce, Is.GreaterThan(0f));
            wounds.SeverPart(target, LimbZone.ArmLeft, genome.ExtraParts[(BodyPartType.Arm, 1)]);
            Assert.That(inventory.TryGetSlot(target, glovesSlot, out _), Is.False);
            Assert.That(entities.System<SharedContainerSystem>().IsEntityInContainer(gloves), Is.False);

            genetics.ApplyAnatomy(target, genome, null);
            Assert.That(thresholds.GetThresholdForState(target, MobState.Dead), Is.EqualTo(before));
            Assert.That(inventory.TryGetSlot(target, secondHelmet, out _), Is.False);

            (float Primary, float Extra) SampleHeads()
            {
                var damage = entities.GetComponent<DamageableComponent>(target);
                var limbs = entities.GetComponent<LimbBodyComponent>(target);
                float? primary = null;
                float? extra = null;
                for (var index = 0; index < 24 && (primary == null || extra == null); index++)
                {
                    var shot = entities.Spawn("BulletLightRifleTrace", shooterAt);
                    var hit = entities.GetComponent<HitscanBasicDamageComponent>(shot);
                    hit.Damage = new DamageSpecifier { DamageDict = { ["Piercing"] = 3 } };
                    var prior = damage.TotalDamage;
                    var fired = new HitscanRaycastFiredEvent
                    {
                        Data = new HitscanRaycastFiredData { Shooter = shooter, Gun = gun, Hitscan = shot, HitEntity = target, ShotDirection = Vector2.UnitY },
                    };
                    entities.EventBus.RaiseLocalEvent(shot, ref fired);
                    var dealt = (damage.TotalDamage - prior).Float();
                    if (limbs.FireOrigin != LimbZone.Head)
                        continue;

                    if (limbs.FireAppendage == null)
                        primary = dealt;
                    else
                        extra = dealt;
                }

                Assert.That(primary, Is.Not.Null);
                Assert.That(extra, Is.Not.Null);
                return (primary!.Value, extra!.Value);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SeedPacketUsesDedicatedStationAndOnePlantLocus()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var ui = entities.System<UserInterfaceSystem>();
        var lab = EntityUid.Invalid;
        var chamber = EntityUid.Invalid;
        var scientist = EntityUid.Invalid;
        var packet = EntityUid.Invalid;
        var other = EntityUid.Invalid;
        string[] initial = [];
        var line = 0;
        var chosen = 0;

        await server.WaitAssertion(() =>
        {
            lab = chamber = entities.Spawn("GeneticsPlantStation", map.MapCoords);
            entities.RemoveComponent<ApcPowerReceiverComponent>(lab);
            Assert.That(entities.System<SharedTransformSystem>().AnchorEntity(lab), Is.True);
            scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            var card = entities.Spawn("ResearchIDCard", map.MapCoords);
            var access = entities.System<Content.Shared.Access.Systems.SharedAccessSystem>();
            Assert.That(access.TrySetTags(card, ["Research", "Genetics"]), Is.True);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, card), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            packet = entities.Spawn("TomatoSeeds", map.MapCoords);
            other = entities.Spawn("TomatoSeeds", map.MapCoords);
            Insert(packet);
            initial = State().Segments;
            chosen = State().Plant!.Value.Probe!.Value.Address;
            Assert.That(initial, Has.Length.EqualTo(BotanySystem.GeneticLineCount));
            Assert.That(initial.All(s => s.Length == 8 && s[0] == '0'), Is.True);
            Assert.That(State().Plant!.Value.KnownLines, Is.All.Zero);
            Assert.That(State().Patient, Is.Null);
            Assert.That(State().CanResonate, Is.False);
            Assert.That(entities.HasComponent<GenomeComponent>(packet), Is.False);
            Send(GeneticsAction.PulseSegment, address: BotanySystem.GeneticLineCount);
            Assert.That(State().Pulse, Is.Null);
            Send(GeneticsAction.PulseSegment, resonance: true);
            Assert.That(State().Pulse, Is.Null);
            Send(GeneticsAction.PulseSegment, digit: 7);
            Assert.That(State().Pulse?.Aiming, Is.True);
        });

        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
        {
            line = State().Plant!.Value.KnownLines[chosen];
            Assert.That(line, Is.InRange(1, BotanySystem.GeneticLineCount));
            Assert.That(State().Plant!.Value.ActiveLine, Is.Zero);
            Assert.That(State().Segments[chosen], Is.Not.EqualTo(initial[chosen]));
            Assert.That(State().PulseHeat, Is.Positive);
            Send(GeneticsAction.PulseSegment);
            Assert.That(State().Pulse?.Aiming, Is.True);
            Send(GeneticsAction.Eject);
            Assert.That(State().Plant, Is.Null);
            Insert(other);
            Assert.That(State().Segments, Is.EqualTo(initial));
        });

        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().Plant!.Value.ActiveLine, Is.Zero);
            Assert.That(State().Plant!.Value.KnownLines, Is.All.Zero);
            Send(GeneticsAction.Eject);
            Insert(packet);
            Assert.That(State().Plant!.Value.KnownLines[chosen], Is.EqualTo(line));
            Send(GeneticsAction.PulseSegment);
        });

        await server.WaitRunTicks(2 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().Plant!.Value.ActiveLine, Is.EqualTo(line));
            Assert.That(State().Segments[chosen][0], Is.EqualTo('8'));
            var data = entities.GetComponent<SeedComponent>(packet).PlantData;
            Assert.That(entities.GetComponent<GeneticCropComponent>(data!.Value).Line, Is.EqualTo(line));
            Send(GeneticsAction.Eject);
            Insert(packet);
            Send(GeneticsAction.PulseSegment, address: 1);
            Assert.That(State().Pulse, Is.Null);
            Assert.That(State().Plant!.Value.ActiveLine, Is.EqualTo(line));
            Send(GeneticsAction.Eject);
            Assert.That(State().Segments, Is.Empty);
        });
        await pair.CleanReturnAsync();

        void Insert(EntityUid seed)
        {
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(scientist, seed), Is.True);
            var use = new InteractUsingEvent(scientist, seed, chamber, new EntityCoordinates(chamber, Vector2.Zero));
            entities.EventBus.RaiseLocalEvent(chamber, use);
            Assert.That(use.Handled, Is.True);
            Assert.That(State().Plant, Is.Not.Null);
        }

        GeneticsState State()
        {
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
            return state!;
        }

        void Send(GeneticsAction action, int address = -1, int digit = 0, bool resonance = false)
        {
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, action,
                segment: address < 0 ? chosen : address, digit: digit, strength: 4, resonance: resonance, pulseRequest: Guid.NewGuid())
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
        }
    }

    [Test]
    public async Task PulseAimsHeatsEmitterAndKeepsHeatAfterEjection()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var tickRate = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var lab = EntityUid.Invalid;
        var scientist = EntityUid.Invalid;
        var patient = EntityUid.Invalid;
        var address = -1;
        var original = string.Empty;
        var afterPreciseShot = string.Empty;
        var preciseRadiation = 0f;
        var radiationOnEject = 0f;
        var precise = Guid.NewGuid();
        var quick = Guid.NewGuid();
        var cancelled = Guid.NewGuid();
        var ui = entities.System<UserInterfaceSystem>();

        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            lab = console;
            patient = entities.Spawn("MobHuman", map.MapCoords);
            scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            var access = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            var layout = entities.System<GeneticsSystem>().GetSequenceLayout(patient);
            address = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Age);
            original = State().Segments[address];
            Assert.That(State().PulseHeat, Is.Zero);

            foreach (var legacy in new[] { 2, 3 })
            {
                Send(GeneticsAction.PulseSegment, Guid.NewGuid(), focus: (GeneticsBeamMode) legacy);
                Assert.That(State().Status.Id, Is.EqualTo("genetics-sequence-invalid"));
                Assert.That(State().PulseHeat, Is.Zero);
                Assert.That(State().Segments[address], Is.EqualTo(original));
            }

            Send(GeneticsAction.PulseSegment, precise);
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(precise, Aiming: true)));
            Send(GeneticsAction.PulseSegment, Guid.NewGuid(), focus: GeneticsBeamMode.Scattered);
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(precise, Aiming: true)));
            Assert.That(State().Segments[address], Is.EqualTo(original));
            Assert.That(State().Vitals.Value.Radiation, Is.Zero);
            Assert.That(State().PulseHeat, Is.Zero);
        });

        await server.WaitRunTicks(tickRate / 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(precise, Aiming: true)));
            Assert.That(State().Segments[address], Is.EqualTo(original));
            Assert.That(State().Vitals.Value.Radiation, Is.Zero);
            Assert.That(State().PulseHeat, Is.Zero);
        });

        await server.WaitRunTicks(tickRate);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(precise, Aiming: false, Hit: 7, Contacts: 0x80)));
            afterPreciseShot = State().Segments[address];
            Assert.That(afterPreciseShot[..7], Is.EqualTo(original[..7]));
            Assert.That(afterPreciseShot[7], Is.Not.EqualTo(original[7]));
            preciseRadiation = State().Vitals.Value.Radiation.Value;
            Assert.That(preciseRadiation, Is.GreaterThan(0f));
            Assert.That(State().PulseHeat, Is.EqualTo(GeneticsPulseRules.HeatPerPulse(1, GeneticsBeamMode.Focused, false)));
            Send(GeneticsAction.PulseSegment, quick, focus: GeneticsBeamMode.Scattered);
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(quick, Aiming: true)));
        });

        await server.WaitRunTicks(tickRate / 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(quick, Aiming: false, Hit: 7, Contacts: 0x80)));
            var current = State().Segments[address];
            Assert.That(current[..7], Is.EqualTo(afterPreciseShot[..7]));
            Assert.That(current[7], Is.Not.EqualTo(afterPreciseShot[7]));
            var quickRadiation = State().Vitals.Value.Radiation.Value - preciseRadiation;
            Assert.That(quickRadiation, Is.GreaterThan(0f).And.LessThan(preciseRadiation));
            Assert.That(GeneticsPulseRules.DeviationChance(State().PulseHeat, GeneticsBeamMode.Scattered), Is.Zero);

            var tags = entities.System<TagSystem>();
            tags.AddTag(scientist, InstantDoAfters);
            var heatPerShot = GeneticsPulseRules.HeatPerPulse(1, GeneticsBeamMode.Scattered, false);
            for (var index = 0; index < 12; index++)
            {
                var previous = State();
                var request = Guid.NewGuid();
                Send(GeneticsAction.PulseSegment, request, focus: GeneticsBeamMode.Scattered);
                var result = State();
                Assert.That(result.PulseHeat, Is.EqualTo(Math.Min(GeneticsPulseRules.MaximumHeat, previous.PulseHeat + heatPerShot)));
                var feedback = result.Pulse.Value;
                var expectedContacts = Enumerable.Range(0, 8)
                    .Where(digit => result.Segments[address][digit] != previous.Segments[address][digit])
                    .Sum(digit => 1 << digit);
                Assert.That(feedback.Request, Is.EqualTo(request));
                Assert.That(feedback.Contacts, Is.EqualTo(expectedContacts));
                Assert.That(expectedContacts, Is.AnyOf(0x40, 0x80, 0xC0));
                if (GeneticsPulseRules.DeviationChance(previous.PulseHeat, GeneticsBeamMode.Scattered) == 0)
                    Assert.That(expectedContacts, Is.EqualTo(0x80));
            }
            tags.RemoveTag(scientist, InstantDoAfters);

            var hot = State().PulseHeat;
            Assert.That(hot, Is.EqualTo(GeneticsPulseRules.MaximumHeat));
            Assert.That(GeneticsPulseRules.DeviationChance(hot, GeneticsBeamMode.Scattered), Is.EqualTo(80));
            Assert.That(GeneticsPulseRules.DeviationChance(hot, GeneticsBeamMode.Focused), Is.EqualTo(20));
            var timing = server.ResolveDependency<IGameTiming>();
            Assert.That(entities.GetComponent<GeneticsWorkbenchComponent>(lab).PulseCooledAt - timing.CurTime,
                Is.EqualTo(TimeSpan.FromSeconds(200)));
            radiationOnEject = State().Vitals.Value.Radiation.Value;
            Send(GeneticsAction.PulseSegment, cancelled);
            Assert.That(State().Pulse, Is.EqualTo(new GeneticsPulseFeedback(cancelled, Aiming: true)));
            Send(GeneticsAction.Eject, Guid.Empty);
            Assert.That(State().Pulse, Is.Null);
            Assert.That(State().PulseHeat, Is.EqualTo(hot));
        });

        await server.WaitRunTicks(4 * tickRate);
        await server.WaitAssertion(() =>
        {
            var damage = entities.GetComponent<DamageableComponent>(patient).Damage.DamageDict["Radiation"];
            Assert.That(damage.Float(), Is.EqualTo(radiationOnEject));
            Assert.That(State().Patient, Is.Null);
            Assert.That(State().Pulse, Is.Null);
            Assert.That(State().PulseHeat, Is.InRange(98, 99));
            Assert.That(GeneticsPulseRules.DeviationChance(State().PulseHeat, GeneticsBeamMode.Scattered), Is.GreaterThan(70));
        });

        await pair.CleanReturnAsync();

        GeneticsState State()
        {
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
            return state!;
        }

        void Send(GeneticsAction action, Guid request, GeneticsBeamMode focus = GeneticsBeamMode.Focused)
        {
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, action,
                segment: address, digit: 7, focus: focus, pulseRequest: request)
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
        }
    }

    [Test]
    public async Task VitalMonitorTracksInjuriesAndResonanceConvertsTheLivingPatient()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var tickRate = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var lab = EntityUid.Invalid;
        var scientist = EntityUid.Invalid;
        var patient = EntityUid.Invalid;
        var mindId = EntityUid.Invalid;
        var address = -1;
        var revision = -1;

        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            lab = console;
            patient = entities.Spawn("MobHuman", map.MapCoords);
            scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var minds = entities.System<MindSystem>();
            var mind = minds.CreateMind(null, "Subject");
            mindId = mind.Owner;
            minds.TransferTo(mindId, patient);
            var access = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot), Is.True);
            Assert.That(entities.System<UserInterfaceSystem>().TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            var initial = State();
            Assert.That(initial.Vitals, Is.Not.Null);
            Assert.That(initial.Vitals.Value.Health, Is.EqualTo(initial.Vitals.Value.MaxHealth));
            Assert.That(initial.Vitals.Value.Radiation, Is.EqualTo(0f));
            var layout = entities.System<GeneticsSystem>().GetSequenceLayout(patient);
            address = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Age);

            var beaker = entities.Spawn("Beaker", map.MapCoords);
            var solutions = entities.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetDrainableSolution(beaker, out var solution, out _), Is.True);
            Assert.That(solutions.TryAddReagent(solution!.Value, "ExtractInfectorDead", 8), Is.True);
            var load = new InteractUsingEvent(scientist, beaker, lab, new EntityCoordinates(lab, Vector2.Zero));
            entities.EventBus.RaiseLocalEvent(lab, load);
            Assert.That(load.Handled, Is.True);
            Assert.That(State().ResonanceCharges, Is.EqualTo(8));

            Pulse(false);
            Assert.That(State().Vitals.Value.Radiation, Is.GreaterThan(0f));
            Assert.That(State().Vitals.Value.Cellular, Is.EqualTo(0f));
            revision = State().Revision;
            Assert.That(entities.System<LimbWoundSystem>().ApplyOrganEdit(patient, LimbOrgan.Brain,
                new LimbOrganEdit { Damage = 16f }), Is.True);
            Assert.That(entities.System<BloodstreamSystem>().TryModifyBloodLevel(patient, -10), Is.True);
        });

        await server.WaitRunTicks(2 * tickRate);
        await server.WaitAssertion(() =>
        {
            var measured = State();
            Assert.That(measured.Revision, Is.EqualTo(revision));
            Assert.That(measured.Vitals.Value.Brain, Is.GreaterThanOrEqualTo(16f));
            Assert.That(measured.Vitals.Value.Blood, Is.LessThan(100f));

            for (var index = 0; index < 3; index++)
                Pulse(true);
            Assert.That(State().Vitals.Value.Phase, Is.EqualTo(GeneticsResonancePhase.Aggression));
            for (var index = 0; index < 3; index++)
                Pulse(true);
            var unstable = State();
            Assert.That(unstable.Vitals.Value.Cellular, Is.EqualTo(78f));
            Assert.That(unstable.Vitals.Value.Phase, Is.EqualTo(GeneticsResonancePhase.Conversion));
            Assert.That(unstable.Vitals.Value.ConversionSeconds, Is.Positive);
            Assert.That(unstable.ResonanceCharges, Is.EqualTo(2));

            var treatment = new DamageSpecifier();
            treatment.DamageDict["Cellular"] = -30;
            entities.System<DamageableSystem>().TryChangeDamage(patient, treatment, ignoreResistances: true);
        });

        await server.WaitRunTicks(3 * tickRate);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().Vitals.Value.Phase, Is.EqualTo(GeneticsResonancePhase.Aggression));
            Assert.That(State().Vitals.Value.ConversionSeconds, Is.Zero);
            Assert.That(entities.HasComponent<NecromorfComponent>(patient), Is.False);
            Pulse(true);
            Pulse(true);
            Assert.That(State().Vitals.Value.Phase, Is.EqualTo(GeneticsResonancePhase.Conversion));
        });

        await server.WaitRunTicks(20 * tickRate);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<NecromorfComponent>(patient), Is.True);
            Assert.That(entities.GetComponent<MindComponent>(mindId).OwnedEntity, Is.EqualTo(patient));
            Assert.That(entities.System<SharedRoleSystem>().MindHasRole<GeneticsNecromorphRoleComponent>(mindId), Is.True);
            Assert.That(State().Vitals.Value.Phase, Is.EqualTo(GeneticsResonancePhase.Necromorph));
            Assert.That(State().CanResonate, Is.False);
        });
        await pair.CleanReturnAsync();

        GeneticsState State()
        {
            Assert.That(entities.System<UserInterfaceSystem>().TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
            return state!;
        }

        void Pulse(bool resonance)
        {
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, GeneticsAction.PulseSegment,
                segment: address, digit: 7, strength: 4, focus: GeneticsBeamMode.Focused, resonance: resonance)
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
        }
    }

    [TestCase("MobMonkey", "MobHuman", "Human")]
    [TestCase("MobReptilian", "MobHuman", "Human")]
    [TestCase("MobReptilian", "MobMonkey", null)]
    [TestCase("MobReptilian", "MobSlimePerson", "SlimePerson")]
    [TestCase("MobReptilian", "MobReptilian", "Reptilian")]
    [TestCase("MobHuman", "MobMouse", null)]
    [TestCase("MobHuman", "MobCarp", null)]
    public async Task PrintedFormSyringesChangeTheRecipientOutsideTheChamber(string initialBody, string donorBody, string species)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var tickRate = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var injectionTicks = (int) Math.Ceiling(3.5 * tickRate);
        var lab = EntityUid.Invalid;
        var scientist = EntityUid.Invalid;
        var recipient = EntityUid.Invalid;
        var dose = EntityUid.Invalid;
        MindComponent mind = null;
        string nativeAnatomy = null;
        const string barcode = "0123456789AB";

        await server.WaitAssertion(() =>
        {
            var maps = entities.System<SharedMapSystem>();
            for (var x = 1; x <= 3; x++)
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);

            var origin = new MapCoordinates(Vector2.Zero, map.MapId);
            var (console, capsule) = SpawnDevices(entities, origin);
            lab = console;
            scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            var donor = entities.Spawn(donorBody, origin);
            nativeAnatomy = entities.GetComponent<BodyComponent>(donor).Prototype?.Id;
            recipient = entities.Spawn(initialBody, new MapCoordinates(new Vector2(3.35f, 0.5f), map.MapId));
            entities.EnsureComponent<GenomeComponent>(recipient).Barcode = barcode;
            var minds = entities.System<MindSystem>();
            var owner = minds.CreateMind(null, "Subject");
            minds.TransferTo(owner.Owner, recipient);
            entities.System<NPCSystem>().SleepNPC(recipient);
            mind = owner.Comp;

            var access = entities.Spawn("ResearchIDCard", origin);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            Assert.That(entities.System<UserInterfaceSystem>().TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(donor, slot), Is.True);
            Send(GeneticsAction.ScanGenome, 0);

            dose = Print(0);
            entities.System<SharedTransformSystem>().SetCoordinates(scientist,
                new EntityCoordinates(map.Grid.Owner, 2.45f, 0.5f));
            Assert.That(entities.System<SharedInteractionSystem>().InRangeAndAccessible(scientist, recipient, 1.5f), Is.True);
            Inject(recipient);
        });

        await server.WaitRunTicks(injectionTicks);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.EntityExists(dose), Is.False);
            var result = mind.OwnedEntity!.Value;
            Assert.That(entities.GetComponent<MetaDataComponent>(result).EntityPrototype?.ID, Is.EqualTo(donorBody));
            Assert.That(entities.GetComponent<GenomeComponent>(result).Barcode, Is.EqualTo(barcode));
            if (species != null)
            {
                Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(result).Species.Id, Is.EqualTo(species));
                Assert.That(entities.GetComponent<BodyComponent>(result).Prototype?.Id, Is.EqualTo(nativeAnatomy));
            }

            if (initialBody == donorBody)
            {
                Assert.That(result, Is.EqualTo(recipient));
                Assert.That(entities.HasComponent<GeneticFormVisualComponent>(result), Is.False);
            }
            else
            {
                Assert.That(result, Is.Not.EqualTo(recipient));
                AssertEffect(result, species == null ? "GeneticsAnimalFormEffect" : "GeneticsHumanoidFormEffect");
            }
        });

        await server.WaitRunTicks(2 * tickRate);
        await server.WaitAssertion(() =>
            Assert.That(entities.HasComponent<GeneticFormVisualComponent>(mind.OwnedEntity!.Value), Is.False));
        await pair.CleanReturnAsync();

        void Send(GeneticsAction action, int buffer)
        {
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(state!.Revision, action, buffer: buffer)
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory
            });
        }

        EntityUid Print(int buffer)
        {
            Send(GeneticsAction.PrintGenomeGraft, buffer);
            EntityUid item = default;
            var doses = entities.EntityQueryEnumerator<GeneticDoseComponent, MetaDataComponent>();
            while (doses.MoveNext(out var doseUid, out _, out var doseMeta))
            {
                if (doseMeta.EntityPrototype?.ID == "GeneticsFormSyringe")
                    item = doseUid;
            }
            var hands = entities.System<SharedHandsSystem>();
            var slots = entities.GetComponent<HandsComponent>(scientist);
            Assert.That(hands.TryGetEmptyHand((scientist, slots), out var freeHand), Is.True);
            hands.TrySetActiveHand((scientist, slots), freeHand);
            Assert.That(hands.TryPickup(scientist, item), Is.True);
            return item;
        }

        void Inject(EntityUid target)
        {
            var interaction = new AfterInteractEvent(scientist, dose, target, new EntityCoordinates(target, Vector2.Zero), canReach: true);
            entities.EventBus.RaiseLocalEvent(dose, interaction);
            Assert.That(interaction.Handled, Is.True);
        }

        void AssertEffect(EntityUid patient, string animation)
        {
            Assert.That(entities.HasComponent<GeneticFormVisualComponent>(patient), Is.True);
            var effect = entities.EntityQuery<GeneticFormEffectComponent, MetaDataComponent, TransformComponent>(includePaused: true)
                .Single(entry => entry.Item3.ParentUid == patient);
            Assert.That(effect.Item2.EntityPrototype?.ID, Is.EqualTo(animation));
        }
    }

    [TestCase("MobMonkey", "Human", "GraftCellsHuman")]
    [TestCase("MobLizard", "Reptilian", "GraftCellsReptile")]
    [TestCase("MobKobold", "Kobolt", "GraftCellsReptile")]
    [TestCase("MobCat", "Tajaran", "GraftCellsFeline")]
    [TestCase("MobCatKitten", "Felinid", "GraftCellsFeline")]
    [TestCase("MobFox", "Vulpkanin", "GraftCellsCanine")]
    [TestCase("MobCorgiPuppy", "Vulpkanin", "GraftCellsCanine")]
    [TestCase("MobShepherd", "Vulpkanin", "GraftCellsCanine")]
    [TestCase("MobMothroach", "Moth", "GraftCellsMoth")]
    [TestCase("MobDionaNymph", "Diona", "Sap")]
    public async Task FormLocusPreservesIdentityAndCreatesNativeTissues(string animal, string species, string reagent)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = new MapCoordinates(Vector2.Zero, map.MapId);
            var (lab, capsule) = SpawnDevices(entities, at);
            var subject = entities.Spawn(animal, at);
            var workbench = entities.GetComponent<GeneticsWorkbenchComponent>(lab);
            var scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var access = entities.Spawn("ResearchIDCard", at);
            var ui = entities.System<UserInterfaceSystem>();
            var chamberSystem = entities.System<SharedContainerSystem>();
            var minds = entities.System<MindSystem>();
            var mind = minds.CreateMind(null, "Подопытный");
            minds.TransferTo(mind.Owner, subject);

            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            Assert.That(chamberSystem.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            var chamber = (ContainerSlot) slot!;
            Assert.That(chamberSystem.Insert(subject, chamber), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);

            var first = State();
            var layout = entities.System<GeneticsSystem>().GetSequenceLayout(subject);
            var address = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Form);
            Assert.That(address, Is.GreaterThanOrEqualTo(0));
            Send(GeneticsAction.ScanGenome);
            Assert.That(workbench.Records[0]?.AnimalForm?.Id, Is.EqualTo(animal));

            var transformed = PulseForm();
            Assert.That(entities.HasComponent<GeneticFormVisualComponent>(transformed), Is.True);
            var before = entities.EntityQuery<GeneticsAnimationComponent, TransformComponent>(includePaused: true)
                .Single(entry => entry.Item2.ParentUid == transformed).Item1;
            Assert.That(before.State, Is.EqualTo($"upper-{animal.ToLowerInvariant()}"));
            Assert.That(before.Length, Is.EqualTo(2.1f));
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(transformed).Species.Id, Is.EqualTo(species));
            Assert.That(entities.GetComponent<BodyComponent>(transformed).Prototype?.Id, Is.EqualTo(species));
            var organs = entities.System<SharedBodySystem>().GetBodyOrgans(transformed).ToArray();
            Assert.That(organs, Is.Not.Empty);
            foreach (var organ in organs)
            {
                Assert.That(entities.System<SurgeryGraftSystem>().TryOrigin(organ.Id, out var marked, out _, out _), Is.True);
                Assert.That(marked, Is.EqualTo(species));
            }

            var bloodstream = entities.GetComponent<BloodstreamComponent>(transformed);
            Assert.That(entities.System<SharedSolutionContainerSystem>().TryGetSolution(transformed,
                bloodstream.BloodSolutionName, out _, out var blood), Is.True);
            Assert.That(blood!.GetTotalPrototypeQuantity(reagent).Float(), Is.GreaterThan(0f));

            var scale = entities.System<SharedScaleVisualsSystem>();
            var proportions = new Vector2(1.11f, 0.93f);
            scale.SetSpriteScale(transformed, proportions);
            var satiation = entities.System<SatiationSystem>();
            if (animal == "MobMonkey")
            {
                var food = entities.GetComponent<SatiationComponent>(transformed);
                satiation.SetValue((transformed, food), SatiationSystem.Hunger, 34f);
                satiation.SetValue((transformed, food), SatiationSystem.Thirst, 28f);
                var limbs = entities.GetComponent<LimbBodyComponent>(transformed);
                var zone = limbs.Zones[(int) LimbZone.Torso];
                zone.Cut = 7;
                limbs.Zones[(int) LimbZone.Torso] = zone;
                var left = entities.System<SharedBodySystem>().GetBodyChildrenOfType(transformed, BodyPartType.Arm)
                    .Single(entry => entry.Component.Symmetry == BodyPartSymmetry.Left);
                Assert.That(chamberSystem.TryRemoveFromContainer(left.Id, force: true), Is.True);
            }

            var name = entities.GetComponent<MetaDataComponent>(transformed).EntityName;
            var reduced = PulseForm();
            Assert.That(entities.GetComponent<MetaDataComponent>(reduced).EntityName, Is.EqualTo(name));
            var after = entities.EntityQuery<GeneticsAnimationComponent, TransformComponent>(includePaused: true)
                .Single(entry => entry.Item2.ParentUid == reduced).Item1;
            Assert.That(after.State, Is.EqualTo($"lower-{animal.ToLowerInvariant()}"));
            Assert.That(entities.GetComponent<MetaDataComponent>(reduced).EntityPrototype?.ID, Is.EqualTo(animal));
            Assert.That(entities.HasComponent<HumanoidAppearanceComponent>(reduced), Is.False);
            var restored = PulseForm();
            Assert.That(scale.GetSpriteScale(restored), Is.EqualTo(proportions));
            Assert.That(entities.GetComponent<MetaDataComponent>(restored).EntityName, Is.EqualTo(name));
            if (animal == "MobMonkey")
            {
                foreach (var target in new[] { reduced, restored })
                {
                    var food = entities.GetComponent<SatiationComponent>(target);
                    Assert.That(satiation.GetValueOrNull((target, food), SatiationSystem.Hunger), Is.EqualTo(34f).Within(0.1f));
                    Assert.That(satiation.GetValueOrNull((target, food), SatiationSystem.Thirst), Is.EqualTo(28f).Within(0.1f));
                }
                Assert.That(entities.GetComponent<LimbBodyComponent>(restored).Zones[(int) LimbZone.Torso].Cut, Is.EqualTo(7));
                Assert.That(entities.System<SharedBodySystem>().GetBodyChildrenOfType(restored, BodyPartType.Arm)
                    .Any(entry => entry.Component.Symmetry == BodyPartSymmetry.Left), Is.False);
            }
            Assert.That(chamberSystem.RemoveEntity(capsule, restored), Is.True);

            EntityUid PulseForm()
            {
                var previous = chamber.ContainedEntity;
                Send(GeneticsAction.PulseSegment, address);
                Assert.That(State().Status, Is.EqualTo((LocId) "genetics-sequence-recorded"));
                Assert.That(State().Barcode, Is.EqualTo(first.Barcode));
                Assert.That(State().SequenceLayoutTag, Is.EqualTo(first.SequenceLayoutTag));
                Assert.That(chamber.ContainedEntity, Is.Not.Null.And.Not.EqualTo(previous));
                Assert.That(mind.Comp.OwnedEntity, Is.EqualTo(chamber.ContainedEntity));
                Assert.That(entities.System<GeneticsSystem>().GetSequenceLayout(chamber.ContainedEntity!.Value), Is.EqualTo(layout));
                return chamber.ContainedEntity!.Value;
            }

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Send(GeneticsAction action, int segment = -1)
            {
                entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, action,
                    segment: segment, digit: 0, strength: 4, focus: GeneticsBeamMode.Focused)
                {
                    Actor = scientist,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ComparingTwoPatientsSeparatesHairPigmentAndStyleFromIdentity()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        GeneticsState first = null;
        GeneticsState empty = null;
        GeneticsState second = null;
        GeneticsState recolored = null;
        GeneticsState restyled = null;
        var hair = -1;
        var style = -1;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var (lab, capsule) = SpawnDevices(entities, map.MapCoords);
            var scientist = entities.Spawn("MobHuman", map.MapCoords);
            var access = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            var a = entities.Spawn("MobHuman", map.MapCoords);
            var b = entities.Spawn("MobHuman", map.MapCoords);
            foreach (var uid in new[] { a, b })
            {
                var app = entities.GetComponent<HumanoidAppearanceComponent>(uid);
                app.Sex = Sex.Male;
                app.Age = 35;
                app.EyeColor = Color.Brown;
                app.SkinColor = Color.FromHex("#C0967F");
                app.HairGradientEnabled = false;
                app.HairGradientColor = Color.Black;
                app.MarkingSet.Markings[MarkingCategories.Hair] =
                    [new Marking("HumanHairBedhead", new List<Color> { Color.FromHex("#FF8800") })];
            }

            var genetics = entities.System<GeneticsSystem>();
            entities.EnsureComponent<GenomeComponent>(a).Barcode = "0123456789AB";
            entities.EnsureComponent<GenomeComponent>(b).Barcode = "1234567890CD";
            var layout = genetics.GetSequenceLayout(a);
            Assert.That(genetics.GetSequenceLayout(b), Is.EqualTo(layout));
            hair = Array.FindIndex(layout, x => x.Kind == GeneticsSystem.SequenceKind.Pigment && x.Layer == HumanoidVisualLayers.Hair);
            style = Array.FindIndex(layout, x => x.Kind == GeneticsSystem.SequenceKind.Contour && x.Layer == HumanoidVisualLayers.Hair);
            Assert.That(hair, Is.Not.Negative);
            Assert.That(style, Is.Not.Negative);

            var containers = entities.System<SharedContainerSystem>();
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(a, slot!), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            first = State();
            Assert.That(containers.RemoveEntity(capsule, a), Is.True);
            empty = State();
            Assert.That(empty.Segments, Is.Empty);
            Assert.That(containers.Insert(b, slot!), Is.True);
            second = State();
            Assert.That(first.Barcode, Is.Not.EqualTo(second.Barcode));
            Assert.That(first.SequenceLayoutTag, Is.EqualTo(second.SequenceLayoutTag));
            Assert.That(first.Segments[hair], Does.StartWith("FF8800"));
            Assert.That(first.Segments[style], Is.Not.EqualTo("00000000"));
            Assert.That(second.Segments, Is.EqualTo(first.Segments));

            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(second.Revision, GeneticsAction.Pigment,
                layer: HumanoidVisualLayers.Hair, pigment: "#2345BC")
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
            recolored = State();
            Assert.That(recolored.Segments[hair], Does.StartWith("2345BC"));
            Assert.That(Changes(second, recolored), Is.EqualTo(new[] { hair }));
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(recolored.Revision, GeneticsAction.Contour,
                layer: HumanoidVisualLayers.Hair, contour: "HumanHairBedheadv2")
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
            restyled = State();
            Assert.That(Changes(recolored, restyled), Is.EqualTo(new[] { style }));
            Assert.That(restyled.Barcode, Is.EqualTo(second.Barcode));
            Assert.That(restyled.SequenceLayoutTag, Is.EqualTo(second.SequenceLayoutTag));
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(a)
                .MarkingSet.Markings[MarkingCategories.Hair][0].MarkingColors[0], Is.EqualTo(Color.FromHex("#FF8800")));

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            static int[] Changes(GeneticsState before, GeneticsState after) =>
                Enumerable.Range(0, before.Segments.Length).Where(i => before.Segments[i] != after.Segments[i]).ToArray();
        });

        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            window.UpdateState(first);
            var modes = window.FindControl<Robust.Client.UserInterface.Controls.BoxContainer>("BeamFocus");
            var buttons = modes.Children.Cast<GenomeDeckButton>().ToArray();
            Assert.That(buttons.Select(button => button.Text), Is.EqualTo(new[]
            {
                Loc.GetString("genetics-beam-wide"),
                Loc.GetString("genetics-beam-tight"),
            }));
            Assert.That(buttons[1].Pressed, Is.True);
            Assert.That(window.FindControl<Robust.Client.UserInterface.Controls.Label>("DiskCount").Text,
                Is.EqualTo(Loc.GetString("genetics-disk-count", ("count", first.Disks))));
            Assert.That(window.FindControl<Robust.Client.UserInterface.Controls.Label>("SyringeCount").Text,
                Is.EqualTo(Loc.GetString("genetics-syringe-count", ("count", first.Syringes))));
            window.UpdateState(empty);
            Assert.That(buttons.All(button => button.Disabled), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FreshBodiesShareRoundLociAndDebugSyringeRestoresTheGuide()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var tickRate = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var patient = EntityUid.Invalid;
        var other = EntityUid.Invalid;
        var scientist = EntityUid.Invalid;
        var syringe = EntityUid.Invalid;
        var name = string.Empty;
        const string guideBarcode = "8659B177D03C";
        const string layoutDigest = "508AB4441E42A2F069765275A10AFF22F161795C6D48174ED3850498EB50F924";

        await server.WaitAssertion(() =>
        {
            patient = entities.Spawn("MobHuman", map.MapCoords);
            other = entities.Spawn("MobHuman", map.MapCoords);
            scientist = entities.Spawn("MobHuman", map.MapCoords);
            syringe = entities.Spawn("GeneticsDebugGenomeSyringe", map.MapCoords);
            name = entities.GetComponent<MetaDataComponent>(patient).EntityName;

            var first = entities.EnsureComponent<GenomeComponent>(patient);
            var second = entities.EnsureComponent<GenomeComponent>(other);
            first.Barcode = second.Barcode = guideBarcode;
            var genetics = entities.System<GeneticsSystem>();
            var layout = genetics.GetSequenceLayout(patient);
            Assert.That(layout, Has.Length.EqualTo(132 + TransferableSkills.Length));
            Assert.That(layout.Any(locus => locus.Kind == GeneticsSystem.SequenceKind.Proportions), Is.False);
            Assert.That(first.SequenceLayoutSeed, Is.Not.Null.And.Not.EqualTo(Guid.Empty));
            Assert.That(layout, Is.EqualTo(genetics.GetSequenceLayout(patient)));
            Assert.That(layout, Is.EqualTo(genetics.GetSequenceLayout(other)));
            Assert.That(second.SequenceLayoutSeed, Is.EqualTo(first.SequenceLayoutSeed));
            first.SequenceVariants.Add(0x44, (0xDEADBEEF, 0x02000087));

            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, syringe), Is.True);
            var interaction = new AfterInteractEvent(scientist, syringe, patient,
                new EntityCoordinates(patient, Vector2.Zero), canReach: true);
            entities.EventBus.RaiseLocalEvent(syringe, interaction);
            Assert.That(interaction.Handled, Is.True);
        });

        await server.WaitRunTicks((int) Math.Ceiling(3.5 * tickRate));
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.EntityExists(syringe), Is.False);
            var genome = entities.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Barcode, Is.EqualTo(guideBarcode));
            Assert.That(genome.SequenceLayoutSeed, Is.EqualTo(Guid.Empty));
            Assert.That(genome.SequenceVariants, Is.Empty);
            Assert.That(entities.GetComponent<MetaDataComponent>(patient).EntityName, Is.EqualTo(name));
            var layout = entities.System<GeneticsSystem>().GetSequenceLayout(patient);
            Assert.That(layout[0x04].Trait?.ID, Is.EqualTo("GeneticsStickyHands"));
            Assert.That(layout[0x44].Trait?.ID, Is.EqualTo("GeneticsHulk"));
            var loci = string.Join('\n', layout.Take(80).Select(locus => $"{locus.Kind}:{locus.Layer}:{locus.Trait?.ID}"));
            Assert.That(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(loci))), Is.EqualTo(layoutDigest));

            var (lab, capsule) = SpawnDevices(entities, map.MapCoords);
            var access = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot!), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var reference), Is.True);
            Assert.That(reference!.Segments[0x44], Is.EqualTo("02000087"));
            Assert.That(reference.Anatomy, Is.EqualTo(new GenomeAnatomy(2, 2)));
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(reference.Revision, GeneticsAction.PulseSegment,
                segment: 0x44, digit: 0, strength: 4, focus: GeneticsBeamMode.Focused)
            {
                Actor = scientist,
                UiKey = GeneticsUiKey.Laboratory,
            });
            Assert.That(entities.HasComponent<GeneticHulkComponent>(patient), Is.True);
            Assert.That(entities.GetComponent<GeneticPhenotypeComponent>(patient).SkinTint.G, Is.GreaterThan(0.65f));
            Assert.That(containers.RemoveEntity(capsule, patient), Is.True);
            Assert.That(containers.Insert(other, slot!), Is.True);
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var normal), Is.True);
            Assert.That(normal!.Barcode, Is.EqualTo(reference.Barcode));
            Assert.That(normal.SequenceLayoutTag, Is.Not.EqualTo(reference.SequenceLayoutTag));
        });


        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HexPulsesToggleHulkAndAuras()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        EntityUid patient = default;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = new MapCoordinates(Vector2.Zero, map.MapId);
            var (lab, capsule) = SpawnDevices(entities, at);
            patient = entities.Spawn("MobHuman", at);
            var scientist = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.75f), map.MapId));
            entities.System<TagSystem>().AddTag(scientist, InstantDoAfters);
            var access = entities.Spawn("ResearchIDCard", at);
            var ui = entities.System<UserInterfaceSystem>();
            var chamberSystem = entities.System<SharedContainerSystem>();
            var melee = entities.System<MeleeWeaponSystem>();
            var previousPunch = melee.GetDamage(patient, patient).DamageDict.GetValueOrDefault("Blunt").Float();
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(scientist, access), Is.True);
            Assert.That(chamberSystem.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(chamberSystem.Insert(patient, slot!), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, scientist), Is.True);

            Pulse("GeneticsStickyHands");
            Assert.That(entities.System<SharedHandsSystem>().EnumerateHeld(patient).Count(), Is.EqualTo(2));
            Pulse("GeneticsStickyHands");
            Assert.That(entities.HasComponent<GeneticStickyHandsComponent>(patient), Is.False);
            Pulse("GeneticsHulk");
            Pulse("GeneticsThermalAura");
            Pulse("GeneticsCryoAura");
            Pulse("GeneticsRadioactiveAura");
            Pulse("GeneticsVacuumAdaptation");
            Assert.That(entities.HasComponent<GeneticHulkComponent>(patient), Is.True);
            Assert.That(entities.HasComponent<GeneticVacuumAdaptationComponent>(patient), Is.True);
            Assert.That(melee.GetDamage(patient, patient).DamageDict["Blunt"].Float(), Is.GreaterThan(previousPunch));
            var genome = entities.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Auras.Keys.Single().Id, Is.EqualTo("GeneticRadiationField"));
            Assert.That(genome.Auras.Values.All(emitter => !entities.HasComponent<PointLightComponent>(emitter)), Is.True);
            var phenotype = entities.GetComponent<GeneticPhenotypeComponent>(patient);
            var originalSkin = entities.GetComponent<HumanoidAppearanceComponent>(patient).SkinColor;
            var tint = phenotype.SkinTint;
            Pulse("GeneticsHulk");
            Assert.That(entities.HasComponent<GeneticHulkComponent>(patient), Is.False);
            Assert.That(genome.Auras.Keys.Single().Id, Is.EqualTo("GeneticRadiationField"));
            Assert.That(phenotype.SkinTint, Is.Not.EqualTo(tint));
            Pulse("GeneticsCryoAura");
            Assert.That(genome.Auras.ContainsKey("GeneticHeatField"), Is.True);
            Assert.That(genome.Auras, Has.Count.EqualTo(2));
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(patient).SkinColor, Is.EqualTo(originalSkin));
            Assert.That(chamberSystem.RemoveEntity(capsule, patient), Is.True);

            void Pulse(string trait)
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                var layout = entities.System<GeneticsSystem>().GetSequenceLayout(patient);
                var address = Array.FindIndex(layout, locus => locus.Trait?.ID == trait);
                Assert.That(address, Is.GreaterThanOrEqualTo(0));
                entities.GetComponent<GeneticsWorkbenchComponent>(lab).PulseCooledAt = TimeSpan.Zero;
                entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(state!.Revision, GeneticsAction.PulseSegment,
                    segment: address, digit: 0, strength: 4, focus: GeneticsBeamMode.Focused)
                {
                    Actor = scientist,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var genome = entities.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Auras.ContainsKey("GeneticHeatField"), Is.True);
            Assert.That(genome.Auras.ContainsKey("GeneticColdField"), Is.False);
        });

        await pair.CleanReturnAsync();
    }

    [TestCase("MobHuman")]
    [TestCase("MobVulpkanin")]
    [TestCase("MobReptilian")]
    public async Task GeneticEyeExpressionTintsTheIrisAndRespectsTheOriginalVisibility(string species)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        EntityUid patient = default;
        NetEntity netPatient = default;
        var iris = Color.FromHex("#674833");

        await server.WaitAssertion(() =>
        {
            patient = entities.Spawn(species, map.MapCoords);
            var minds = entities.System<MindSystem>();
            var mind = minds.CreateMind(player.UserId, "Subject");
            minds.TransferTo(mind, patient);
            netPatient = entities.GetNetEntity(patient);
            var appearance = entities.GetComponent<HumanoidAppearanceComponent>(patient);
            appearance.EyeColor = iris;
            entities.Dirty(patient, appearance);
            var phenotype = entities.EnsureComponent<GeneticPhenotypeComponent>(patient);
            phenotype.SkinTint = Color.FromHex("#7DB64ACB");
            entities.Dirty(patient, phenotype);
        });

        await pair.RunTicksSync(16);
        await AssertEyeLayer(visible: true, sheen: true);
        await server.WaitAssertion(() => entities.System<SharedHumanoidAppearanceSystem>()
            .SetLayerVisibility(patient, HumanoidVisualLayers.Eyes, false, SlotFlags.MASK));
        await pair.RunTicksSync(16);
        await AssertEyeLayer(visible: false, sheen: true);

        await server.WaitAssertion(() =>
        {
            entities.System<SharedHumanoidAppearanceSystem>()
                .SetLayerVisibility(patient, HumanoidVisualLayers.Eyes, true, SlotFlags.MASK);
            var phenotype = entities.GetComponent<GeneticPhenotypeComponent>(patient);
            phenotype.SkinTint = Color.Transparent;
            entities.Dirty(patient, phenotype);
        });
        await pair.RunTicksSync(16);
        await AssertEyeLayer(visible: true, sheen: false);
        await pair.CleanReturnAsync();

        Task AssertEyeLayer(bool visible, bool sheen) => pair.Client.WaitAssertion(() =>
        {
            var client = pair.Client.EntMan;
            var human = client.GetEntity(netPatient);
            var sprite = client.GetComponent<Robust.Client.GameObjects.SpriteComponent>(human);
            Assert.That(client.System<Robust.Client.GameObjects.SpriteSystem>()
                .LayerMapTryGet((human, sprite), HumanoidVisualLayers.Eyes, out var index, false), Is.True);
            var eyes = (Robust.Client.GameObjects.SpriteComponent.Layer) sprite[index];
            Assert.That(eyes.Visible, Is.EqualTo(visible));
            Assert.That(eyes.ShaderPrototype?.Id, Is.EqualTo(sheen ? "GeneticEyeSheen" : null));
            Assert.That(eyes.Color, sheen ? Is.Not.EqualTo(iris) : Is.EqualTo(iris));
        });
    }

    [Test]
    public async Task MyofibrilPunchHasTheSamePredictedAndServerDamage()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        NetEntity netPatient = default;
        var expected = 0f;
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var patient = em.Spawn("MobHuman", map.MapCoords);
            var minds = em.System<MindSystem>();
            minds.TransferTo(minds.CreateMind(pair.Player!.UserId, "Subject"), patient);
            netPatient = em.GetNetEntity(patient);
            var melee = em.System<Content.Shared.Weapons.Melee.SharedMeleeWeaponSystem>();
            expected = melee.GetDamage(patient, patient).DamageDict["Blunt"].Float() + 9;
            var gene = server.ResolveDependency<IPrototypeManager>().Index(Myofibril);
            Assert.That(em.System<GeneticsSystem>().Introduce(patient, [gene]), Is.True);
            Assert.That(melee.GetDamage(patient, patient).DamageDict["Blunt"].Float(), Is.EqualTo(expected).Within(0.01));
        });
        await pair.RunTicksSync(16);
        await pair.Client.WaitAssertion(() =>
        {
            var em = pair.Client.EntMan;
            var patient = em.GetEntity(netPatient);
            var melee = em.System<Content.Shared.Weapons.Melee.SharedMeleeWeaponSystem>();
            Assert.That(melee.GetDamage(patient, patient).DamageDict["Blunt"].Float(), Is.EqualTo(expected).Within(0.01));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChamberMetersMedicineAndConsumesOnlyEmptySupplies()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var (lab, capsule) = SpawnDevices(entities, map.MapCoords);
            var patient = entities.Spawn("MobHuman", map.MapCoords);
            var user = entities.Spawn("MobHuman", map.MapCoords);
            var card = entities.Spawn("ResearchIDCard", map.MapCoords);
            var workbench = entities.GetComponent<GeneticsWorkbenchComponent>(lab);
            var containers = entities.System<SharedContainerSystem>();
            var ui = entities.System<UserInterfaceSystem>();
            var solutions = entities.System<SharedSolutionContainerSystem>();
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(user, card), Is.True);
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot!), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, user), Is.True);
            Assert.That(solutions.TryGetSolution(capsule, "medication", out var reservoir, out var mixture), Is.True);
            var beaker = entities.Spawn("Beaker", map.MapCoords);
            var hands = entities.System<SharedHandsSystem>();
            Assert.That(hands.TryGetEmptyHand((user, entities.GetComponent<HandsComponent>(user)), out var empty), Is.True);
            hands.TrySetActiveHand((user, entities.GetComponent<HandsComponent>(user)), empty);
            Assert.That(hands.TryPickup(user, beaker), Is.True);
            Assert.That(solutions.TryGetSolution(beaker, "beaker", out var glass, out var contents), Is.True);
            Assert.That(solutions.TryAddReagent(glass!.Value, "Tricordrazine", 10), Is.True);
            for (var pour = 0; pour < 10 && contents!.Volume > 0; pour++)
            {
                var interaction = new AfterInteractEvent(user, beaker, capsule, new EntityCoordinates(capsule, Vector2.Zero), canReach: true);
                entities.EventBus.RaiseLocalEvent(beaker, interaction);
                Assert.That(interaction.Handled, Is.True);
            }
            Assert.That(contents!.Volume, Is.EqualTo(FixedPoint2.Zero));
            Assert.That(mixture!.Volume.Float(), Is.EqualTo(10));
            Assert.That(solutions.TryGetInjectableSolution(patient, out var stream, out var blood), Is.True);
            Assert.That(solutions.TryAddReagent(stream!.Value, "GraftCellsHuman", 1), Is.True);

            Send(GeneticsAction.InjectMedication, 0);
            Assert.That(State().Medication.Circulating, Is.Empty);
            Send(GeneticsAction.InjectMedication, 11);
            Assert.That(mixture!.Volume.Float(), Is.EqualTo(10));
            Send(GeneticsAction.InjectMedication, 3);
            Assert.That(mixture.Volume.Float(), Is.EqualTo(7));
            Assert.That(blood!.GetTotalPrototypeQuantity("Tricordrazine").Float(), Is.EqualTo(3));
            Assert.That(State().Medication.Available, Is.EqualTo(7));
            Assert.That(State().Medication.Circulating, Does.Contain("3"));
            Assert.That(State().Medication.Circulating, Does.Not.Contain("\n"));
            Assert.That(blood.ContainsPrototype(new ProtoId<ReagentPrototype>("GraftCellsHuman")), Is.True);
            Assert.That(State().Syringes, Is.EqualTo(3));
            Assert.That(State().Disks, Is.EqualTo(1));
            Send(GeneticsAction.ScanGenome);
            Send(GeneticsAction.ExportGenome);
            Assert.That(State().Disks, Is.Zero);
            Send(GeneticsAction.ExportGenome);
            Assert.That(entities.EntityQuery<GenomeCassetteComponent>().Count(), Is.EqualTo(1));
            for (var index = 0; index < 4; index++)
                Send(GeneticsAction.PrintGenomeGraft);
            Assert.That(State().Syringes, Is.Zero);
            Assert.That(entities.EntityQuery<GeneticDoseComponent>().Count(dose => dose.GenomeGraft.HasValue), Is.EqualTo(3));
            var filled = entities.Spawn("Syringe", map.MapCoords);
            Assert.That(solutions.TryGetSolution(filled, "injector", out var injector, out var syringe), Is.True);
            solutions.TryAddReagent(injector!.Value, "Water", 1);
            Insert(filled);
            Assert.That(State().Syringes, Is.Zero);
            Assert.That(syringe!.Volume.Float(), Is.EqualTo(1));
            Insert(entities.Spawn("Syringe", map.MapCoords));
            Insert(entities.Spawn("ResearchDisk", map.MapCoords));
            Assert.That(State().Syringes, Is.EqualTo(1));
            Assert.That(State().Disks, Is.EqualTo(1));
            Assert.That(containers.RemoveEntity(capsule, patient), Is.True);
            Send(GeneticsAction.InjectMedication, 2);
            Assert.That(mixture.Volume.Float(), Is.EqualTo(7));

            void Insert(EntityUid item)
            {
                var deposit = new InteractUsingEvent(user, item, lab, new EntityCoordinates(lab, Vector2.Zero));
                entities.EventBus.RaiseLocalEvent(lab, deposit);
                Assert.That(deposit.Handled, Is.True);
            }

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Send(GeneticsAction action, int dose = 0)
            {
                workbench.NextPrint = TimeSpan.Zero;
                entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, action, dose: dose)
                {
                    Actor = user,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChamberMetersMixturesRejectsStaleCommandsAndRespectsPrinterCooldown()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);
        var lab = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        var ui = entities.System<UserInterfaceSystem>();

        await server.WaitAssertion(() =>
        {
            var (console, capsule) = SpawnDevices(entities, map.MapCoords);
            lab = console;
            user = entities.Spawn("MobHuman", map.MapCoords);
            var first = entities.Spawn("MobHuman", map.MapCoords);
            var second = entities.Spawn("MobHuman", map.MapCoords);
            var card = entities.Spawn("ResearchIDCard", map.MapCoords);
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(user, card), Is.True);
            var containers = entities.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(first, slot!), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, user), Is.True);
            var solutions = entities.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(capsule, "medication", out var reservoir, out var mixture), Is.True);
            Assert.That(solutions.TryAddReagent(reservoir!.Value, "Tricordrazine", 5), Is.True);
            Assert.That(solutions.TryAddReagent(reservoir.Value, "Water", 5), Is.True);
            var revision = State().Revision;
            Assert.That(containers.RemoveEntity(capsule, first), Is.True);
            Assert.That(containers.Insert(second, slot!), Is.True);
            Assert.That(State().Revision, Is.Not.EqualTo(revision));
            Assert.That(solutions.TryGetInjectableSolution(second, out var stream, out var blood), Is.True);
            Assert.That(solutions.TryAddReagent(stream!.Value, "GraftCellsFeline", 1), Is.True);
            Send(GeneticsAction.InjectMedication, revision);
            Assert.That(mixture!.Volume.Float(), Is.EqualTo(10));
            Assert.That(blood!.ContainsPrototype(new ProtoId<ReagentPrototype>("Tricordrazine")), Is.False);
            revision = State().Revision;
            Send(GeneticsAction.InjectMedication, revision);
            Send(GeneticsAction.InjectMedication, revision);
            Assert.That(mixture.Volume.Float(), Is.EqualTo(6));
            foreach (var reagent in new[] { "Tricordrazine", "Water" })
            {
                Assert.That(mixture.GetTotalPrototypeQuantity(reagent).Float(), Is.EqualTo(3));
                Assert.That(blood.GetTotalPrototypeQuantity(reagent).Float(), Is.EqualTo(2));
            }
            Assert.That(State().Medication.Available, Is.EqualTo(6));
            Assert.That(State().Medication.Circulating.Split('\n'), Has.Length.EqualTo(2));
            Assert.That(State().Medication.Reservoir.Split('\n'), Has.Length.EqualTo(2));
            Assert.That(solutions.TryAddReagent(reservoir.Value, "GraftCellsFeline", 1), Is.True);
            Send(GeneticsAction.ScanGenome);
            Assert.That(State().Medication.Reservoir.Split('\n'), Has.Length.EqualTo(3));
            Assert.That(State().Medication.Circulating.Split('\n'), Has.Length.EqualTo(2));
            Assert.That(State().Records[1], Is.Not.Null);
            Send(GeneticsAction.ExportGenome);
            Assert.That(State().Disks, Is.Zero);
            Assert.That(State().CanPrint, Is.False);
            Send(GeneticsAction.PrintGenomeGraft);
            Assert.That(State().Syringes, Is.EqualTo(3));
            Assert.That(containers.RemoveEntity(capsule, second), Is.True);
        });

        await server.WaitRunTicks(9 * ticks);
        await server.WaitAssertion(() =>
        {
            Assert.That(State().CanPrint, Is.True);
            Assert.That(State().Patient, Is.Null);
            Send(GeneticsAction.ExportGenome);
            Assert.That(State().Disks, Is.Zero);
            Assert.That(State().CanPrint, Is.True);
            Send(GeneticsAction.PrintGenomeGraft);
            Assert.That(State().CanPrint, Is.False);
            Send(GeneticsAction.PrintGenomeGraft);
            Assert.That(State().Syringes, Is.EqualTo(2));
        });
        await pair.CleanReturnAsync();

        GeneticsState State()
        {
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
            return state!;
        }

        void Send(GeneticsAction action, int? revision = null)
        {
            entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(revision ?? State().Revision, action,
                dose: 4, buffer: 1, transfer: GenomeTransfer.Species)
            {
                Actor = user,
                UiKey = GeneticsUiKey.Laboratory,
            });
        }
    }

    [Test]
    public async Task EveryGeneticTraitHasLocalizedNameDescriptionAndManifestation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var loc = server.ResolveDependency<ILocalizationManager>();
            var traits = server.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<GeneticTraitPrototype>();
            foreach (var trait in traits)
            {
                Assert.That(loc.HasString(trait.Name.Id), Is.True, trait.Name.Id);
                Assert.That(loc.HasString(trait.Description.Id), Is.True, trait.Description.Id);
                if (trait.Manifestation is { } message)
                    Assert.That(loc.HasString(message.Id), Is.True, message.Id);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AllAnimalBodiesAndAliasesResolveToTheirConfiguredForm()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var forms = server.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<GeneticFormPrototype>().ToArray();
            Assert.That(forms, Is.Not.Empty);
            var genetics = entities.System<GeneticsSystem>();
            var mismatches = new List<string>();
            foreach (var form in forms)
            {
                foreach (var body in form.AlternateBodies.Prepend(form.Animal))
                {
                    var animal = entities.Spawn(body, map.MapCoords);
                    var actual = genetics.AnimalForm(animal)?.ID;
                    if (actual != form.ID)
                        mismatches.Add($"{body} -> {actual}, expected {form.ID}");
                    entities.DeleteEntity(animal);
                }
            }

            Assert.That(mismatches, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PulseFindsGenesAndStructuralTransferPreservesLearnedSpeech()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;

        await server.WaitAssertion(() =>
        {
            const string trait = "GeneticsVenomSieve";
            var (lab, capsule) = SpawnDevices(entities, map.MapCoords);
            var patient = entities.Spawn("MobHuman", map.MapCoords);
            var operatorUid = entities.Spawn("MobHuman", map.MapCoords);
            entities.System<TagSystem>().AddTag(operatorUid, InstantDoAfters);
            var access = entities.Spawn("ResearchIDCard", map.MapCoords);
            var containers = entities.System<SharedContainerSystem>();
            var ui = entities.System<UserInterfaceSystem>();
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(operatorUid, access), Is.True);
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot!), Is.True);
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, operatorUid), Is.True);
            var layout = entities.System<GeneticsSystem>().GetSequenceLayout(patient);
            var address = Array.FindIndex(layout, locus => locus.Trait?.ID == trait);
            Assert.That(address, Is.GreaterThanOrEqualTo(0));
            Pulse(0);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-trait-found"));
            Assert.That(entities.GetComponent<GenomeComponent>(patient).Active.Contains(trait), Is.True);
            var speech = entities.GetComponent<LanguageComponent>(patient);
            Assert.That(speech.KnownLanguages.Contains("GeneralLanguage"), Is.True);
            speech.KnownLanguages.Add("DwarfLanguage");
            Transfer(GeneticsAction.ScanGenome, GenomeTransfer.Full);
            speech.KnownLanguages.Remove("DwarfLanguage");
            Assert.That(speech.KnownLanguages.Contains("DwarfLanguage"), Is.False);
            Assert.That(speech.KnownLanguages.Contains("GeneralLanguage"), Is.True);
            Transfer(GeneticsAction.RewriteGenome, GenomeTransfer.Species);
            Assert.That(speech.KnownLanguages.Contains("DwarfLanguage"), Is.False);
            Transfer(GeneticsAction.RewriteGenome, GenomeTransfer.Structural);
            Assert.That(speech.KnownLanguages.Contains("DwarfLanguage"), Is.True);
            Assert.That(speech.KnownLanguages.Contains("GeneralLanguage"), Is.True);
            Assert.That(speech.CantSpeakLanguages.Contains("DwarfLanguage"), Is.False);

            void Transfer(GeneticsAction action, GenomeTransfer mode)
            {
                entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, action, transfer: mode)
                {
                    Actor = operatorUid,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Pulse(int digit)
            {
                entities.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, GeneticsAction.PulseSegment,
                    segment: address, digit: digit, strength: 4, focus: GeneticsBeamMode.Focused)
                {
                    Actor = operatorUid,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task HulkInjectionCreatesAMouseGhostRoleThatRespondsToStationBond(bool loyaltyFirst)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var guest = await server.AddDummySession();
        var entities = server.EntMan;
        var researcher = EntityUid.Invalid;
        var mouse = EntityUid.Invalid;
        var hulk = EntityUid.Invalid;
        const string loyalty = "GeneticsStationBond";
        const string muscle = "GeneticsHulk";

        await server.WaitAssertion(() =>
        {
            entities.System<SharedMapSystem>().SetTile(map.Grid, new Vector2i(1, 0), map.Tile.Tile);
            var adjacent = new MapCoordinates(map.MapCoords.Position + new Vector2(0.85f, 0f), map.MapId);
            researcher = entities.Spawn("MobHuman", adjacent);
            mouse = entities.Spawn("MobMouse2", map.MapCoords);
            entities.System<NPCSystem>().SleepNPC(mouse);
        });

        if (loyaltyFirst)
            await Inject(mouse, loyalty);
        await Inject(mouse, muscle);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.EntityExists(mouse), Is.False);
            var hulks = entities.EntityQueryEnumerator<GeneticHulkMouseComponent>();
            Assert.That(hulks.MoveNext(out hulk, out _), Is.True);
            Assert.That(entities.GetComponent<GenomeComponent>(hulk).Active.Contains(muscle), Is.True);
            EntityUid growth = default;
            var growths = entities.EntityQueryEnumerator<GeneticMouseGrowthComponent, TransformComponent>();
            while (growths.MoveNext(out var growthUid, out _, out var growthXform))
            {
                if (growthXform.ParentUid == hulk)
                    growth = growthUid;
            }
            Assert.That(entities.GetComponent<GeneticsAnimationComponent>(growth).State, Is.EqualTo("mouse-2"));
            Assert.That(entities.GetComponent<GeneticFormVisualComponent>(hulk).FullOpacityAt -
                        entities.GetComponent<GeneticFormVisualComponent>(hulk).RevealAt,
                Is.EqualTo(TimeSpan.FromSeconds(GeneticMouseGrowthComponent.Duration) -
                           TimeSpan.FromSeconds(GeneticMouseGrowthComponent.Handoff)));
            entities.System<NPCSystem>().SleepNPC(hulk);
            AssertAlignment(loyaltyFirst);
            Assert.That(entities.System<GhostRoleSystem>().CanTakeGhost(hulk), Is.True);
            var claim = new TakeGhostRoleEvent(guest);
            entities.EventBus.RaiseLocalEvent(hulk, ref claim);
            Assert.That(claim.TookRole, Is.True);
            AssertMind(loyaltyFirst);
        });

        if (!loyaltyFirst)
        {
            await server.WaitRunTicks(8);
            await Inject(hulk, loyalty);
        }
        await server.WaitAssertion(() =>
        {
            AssertAlignment(true);
            AssertMind(true);
        });
        await pair.CleanReturnAsync();

        async Task Inject(EntityUid target, string gene)
        {
            var syringe = EntityUid.Invalid;
            await server.WaitAssertion(() =>
            {
                syringe = entities.Spawn("GeneticsInjector", map.MapCoords);
                entities.GetComponent<GeneticDoseComponent>(syringe).Traits = [gene];
                Assert.That(entities.System<SharedHandsSystem>().TryPickup(researcher, syringe), Is.True);
                var interaction = new AfterInteractEvent(researcher, syringe, target,
                    new EntityCoordinates(target, Vector2.Zero), canReach: true);
                entities.EventBus.RaiseLocalEvent(syringe, interaction);
                Assert.That(interaction.Handled, Is.True);
            });
            await server.WaitRunTicks((int) Math.Ceiling(3.5 * server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate)));
            await server.WaitAssertion(() => Assert.That(entities.EntityExists(syringe), Is.False));
        }

        void AssertAlignment(bool station)
        {
            var role = entities.GetComponent<GhostRoleComponent>(hulk);
            var factions = entities.System<NpcFactionSystem>();
            Assert.That(role.MindRoles.Single().Id, Is.EqualTo(station ? "MindRoleGeneticsStationMouse" : "MindRoleGeneticsRogueMouse"));
            Assert.That(factions.IsMember(hulk, new ProtoId<NpcFactionPrototype>("NanoTrasen")), Is.EqualTo(station));
            Assert.That(factions.IsMember(hulk, new ProtoId<NpcFactionPrototype>("SimpleHostile")), Is.EqualTo(!station));
            Assert.That(entities.HasComponent<RatKingComponent>(hulk), Is.False);
        }

        void AssertMind(bool station)
        {
            Assert.That(entities.System<MindSystem>().TryGetMind(hulk, out _, out var mind), Is.True);
            Assert.That(mind!.UserId, Is.EqualTo(guest.UserId));
            Assert.That(mind.RoleType.Id, Is.EqualTo(station ? "Neutral" : "SoloAntagonist"));
            var roles = mind.MindRoleContainer.ContainedEntities
                .Select(uid => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID)
                .Where(id => id is "MindRoleGeneticsStationMouse" or "MindRoleGeneticsRogueMouse" or "MindRoleGhostRoleFreeAgentHarmless");
            Assert.That(roles, Is.EqualTo(new[] { station ? "MindRoleGeneticsStationMouse" : "MindRoleGeneticsRogueMouse" }));
        }
    }

    [TestCase("MobCorgi", "GeneticsHonkGland", "GeneticsPeelShed", "MobCorgiMouse", "ActionGeneticsHonk", "ActionGeneticsPeel")]
    [TestCase("MobCatCalico", "GeneticsVacuumAdaptation", "GeneticsLanternGland", "MobCatSpace", "ActionGeneticsLight", null)]
    public async Task MixedMorphogeneticsDoseProducesAnAnimalWithTheCombinedPhenotype(string subject, string first,
        string second, string result, string firstAction, string secondAction)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        MindComponent mind = null;
        var original = EntityUid.Invalid;
        var syringe = EntityUid.Invalid;
        var tickRate = server.ResolveDependency<IConfigurationManager>().GetCVar(CVars.NetTickrate);

        await server.WaitAssertion(() =>
        {
            original = entities.Spawn(subject, map.MapCoords);
            var researcher = entities.Spawn("MobHuman", map.MapCoords);
            var minds = entities.System<MindSystem>();
            var owner = minds.CreateMind(null, "Subject");
            minds.TransferTo(owner.Owner, original);
            mind = owner.Comp;
            entities.System<NPCSystem>().SleepNPC(original);
            syringe = entities.Spawn("GeneticsInjector", map.MapCoords);
            entities.GetComponent<GeneticDoseComponent>(syringe).Traits = [first, second];
            Assert.That(entities.System<SharedHandsSystem>().TryPickup(researcher, syringe), Is.True);
            var interaction = new AfterInteractEvent(researcher, syringe, original,
                new EntityCoordinates(original, Vector2.Zero), canReach: true);
            entities.EventBus.RaiseLocalEvent(syringe, interaction);
            Assert.That(interaction.Handled, Is.True);
        });

        await server.WaitRunTicks((int) Math.Ceiling(3.5 * tickRate));
        await server.WaitAssertion(() =>
        {
            var mob = mind.OwnedEntity!.Value;
            Assert.That(entities.EntityExists(syringe), Is.False);
            Assert.That(entities.EntityExists(original), Is.False);
            Assert.That(entities.GetComponent<MetaDataComponent>(mob).EntityPrototype?.ID, Is.EqualTo(result));
            var genome = entities.GetComponent<GenomeComponent>(mob);
            Assert.That(genome.Phenotypes.Contains(first) && genome.Phenotypes.Contains(second), Is.True);
            Assert.That(genome.Actions[firstAction], Is.Not.Null);
            if (secondAction != null)
            {
                var action = genome.Actions[secondAction];
                Assert.That(action, Is.Not.Null);
                var peel = new GeneticPeelActionEvent
                {
                    Performer = mob,
                    Action = (action!.Value, entities.GetComponent<ActionComponent>(action.Value)),
                };
                entities.EventBus.RaiseLocalEvent(mob, peel);
                Assert.That(peel.Handled, Is.True);
                Assert.That(entities.EntityQuery<MetaDataComponent>()
                    .Any(meta => meta.EntityPrototype?.ID == "GeneticsBananaPeel"), Is.True);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RemovingOneHeadLeavesTheOtherPlayerAlive()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        var mainPlayer = await server.AddDummySession();
        EntityUid body = default;
        EntityUid successor = default;
        EntityUid originalMind = default;
        EntityUid security = default;
        EntityUid? originalHead = null;
        NetEntity netBody = default;
        NetEntity netHead = default;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = new MapCoordinates(Vector2.Zero, map.MapId);
            body = entities.Spawn("MobHuman", at);
            var genome = entities.AddComponent<GenomeComponent>(body);
            var genetics = entities.System<GeneticsSystem>();
            var minds = entities.System<MindSystem>();
            var wounds = entities.System<LimbWoundSystem>();
            var inventory = entities.System<InventorySystem>();
            var alive = entities.System<MobStateSystem>();
            server.CfgMan.SetCVar(CVars.NetPVS, true);
            server.CfgMan.SetCVar(CVars.ThreadParallelCount, 1);
            var first = minds.CreateMind(mainPlayer.UserId, "Первый");
            originalMind = first.Owner;
            minds.TransferTo(first.Owner, body, mind: first.Comp);
            server.PlayerMan.SetStatus(mainPlayer, SessionStatus.InGame);
            genetics.ApplyAnatomy(body, genome, new GenomeAnatomy(2, 2, 2));
            var phenotype = entities.GetComponent<GeneticPhenotypeComponent>(body);
            originalHead = phenotype.PrimaryHead;
            var firstGuestHead = phenotype.SecondaryHeads.Single();
            Assert.That(entities.HasComponent<GhostTakeoverAvailableComponent>(firstGuestHead), Is.True);
            Assert.That(entities.HasComponent<BlockMovementComponent>(firstGuestHead), Is.True);
            var firstGuest = minds.CreateMind(null, "Второй");
            minds.TransferTo(firstGuest.Owner, firstGuestHead, mind: firstGuest.Comp);

            var mainEyes = entities.GetComponent<BlindableComponent>(body);
            entities.System<BlindableSystem>().AdjustEyeDamage((body, mainEyes), mainEyes.MaxDamage);
            Assert.That(mainEyes.IsBlind, Is.True);
            Assert.That(entities.GetComponent<BlindableComponent>(firstGuestHead).IsBlind, Is.False);
            wounds.SeverPart(body, LimbZone.Head, firstGuestHead);
            Assert.That(entities.HasComponent<GhostComponent>(firstGuest.Comp.OwnedEntity!.Value), Is.True);
            Assert.That(first.Comp.OwnedEntity, Is.EqualTo(body));
            Assert.That(alive.IsAlive(body), Is.True);

            genetics.ApplyAnatomy(body, genome, new GenomeAnatomy(4, 4, 2));
            var hands = entities.System<SharedHandsSystem>();
            var grip = hands.EnumerateHands(body).First(name => name.Contains("genetic-arm-0-", StringComparison.Ordinal));
            var tool = entities.Spawn("Crowbar", at);
            Assert.That(hands.TryPickup(body, tool, grip, checkActionBlocker: false), Is.True);
            successor = phenotype.SecondaryHeads.Single();
            var ghost = entities.Spawn("MobObserver", at);
            var sleeper = minds.CreateMind(player.UserId, "Следующий");
            minds.TransferTo(sleeper, ghost);
            var roleId = entities.GetComponent<GhostRoleComponent>(successor).Identifier;
            Assert.That(entities.System<GhostRoleSystem>().Takeover(player, roleId), Is.True);
            Assert.That(player.AttachedEntity, Is.EqualTo(successor));
            var medical = entities.Spawn("ClothingEyesHudMedical", at);
            security = entities.Spawn("ClothingEyesHudSecurity", at);
            Assert.That(inventory.TryEquip(body, medical, "eyes", force: true), Is.True);
            Assert.That(inventory.TryEquip(successor, security, "eyes", force: true), Is.True);
            netBody = entities.GetNetEntity(body);
            netHead = entities.GetNetEntity(successor);
        });

        await pair.RunTicksSync(30);
        await pair.Client.WaitAssertion(() =>
        {
            var entities = pair.Client.EntMan;
            var head = entities.GetEntity(netHead);
            var human = entities.GetEntity(netBody);
            Assert.That(entities.GetComponent<EyeComponent>(head).Target, Is.EqualTo(human));
            Assert.That(entities.GetComponent<BlindableComponent>(head).IsBlind, Is.False);
            Assert.That(entities.System<ShowHealthIconsSystem>().IsActive, Is.True);
            Assert.That(entities.System<ShowJobIconsSystem>().IsActive, Is.True);

            var extraSlots = entities.GetComponent<Content.Client.Inventory.InventorySlotsComponent>(human).SlotData;
            Assert.That(extraSlots.ContainsKey(new GeneticEquipmentSlot("gloves", 0).Name), Is.True);
            Assert.That(extraSlots.ContainsKey(new GeneticEquipmentSlot("shoes", 0).Name), Is.True);
            Assert.That(extraSlots.ContainsKey(new GeneticEquipmentSlot("head", 0).Name), Is.True);

            var sprite = entities.GetComponent<Robust.Client.GameObjects.SpriteComponent>(human);
            var layers = entities.System<Robust.Client.GameObjects.SpriteSystem>();
            Assert.That(layers.LayerMapTryGet((human, sprite), "genetic-head-0", out var extraHead, false), Is.True);
            Assert.That(sprite[extraHead].Rotation, Is.Not.EqualTo(Angle.Zero));
            AssertJoint("genetic-arm-0", "genetic-hand-0");
            AssertJoint("genetic-leg-0", "genetic-foot-0");
            var hands = entities.System<SharedHandsSystem>();
            var hand = hands.EnumerateHands(human).First(name => name.Contains("genetic-arm-0-", StringComparison.Ordinal));
            Assert.That(hands.TryGetHeldItem(human, hand, out _), Is.True, hand);
            var grips = entities.GetComponent<Content.Client.DeadSpace.Genetics.GeneticSpriteLayersComponent>(human).Held;
            Assert.That(grips.ContainsKey(0), Is.True);
            Assert.That(grips[0], Is.Not.Empty);
            AssertJoint("genetic-hand-0", grips[0].First());

            void AssertJoint(string limb, string extremity)
            {
                Assert.That(layers.LayerMapTryGet((human, sprite), limb, out var limbLayer, false), Is.True);
                Assert.That(layers.LayerMapTryGet((human, sprite), extremity, out var extremityLayer, false), Is.True);
                Assert.That(sprite[limbLayer].Rotation, Is.Not.EqualTo(Angle.Zero));
                Assert.That(sprite[extremityLayer].Rotation, Is.EqualTo(sprite[limbLayer].Rotation));
                Assert.That(sprite.LayerData[extremityLayer].Offset, Is.EqualTo(sprite.LayerData[limbLayer].Offset));
            }
        });

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            Assert.That(player.ViewSubscriptions, Does.Contain(body));
            Assert.That(minds.TryGetMind(player, out var mindId, out var mind), Is.True);
            Assert.That(entities.System<GhostSystem>().OnGhostAttempt(mindId, true, viaCommand: true, mind: mind), Is.True);
            Assert.That(entities.HasComponent<GhostComponent>(player.AttachedEntity), Is.True);
            Assert.That(mainPlayer.AttachedEntity, Is.EqualTo(body));
            Assert.That(player.ViewSubscriptions, Does.Not.Contain(body));
        });

        await pair.RunTicksSync(15);
        await server.WaitAssertion(() =>
        {
            server.System<MindSystem>().UnVisit(player);
            Assert.That(player.AttachedEntity, Is.EqualTo(successor));
            Assert.That(player.ViewSubscriptions, Does.Contain(body));
        });

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var wounds = entities.System<LimbWoundSystem>();
            var phenotype = entities.GetComponent<GeneticPhenotypeComponent>(body);
            var first = entities.GetComponent<MindComponent>(originalMind);
            Assert.That(wounds.Amputate(body, LimbZone.Head, Vector2.Zero), Is.True);
            Assert.That(entities.HasComponent<GhostComponent>(first.OwnedEntity!.Value), Is.True);
            Assert.That(player.AttachedEntity, Is.EqualTo(body));
            Assert.That(phenotype.PrimaryHead, Is.EqualTo(successor).And.Not.EqualTo(originalHead));
            Assert.That(entities.GetComponent<BlindableComponent>(body).IsBlind, Is.False);
            Assert.That(phenotype.SecondaryHeads, Is.Empty);
            Assert.That(entities.System<InventorySystem>().TryGetSlotEntity(successor, "eyes", out var glasses), Is.True);
            Assert.That(glasses, Is.EqualTo(security));
            Assert.That(entities.System<MobStateSystem>().IsAlive(body), Is.True);
        });

        await pair.RunTicksSync(15);
        await pair.Client.WaitAssertion(() =>
        {
            var entities = pair.Client.EntMan;
            Assert.That(entities.System<ShowHealthIconsSystem>().IsActive, Is.False);
            Assert.That(entities.System<ShowJobIconsSystem>().IsActive, Is.True);
        });

        await server.RemoveDummySession(mainPlayer);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChamberKeepsPulseResearchTreatmentAndServiceAccessConsistent()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = new MapCoordinates(Vector2.Zero, map.MapId);
            var (machine, capsule) = SpawnDevices(entities, at);
            var operatorUid = entities.Spawn("MobHuman", new MapCoordinates(new Vector2(0, 0.8f), map.MapId));
            entities.System<TagSystem>().AddTag(operatorUid, InstantDoAfters);
            var card = entities.Spawn("ResearchIDCard", at);
            var first = entities.Spawn("MobMonkey", at);
            var second = entities.Spawn("MobMonkey", at);
            var containers = entities.System<SharedContainerSystem>();
            var ui = entities.System<UserInterfaceSystem>();
            var key = GeneticsUiKey.Laboratory;

            Assert.That(entities.System<SharedHandsSystem>().TryPickup(operatorUid, card), Is.True);
            Assert.That(containers.TryGetContainer(capsule, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(first, slot!), Is.True);
            Assert.That(ui.TryOpenUi(machine, key, operatorUid), Is.True);
            Assert.That(ui.TryGetUiState<GeneticsState>(machine, key, out var state), Is.True);

            const string trait = "GeneticsClotMesh";
            var location = Array.FindIndex(entities.System<GeneticsSystem>().GetSequenceLayout(first),
                locus => locus.Trait?.ID == trait);
            Assert.That(containers.RemoveEntity(capsule, first), Is.True);
            Assert.That(containers.Insert(second, slot!), Is.True);
            Send(state!, GeneticsAction.PulseSegment, segment: location, digit: 0, strength: 4);
            var secondGenome = entities.GetComponent<GenomeComponent>(second);
            Assert.That(secondGenome.Active.Contains(trait), Is.False);
            Send(State(), GeneticsAction.PulseSegment, segment: location, digit: 7);
            Assert.That(secondGenome.Active.Contains(trait), Is.False);
            Send(State(), GeneticsAction.PulseSegment, segment: location, digit: 0, strength: 4);
            Assert.That(secondGenome.Active.Contains(trait), Is.True);
            Assert.That(State().Pulse?.Locus, Is.EqualTo(trait));
            Assert.That(entities.GetComponent<GeneticPhenotypeComponent>(second).Bleed, Is.LessThan(1f));
            Assert.That(ui.TryGetUiState<GeneticsState>(machine, key, out var expressed), Is.True);
            Send(expressed!, GeneticsAction.PulseSegment, segment: location, digit: 0, strength: 4);
            Assert.That(entities.GetComponent<GeneticPhenotypeComponent>(second).Bleed, Is.EqualTo(1f));

            Assert.That(containers.RemoveEntity(capsule, second), Is.True);
            var subject = entities.Spawn("MobHuman", at);
            Assert.That(containers.Insert(subject, slot!), Is.True);
            var appearance = entities.GetComponent<HumanoidAppearanceComponent>(subject);
            var scale = entities.System<SharedScaleVisualsSystem>();
            var originalScale = scale.GetSpriteScale(subject);

            Assert.That(ui.TryGetUiState<GeneticsState>(machine, key, out var person), Is.True);
            Send(person!, GeneticsAction.Pigment, layer: HumanoidVisualLayers.Eyes, pigment: "#DE4077");
            Assert.That(appearance.EyeColor, Is.EqualTo(Color.FromHex("#DE4077")));
            Assert.That(ui.TryGetUiState<GeneticsState>(machine, key, out var painted), Is.True);
            Send(painted!, GeneticsAction.Shape, shape: 2);
            Assert.That(scale.GetSpriteScale(subject), Is.EqualTo(originalScale));

            const string lantern = "GeneticsLanternGland";
            var lanternAddress = Array.FindIndex(entities.System<GeneticsSystem>().GetSequenceLayout(subject),
                locus => locus.Trait?.ID == lantern);
            Send(State(), GeneticsAction.PulseSegment, segment: lanternAddress, digit: 0, strength: 4);
            var genome = entities.GetComponent<GenomeComponent>(subject);
            Assert.That(genome.Active.Contains(lantern), Is.True);

            var sampleSolutions = entities.System<SharedSolutionContainerSystem>();
            var mixed = DrawBlood(first);
            DrawBlood(second, mixed);
            Assert.That(sampleSolutions.TryGetSolution(mixed, "injector", out _, out var mixedContents), Is.True);
            var mixedVolume = mixedContents!.Volume;
            Deposit(mixed);
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-blood-mixed"));
            Assert.That(mixedContents.Volume, Is.EqualTo(mixedVolume));

            var contaminated = DrawBlood(first);
            Assert.That(sampleSolutions.TryGetSolution(contaminated, "injector", out var contaminatedSolution, out var contaminatedContents), Is.True);
            Assert.That(sampleSolutions.TryAddReagent(contaminatedSolution!.Value, "Water", 1), Is.True);
            var contaminatedVolume = contaminatedContents!.Volume;
            Deposit(contaminated);
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-blood-contaminated"));
            Assert.That(contaminatedContents.Volume, Is.EqualTo(contaminatedVolume));
            Assert.That(State().Donors, Is.Zero);

            var pure = DrawBlood(first);
            DrawBlood(first, pure);
            Deposit(pure);
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-filed"));
            Assert.That(sampleSolutions.TryGetSolution(pure, "injector", out _, out var drainedContents), Is.True);
            Assert.That(drainedContents!.Volume, Is.EqualTo(FixedPoint2.Zero));
            Deposit(DrawBlood(first));
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-duplicate-donor"));
            Assert.That(State().Donors, Is.EqualTo(1));
            Assert.That(State().Samples, Is.EqualTo(new[] { GeneticLineage.Fauna }));
            entities.System<GeneticsSystem>().GetSequenceLayout(operatorUid);
            entities.GetComponent<GenomeComponent>(operatorUid).Affinity = GeneticLineage.Dermal;
            Deposit(DrawBlood(operatorUid));

            foreach (var (species, fluid) in new[] { ("MobDiona", "Sap"), ("MobSlimePerson", "Slime") })
            {
                var sample = DrawBlood(entities.Spawn(species, at));
                Assert.That(sampleSolutions.TryGetSolution(sample, "injector", out _, out var contents), Is.True);
                Assert.That(contents!.ContainsPrototype(fluid), Is.True);
                Deposit(sample);
                Assert.That(State().Status, Is.EqualTo((LocId) "genetics-filed"));
            }

            Send(State(), GeneticsAction.PulseSegment, segment: lanternAddress, digit: 7);
            Assert.That(genome.Active.Contains(lantern), Is.True);
            var workbench = entities.GetComponent<GeneticsWorkbenchComponent>(machine);
            Write(lanternAddress, "02000000");
            Assert.That(genome.Active, Is.Empty);
            Write(lanternAddress, "82000000");
            Write(location, "82000000");
            Assert.That(genome.Active.Select(id => id.Id), Is.EquivalentTo(new[] { lantern, trait }));
            var action = genome.Actions["ActionGeneticsLight"];
            Assert.That(action, Is.Not.Null);
            var activate = new GeneticLightActionEvent
            {
                Action = (action!.Value, entities.GetComponent<ActionComponent>(action.Value)),
                Performer = subject,
            };
            entities.EventBus.RaiseLocalEvent(subject, activate);
            Assert.That(genome.Light, Is.Not.Null);
            Assert.That(genome.Strain, Is.GreaterThan(0));
            Write(lanternAddress, "02000000");
            Write(location, "02000000");
            Assert.That(genome.Actions, Is.Empty);
            Assert.That(genome.Light, Is.Null);

            Write(location, "83050500");
            var circuit = genome.Circuits[trait];
            Assert.That(genome.Phenotypes, Is.Empty);
            var damage = new DamageSpecifier { DamageDict = { ["Blunt"] = 6 } };
            entities.System<DamageableSystem>().TryChangeDamage(subject, damage, ignoreResistances: true);
            Assert.That(genome.Phenotypes.Contains(trait), Is.True);
            Assert.That(circuit.Driver, Is.EqualTo(GeneDriver.Trauma));

            var donorEyes = Color.FromHex("#DE4077");
            var donorSize = new Vector2(1.13f, 0.88f);
            appearance.EyeColor = donorEyes;
            scale.SetSpriteScale(subject, donorSize);
            Send(State(), GeneticsAction.ScanGenome, buffer: 1);
            var forensic = entities.GetComponent<DnaComponent>(subject).DNA;
            var fingerprint = entities.GetComponent<FingerprintComponent>(subject).Fingerprint;
            Assert.That(containers.RemoveEntity(capsule, subject), Is.True);
            var recipient = entities.Spawn("MobHuman", at);
            var recipientSize = new Vector2(0.96f, 1.07f);
            scale.SetSpriteScale(recipient, recipientSize);
            Assert.That(containers.Insert(recipient, slot!), Is.True);
            Assert.That(entities.System<GeneticsSystem>().PayForGrowth(machine, subject, new GenomeAnatomy(3, 2)),
                Is.EqualTo("genetics-incubator-missing"));
            var incubator = entities.SpawnAtPosition("GeneticIncubator", map.GridCoords);
            entities.RemoveComponent<Content.Server.Power.Components.ApcPowerReceiverComponent>(incubator);
            entities.System<SharedTransformSystem>().AnchorEntity(incubator);
            var biomass = entities.System<Content.Server.Materials.MaterialStorageSystem>();
            Send(State(), GeneticsAction.RewriteGenome, buffer: 1, transfer: GenomeTransfer.Full);
            Assert.That(State().Status.Id, Is.EqualTo("genetics-incubator-short"));
            Assert.That(biomass.TryChangeMaterialAmount(incubator, "Biomass", 12), Is.True);
            Send(State(), GeneticsAction.RewriteGenome, buffer: 1, transfer: GenomeTransfer.Full);
            Assert.That(biomass.GetMaterialAmount(incubator, "Biomass"), Is.Zero);
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(recipient).EyeColor, Is.EqualTo(donorEyes));
            Assert.That(scale.GetSpriteScale(recipient), Is.EqualTo(recipientSize));
            Assert.That(entities.GetComponent<DnaComponent>(recipient).DNA, Is.EqualTo(forensic));
            Assert.That(entities.GetComponent<FingerprintComponent>(recipient).Fingerprint, Is.EqualTo(fingerprint));
            Assert.That(entities.GetComponent<GenomeComponent>(recipient).Circuits[trait], Is.EqualTo(circuit));
            Assert.That(entities.GetComponent<GenomeComponent>(recipient).Phenotypes.Contains(trait), Is.False);

            Send(State(), GeneticsAction.ExportGenome, buffer: 1);
            var cassettes = entities.EntityQueryEnumerator<GenomeCassetteComponent>();
            Assert.That(cassettes.MoveNext(out var cassetteUid, out var cassette), Is.True);
            Assert.That(cassette.Record?.Barcode, Is.EqualTo(genome.Barcode));
            Send(State(), GeneticsAction.ClearGenome, buffer: 1);
            var insertCassette = new InteractUsingEvent(operatorUid, cassetteUid, machine, new EntityCoordinates(machine, Vector2.Zero));
            entities.EventBus.RaiseLocalEvent(machine, insertCassette);
            Assert.That(insertCassette.Handled, Is.True);
            Assert.That(State().Records[0]?.Label, Is.EqualTo(entities.GetComponent<MetaDataComponent>(subject).EntityName));

            workbench.NextPrint = TimeSpan.Zero;
            const GeneticsAction removedCloneAction = (GeneticsAction) 24;
            Send(State(), removedCloneAction);
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-unavailable"));
            Assert.That(containers.RemoveEntity(capsule, recipient), Is.True);
            Assert.That(containers.Insert(subject, slot!), Is.True);

            var scaffold = Array.FindIndex(entities.System<GeneticsSystem>().GetSequenceLayout(subject),
                locus => locus.Trait?.ID == "GeneticsMorphogenicScaffold");
            Write(scaffold, "82000000");
            Send(State(), GeneticsAction.Grow, layer: HumanoidVisualLayers.LArm);
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-incubator-short"));
            var scanner = entities.EntityQueryEnumerator<LimbFleshComponent, BodyPartComponent>();
            var grownArm = false;
            while (scanner.MoveNext(out _, out var flesh, out var part))
            {
                if (part.PartType == BodyPartType.Arm && part.Symmetry == BodyPartSymmetry.Left && flesh.Donor == State().Patient)
                    grownArm = true;
            }
            Assert.That(grownArm, Is.False);

            const string shield = "GeneticsFlashShield";
            var sequenceSystem = entities.System<GeneticsSystem>();
            var layout = sequenceSystem.GetSequenceLayout(subject);
            var armsAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Arms);
            var legsAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Legs);
            var headsAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Heads);
            var eyesAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Eyes);
            var eyeCountAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.EyeCount);
            var ageAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Age);
            var sexAddress = Array.FindIndex(layout, locus => locus.Kind == GeneticsSystem.SequenceKind.Sex);
            var shieldAddress = Array.FindIndex(layout, locus => locus.Trait?.ID == shield);
            var slowAddress = Array.FindIndex(layout, locus => locus.Trait?.ID == "GeneticsSlowFibers");
            Assert.That(State().Segments, Has.Length.EqualTo(layout.Length));
            Assert.That(State().Segments.All(code => code.Length == 8 && code.All(char.IsAsciiHexDigit)), Is.True);
            var initial = State().Anatomy;
            Send(State(), GeneticsAction.PulseSegment, segment: armsAddress, digit: 8);
            Assert.That(State().Anatomy, Is.EqualTo(initial));
            Assert.That(State().Status, Is.EqualTo((LocId) "genetics-sequence-invalid"));
            Send(State(), GeneticsAction.PulseSegment, segment: layout.Length, digit: 0);
            Assert.That(State().Anatomy, Is.EqualTo(initial));
            var beforePulse = State().Segments[armsAddress];
            var radiation = entities.GetComponent<DamageableComponent>(subject).Damage.DamageDict.GetValueOrDefault("Radiation");
            Send(State(), GeneticsAction.PulseSegment, segment: armsAddress, digit: 6, strength: 4, focus: GeneticsBeamMode.Scattered);
            var pulseCode = State().Segments[armsAddress];
            var impacted = Enumerable.Range(0, 8).Where(index => beforePulse[index] != pulseCode[index]).ToArray();
            Assert.That(impacted, Is.EqualTo(new[] { 6 }));
            Assert.That(State().Status.Id, Is.EqualTo("genetics-sequence-recorded"));
            Assert.That(State().Anatomy, Is.EqualTo(initial));
            Assert.That(entities.GetComponent<DamageableComponent>(subject).Damage.DamageDict["Radiation"], Is.GreaterThan(radiation));
            Write(shieldAddress, "82000000");
            Assert.That(entities.HasComponent<FlashImmunityComponent>(subject), Is.True);
            Write(slowAddress, "84000100");
            Assert.That(entities.GetComponent<GeneticPhenotypeComponent>(subject).Sprint, Is.LessThan(1));
            Write(slowAddress, "04000100");
            Write(shieldAddress, "02000000");
            Assert.That(entities.HasComponent<FlashImmunityComponent>(subject), Is.False);
            Write(shieldAddress, "82000000");
            Assert.That(State().CanEditAnatomy, Is.True);
            Assert.That(biomass.TryChangeMaterialAmount(incubator, "Biomass", 1000), Is.True);
            Write(armsAddress, "08000000");
            Assert.That(biomass.GetMaterialAmount(incubator, "Biomass"), Is.EqualTo(1000 - 6 * 13));
            Write(legsAddress, "03000000");
            Write(headsAddress, "02000000");
            Write(eyesAddress, "4499CC00");
            Assert.That(appearance.EyeColor, Is.EqualTo(Color.FromHex("#4499CC")));
            Write(eyeCountAddress, "05000000");
            Assert.That(entities.GetComponent<GeneticPhenotypeComponent>(subject).EyeCount, Is.EqualTo(5));
            Write(eyeCountAddress, "02000000");
            Write(ageAddress, "00000012");
            Assert.That(appearance.Age, Is.EqualTo(18));
            Write(ageAddress, "0000003A");
            Assert.That(appearance.Age, Is.EqualTo(58));
            var nextSex = appearance.Sex == Sex.Female ? Sex.Male : Sex.Female;
            Write(sexAddress, $"{(int) nextSex:X2}000000");
            Assert.That(appearance.Sex, Is.EqualTo(nextSex));
            Assert.That(appearance.Gender, Is.EqualTo(nextSex == Sex.Male ? Gender.Male : Gender.Female));
            var body = entities.System<SharedBodySystem>();
            var hands = entities.GetComponent<HandsComponent>(subject);
            var handsSystem = entities.System<SharedHandsSystem>();
            Assert.That(hands.Count, Is.EqualTo(4));
            Assert.That(State().Anatomy, Is.EqualTo(new GenomeAnatomy(8, 3, 2)));
            Assert.That(body.GetBodyChildrenOfType(subject, BodyPartType.Head).Count(), Is.EqualTo(2));
            var phenotype = entities.GetComponent<GeneticPhenotypeComponent>(subject);
            Assert.That(BitOperations.PopCount((uint) phenotype.Appendages.AtrophiedArms), Is.EqualTo(4));
            Assert.That(phenotype.HungerRate, Is.GreaterThan(2f));
            var extraHand = handsSystem.EnumerateHands(subject).First(name => name.Contains("genetic-arm", StringComparison.Ordinal));
            var held = entities.Spawn("ResearchIDCard", at);
            Assert.That(handsSystem.TryPickup(subject, held, extraHand, checkActionBlocker: false), Is.True);

            for (var legs = 4; legs <= 6; legs++)
            {
                var arrangement = new GenomeAnatomy(8, legs, 2);
                Write(legsAddress, $"{legs:X2}000000");
                Assert.That(State().Anatomy, Is.EqualTo(arrangement));
                Assert.That(body.GetBodyChildrenOfType(subject, BodyPartType.Leg).Count(), Is.EqualTo(legs));
                Assert.That(handsSystem.IsHolding(subject, held), Is.True);
            }

            Send(State(), GeneticsAction.ScanGenome, buffer: 2);
            Assert.That(State().Records[2]?.Anatomy, Is.EqualTo(new GenomeAnatomy(8, 6, 2)));
            Write(armsAddress, "01000000");
            Write(legsAddress, "00000000");
            Write(headsAddress, "01000000");
            Assert.That(hands.Count, Is.EqualTo(1));
            Assert.That(handsSystem.IsHolding(subject, held), Is.False);
            Assert.That(body.GetBodyChildrenOfType(subject, BodyPartType.Leg), Is.Empty);
            Write(armsAddress, "02000000");
            Write(legsAddress, "02000000");
            Assert.That(State().Anatomy, Is.EqualTo(new GenomeAnatomy(2, 2)));
            var priorBiomass = biomass.GetMaterialAmount(incubator, "Biomass");
            Send(State(), GeneticsAction.RewriteGenome, buffer: 2, transfer: GenomeTransfer.Structural);
            Assert.That(biomass.GetMaterialAmount(incubator, "Biomass"), Is.EqualTo(priorBiomass - 10 * 13 - 18));
            Assert.That(hands.Count, Is.EqualTo(4));
            Assert.That(State().Anatomy, Is.EqualTo(new GenomeAnatomy(8, 6, 2)));
            Assert.That(entities.HasComponent<FlashImmunityComponent>(subject), Is.True);
            Write(armsAddress, "02000000");
            Write(legsAddress, "02000000");
            Write(headsAddress, "01000000");
            Write(shieldAddress, "02000000");
            Assert.That(hands.Count, Is.EqualTo(2));
            Assert.That(handsSystem.IsHolding(subject, held), Is.False);
            Assert.That(body.GetBodyChildrenOfType(subject, BodyPartType.Leg).Count(), Is.EqualTo(2));
            Assert.That(entities.HasComponent<FlashImmunityComponent>(subject), Is.False);

            var covertKey = GeneticsUiKey.Covert;
            Assert.That(ui.TryOpenUi(machine, covertKey, operatorUid), Is.False);
            var emag = new GotEmaggedEvent(operatorUid, EmagType.Interaction);
            entities.EventBus.RaiseLocalEvent(machine, ref emag);
            Assert.That(emag.Handled, Is.True);
            Assert.That(ui.TryOpenUi(machine, covertKey, operatorUid), Is.True);
            Assert.That(ui.TryGetUiState<GeneticsState>(machine, covertKey, out _), Is.False);

            const string seal = "GeneticsBlackSeal";
            var serviceLoci = server.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<GeneticTraitPrototype>()
                .Where(entry => entry.Trigger != GeneticTrigger.Immediate && !entry.Morphogenic)
                .OrderBy(entry => entry.ID, StringComparer.Ordinal).ToArray();
            var hiddenAddress = Array.FindIndex(serviceLoci, entry => entry.ID == seal);
            Assert.That(hiddenAddress, Is.GreaterThanOrEqualTo(0));
            PulseService();
            Assert.That(workbench.Covert.Pulse?.Locus, Is.EqualTo(seal));
            Assert.That(State().Pulse?.Locus, Is.Not.EqualTo(seal));
            Assert.That(genome.Latent.ContainsKey(seal), Is.True);
            PulseService();
            Assert.That(genome.Latent.ContainsKey(seal), Is.False);

            var paired = entities.Spawn("GeneticsSignalTransmitter", at);
            var unpaired = entities.Spawn("GeneticsSignalTransmitter", at);
            entities.GetComponent<GeneticsTransmitterComponent>(paired).Target = subject;
            entities.GetComponent<GeneticsTransmitterComponent>(unpaired).Target = subject;
            genome.Latent.Add(seal, TimeSpan.Zero);
            genome.Receivers.Add(seal, paired);
            entities.EventBus.RaiseLocalEvent(unpaired, new UseInHandEvent(operatorUid));
            Assert.That(genome.Latent.ContainsKey(seal), Is.True);
            entities.EventBus.RaiseLocalEvent(paired, new UseInHandEvent(operatorUid));
            Assert.That(genome.Active.Contains(seal), Is.True);
            PulseService();
            Assert.That(genome.Active.Contains(seal), Is.False);

            genome.Lineage = GenomeLineage.Changeling;
            SendService(GeneticsAction.ScanGenome);
            Assert.That(workbench.CovertRecords[0]?.Lineage, Is.EqualTo(GenomeLineage.Changeling));
            Assert.That(workbench.Records[0]?.Lineage, Is.EqualTo(GenomeLineage.None));
            Assert.That(containers.RemoveEntity(capsule, subject), Is.True);
            Assert.That(containers.Insert(recipient, slot!), Is.True);
            SendService(GeneticsAction.RewriteGenome);
            Assert.That(entities.TryGetComponent<ChangelingIdentityComponent>(recipient, out var identity), Is.True);
            Assert.That(identity.ConsumedIdentities.All(entry => entry.Original == recipient), Is.True);

            Assert.That(containers.RemoveEntity(capsule, recipient), Is.True);
            var otherSpecies = entities.Spawn("MobReptilian", at);
            var originalReptilianSize = scale.GetSpriteScale(otherSpecies);
            Assert.That(containers.Insert(otherSpecies, slot!), Is.True);
            var reptilianLayout = sequenceSystem.GetSequenceLayout(otherSpecies);
            var reptilianAddress = Array.FindIndex(reptilianLayout, locus => locus.Kind == GeneticsSystem.SequenceKind.Species);
            var reptilianCode = State().Segments[reptilianAddress];
            Send(State(), GeneticsAction.RewriteGenome, transfer: GenomeTransfer.Full);
            var transformed = ((ContainerSlot) slot!).ContainedEntity!.Value;
            Assert.That(transformed, Is.Not.EqualTo(otherSpecies));
            Assert.That(entities.HasComponent<PolymorphedEntityComponent>(transformed), Is.False);
            var transformedAppearance = entities.GetComponent<HumanoidAppearanceComponent>(transformed);
            Assert.That(transformedAppearance.Species, Is.EqualTo(appearance.Species));
            Assert.That(scale.GetSpriteScale(transformed), Is.EqualTo(originalReptilianSize));
            Assert.That(((ContainerSlot) slot!).ContainedEntity, Is.EqualTo(transformed));
            var inheritedBarcode = State().Barcode;
            var inheritedLayout = sequenceSystem.GetSequenceLayout(transformed);
            Assert.That(inheritedLayout, Is.EqualTo(layout));
            var inheritedSpecies = Array.FindIndex(inheritedLayout, locus => locus.Kind == GeneticsSystem.SequenceKind.Species);
            var inheritedHeads = Array.FindIndex(inheritedLayout, locus => locus.Kind == GeneticsSystem.SequenceKind.Heads);
            Write(inheritedHeads, "02000000");
            Write(inheritedSpecies, reptilianCode);
            var remodeled = ((ContainerSlot) slot!).ContainedEntity;
            Assert.That(remodeled, Is.Not.Null.And.Not.EqualTo(transformed));
            Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(remodeled!.Value).Species.Id, Is.EqualTo("Reptilian"));
            Assert.That(State().Barcode, Is.EqualTo(inheritedBarcode));
            Assert.That(State().Anatomy.Heads, Is.EqualTo(2));

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(machine, key, out var current), Is.True);
                return current!;
            }

            EntityUid DrawBlood(EntityUid donor, EntityUid? syringe = null)
            {
                var used = syringe ?? entities.Spawn("Syringe", at);
                var draw = new InjectorDoAfterEvent();
                var drawArgs = new DoAfterArgs(entities, operatorUid, 0, draw, used, target: donor, used: used);
                Assert.That(entities.System<SharedDoAfterSystem>().TryStartDoAfter(drawArgs), Is.True);
                Assert.That(draw.Handled, Is.True);
                return used;
            }

            void Deposit(EntityUid syringe)
            {
                var deposit = new InteractUsingEvent(operatorUid, syringe, machine, new EntityCoordinates(machine, Vector2.Zero));
                entities.EventBus.RaiseLocalEvent(machine, deposit);
                Assert.That(deposit.Handled, Is.True);
            }

            void Send(GeneticsState current, GeneticsAction action,
                HumanoidVisualLayers layer = default, string pigment = null, int shape = 0,
                int buffer = 0, GenomeTransfer transfer = GenomeTransfer.Species, int segment = -1, int digit = -1,
                int strength = 1, GeneticsBeamMode focus = GeneticsBeamMode.Focused, bool reverse = false)
            {
                var message = new GeneticsMessage(current.Revision, action, null, layer, pigment, shape,
                    buffer: buffer, transfer: transfer, segment: segment, digit: digit,
                    strength: strength, focus: focus, reverse: reverse)
                {
                    Actor = operatorUid,
                    UiKey = key,
                };
                entities.EventBus.RaiseLocalEvent(machine, message);
            }

            void Write(int address, string code)
            {
                for (var digit = 7; digit >= 0; digit--)
                {
                    var target = Convert.ToInt32(code[digit].ToString(), 16);
                    var current = Convert.ToInt32(State().Segments[address][digit].ToString(), 16);
                    var offset = (target - current + 16) % 16;
                    var reverse = offset > 8;
                    if (reverse)
                        offset = 16 - offset;

                    for (var strength = 4; strength >= 1; strength--)
                    {
                        if ((offset & (1 << (strength - 1))) == 0)
                            continue;

                        workbench.PulseCooledAt = TimeSpan.Zero;
                        Send(State(), GeneticsAction.PulseSegment, segment: address, digit: digit, strength: strength, reverse: reverse);
                        Assert.That(State().Pulse?.Contacts, Is.EqualTo(1 << digit));
                    }
                }

                Assert.That(State().Segments[address], Is.EqualTo(code));
                var exposure = entities.GetComponent<DamageableComponent>(subject).Damage.DamageDict.GetValueOrDefault("Radiation");
                var treatment = new DamageSpecifier { DamageDict = { ["Radiation"] = -exposure } };
                entities.System<DamageableSystem>().TryChangeDamage(subject, treatment, ignoreResistances: true);
            }

            void PulseService()
            {
                workbench.PulseCooledAt = TimeSpan.Zero;
                entities.EventBus.RaiseLocalEvent(machine, new GeneticsMessage(workbench.Revision, GeneticsAction.PulseSegment,
                    segment: hiddenAddress, digit: 0, strength: 4, focus: GeneticsBeamMode.Focused)
                {
                    Actor = operatorUid,
                    UiKey = covertKey,
                });
            }

            void SendService(GeneticsAction action)
            {
                entities.EventBus.RaiseLocalEvent(machine, new GeneticsMessage(workbench.Revision, action, transfer: GenomeTransfer.Full)
                {
                    Actor = operatorUid,
                    UiKey = covertKey,
                });
            }
        });

        await pair.CleanReturnAsync();
    }
    private static (EntityUid Console, EntityUid Capsule) SpawnDevices(IEntityManager entities, MapCoordinates at)
    {
        var console = entities.Spawn("GeneticsConsole", at);
        var capsule = entities.Spawn("GeneticsWorkbench", at);
        entities.RemoveComponent<ApcPowerReceiverComponent>(console);
        entities.RemoveComponent<ApcPowerReceiverComponent>(capsule);
        var transform = entities.System<SharedTransformSystem>();
        Assert.That(transform.AnchorEntity(console), Is.True);
        Assert.That(transform.AnchorEntity(capsule), Is.True);
        entities.System<DeviceLinkSystem>().LinkDefaults(null, console, capsule);
        return (console, capsule);
    }

}
