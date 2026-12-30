// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Body.Neurology;
using System.Numerics;
using Content.Client.DeadSpace.Body.Neurology;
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
using Robust.Shared.Prototypes;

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

    [TestCase("MobHuman", "OpenHead")]
    [TestCase("MobDiona", "OpenHeadPlant")]
    public async Task HeadOperationFromChairMenu(string prototype, string operation)
    {
        await PlaceInHands("SurgeryMarker");
        await SpawnTarget(prototype, PlayerCoords);
        await Server.WaitAssertion(() =>
        {
            var table = SEntMan.SpawnAtPosition("OperatingTable", SEntMan.GetCoordinates(PlayerCoords));
            var buckle = Server.System<SharedBuckleSystem>();
            Assert.That(buckle.TryBuckle(STarget.Value, null, table, popup: false), Is.True);
            var seat = SEntMan.GetComponent<SurgeryXrayTableComponent>(table);
            seat.Raised = true;
            SEntMan.Dirty(table, seat);
            buckle.SetSurgeryPosition(table, true);
        });
        await RunTicks(10);
        await Client.WaitAssertion(() =>
        {
            var surgery = Client.System<SurgeryClientSystem>();
            var head = Client.ProtoMan.Index<SurgeryOperationPrototype>(operation);
            var torso = Client.ProtoMan.Index<SurgeryOperationPrototype>(prototype == "MobDiona" ? "OpenTorsoPlant" : "OpenTorso");
            Assert.That(OperatingPosition.Seated(CEntMan, CTarget.Value), Is.True);
            Assert.That(surgery.MenuFits(CTarget.Value, LimbZone.Head, head), Is.True);
            Assert.That(surgery.MenuFits(CTarget.Value, LimbZone.Torso, torso), Is.False);
            surgery.ChooseOperation(CTarget.Value, LimbZone.Head, head.ID);
        });
        await RunTicks(10);
        await Server.WaitAssertion(() =>
        {
            var site = SEntMan.GetComponent<SurgerySiteComponent>(STarget.Value);
            Assert.That(site.Zone, Is.EqualTo(LimbZone.Head));
            Assert.That(site.Queued, Is.EqualTo(operation));
            Assert.That(site.Step, Is.Zero);
        });
    }

    [Test]
    public async Task NeurosurgeryFramesFollowPatientSpecies()
    {
        await Client.WaitAssertion(() =>
        {
            var prototypes = Client.ProtoMan;
            string Frame(ProtoId<SurgerySpeciesPrototype> species, BrainShape? donor = null)
            {
                var patient = prototypes.Index(species);
                return donor is { } shape ? patient.BrainFrameFor(prototypes, shape) : patient.BrainFrame;
            }

            foreach (var layout in prototypes.EnumeratePrototypes<BrainLayoutPrototype>())
            {
                var patient = prototypes.Index<SurgerySpeciesPrototype>(layout.ID);
                Assert.That(patient.BrainFrameFor(prototypes, layout.Shape), Is.EqualTo(patient.BrainFrame));
                var plate = BrainTextures.Plate(layout.Shape, layout.Palette);
                Assert.That(plate.Size, Is.EqualTo(new Vector2i(560, 640)), layout.ID);
                for (var i = 0; i < BrainMap.Count; i++)
                    Assert.That(BrainTextures.Zone(layout.Shape, i).Size, Is.EqualTo(plate.Size), $"{layout.ID} / {i}");
                foreach (var shape in System.Enum.GetValues<BrainShape>())
                {
                    var frame = patient.BrainFrameFor(prototypes, shape);
                    Assert.That(BrainTextures.Frame(frame).Size, Is.EqualTo(new Vector2i(70, 78)), $"{layout.ID} - {shape} - {frame}");
                }
            }

            foreach (var mark in new[] { "bruise", "clamp", "clot", "edema", "heat", "joint", "lead",
                         "necrosis", "scorch", "socket-empty", "vessel" })
                Assert.That(BrainTextures.Mark(mark).Size, Is.EqualTo(new Vector2i(32, 32)), mark);

            Assert.That(Frame("Reptilian", BrainShape.Cortex), Is.EqualTo("crest-wide"));
            Assert.That(Frame("Reptilian", BrainShape.Reptile), Is.EqualTo("crest"));
            Assert.That(Frame("Dwarf"), Is.Not.EqualTo(Frame("Human")));
            Assert.That(Frame("Tajaran"), Is.Not.EqualTo(Frame("Felinid")));
            Assert.That(Frame("Kobolt"), Is.Not.EqualTo(Frame("Reptilian")));
            Assert.That(Frame("IPC"), Is.EqualTo("socket"));
            Assert.That(Frame("Diona"), Is.EqualTo("skull-diona"));
        });
    }

    [Test]
    public async Task SecondSurgeonCanRemoveNewElectrodeWithoutReopening()
    {
        await SpawnTarget("MobHuman", PlayerCoords);
        var patient = STarget.Value;
        var where = SEntMan.GetCoordinates(PlayerCoords);
        var point = BrainMap.Center(1, BrainShape.Cortex);
        EntityUid surgeon = default;
        await Server.WaitAssertion(() =>
        {
            surgeon = SEntMan.SpawnAtPosition("MobHuman", where);
            SurgeryRegressionTest.OpenHead(SEntMan, patient, surgeon, where);
        });
        await RunTicks(5);
        await InteractUsing("NeuroForceps");
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            var view = Client.System<SurgeryClientSystem>();
            Assert.That(view.Operating, Is.EqualTo(CTarget.Value));
            Assert.That(view.Brain.Contacts, Is.Empty);
        });

        await Server.WaitAssertion(() =>
        {
            var site = SEntMan.GetComponent<SurgerySiteComponent>(patient);
            var tool = SEntMan.SpawnAtPosition("NeuroElectrode", where);
            Assert.That(Server.System<SharedHandsSystem>().TryPickup(surgeon, tool), Is.True);
            Server.System<SurgerySystem>().Contact(surgeon, new NeuroContactMessage
            {
                Patient = SEntMan.GetNetEntity(patient), Tool = SEntMan.GetNetEntity(tool),
                Stage = SurgeryStage.From(site), Point = point, Mode = NeuroTool.Electrode,
            }, TimeSpan.Zero);
            Assert.That(Server.System<SurgerySystem>().ViewBrain(patient, site).Contacts, Is.EqualTo(new[] { point }));
        });
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            var view = Client.System<SurgeryClientSystem>();
            Assert.That(view.Operating, Is.EqualTo(CTarget.Value));
            Assert.That(view.Brain.Contacts, Is.EqualTo(new[] { point }));
            view.OnBrainTouched(point, null);
        });
        await RunTicks(5);
        await Server.WaitAssertion(() =>
        {
            var site = SEntMan.GetComponent<SurgerySiteComponent>(patient);
            Assert.That(Server.System<SurgerySystem>().ViewBrain(patient, site).Contacts, Is.Empty);
        });
    }

    [Test]
    public async Task NeurosurgeryPickerTargetsTheDisplayedMap()
    {
        SurgeryOrganPicker picker = null;
        var contacts = new System.Collections.Generic.List<BrainPoint>();
        var field = new SurgeryField();
        var view = new Vector2(1024, 600);
        await Client.WaitAssertion(() =>
        {
            var root = new LayoutContainer();
            picker = new SurgeryOrganPicker(field);
            root.AddChild(picker);
            picker.SetBrain(new BrainView(), "probe");
            picker.Touched += contacts.Add;
            root.Measure(view);
            root.Arrange(UIBox2.FromDimensions(Vector2.Zero, view));
            picker.Place(new Vector2(510, 100), view);
            Assert.That(field.Visible, Is.False);
            Assert.That(picker.MinSize, Is.EqualTo(new Vector2(370, 458)));
            Assert.That(SurgeryOrganPicker.ContactAt(new Vector2(20, 365), BrainShape.Cortex), Is.Null);
            Assert.That(SurgeryOrganPicker.ContactAt(new Vector2(100, 25), BrainShape.Cortex), Is.Null);
            Assert.That(SurgeryOrganPicker.ContactAt(new Vector2(5, 120), BrainShape.Cortex), Is.Null);
            foreach (var shape in System.Enum.GetValues<BrainShape>())
            {
                Assert.That(SurgeryOrganPicker.ContactAt(new Vector2(46, 70), shape), Is.Null);
                Assert.That(SurgeryOrganPicker.ContactAt(new Vector2(180, 400), shape), Is.Null);
                for (var i = 0; i < BrainMap.Count; i++)
                {
                    var center = BrainMap.Center(i, shape);
                    var xy = new Vector2(45, 69) + new Vector2(center.X, center.Y) * new Vector2(280, 320) / 255f;
                    Assert.That(SurgeryOrganPicker.ContactAt(xy, shape), Is.EqualTo(center));
                }
            }
        });

        var steps = new System.Collections.Generic.List<SolderStep>();
        var joint = BrainMap.Center(5, BrainShape.Processor);
        var pin = new Vector2(45, 69) + new Vector2(joint.X, joint.Y) * new Vector2(280, 320) / 255f;
        await Client.WaitAssertion(() =>
        {
            var board = new BrainView { Shape = BrainShape.Processor, Damage = new byte[BrainMap.Count] };
            board.Damage[5] = 2;
            picker.SetBrain(board, "iron", true);
            picker.Solder += (p, step) =>
            {
                Assert.That(p, Is.EqualTo(joint));
                steps.Add(step);
            };
        });
        await Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
            BoundKeyState.Down, default, false, pin, pin));
        await Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIRightClick,
            BoundKeyState.Down, default, false, pin, pin));
        await Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
            BoundKeyState.Up, default, false, pin, pin));
        await Client.WaitAssertion(() =>
        {
            Assert.That(steps, Is.EqualTo(new[] { SolderStep.Heat, SolderStep.Feed, SolderStep.Lift }));
            Assert.That(contacts, Is.Empty);
            picker.SetBrain(new BrainView(), "probe");
        });

        var point = BrainMap.Center(9, BrainShape.Cortex);
        var pos = new Vector2(45, 69) + new Vector2(point.X, point.Y) * new Vector2(280, 320) / 255f;
        await Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
            BoundKeyState.Down, default, false, pos, pos));
        await Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
            BoundKeyState.Up, default, false, pos, pos));
        await Client.WaitAssertion(() =>
        {
            Assert.That(contacts, Is.EqualTo(new[] { point }));
            Assert.That(picker.Dragging, Is.False);
            picker.SetBrain(null, "");
            Assert.That(picker.MinSize, Is.EqualTo(new Vector2(260, 268)));
            picker.Orphan();
        });
    }

    [Test]
    public async Task CauteryAndPulseUseTheSameBrainPicker()
    {
        var field = new SurgeryField();
        var stopped = 0;
        var motions = new System.Collections.Generic.List<NeuroMotion>();
        var at = new Vector2(180, 226);
        SurgeryOrganPicker picker = null;
        await Client.WaitAssertion(() =>
        {
            picker = new SurgeryOrganPicker(field);
            picker.SetBrain(new BrainView(), "cautery");
            field.Stanched += () => stopped++;
            field.Bleed(1);
            Assert.That(field.Visible, Is.False);
            var position = field.BleedCenter(0) + new Vector2(65, 129);
            var root = new LayoutContainer();
            root.AddChild(picker);
            var bounds = new Vector2(960, 600);
            root.Measure(bounds);
            root.Arrange(UIBox2.FromDimensions(Vector2.Zero, bounds));
            field.StanchInPicker(picker.VesselPoint(picker.GlobalPixelPosition + position * picker.UIScale), 0.7f);
            Assert.That(stopped, Is.EqualTo(1));
            field.StopBleed();
            picker.SetInstrument(null, NeuroTool.Pulse, default);
            picker.Motion += (_, step, _) => motions.Add(step);
            var point = BrainMap.Center(2, BrainShape.Cortex);
            at = new Vector2(45, 69) + new Vector2(point.X, point.Y) * new Vector2(280, 320) / 255f;
        });
        foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            await Client.DoGuiEvent(picker, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
                state, default, false, at, at));
        await Client.WaitAssertion(() =>
        {
            Assert.That(motions, Is.EqualTo(new[] { NeuroMotion.Start, NeuroMotion.Release }));
            picker.Orphan();
        });
    }

    [TestCase(NeuroTool.Repair)]
    [TestCase(NeuroTool.Drain)]
    [TestCase(NeuroTool.Chip)]
    [TestCase(NeuroTool.Debugger)]
    public void BrainStrokeRequiresOrderedCheckpoints(NeuroTool mode)
    {
        foreach (var xy in new byte[] { 10, 245 })
        {
            var stroke = new NeuroStroke(mode, new BrainPoint(xy, xy));
            Assert.That(stroke.Finish(Vector2.Zero, 1), Is.False);
            Assert.That(stroke.Pass(stroke.Target(2)), Is.False);
            Assert.That(stroke.OnPath(new Vector2(120, 120)), Is.False);
            for (var n = 1; n <= stroke.Steps; n++)
            {
                Assert.That(stroke.OnPath(stroke.Target(n)), Is.True);
                Assert.That(stroke.Pass(stroke.Target(n)), Is.True);
            }
            var end = stroke.Target(stroke.Steps);
            Assert.That(stroke.Finish(end, 0), Is.False);
            Assert.That(stroke.Finish(end, 1), Is.True);
            Assert.That(stroke.Finish(end, 6), Is.False);
        }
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

    [TestCase("MobPlaf")]
    [TestCase("MobSurgeryMannequin")]
    public async Task ObserverSeesSurgeryOnPatient(string prototype)
    {
        var where = SEntMan.GetCoordinates(PlayerCoords).Offset(new Vector2(2f, 0f));
        await SpawnTarget(prototype, SEntMan.GetNetCoordinates(where));
        EntityUid surgeon = default;
        NetEntity scalpel = default;
        await Server.WaitAssertion(() =>
        {
            var patient = STarget.Value;
            var table = SEntMan.SpawnAtPosition("OperatingTable", where);
            surgeon = SEntMan.SpawnAtPosition("MobHuman", where);
            var tool = SEntMan.SpawnAtPosition("Scalpel", where);
            scalpel = SEntMan.GetNetEntity(tool);
            Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(surgeon, tool), Is.True);
            Assert.That(Server.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false), Is.True);
            Server.System<SurgerySystem>().Queue(patient, surgeon, "OpenTorso");
            SEntMan.EnsureComponent<SurgeryFocusComponent>(surgeon);
        });
        await RunTicks(8);

        SurgeryStrokeMessage lastStroke = null;
        void SendStroke()
        {
            var patient = STarget.Value;
            var site = SEntMan.GetComponent<SurgerySiteComponent>(patient);
            var motion = new SurgeryStrokeMessage
            {
                Patient = SEntMan.GetNetEntity(patient),
                Revision = site.Revision,
                Verb = SurgeryVerbKind.Incise,
                Tool = SEntMan.GetNetEntity(patient),
                X = 128,
                Y = 140,
                Progress = 115,
            };
            Server.System<SurgerySystem>().ShareStroke(surgeon, motion);
            Assert.That(motion.Tool, Is.EqualTo(scalpel));
            lastStroke = motion;
        }

        void CheckStroke()
        {
            var surgery = Client.System<SurgeryClientSystem>();
            Assert.That(surgery.TryGetObserved(CTarget.Value, out _, out var stroke), Is.True);
            Assert.That(stroke, Is.Not.Null);
            Assert.That(stroke.Revision, Is.EqualTo(CEntMan.GetComponent<SurgerySiteComponent>(CTarget.Value).Revision));
            Assert.That(stroke.Tool, Is.EqualTo(scalpel));
            Assert.That(stroke.Progress, Is.EqualTo(115));
            Assert.That(surgery.Operating, Is.Null);
        }

        await Server.WaitAssertion(SendStroke);
        await RunTicks(4);
        await Client.WaitAssertion(CheckStroke);
        await Server.WaitAssertion(() =>
        {
            var patient = STarget.Value;
            var site = SEntMan.GetComponent<SurgerySiteComponent>(patient);
            site.Layers = [new SurgeryLayerState { Kind = SurgeryLayerKind.Skin, Integrity = 0f }];
            SEntMan.Dirty(patient, site);
        });
        await RunTicks(4);

        void Check(string prefix, bool visible)
        {
            var uid = CTarget.Value;
            var system = Client.System<SurgeryClientSystem>();
            system.FrameUpdate(0.016f);
            Assert.That(system.Operating, Is.Null);
            var key = prefix + SurgeryWounds.Key(LimbZone.Torso, "", false);
            var sprite = CEntMan.GetComponent<SpriteComponent>(uid);
            var sprites = Client.System<SpriteSystem>();
            Assert.That(sprites.LayerMapTryGet((uid, sprite), key, out var index, false) && sprite[index].Visible,
                Is.EqualTo(visible), key);
        }

        await Client.WaitAssertion(() =>
        {
            Check("surgery-wound-line-", true);
            CheckStroke();
        });
        await Server.WaitAssertion(SendStroke);
        await RunTicks(4);
        await Client.WaitAssertion(CheckStroke);
        await Server.WaitAssertion(() =>
        {
            var site = SEntMan.GetComponent<SurgerySiteComponent>(STarget.Value);
            site.Revision++;
            site.Layers =
            [
                new SurgeryLayerState { Kind = SurgeryLayerKind.Skin, Integrity = 0f, Retracted = true },
                new SurgeryLayerState { Kind = SurgeryLayerKind.Bone, Integrity = 0f, Retracted = true },
                new SurgeryLayerState { Kind = SurgeryLayerKind.Cavity, Integrity = 0f, Retracted = true },
            ];
            SEntMan.Dirty(STarget.Value, site);
        });
        await RunTicks(4);
        await Client.WaitAssertion(() =>
        {
            Check("surgery-wound-", true);
            var surgery = Client.System<SurgeryClientSystem>();
            Assert.That(surgery.TryGetObserved(CTarget.Value, out var field, out var stroke), Is.True);
            Assert.That(stroke, Is.Null);
            Assert.That(field?.Visible, Is.True);
            Assert.That(field.Alive, Is.True);
            Assert.That(field.Has(LimbOrgan.Heart), Is.True);
            Assert.That(field.Has(LimbOrgan.Kidneys), Is.False);
        });

        await Server.WaitAssertion(() => SEntMan.EntityNetManager.SendSystemNetworkMessage(lastStroke));
        await RunTicks(4);
        await Client.WaitAssertion(() =>
        {
            Assert.That(Client.System<SurgeryClientSystem>().TryGetObserved(CTarget.Value, out _, out var stroke), Is.True);
            Assert.That(stroke, Is.Null);
        });

        await Server.WaitAssertion(SendStroke);
        await RunTicks(4);
        await Client.WaitAssertion(CheckStroke);
        EntityUid wall = default;
        await Server.WaitAssertion(() => wall = SEntMan.SpawnAtPosition(WallPrototype, SEntMan.GetCoordinates(TargetCoords)));
        await RunTicks(4);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.HasComponent<SurgerySiteComponent>(CTarget.Value), Is.True);
            var surgery = Client.System<SurgeryClientSystem>();
            Assert.That(surgery.TryGetObserved(CTarget.Value, out var field, out var stroke), Is.False);
            Assert.That(field, Is.Null);
            Assert.That(stroke, Is.Null);
        });
        await Server.WaitAssertion(() => SEntMan.DeleteEntity(wall));
        await RunSeconds(0.35f);
        await Client.WaitAssertion(() =>
        {
            var surgery = Client.System<SurgeryClientSystem>();
            Assert.That(surgery.TryGetObserved(CTarget.Value, out var field, out var stroke), Is.True);
            Assert.That(field?.Has(LimbOrgan.Heart), Is.True);
            Assert.That(stroke, Is.Null);
        });
        await Server.WaitAssertion(() =>
        {
            var body = SEntMan.GetComponent<LimbBodyComponent>(STarget.Value);
            var heart = body.Organs[(int) LimbOrgan.Heart];
            heart.Missing = true;
            body.Organs[(int) LimbOrgan.Heart] = heart;
            SEntMan.Dirty(STarget.Value, body);
        });
        await RunTicks(8);
        await Client.WaitAssertion(() =>
        {
            Assert.That(Client.System<SurgeryClientSystem>().TryGetObserved(CTarget.Value, out var field, out _), Is.True);
            Assert.That(field?.Has(LimbOrgan.Heart), Is.False);
        });
        await Server.WaitAssertion(() => SEntMan.RemoveComponent<SurgerySiteComponent>(STarget.Value));
        await RunTicks(8);
        await Client.WaitAssertion(() =>
        {
            Check("surgery-wound-", false);
            Assert.That(Client.System<SurgeryClientSystem>().TryGetObserved(CTarget.Value, out _, out _), Is.False);
        });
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
