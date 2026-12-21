// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Surgery;
using Content.Client.Power;
using Content.IntegrationTests.Tests.Movement;
using Content.Server.DeadSpace.Surgery;
using Content.Server.Power.EntitySystems;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Autopsy;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.DragDrop;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.DeadSpace.Limbs;

public sealed class SurgeryDisplayTest : MovementTest
{
    private void CheckLayer(Enum key, string expected)
    {
        var uid = CTarget.Value;
        var sprites = Client.System<SpriteSystem>();
        var layer = sprites.LayerMapGet(uid, key);
        var sprite = CEntMan.GetComponent<SpriteComponent>(uid);
        Assert.That(sprite[layer].Visible, Is.EqualTo(expected != null), key.ToString());
        if (expected != null)
            Assert.That(sprites.LayerGetRsiState(uid, layer).ToString(), Is.EqualTo(expected));
    }

    [Test]
    public async Task OrganPickerOnlyDragsFromHeader()
    {
        var view = new Vector2(960, 540);
        var origin = new Vector2(500, 140);
        SurgeryOrganPicker picker = null;
        await Client.WaitAssertion(() =>
        {
            var root = new LayoutContainer();
            picker = new SurgeryOrganPicker(new SurgeryField());
            root.AddChild(picker);
            root.Measure(view);
            root.Arrange(UIBox2.FromDimensions(Vector2.Zero, view));
            picker.Place(origin, view);
        });

        Task Click(BoundKeyState state, Vector2 at) =>
            Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick, state, default, false, at, at));

        var tissue = new Vector2(70, 100);
        await Click(BoundKeyState.Down, tissue);
        await Client.WaitAssertion(() => Assert.That(picker.Dragging, Is.False));
        await Click(BoundKeyState.Up, tissue);
        var header = new Vector2(65, 14);
        await Click(BoundKeyState.Down, header);
        await Client.WaitAssertion(() =>
        {
            Assert.That(picker.Dragging, Is.True);
            picker.DragTo(new Vector2(100, 90));
            Assert.That(picker.Position, Is.EqualTo(new Vector2(35, 76)));
            picker.DragTo(view + new Vector2(60, 90));
            Assert.That(picker.Position, Is.EqualTo(view - picker.MinSize));
        });
        await Click(BoundKeyState.Up, header);
        await Client.WaitAssertion(() =>
        {
            Assert.That(picker.Dragging, Is.False);
            picker.Place(origin, view);
            Assert.That(picker.Position, Is.EqualTo(view - picker.MinSize));
            picker.ResetPlacement();
            picker.Place(origin, view);
            Assert.That(picker.Position, Is.EqualTo(origin));
            picker.Orphan();
        });
    }

    [Test]
    public async Task RotTintFollowsInfectionAndClearsAfterTreatment()
    {
        await SpawnTarget("MobHuman", PlayerCoords);
        await RunTicks(6);

        void CheckArm(bool infected)
        {
            Client.System<SurgeryClientSystem>().FrameUpdate(0.016f);
            var uid = CTarget.Value;
            var sprite = CEntMan.GetComponent<SpriteComponent>(uid);
            var skin = CEntMan.GetComponent<HumanoidAppearanceComponent>(uid).SkinColor;
            var layer = Client.System<SpriteSystem>().LayerMapGet(uid, HumanoidVisualLayers.LArm);
            Assert.That(sprite[layer].Color != skin, Is.EqualTo(infected));
        }

        await Server.WaitAssertion(() =>
        {
            var infection = SEntMan.EnsureComponent<SurgeryInfectionComponent>(STarget.Value);
            infection.Rotting.Add(LimbZone.ArmLeft);
            SEntMan.Dirty(STarget.Value, infection);
        });
        await RunTicks(6);
        await Client.WaitAssertion(() => CheckArm(true));
        await Server.WaitAssertion(() =>
        {
            var infection = SEntMan.GetComponent<SurgeryInfectionComponent>(STarget.Value);
            infection.Rotting.Clear();
            SEntMan.Dirty(STarget.Value, infection);
        });
        await RunTicks(6);
        await Client.WaitAssertion(() => CheckArm(false));
    }

    [Test]
    public async Task TableScreenFollowsPatient()
    {
        await SpawnTarget("OperatingTable", PlayerCoords);
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            CheckLayer(AutopsyTableLayers.Base, "table");
            CheckLayer(AutopsyTableLayers.WithDevice, null);
        });
        EntityUid patient = default;
        await Server.WaitAssertion(() =>
        {
            patient = SEntMan.SpawnAtPosition("MobHuman", SEntMan.GetCoordinates(PlayerCoords));
            Assert.That(Server.System<SharedBuckleSystem>().TryBuckle(patient, null, STarget.Value, popup: false), Is.True);
            Assert.That(SEntMan.GetComponent<TransformComponent>(patient).LocalPosition, Is.EqualTo(new Vector2(0, -1f / 32)));
        });
        await RunTicks(24);
        await Client.WaitAssertion(() => CheckLayer(AutopsyTableLayers.WithDevice, "device"));
        await Server.WaitAssertion(() =>
            Assert.That(Server.System<SharedBuckleSystem>().TryUnbuckle(patient, null, popup: false), Is.True));
        await RunTicks(5);
        await Client.WaitAssertion(() => CheckLayer(AutopsyTableLayers.WithDevice, null));
    }

    [Test]
    public async Task GlovesReserveBothHandsAndCutInsteadOfDragging()
    {
        await SpawnTarget("MobSurgeryMannequin", PlayerCoords);
        EntityUid gloves = default;
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var table = SEntMan.SpawnAtPosition("OperatingTable", where);
            Assert.That(Server.System<SharedBuckleSystem>().TryBuckle(STarget.Value, null, table, popup: false), Is.True);
            gloves = SEntMan.SpawnAtPosition("ClothingHandsSurgeryOmnitool", where);
            Assert.That(Server.System<InventorySystem>().TryEquip(SPlayer, gloves, "gloves", silent: true), Is.True);
        });
        await RunTicks(6);

        void CheckDrag(bool expected)
        {
            var drag = new CanDragEvent();
            CEntMan.EventBus.RaiseLocalEvent(CTarget.Value, ref drag);
            Assert.That(drag.Handled, Is.EqualTo(expected));
        }

        await Client.WaitAssertion(() => CheckDrag(true));
        await Server.WaitAssertion(() =>
            Assert.That(Server.System<SharedInteractionSystem>().InteractionActivate(SPlayer, gloves), Is.True));
        await RunTicks(6);
        await Client.WaitAssertion(() =>
        {
            var hands = Client.System<SharedHandsSystem>();
            var active = Client.System<SurgeryOmnitoolSystem>().Active(CPlayer);
            Assert.That(active, Is.Not.Null);
            Assert.That(hands.GetEmptyHandCount(CPlayer), Is.Zero);
            foreach (var hand in hands.EnumerateHeld(CPlayer))
                Assert.That(CEntMan.GetComponent<VirtualItemComponent>(hand).BlockingEntity, Is.EqualTo(active));
            CheckDrag(false);
        });
        await Server.WaitAssertion(() =>
        {
            Server.System<SurgerySystem>().Queue(STarget.Value, SPlayer, "OpenTorso");
            Server.System<SurgeryOmnitoolSystem>().Prepare(SPlayer);
        });
        await Interact(awaitDoAfters: false);
        await Server.WaitAssertion(() =>
        {
            var mode = SEntMan.GetComponent<SurgeryOmnitoolComponent>(gloves);
            Assert.That(mode.CanUse(SurgeryVerbKind.Incise), Is.True);
            var patient = STarget.Value;
            var surgery = Server.System<SurgerySystem>();
            var site = SEntMan.GetComponent<SurgerySiteComponent>(patient);
            surgery.CurrentStep(patient, site, out var verb, out var layer);
            var stage = SurgeryStage.From(site);
            surgery.Cut(SPlayer, new SurgeryCutMessage
            {
                Patient = SEntMan.GetNetEntity(patient),
                Stage = stage,
                Verb = (byte) verb,
                Layer = (byte) layer,
                Progress = 1f,
            });
            Assert.That(SurgeryStage.From(site), Is.Not.EqualTo(stage));
            Assert.That(Server.System<SharedInteractionSystem>().InteractionActivate(SPlayer, gloves, checkUseDelay: false), Is.True);
            Assert.That(mode.Enabled, Is.False);
        });
        await RunTicks(6);
        await Client.WaitAssertion(() =>
            Assert.That(Client.System<SharedHandsSystem>().GetEmptyHandCount(CPlayer), Is.EqualTo(2)));
    }

    [Test]
    public async Task BoltFillsOnlyWhenOneShockIsAvailable()
    {
        await SpawnTarget("SurgeryPocketDefibrillator", PlayerCoords);
        await RunTicks(5);
        await Client.WaitAssertion(() => CheckLayer(PowerDeviceVisualLayers.Powered, "defib-ready"));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<PowerCellSystem>().TryUseActivatableCharge(STarget.Value), Is.True);
        });
        await RunTicks(5);
        await Client.WaitAssertion(() => CheckLayer(PowerDeviceVisualLayers.Powered, null));
        foreach (var charge in new[] { 359f, 360f })
        {
            await Server.WaitAssertion(() =>
            {
                Assert.That(Server.System<PowerCellSystem>().TryGetBatteryFromSlot(STarget.Value, out var cell), Is.True);
                Server.System<SharedBatterySystem>().SetCharge(cell.Value.AsNullable(), charge);
            });
            await RunTicks(5);
            await Client.WaitAssertion(() => CheckLayer(PowerDeviceVisualLayers.Powered,
                charge == 360f ? "defib-ready" : null));
        }
    }

    [Test]
    public async Task ClientSeesMovingRollersAndIndependentGauges()
    {
        await SpawnTarget("SurgerySupportKidneys", PlayerCoords);
        await RunTicks(5);
        await Client.WaitAssertion(() => CheckLayer(SurgerySupportVisuals.Display, "kidneys-off"));
        await Server.WaitAssertion(() =>
        {
            var device = STarget.Value;
            Server.System<PowerReceiverSystem>().SetNeedsPower(device, false);
            var filter = SEntMan.SpawnAtPosition("SurgeryDialysisFilter", SEntMan.GetCoordinates(PlayerCoords));
            Assert.That(Server.System<ItemSlotsSystem>().TryInsert(device, "dialysisFilter", filter, null), Is.True);
            var solutions = Server.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(device, "tank", out var tank), Is.True);
            solutions.TryAddReagent(tank.Value, "SurgeryDialysate", 50);
        });
        await RunTicks(10);
        await Client.WaitAssertion(() =>
        {
            CheckLayer(SurgerySupportVisuals.Display, "kidneys-idle");
            CheckLayer(SurgerySupportVisuals.Reserve, "kidneys-reserve-3");
            CheckLayer(SurgerySupportVisuals.Secondary, "kidneys-secondary-5");
        });
        await Server.WaitAssertion(() =>
        {
            var device = STarget.Value;
            var unit = SEntMan.GetComponent<SurgerySupportUnitComponent>(device);
            var support = Server.System<SurgerySupportSystem>();
            support.ToggleLine((device, unit), SPlayer);
            Assert.That(unit.Line, Is.Not.Null);
            var line = unit.Line.Value;
            var needle = SEntMan.GetComponent<SurgerySupportLineComponent>(line);
            Assert.That(support.AttachLine((line, needle), SPlayer, SPlayer), Is.True);
        });
        await RunTicks(5);
        await Client.WaitAssertion(() => CheckLayer(SurgerySupportVisuals.Display, "kidneys-running"));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<ItemSlotsSystem>().TryEject(STarget.Value, "dialysisFilter", null, out _), Is.True);
        });
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            CheckLayer(SurgerySupportVisuals.Display, "kidneys-idle");
            CheckLayer(SurgerySupportVisuals.Reserve, "kidneys-reserve-3");
            CheckLayer(SurgerySupportVisuals.Secondary, null);
        });
    }
}
