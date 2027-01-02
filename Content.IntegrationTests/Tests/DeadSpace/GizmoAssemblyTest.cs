// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Standing;
using System;
using Content.Server.Radio;
using Content.Server.DeadSpace.Languages;
using CCCVars = Content.Shared.Corvax.CCCVars.CCCVars;
using Content.Shared.DeadSpace.TTS;
using Robust.Shared.Audio.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Pointing;
using Content.Shared.Radio;
using Content.Shared.Speech;
using Robust.Shared.Containers;
using System.IO;
using System.Collections.Generic;
using Content.Shared.Chat;
using Content.Shared.Corvax.TTS;
using Content.Shared.DeadSpace.Pointing;
using System.Linq;
using System.Text.RegularExpressions;
using Content.Client.DeadSpace.Gizmo;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Shared.Construction.Components;
using Content.Shared.Construction.EntitySystems;
using Content.Shared.Physics;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Content.Shared.Wall;
using Robust.Server.GameObjects;
using Content.Server.Administration.Managers;
using Content.Server.Mind;
using Content.Server.CartridgeLoader;
using Content.Server.DeadSpace.Gizmo;
using Content.Server.Gravity;
using Content.Server.Lathe;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.CartridgeLoader;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Lathe.Prototypes;
using Content.Shared.Research.Prototypes;
using Content.Shared.Lock;
using Content.Shared.Inventory;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Pinpointer;
using Content.Shared.Warps;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Input;
using Robust.Shared.Input;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Gravity;
using Content.Shared.Conveyor;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Verbs;
using Content.Shared.VendingMachines;
using Content.Shared.Radio.Components;
using Content.Shared.Roles;
using Content.Shared.Preferences.Loadouts;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.DeadSpace;

[TestFixture]
public sealed partial class GizmoAssemblyTest
{
    private static readonly ProtoId<JobPrototype> Technician = "TechEngineer";
    private static readonly ProtoId<JobPrototype> Scientist = "Scientist";
    private static readonly ProtoId<RoleLoadoutPrototype> TechnicianLoadout = "JobTechEngineer";
    private static readonly ProtoId<VendingMachineInventoryPrototype> Robotics = "RoboticsInventory";
    private static readonly ProtoId<RadioChannelPrototype> EngineeringChannel = "Engineering";
    private static readonly ProtoId<RadioChannelPrototype> ScienceChannel = "Science";

    [GeneratedRegex(@"\b[a-z]+(?=\()")]
    private static partial Regex HelpCommandPattern();

    private static EntityUid Board(IEntityManager entities, EntityCoordinates at, string program,
        params (string Id, string Name)[] modules)
    {
        var uid = entities.SpawnEntity("GizmoBoardSmall", at);
        var board = entities.GetComponent<GizmoBoardComponent>(uid);
        board.Stage = GizmoBoardStage.Soldered;
        board.Layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 0, 0));
        board.Layout.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 0, 1));
        board.Layout.Traces.Add(new GizmoTrace(0, 0, 0, 0, 1));
        board.Layout.Traces.Add(new GizmoTrace(0, 1, 0, 2, 1));
        var y = 5;
        foreach (var (id, name) in modules)
        {
            board.Layout.Parts.Add(new GizmoPlacedPart(id, name, 0, y));
            if (id == "ViewSensor")
            {
                board.Layout.Traces.Add(new GizmoTrace(1, 0, 0, 2, y));
                board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, 1, y));
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, y));
                y++;
                continue;
            }
            if (id is "Motor" or "SpeechSynthesizer" or "Wireless")
            {
                board.Layout.Traces.Add(new GizmoTrace(1, 0, 0, 0, y));
                var ground = id switch { "Motor" => (2, y), "Wireless" => (1, y), _ => (0, y + 1) };
                board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, ground.Item1, ground.Item2));
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 1, y + 1));
                y += 2;
                continue;
            }
            if (id is "Usb" or "Light")
            {
                board.Layout.Traces.Add(new GizmoTrace(1, 0, 0, 1, y));
                board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, 2, y));
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, y));
                y++;
                continue;
            }
            board.Layout.Traces.Add(new GizmoTrace(1, 0, 0, 0, y));
            if (id == "Display")
            {
                board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, 3, y));
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, y + 1));
                y += 2;
                continue;
            }
            if (id == "StationLink")
            {
                board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, 2, y));
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 1, y));
                y++;
                continue;
            }
            if (id == "Button")
            {
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 1, y + 1));
                y += 2;
                continue;
            }
            board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, 1, y));
            board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 2, y));
            y++;
        }
        board.Source = program;
        return uid;
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ServerBusChecksBothOperators(bool sameOwner)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var module = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            var installer = sameOwner ? user : entities.SpawnAtPosition("MobHuman", at);
            var rack = entities.SpawnAtPosition("GizmoCaseServer", at);
            server.System<SharedTransformSystem>().AnchorEntity(rack);
            module = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            var main = Board(entities, at, "on press btn1 ok = bus(\"a\",\"check\",7) end", ("Button", "btn1"));
            var aux = Board(entities, at, "on event \"check\" received = payload end");
            Assert.That(slots.TryInsert(rack, "gizmo_board", main, user), Is.True);
            Assert.That(slots.TryInsert(module, "gizmo_board", aux, installer), Is.True);
            Assert.That(slots.TryInsert(rack, "gizmo_a", module, user), Is.True);
            entities.EventBus.RaiseLocalEvent(rack, new ActivateInWorldEvent(user, rack, true));
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(rack);
            Assert.That(runtime.Vm.Variables["ok"].Truthy, Is.EqualTo(sameOwner));
        });
        await server.WaitRunTicks(8);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(module);
            Assert.That(runtime.Vm.Variables.ContainsKey("received"), Is.EqualTo(sameOwner));
            if (sameOwner)
                Assert.That(runtime.Vm.Variables["received"].AsNumber(), Is.EqualTo(7));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoPhotoBootBoundsStoredEntriesAndCaption()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var shell = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            var board = Board(entities, at, "on start done = 1 end", ("Photo", "photo1"));
            var stored = entities.GetComponent<GizmoBoardComponent>(board);
            stored.LastPhoto = Enumerable.Repeat("Wrench 1 -2", 100).ToArray();
            stored.LastPhoto[0] = new string('a', 8001);
            stored.LastPhoto[1] = "Wrench 99999 0";
            stored.LastPhoto[2] = "MissingPhotoPrototype 1 1";
            stored.PhotoCaption = new string('a', 239) + "\U0001F4F7" + new string('x', 1000);
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(shell, "gizmo_board", board, null), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(shell);
            Assert.That(live.Snapshot, Is.EqualTo(new string('a', 239)));
            Assert.That(live.Photograph, Has.Length.EqualTo(9));
            Assert.That(live.Photograph, Is.All.EqualTo("Wrench 1 -2"));
            stored.LastPhoto[3] = "Wrench 2 3";
            Assert.That(live.Photograph[0], Is.EqualTo("Wrench 1 -2"));
        });
        await pair.CleanReturnAsync();
    }


    [Test]
    public async Task GizmoPhotoSurvivesTransferAndErasure()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var board = EntityUid.Invalid;
        var shell = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            user = entities.SpawnAtPosition("MobHuman", at);
            shell = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            entities.SpawnAtPosition("Wrench", at);
            board = Board(entities, at,
                "on press btn1 if read(photo1,\"last\") == \"\" then seen = picture() else seen = picture(\"clear\") end end",
                ("Photo", "photo1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(shell, "gizmo_board", board, user), Is.True);
        });
        await server.WaitRunTicks(12);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(shell);
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            entities.EventBus.RaiseLocalEvent(shell, new ActivateInWorldEvent(user, shell, true));
            var stored = entities.GetComponent<GizmoBoardComponent>(board);
            Assert.That(stored.LastPhoto.Any(item => item.StartsWith("Wrench ")), Is.True, live.LastError);
            var slots = server.System<ItemSlotsSystem>();
            var card = entities.SpawnAtPosition("ResearchIDCard", map.GridCoords);
            entities.EventBus.RaiseLocalEvent(shell, new InteractUsingEvent(user, card, shell, map.GridCoords));
            Assert.That(slots.TryEject(shell, "gizmo_board", user, out _), Is.True);
            shell = entities.SpawnAtPosition("GizmoCaseHandheld", map.GridCoords);
            Assert.That(slots.TryInsert(shell, "gizmo_board", board, user), Is.True);
            var next = entities.GetComponent<GizmoRuntimeComponent>(shell);
            Assert.That(next.Photograph, Is.EqualTo(stored.LastPhoto));
            Assert.That(next.Snapshot, Is.Not.Empty);
            entities.EventBus.RaiseLocalEvent(shell, new ActivateInWorldEvent(user, shell, true));
            Assert.That(stored.LastPhoto, Is.Empty, next.LastError);
            Assert.That(stored.PhotoCaption, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoBeaconLayersAndMovement()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var cases = new Dictionary<NetEntity, string>();
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            foreach (var (prototype, profile) in new (string, string)[]
                     {
                         ("GizmoCaseGate", "gate"),
                         ("GizmoCaseCart", "cart"),
                         ("GizmoCaseAlarm", "alarm"),
                         ("GizmoRobot", "robot"),
                         ("GizmoRobotWalker", "walker"),
                         ("GizmoRobotSpider", "spider"),
                         ("GizmoRobotWheel", "wheel"),
                         ("GizmoDrone", "drone"),
                         ("GizmoDroneOrb", "orb"),
                         ("GizmoDroneManta", "manta"),
                         ("GizmoRobotMedic", "medic"),
                     })
            {
                var uid = entities.SpawnAtPosition(prototype, at);
                cases.Add(entities.GetNetEntity(uid), profile);
            }
        });
        foreach (var mode in new[] { "security", "medical", "amber", "" })
        {
            await server.WaitAssertion(() =>
            {
                foreach (var id in cases.Keys)
                {
                    var uid = server.EntMan.GetEntity(id);
                    var body = server.EntMan.GetComponent<GizmoCaseComponent>(uid);
                    body.SirenLights = mode;
                    server.EntMan.Dirty(uid, body);
                }
            });
            await pair.RunTicksSync(16);
            await client.WaitAssertion(() =>
            {
                client.System<Content.Client.DeadSpace.Gizmo.GizmoItemVisualsSystem>().FrameUpdate(0f);
                var sprites = client.System<Robust.Client.GameObjects.SpriteSystem>();
                foreach (var (id, profile) in cases)
                {
                    var uid = client.EntMan.GetEntity(id);
                    var sprite = client.EntMan.GetComponent<Robust.Client.GameObjects.SpriteComponent>(uid);
                    Assert.That(sprites.LayerMapTryGet((uid, sprite), "gizmo-siren", out var index, false), Is.True, profile);
                    Assert.That(sprite.LayerData[index].Visible, Is.EqualTo(mode != ""), profile);
                    if (mode == "")
                        continue;
                    Assert.That(sprite.LayerData[index].State.Name, Is.EqualTo(profile + "-" + mode));
                    if (profile is not ("drone" or "manta" or "orb" or "walker" or "spider"))
                        continue;
                    Assert.That(sprites.LayerMapTryGet((uid, sprite), "movement", out var movement, false), Is.True);
                    if (profile is "walker" or "spider")
                        sprites.LayerSetRsi((uid, sprite), movement, new Robust.Shared.Utility.ResPath("_DeadSpace/Objects/Gizmo/robot.rsi"), profile + "-move");
                    var duration = profile switch
                    {
                        "spider" => 0.12f,
                        "manta" or "orb" => 0.25f,
                        _ => 0.2f,
                    };
                    foreach (var frame in new[] { 0, 1, 0 })
                    {
                        sprites.LayerSetAnimationTime((uid, sprite), movement, (frame + 0.5f) * duration);
                        client.System<Content.Client.DeadSpace.Gizmo.GizmoItemVisualsSystem>().FrameUpdate(0f);
                        Assert.That(sprite.LayerData[movement].AnimationFrame, Is.EqualTo(frame), profile);
                        Assert.That(sprite.LayerData[index].Offset.Y, Is.EqualTo(-frame / 32f), profile);
                    }
                }
            });
        }
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MedicReversesWithoutTurningAndLightsOnlyWhileBackingUp()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var entities = server.EntMan;
        var robot = EntityUid.Invalid;
        NetEntity net = default;
        EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);
        await server.WaitAssertion(() =>
        {
            server.System<GravitySystem>().EnableGravity(grid, entities.EnsureComponent<GravityComponent>(grid));
            for (var x = -1; x <= 2; x++)
            for (var y = -7; y <= 1; y++)
                server.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, Cell(x, y), map.Tile.Tile);
            var user = entities.SpawnAtPosition("MobHuman", Cell(1, 0));
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            robot = entities.SpawnAtPosition("GizmoRobotMedic", Cell(0, 0));
            net = entities.GetNetEntity(robot);
            server.System<SharedTransformSystem>().SetWorldRotation(robot, Robust.Shared.Maths.Angle.FromDegrees(180));
            var board = Board(entities, Cell(0, 0), "on press btn1 ok = move(\"back\", 6) end",
                ("Motor", "motor1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
        });
        void CheckLights(bool expected)
        {
            var uid = client.EntMan.GetEntity(net);
            client.System<GizmoItemVisualsSystem>().FrameUpdate(0f);
            var sprite = client.EntMan.GetComponent<Robust.Client.GameObjects.SpriteComponent>(uid);
            var sprites = client.System<Robust.Client.GameObjects.SpriteSystem>();
            Assert.That(sprites.LayerMapTryGet((uid, sprite), "gizmo-reverse", out var index, false), Is.True);
            Assert.That(sprite.LayerData[index].State.Name, Is.EqualTo("reverse"));
            Assert.That(sprite.LayerData[index].Visible, Is.EqualTo(expected),
                client.EntMan.GetComponent<PhysicsComponent>(uid).LinearVelocity.ToString());
            var transform = client.System<SharedTransformSystem>();
            var children = client.EntMan.GetComponent<TransformComponent>(uid).ChildEnumerator;
            var count = 0;
            while (children.MoveNext(out var child))
            {
                if (!client.EntMan.TryGetComponent<Robust.Client.GameObjects.PointLightComponent>(child, out var lamp) ||
                    !lamp.Enabled)
                    continue;
                count++;
                Assert.That(lamp.Color.R, Is.GreaterThan(lamp.Color.G));
                Assert.That(lamp.Radius, Is.InRange(1f, 1.5f));
                var offset = transform.GetWorldPosition(child) - transform.GetWorldPosition(uid);
                var forward = transform.GetWorldRotation(uid).ToWorldVec();
                Assert.That(System.Numerics.Vector2.Dot(offset, forward), Is.LessThan(-0.4f));
            }
            Assert.That(count, Is.EqualTo(expected ? 1 : 0));
        }
        await pair.RunTicksSync(20);
        await client.WaitAssertion(() => CheckLights(false));
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.Vm.Fire(GizmoEventKind.Press, "btn1"), Is.Null);
        });
        await pair.RunTicksSync(50);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<PhysicsComponent>(robot).LinearVelocity.Y, Is.LessThan(-0.1f));
            Assert.That(server.System<SharedTransformSystem>().GetWorldRotation(robot).ToWorldVec().Y, Is.GreaterThan(0.99f));
        });
        await client.WaitAssertion(() => CheckLights(true));
        await pair.RunTicksSync(170);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Arrived, Is.True);
            Assert.That(entities.HasComponent<Content.Shared.Movement.Components.NoRotateOnMoveComponent>(robot), Is.False);
        });
        await client.WaitAssertion(() =>
        {
            CheckLights(false);
            var uid = client.EntMan.GetEntity(net);
            var physics = client.System<SharedPhysicsSystem>();
            physics.SetLinearVelocity(uid, System.Numerics.Vector2.UnitY);
            CheckLights(false);
            physics.SetLinearVelocity(uid, System.Numerics.Vector2.UnitX);
            CheckLights(false);
            client.System<SharedTransformSystem>().SetWorldRotation(uid, Robust.Shared.Maths.Angle.FromDegrees(-90));
            CheckLights(true);
            physics.SetLinearVelocity(uid, System.Numerics.Vector2.Zero);
            CheckLights(false);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HatLayerAppearsOnAllChassis()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var rider = EntityUid.Invalid;
        var robots = new List<(NetEntity Id, string Prototype)>();
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            foreach (var chassis in new[] { "GizmoRobot", "GizmoRobotWalker", "GizmoRobotSpider", "GizmoRobotWheel",
                         "GizmoDrone", "GizmoDroneOrb", "GizmoDroneManta", "GizmoRobotMedic" })
            {
                var robot = entities.SpawnAtPosition(chassis, at);
                if (chassis == "GizmoRobotMedic")
                {
                    var body = entities.GetComponent<GizmoCaseComponent>(robot);
                    body.SirenLights = "medical";
                    entities.Dirty(robot, body);
                    var patient = rider = entities.SpawnAtPosition("MobHuman", at);
                    Assert.That(server.System<SharedBuckleSystem>().TryBuckle(patient, user, robot), Is.True);
                }
                var hat = entities.SpawnAtPosition("ClothingHeadHatTophat", at);
                Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, hat), Is.True);
                entities.EventBus.RaiseLocalEvent(robot, new InteractUsingEvent(user, hat, robot, at));
                Assert.That(server.System<InventorySystem>().TryGetSlotEntity(robot, "head", out var head), Is.True);
                Assert.That(head, Is.EqualTo(hat));
                robots.Add((entities.GetNetEntity(robot), chassis));
            }
        });
        await pair.RunTicksSync(15);
        await client.WaitAssertion(() =>
        {
            var sprites = client.System<Robust.Client.GameObjects.SpriteSystem>();
            foreach (var (id, prototype) in robots)
            {
                var robot = client.EntMan.GetEntity(id);
                var sprite = client.EntMan.GetComponent<Robust.Client.GameObjects.SpriteComponent>(robot);
                Assert.That(sprites.LayerMapTryGet((robot, sprite), "head-0", out var index, false), Is.True, prototype);
                Assert.That(index, Is.GreaterThan(0), prototype);
                if (prototype == "GizmoRobotMedic")
                {
                    var back = -client.System<SharedTransformSystem>().GetWorldRotation(robot).ToWorldVec();
                    client.System<SharedPhysicsSystem>().SetLinearVelocity(robot, back);
                    client.System<Content.Client.DeadSpace.Gizmo.GizmoItemVisualsSystem>().FrameUpdate(0f);
                    var children = client.EntMan.GetComponent<TransformComponent>(robot).ChildEnumerator;
                    Assert.That(sprite.LayerData[index].Visible, Is.False);
                    Assert.That(client.EntMan.GetComponent<GizmoCaseComponent>(robot).SirenLights, Is.EqualTo("medical"));
                    var visible = false;
                    while (children.MoveNext(out var child))
                    {
                        if (client.EntMan.TryGetComponent<Robust.Client.GameObjects.SpriteComponent>(child, out var front) &&
                            sprites.LayerMapTryGet((child, front), "belt", out var belt, false) &&
                            front.LayerData[belt].State.Name == "restraint")
                        {
                            visible = true;
                            Assert.That(sprites.LayerMapTryGet((child, front), "gizmo-siren", out var lights, false), Is.True);
                            Assert.That(front.LayerData[lights].Visible, Is.True);
                            Assert.That(sprites.LayerMapTryGet((child, front), "gizmo-reverse", out var reverse, false), Is.True);
                            Assert.That(front.LayerData[reverse].Visible, Is.True);
                            Assert.That(front.LayerData[reverse].State.Name, Is.EqualTo("reverse"));
                        }
                    }
                    Assert.That(visible, Is.True, "medic belt");
                    client.System<SharedPhysicsSystem>().SetLinearVelocity(robot, System.Numerics.Vector2.Zero);
                }
            }
        });
        await server.WaitAssertion(() =>
        {
            var damage = new DamageSpecifier();
            damage.DamageDict["Asphyxiation"] = server.System<MobThresholdSystem>().GetThresholdForState(rider, MobState.Critical);
            damage.DamageDict["Poison"] = 8;
            server.System<DamageableSystem>().TryChangeDamage(rider, damage, true, false);
            Assert.That(server.System<MobStateSystem>().IsCritical(rider), Is.True);
        });
        await pair.RunTicksSync(12);
        await server.WaitAssertion(() =>
        {
            var seat = server.EntMan.GetComponent<GizmoMedicComponent>(server.EntMan.GetEntity(robots.Last().Id));
            Assert.That(server.System<MobStateSystem>().IsCritical(rider), Is.True, "patient state");
            Assert.That(seat.Occupied, Is.True, "buckle");
            Assert.That(seat.Reclined, Is.True, "server seat");
        });
        await client.WaitAssertion(() =>
        {
            var id = client.EntMan.GetEntity(robots.Last().Id);
            var medic = client.EntMan.GetComponent<GizmoMedicComponent>(id);
            Assert.That(medic.Reclined, Is.True);
            var back = -client.System<SharedTransformSystem>().GetWorldRotation(id).ToWorldVec();
            client.System<SharedPhysicsSystem>().SetLinearVelocity(id, back);
            client.System<Content.Client.DeadSpace.Gizmo.GizmoItemVisualsSystem>().FrameUpdate(0f);
            var sprites = client.System<Robust.Client.GameObjects.SpriteSystem>();
            var sprite = client.EntMan.GetComponent<Robust.Client.GameObjects.SpriteComponent>(id);
            var children = client.EntMan.GetComponent<TransformComponent>(id).ChildEnumerator;
            var lit = false;
            while (children.MoveNext(out var child))
            {
                if (client.EntMan.TryGetComponent<Robust.Client.GameObjects.SpriteComponent>(child, out var front) &&
                    sprites.LayerMapTryGet((child, front), "gizmo-reverse", out var reverse, false))
                    lit |= front.LayerData[reverse].Visible && front.LayerData[reverse].State.Name == "reverse-bed";
            }
            Assert.That(lit, Is.True);
            client.System<SharedPhysicsSystem>().SetLinearVelocity(id, System.Numerics.Vector2.Zero);
            Assert.That(sprites.LayerMapTryGet((id, sprite), "gizmo-seat", out var baseLayer, false), Is.True);
            Assert.That(sprite.LayerData[baseLayer].State.Name, Is.EqualTo("flat"));
            Assert.That(sprites.LayerMapTryGet((id, sprite), "head-0", out var head, false), Is.True);
            Assert.That(sprite.LayerData[head].Visible, Is.False);
        });
        await server.WaitAssertion(() => server.System<SharedBuckleSystem>().Unbuckle(rider, null));
        await pair.RunTicksSync(8);
        await client.WaitAssertion(() =>
        {
            var robot = client.EntMan.GetEntity(robots.Last().Id);
            Assert.That(client.EntMan.GetComponent<GizmoMedicComponent>(robot).Occupied, Is.False);
            client.System<Content.Client.DeadSpace.Gizmo.GizmoItemVisualsSystem>().FrameUpdate(0f);
            var sprite = client.EntMan.GetComponent<Robust.Client.GameObjects.SpriteComponent>(robot);
            var sprites = client.System<Robust.Client.GameObjects.SpriteSystem>();
            Assert.That(sprites.LayerMapTryGet((robot, sprite), "head-0", out var index, false), Is.True);
            Assert.That(sprite.LayerData[index].Visible, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GizmoRobot")]
    [TestCase("GizmoDroneOrb")]
    public async Task HatLeavesRobotHandAndControlsFree(string chassis)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            var robot = entities.SpawnAtPosition(chassis, at);
            var hat = entities.SpawnAtPosition("ClothingHeadHatTophat", at);
            var board = Board(entities, at, "on press btn1 clicked = 1 end", ("Motor", "motor1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var hands = server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(user, hat), Is.True);
            entities.EventBus.RaiseLocalEvent(robot, new InteractUsingEvent(user, hat, robot, at));
            Assert.That(server.System<InventorySystem>().TryGetSlotEntity(robot, "head", out var head), Is.True);
            Assert.That(head, Is.EqualTo(hat));
            Assert.That(hands.IsHolding(robot, hat), Is.False);
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.Vm.Variables["clicked"].AsNumber(), Is.EqualTo(1));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("missing")]
    [TestCase("locked")]
    [TestCase("permitted")]
    public async Task ValveRequiresPhysicalAccessAndEnabledStationInterface(string mode)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var robot = entities.SpawnAtPosition("GizmoRobot", at);
            var user = entities.SpawnAtPosition("MobHuman", at);
            var valve = entities.SpawnAtPosition("GasValve", at);
            var tap = entities.GetComponent<Content.Shared.Atmos.Piping.Binary.Components.GasValveComponent>(valve);
            var initial = tap.Open;
            var board = Board(entities, at, $"on press btn1 ok = machine(\"open\",{(initial ? 0 : 1)}) end",
                ("Machine", "machine1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            if (mode != "missing")
            {
                var containers = server.System<SharedContainerSystem>();
                var card = entities.SpawnAtPosition("AtmosIDCard", at);
                Assert.That(containers.Insert(card, containers.EnsureContainer<ContainerSlot>(robot, "gizmo_robot_id")), Is.True);
            }
            if (mode == "locked")
                entities.GetComponent<GizmoCaseComponent>(robot).Denied.Add("station");
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            live.Target = valve;
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            Assert.That(live.Vm.Variables["ok"].Truthy, Is.EqualTo(mode == "permitted"), live.LastError);
            Assert.That(tap.Open, Is.EqualTo(mode == "permitted" ? !initial : initial));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WallGameSeatsAndRobotKits()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var robot = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var panel = entities.SpawnAtPosition("GizmoWallPanel", at);
            var cart = entities.SpawnAtPosition("GizmoGameCartridge", at);
            var first = entities.SpawnAtPosition("MobHuman", at);
            var second = entities.SpawnAtPosition("MobHuman", at);
            var slots = server.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(panel, "gizmo_game", cart, first), Is.True);
            var game = new GizmoMatch(cart, "on press act score 1 end on press p2act score 2 end",
                server.ResolveDependency<IPrototypeManager>(), 7);
            Assert.That(game.Failed, Is.False);
            game.Seats[first] = 1;
            game.Seats[second] = 2;
            game.Seats[panel] = 0;
            game.Key(first, "act", true, TimeSpan.FromSeconds(1));
            game.Key(second, "act", true, TimeSpan.FromSeconds(1));
            game.Key(panel, "act", true, TimeSpan.FromSeconds(1));
            game.Advance();
            Assert.That(game.Snapshot(0, 0).Score, Is.EqualTo(3));
            Assert.That(game.Held("p2act"), Is.True);
            game.Leave(second);
            Assert.That(game.Held("p2act"), Is.False);
            robot = entities.SpawnAtPosition("GizmoRobotMedic", at);
            var board = Board(entities, at, """
                on press button1
                  ok = eyes("happy")
                  shade = paint("science")
                  guardon = shield(1)
                  mode = bay("tools")
                end
                """, ("Animator", "pose1"), ("Guard", "guard1"), ("Button", "button1"), ("Arm", "arm1"));
            Assert.That(slots.TryInsert(robot, "gizmo_board", board, first), Is.True);
            var seat = entities.GetComponent<StrapComponent>(robot);
            var buckle = server.System<SharedBuckleSystem>();
            var standing = server.System<StandingStateSystem>();
            Assert.That(seat.Position, Is.EqualTo(StrapPosition.Stand));
            Assert.That(seat.BuckleOffset, Is.EqualTo(System.Numerics.Vector2.Zero));
            Assert.That(standing.Down(second), Is.True);
            Assert.That(buckle.TryBuckle(second, robot, robot, popup: false), Is.True);
            Assert.That(buckle.TryBuckle(first, robot, robot, popup: false), Is.False);
            var passenger = entities.GetComponent<TransformComponent>(second);
            foreach (var direction in new[] { 0, 90, 180, 270 })
            {
                server.System<SharedTransformSystem>().SetLocalRotation(robot, Robust.Shared.Maths.Angle.FromDegrees(direction));
                Assert.That(passenger.ParentUid, Is.EqualTo(robot));
                Assert.That(passenger.LocalPosition, Is.EqualTo(System.Numerics.Vector2.Zero));
                Assert.That(passenger.LocalRotation, Is.EqualTo(Robust.Shared.Maths.Angle.Zero));
            }
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(first, robot, true));
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            var body = entities.GetComponent<GizmoCaseComponent>(robot);
            Assert.That(body.Eyes, Is.EqualTo("happy"), live.LastError);
            Assert.That(body.Guard, Is.True);
            Assert.That(live.Barrier.HasValue, Is.True);
            Assert.That(entities.GetComponent<PhysicsComponent>(live.Barrier.Value).CanCollide, Is.True);
            Assert.That(entities.GetComponent<TransformComponent>(live.Barrier.Value).ParentUid, Is.EqualTo(robot));
            Assert.That(body.Paint, Is.EqualTo("science"));
            Assert.That(live.SelectedBin, Is.EqualTo("tools"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoBeaconTextBoundedBeforeFireEvent()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid robot = default;
        EntityUid alarm = default;
        var room = new string('Я', GizmoInterpreter.MaxText);
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            var beacon = entities.SpawnAtPosition("DefaultStationBeacon", at);
            var nav = entities.GetComponent<NavMapBeaconComponent>(beacon);
            var warp = entities.GetComponent<WarpPointComponent>(beacon);
            var cfg = server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>();
            var limit = Content.Shared.CCVar.CCVars.MaxNameLength;
            var previous = cfg.GetCVar(limit);
            void Configure(string label) => entities.EventBus.RaiseLocalEvent(beacon,
                new NavMapBeaconConfigureBuiMessage(label, true, nav.Color) { Actor = user });
            try
            {
                cfg.SetCVar(limit, 8);
                Configure("123456789");
                Assert.That(nav.Text, Is.EqualTo("12345678"));
                Assert.That(warp.Location, Is.EqualTo(nav.Text));
                Configure("1234567\U0001F680");
                Assert.That(nav.Text, Is.EqualTo("1234567"));
                Configure(null);
                Assert.That(nav.Text, Is.Null);
                Assert.That(warp.Location, Is.Null);
                cfg.SetCVar(limit, GizmoInterpreter.MaxText + 16);
                Configure(room + "suffix");
                Assert.That(nav.Text, Is.EqualTo(room + "suffix"));
            }
            finally
            {
                cfg.SetCVar(limit, previous);
            }

            alarm = entities.SpawnAtPosition("FireAlarm", at);
            if (entities.TryGetComponent<ApcPowerReceiverComponent>(alarm, out var power))
                power.NeedsPower = false;
            robot = entities.SpawnAtPosition("GizmoRobot", at);
            var board = Board(entities, at, "on event \"fire\" received = value end",
                ("StationLink", "link1"), ("Mapper", "atlas1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var containers = server.System<SharedContainerSystem>();
            var card = entities.SpawnAtPosition("EngineeringIDCard", at);
            Assert.That(containers.Insert(card, containers.EnsureContainer<ContainerSlot>(robot, "gizmo_robot_id")), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.Vm, Is.Not.Null, runtime.LastError);
            Assert.That(runtime.Net.LinkedToProcessor(runtime.Parts["link1"]), Is.True);
        });
        await server.WaitRunTicks(10);
        await server.WaitAssertion(() =>
        {
            var signals = entities.GetComponent<Content.Server.Atmos.Monitor.Components.AtmosAlarmableComponent>(alarm);
            signals.NetworkAlarmStates["test"] = Content.Shared.Atmos.Monitor.AtmosAlarmType.Danger;
            if (entities.TryGetComponent<ApcPowerReceiverComponent>(alarm, out var power))
                Assert.That(power.Powered, Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            runtime.WatchedMachine = alarm;
        });
        await server.WaitRunTicks(45);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.LastRoom, Is.EqualTo(room));
            Assert.That(runtime.WatchedMachine, Is.EqualTo(alarm));
            Assert.That(runtime.LastSignal, Is.EqualTo("danger"));
            Assert.That(runtime.Vm.Variables.ContainsKey("received"), Is.True, runtime.LastError);
            Assert.That(runtime.Vm.Variables["received"].Text, Is.EqualTo(room));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoFirmwareStartupEnforcesSourceLimit()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            GizmoRuntimeComponent Boot(string program)
            {
                var shell = entities.SpawnAtPosition("GizmoCaseHandheld", at);
                Assert.That(slots.TryInsert(shell, "gizmo_board", Board(entities, at, program), user), Is.True);
                return entities.GetComponent<GizmoRuntimeComponent>(shell);
            }

            var valid = "on start done = 1 end".PadRight(GizmoTerminalComponent.BoardLimit);
            var active = Boot(valid);
            Assert.That(active.Vm, Is.Not.Null, active.LastError);
            Assert.That(active.Vm.Variables["done"].Truthy, Is.True);
            var blocked = Boot(valid + " ");
            Assert.That(blocked.Vm, Is.Null);
            Assert.That(blocked.LastError, Does.Contain(Loc.GetString("gizmo-script-error-too-long")));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true, 0)]
    [TestCase(false, 0)]
    [TestCase(true, GizmoTerminalComponent.BoardLimit)]
    [TestCase(true, GizmoTerminalComponent.BoardLimit + 1)]
    public async Task GizmoFirmwareRequiresNamedSender(bool allowed, int size)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            var rack = entities.SpawnAtPosition("GizmoCaseServer", at);
            server.System<SharedTransformSystem>().AnchorEntity(rack);
            var sender = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            var target = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            var board = Board(entities, at, "on start x = 1 end", ("Wireless", "wifi1"), ("Button", "btn1"));
            Assert.That(slots.TryInsert(target, "gizmo_board", board, user), Is.True);
            var receiver = entities.GetComponent<GizmoRuntimeComponent>(target);
            var data = entities.GetComponent<GizmoBoardComponent>(board);
            data.Parameters["setting"] = "value";
            data.Interface = GizmoLayout.Sample;
            var source = $"on press btn1 ok = network(\"flash\",\"{receiver.Address}\") end";
            var main = Board(entities, at, source, ("Wireless", "wifi1"), ("Button", "btn1"));
            Assert.That(slots.TryInsert(sender, "gizmo_board", main, user), Is.True);
            Assert.That(slots.TryInsert(rack, "gizmo_board", Board(entities, at, "on start x = 1 end"), user), Is.True);
            source = source.PadRight(size);
            entities.GetComponent<GizmoBoardComponent>(main).Source = source;
            var accepted = allowed && size <= GizmoTerminalComponent.BoardLimit;
            receiver.UpdateSource = allowed ? sender : rack;
            receiver.UpdateUntil = TimeSpan.MaxValue;
            entities.EventBus.RaiseLocalEvent(sender, new ActivateInWorldEvent(user, sender, true));
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(sender);
            Assert.That(runtime.Vm, Is.Not.Null, runtime.LastError);
            Assert.That(runtime.Vm.Variables["ok"].Truthy, Is.EqualTo(accepted));
            Assert.That(data.Parameters["setting"], Is.EqualTo("value"));
            Assert.That(data.Interface, Is.EqualTo(GizmoLayout.Sample));
            Assert.That(data.Source, Is.EqualTo(accepted ? source : "on start x = 1 end"));
            Assert.That(data.Versions.Count, Is.EqualTo(accepted ? 1 : 0));
            Assert.That(receiver.HardwareChanged, Is.EqualTo(accepted));
            if (accepted)
                Assert.That(receiver.UpdateSource, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GizmoRobotMedic", "medical", "security", true)]
    [TestCase("GizmoDroneOrb", "security", "medical", true)]
    [TestCase("GizmoCaseAlarm", "amber", "silent", false)]
    [TestCase("GizmoCaseCart", "medical", "medical", false)]
    [TestCase("GizmoCaseGate", "security", "security", true)]
    [TestCase("GizmoCaseMounted", "", "silent", false)]
    [TestCase("GizmoCaseHandheld", "", "silent", false)]
    public async Task GizmoSirenModesAndStop(string chassis, string light, string tone, bool sound)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var robot = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            robot = entities.SpawnAtPosition(chassis, at);
            var user = entities.SpawnAtPosition("MobHuman", at);
            var body = entities.GetComponent<GizmoCaseComponent>(robot);
            if (!sound && tone != "silent")
                body.VolumeLimit = 0;
            var call = $"siren(\"{light}\",\"{tone}\",1)";
            if (light == "")
                call = "siren(1)";
            if (chassis == "GizmoDroneOrb")
            {
                body.DefaultSirenLights = light;
                body.DefaultSirenSound = tone;
                call = "siren(1)";
            }
            var board = Board(entities, at, $"on press btn1 ok = {call} end",
                ("Siren", "siren1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            Assert.That(body.SirenLights, Is.EqualTo(light), live.LastError);
            if (light == "")
            {
                Assert.That(live.SirenAudio.HasValue || live.SirenLight.HasValue, Is.False);
                Assert.That(live.Hardware.Contains("Siren"), Is.False);
                return;
            }
            Assert.That(live.SirenLight.HasValue, Is.True);
            Assert.That(entities.GetComponent<TransformComponent>(live.SirenLight.Value).ParentUid, Is.EqualTo(robot));
            Assert.That(live.SirenAudio.HasValue, Is.EqualTo(sound));
            Assert.That(live.SirenSound, Is.EqualTo(sound ? tone : "silent"));
        });
        await server.WaitRunTicks(chassis == "GizmoDroneOrb" ? 420 : 90);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.SirenLight, Is.Null);
            Assert.That(live.SirenAudio, Is.Null);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(robot).SirenLights, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoMedicSeatChangesWithoutUnbuckling()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var robot = entities.SpawnAtPosition("GizmoRobotMedic", at);
            var user = entities.SpawnAtPosition("MobHuman", at);
            var board = Board(entities, at, """
                on press btn1
                  write motor1 "seat" posture
                  riding = read(motor1,"occupied")
                  flat = read(motor1,"reclined")
                  current = read(motor1,"seat")
                end
                """, ("Motor", "motor1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            var vm = runtime.Vm;
            Assert.That(vm, Is.Not.Null, runtime.LastError);
            var chair = entities.GetComponent<GizmoMedicComponent>(robot);
            var standing = server.System<StandingStateSystem>();
            void Posture(string mode, bool occupied, bool reclined)
            {
                vm.Variables["posture"] = new GizmoValue(mode);
                Assert.That(vm.Fire(GizmoEventKind.Press, "btn1"), Is.Null);
                Assert.That(vm.Variables["current"].ToString(), Is.EqualTo(mode));
                Assert.That(vm.Variables["riding"].Truthy, Is.EqualTo(occupied));
                Assert.That(vm.Variables["flat"].Truthy, Is.EqualTo(reclined));
                Assert.That(chair.Reclined, Is.EqualTo(reclined));
                if (!occupied)
                    return;
                Assert.That(entities.GetComponent<BuckleComponent>(user).BuckledTo, Is.EqualTo(robot));
                Assert.That(standing.IsDown(user), Is.EqualTo(reclined));
            }
            Posture("bed", false, true);
            Posture("chair", false, false);
            Assert.That(server.System<SharedBuckleSystem>().TryBuckle(user, null, robot, popup: false), Is.True);
            Posture("bed", true, true);
            Posture("chair", true, false);
            Posture("bed", true, true);
            Posture("auto", true, false);
            server.System<MobStateSystem>().ChangeMobState(user, MobState.Critical);
            Assert.That(chair.Reclined, Is.True);
            Posture("chair", true, true);
            server.System<MobStateSystem>().ChangeMobState(user, MobState.Alive);
            Assert.That(chair.Reclined, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoMedicSeatsCriticalAndDeadPatients()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var robot = entities.SpawnAtPosition("GizmoRobotMedic", at);
            var user = entities.SpawnAtPosition("MobHuman", at);
            var board = Board(entities, at, "on start end", ("Arm", "arm1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var buckle = server.System<SharedBuckleSystem>();
            var standing = server.System<StandingStateSystem>();
            var states = server.System<MobStateSystem>();
            foreach (var state in new[] { MobState.Critical, MobState.Dead })
            {
                var patient = entities.SpawnAtPosition("MobHuman", at);
                states.ChangeMobState(patient, state);
                Assert.That(states.IsIncapacitated(patient), Is.True, state.ToString());
                Assert.That(buckle.TryBuckle(patient, robot, robot, popup: false), Is.True, state.ToString());
                var chair = entities.GetComponent<GizmoMedicComponent>(robot);
                Assert.That(standing.IsDown(patient), Is.True, state.ToString());
                Assert.That(chair.Reclined && chair.Occupied, Is.True);
                Assert.That(entities.GetComponent<TransformComponent>(patient).LocalPosition, Is.EqualTo(System.Numerics.Vector2.Zero));
                if (state == MobState.Critical)
                {
                    states.ChangeMobState(patient, MobState.Alive);
                    Assert.That(chair.Reclined, Is.False);
                    Assert.That(standing.IsDown(patient), Is.False);
                    states.ChangeMobState(patient, MobState.Critical);
                    Assert.That(chair.Reclined, Is.True);
                    Assert.That(standing.IsDown(patient), Is.True);
                }
                Assert.That(states.IsIncapacitated(patient), Is.True);
                buckle.Unbuckle(patient, robot);
                Assert.That(chair.Reclined || chair.Occupied, Is.False);
                Assert.That(standing.IsDown(patient), Is.True, state.ToString());
                Assert.That(states.IsIncapacitated(patient), Is.True);
            }
            foreach (var proto in new[] { "GizmoCaseSafe", "GizmoCaseAlarm", "GizmoCaseSorter", "GizmoDockCircuitboard", "GizmoDock" })
                Assert.That(entities.EntityExists(entities.SpawnAtPosition(proto, at)), Is.True, proto);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void GizmoEditorSceneAndGraphics()
    {
        const string source = "on tick\ncounted = counted + 1 # counted\nlabel1 = \"counted\"\nend";
        var renamed = GizmoEditorTools.Rename(source, "counted", "sum1", []);
        Assert.That(renamed, Does.Contain("sum1 = sum1 + 1 # counted"));
        Assert.That(renamed, Does.Contain("\"counted\""));
        Assert.That(GizmoEditorTools.Unused(source).Single(), Does.EndWith("label1"));
        Assert.That(GizmoEditorTools.Format(source).Blocks, Does.Contain((0, 3)));
        var host = new QuietHost { Simulating = true };
        host.Place("sim add item 3 2");
        host.Write("arm1", "grab", GizmoValue.One);
        Assert.That(host.Read("arm1", "holding").AsNumber(), Is.EqualTo(1));
        host.Place("sim add wall 3 2");
        host.Place("sim add target 5 2");
        host.Drive("drive1", GizmoDriveMode.Selected);
        host.Advance();
        Assert.That(host.Read("gps1", "x").AsNumber(), Is.EqualTo(2));
        var layout = "<screen><style id=\"g\" color=\"gold\" gap=\"2\" size=\"20\" align=\"right\"/>" +
            string.Concat(Enumerable.Repeat("<row style=\"g\"/>", 140)) + "</screen>";
        Assert.That(GizmoLayout.TryParse(layout, out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse(layout, out var panel, out _, true), Is.True);
        Assert.That(panel.Root.Children[0].Children[0].Gap, Is.EqualTo(2));
    }

    [Test]
    public async Task RobotUsesKitchenKnifeOnBread()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var robot = EntityUid.Invalid;
        var bread = EntityUid.Invalid;
        var item = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        var hands = server.System<SharedHandsSystem>();
        void Press() => entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            robot = entities.SpawnAtPosition("GizmoDroneOrb", at);
            user = entities.SpawnAtPosition("MobHuman", at);
            item = entities.SpawnAtPosition("KitchenKnife", at);
            bread = entities.SpawnAtPosition("FoodBreadPlain", at);
            var board = Board(entities, at, """
                on press button1
                  if read(arm1,"holding") then
                    apply arm1
                  else
                    grab arm1
                  end
                end
                """, ("Arm", "arm1"), ("Motor", "motor1"), ("Button", "button1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            live.Target = item;
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            Press();
        });
        await server.WaitRunTicks(45);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(hands.IsHolding(robot, item), Is.True, live.Error);
            live.Target = bread;
            Press();
        });
        await server.WaitRunTicks(200);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.ArmWork == null, Is.True, live.Error);
            Assert.That(entities.EntityExists(bread), Is.False, live.Error);
            Assert.That(hands.IsHolding(robot, item), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneArmStoresRetrievesAndThrows()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var robot = EntityUid.Invalid;
        var item = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        var hands = server.System<SharedHandsSystem>();
        void Press() => entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            robot = entities.SpawnAtPosition("GizmoDroneOrb", at);
            user = entities.SpawnAtPosition("MobHuman", at);
            item = entities.SpawnAtPosition("Multitool", at);
            var board = Board(entities, at, """
                on press button1
                  n = n + 1
                  if n == 1 then
                    grab arm1
                  elif n == 2 then
                    store arm1
                  elif n == 3 then
                    take arm1 1
                  else
                    throw arm1
                  end
                end
                """, ("Arm", "arm1"), ("Motor", "motor1"), ("Button", "button1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            live.Target = item;
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            Press();
        });
        await server.WaitRunTicks(45);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.Flying, Is.True);
            Assert.That(entities.GetComponent<Robust.Shared.Physics.Components.PhysicsComponent>(robot).BodyStatus,
                Is.EqualTo(Robust.Shared.Physics.Components.BodyStatus.InAir));
            Assert.That(hands.IsHolding(robot, item), Is.True, live.Error);
            Press();
        });
        await server.WaitRunTicks(45);
        await server.WaitAssertion(() =>
        {
            Assert.That(hands.IsHolding(robot, item), Is.False);
            Assert.That(entities.GetComponent<TransformComponent>(item).ParentUid, Is.EqualTo(robot));
            Press();
        });
        await server.WaitRunTicks(45);
        await server.WaitAssertion(() =>
        {
            Assert.That(hands.IsHolding(robot, item), Is.True);
            Press();
        });
        await server.WaitRunTicks(45);
        await server.WaitAssertion(() =>
        {
            Assert.That(hands.IsHolding(robot, item), Is.False);
            Assert.That(entities.GetComponent<TransformComponent>(item).ParentUid, Is.Not.EqualTo(robot));
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Error, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task InstalledGameKeepsFlashedSourceAfterEject()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        string direct = "", saved = "";
        await server.WaitAssertion(() =>
        {
            const string source = "on start\n  sprite boss 71 20 melon\nend";
            var slots = server.System<ItemSlotsSystem>();
            var loader = server.System<CartridgeLoaderSystem>();
            var terminal = entities.SpawnAtPosition("GizmoTerminal", map.GridCoords);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var cart = entities.SpawnAtPosition("GizmoGameCartridge", map.GridCoords);
            var pda = entities.SpawnAtPosition("PassengerPDA", map.GridCoords);
            server.System<UserInterfaceSystem>().OpenUi(terminal, GizmoTerminalUiKey.Key, user);
            var gameSlot = entities.GetComponent<GizmoTerminalComponent>(terminal).GameSlot;
            Assert.That(slots.TryInsert(terminal, gameSlot, cart, null), Is.True);
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTerminalWriteGameMessage(source) { Actor = user });
            Assert.That(entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source, Is.EqualTo(source));
            Assert.That(slots.TryEject(terminal, gameSlot, null, out _), Is.True);

            Assert.That(slots.TryInsert(pda, CartridgeLoaderComponent.CartridgeSlotId, cart, null), Is.True);
            Assert.That(entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source, Is.EqualTo(source));
            direct = entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source;
            Assert.That(loader.InstallCartridge(pda, cart), Is.True);
            Assert.That(slots.TryEject(pda, CartridgeLoaderComponent.CartridgeSlotId, null, out _), Is.True);
            var installed = loader.GetInstalled(pda).Single(uid => entities.HasComponent<GizmoGameCartridgeComponent>(uid));
            Assert.That(installed, Is.Not.EqualTo(cart));
            saved = entities.GetComponent<GizmoGameCartridgeComponent>(installed).Source;
            Assert.That(saved, Is.EqualTo(source));
        });
        await pair.Client.WaitAssertion(() =>
        {
            using var game = new GizmoGameBoard();
            foreach (var program in new[] { direct, saved })
            {
                Assert.That(game.Play(program), Is.Empty);
                Assert.That(game.X("boss"), Is.EqualTo(71));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task InstalledGameChecksSourceSizeBeforeCopying()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var loader = server.System<CartridgeLoaderSystem>();
            string Install(string source)
            {
                var cart = entities.SpawnAtPosition("GizmoGameCartridge", map.GridCoords);
                var pda = entities.SpawnAtPosition("PassengerPDA", map.GridCoords);
                entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source = source;
                Assert.That(slots.TryInsert(pda, CartridgeLoaderComponent.CartridgeSlotId, cart, null), Is.True);
                Assert.That(loader.InstallCartridge(pda, cart), Is.True);
                var installed = loader.GetInstalled(pda).Single(uid => entities.HasComponent<GizmoGameCartridgeComponent>(uid));
                Assert.That(entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source, Is.EqualTo(source));
                return entities.GetComponent<GizmoGameCartridgeComponent>(installed).Source;
            }

            var limit = new string('a', GizmoGameCartridgeComponent.MaxSource);
            Assert.That(Install(limit), Is.EqualTo(limit));
            Assert.That(Install(limit + "x"), Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WorkbenchConsumesOneKitAndTemplatePreservesIt()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var ui = server.System<UserInterfaceSystem>();
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            var user = Spawn("MobHuman");
            var bench = Spawn("GizmoWorkbench");
            var layout = new GizmoBoardLayout();
            layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 7, 2));
            layout.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 7, 5));
            layout.Parts.Add(new GizmoPlacedPart("Wireless", "wifi1", 3, 5));
            layout.Parts.Add(new GizmoPlacedPart("Light", "light1", 12, 6));
            layout.Parts.Add(new GizmoPlacedPart("Button", "button1", 4, 9));
            layout.Traces.Add(new GizmoTrace(1, 0, 2, 0, 3));
            layout.Vias.Add(new Robust.Shared.Maths.Vector2i(0, 3));
            var parts = layout.Parts.Select(p => Spawn("GizmoPart" + p.Part)).ToArray();
            foreach (var item in parts.Append(Spawn("GizmoSolder10")))
                entities.EventBus.RaiseLocalEvent(bench, new InteractUsingEvent(user, item, bench, map.GridCoords));
            Assert.That(slots.TryInsert(bench, "gizmo_iron", Spawn("GizmoSolderingIron"), null), Is.True);

            GizmoBoardComponent Insert()
            {
                var uid = Spawn("GizmoBoardSmall");
                var board = entities.GetComponent<GizmoBoardComponent>(uid);
                board.Layout = layout.Clone();
                board.Stage = GizmoBoardStage.Soldering;
                foreach (var key in new GizmoSolderPlan(board.Layout, prototypes).Sides.Keys)
                    board.Joints[key] = 1;
                Assert.That(slots.TryInsert(bench, "gizmo_board", uid, null), Is.True);
                return board;
            }

            GizmoWorkbenchBoundUserInterfaceState State()
            {
                Assert.That(ui.TryGetUiState<GizmoWorkbenchBoundUserInterfaceState>(bench, GizmoWorkbenchUiKey.Key, out var state), Is.True);
                return state;
            }

            void Finish() => entities.EventBus.RaiseLocalEvent(bench,
                new GizmoWorkbenchSolderMessage(SolderStep.Finish, "") { Actor = user });

            var first = Insert();
            Assert.That(ui.TryGetUiState<GizmoWorkbenchBoundUserInterfaceState>(bench, GizmoWorkbenchUiKey.Key, out _), Is.False);
            ui.OpenUi(bench, GizmoWorkbenchUiKey.Key, user);
            Assert.That(State().Stored.Count, Is.EqualTo(5));
            Finish();
            Assert.That(first.Stage, Is.EqualTo(GizmoBoardStage.Soldered));
            Assert.That(State().Stored, Is.Empty);
            Assert.That(State().Solder, Is.EqualTo(5));
            Assert.That(parts.All(id => !entities.EntityExists(id)), Is.True);
            ui.CloseUi(bench, GizmoWorkbenchUiKey.Key, user);
            Assert.That(ui.TryGetUiState<GizmoWorkbenchBoundUserInterfaceState>(bench, GizmoWorkbenchUiKey.Key, out _), Is.False);
            Assert.That(slots.TryEject(bench, "gizmo_board", null, out _), Is.True);
            var second = Insert();
            Finish();
            Assert.That(second.Stage, Is.EqualTo(GizmoBoardStage.Soldering));
            ui.OpenUi(bench, GizmoWorkbenchUiKey.Key, user);
            Assert.That(State().Stored, Is.Empty);
            Assert.That(State().Solder, Is.EqualTo(5));

            first.Source = "on press button1 out light1 1 end";
            var template = GizmoBoardTemplate.Capture("Судья", "GizmoBoardSmall", first);
            using var reader = new StringReader(template.Encode());
            var copy = GizmoBoardTemplate.Decode(reader);
            Assert.That(copy.Valid(prototypes, server.ResolveDependency<IComponentFactory>()), Is.True);
            Assert.That(copy.Layout.Traces, Is.EqualTo(layout.Traces));
            Assert.That(copy.Layout.Vias, Is.EqualTo(layout.Vias));
            var printed = entities.GetComponent<GizmoBoardComponent>(Spawn(copy.Board));
            copy.Apply(printed);
            Assert.That(printed.Stage, Is.EqualTo(GizmoBoardStage.Soldered));
            Assert.That(printed.Source, Is.EqualTo(first.Source));
            Assert.That(printed.Joints, Is.EquivalentTo(first.Joints));
            printed.Layout.Parts.Clear();
            Assert.That(copy.Layout.Parts.Count, Is.EqualTo(5));

            Assert.That(slots.TryEject(bench, "gizmo_board", null, out _), Is.True);
            var repair = Spawn("GizmoBoardSmall");
            copy.Apply(entities.GetComponent<GizmoBoardComponent>(repair));
            Assert.That(slots.TryInsert(bench, "gizmo_board", repair, null), Is.True);
            var circuit = entities.GetComponent<GizmoBoardComponent>(repair);
            void Remove() => entities.EventBus.RaiseLocalEvent(bench,
                new GizmoBenchMessage(GizmoBenchAction.Remove, "light1") { Actor = user });
            Remove();
            Remove();
            Assert.That(circuit.Installed.Count, Is.EqualTo(4));
            Assert.That(circuit.Stage, Is.EqualTo(GizmoBoardStage.Drawn));
            Assert.That(circuit.Layout.Parts.Any(p => p.Name == "light1"), Is.False);
            Assert.That(circuit.Joints.Keys.Any(k => k.Contains("light1")), Is.False);
            var fixedJoints = circuit.Joints.Count;
            Assert.That(fixedJoints, Is.Positive);
            var draft = circuit.Layout.Clone();
            draft.Parts.RemoveAt(0);
            entities.EventBus.RaiseLocalEvent(bench, new GizmoWorkbenchSaveLayoutMessage(draft) { Actor = user });
            Assert.That(circuit.Layout.Parts.Count, Is.EqualTo(4));
            entities.EventBus.RaiseLocalEvent(bench, new GizmoWorkbenchWipeMessage { Actor = user });
            Assert.That(circuit.Layout.Parts.Count, Is.EqualTo(4));
            draft = circuit.Layout.Clone();
            draft.Parts[0].X++;
            entities.EventBus.RaiseLocalEvent(bench, new GizmoBenchMessage(GizmoBenchAction.Begin, "", draft) { Actor = user });
            Assert.That(circuit.Stage, Is.EqualTo(GizmoBoardStage.Drawn));
            draft = circuit.Layout.Clone();
            draft.Traces.Clear();
            draft.Parts.Add(new GizmoPlacedPart("Button", "button2", 12, 6));
            entities.EventBus.RaiseLocalEvent(bench, new GizmoWorkbenchSaveLayoutMessage(draft) { Actor = user });
            Assert.That(circuit.Layout.Parts.Count, Is.EqualTo(5));
            Assert.That(circuit.Layout.Traces, Is.Empty);
            entities.EventBus.RaiseLocalEvent(bench, new GizmoBenchMessage(GizmoBenchAction.Begin, "", draft) { Actor = user });
            Assert.That(circuit.Stage, Is.EqualTo(GizmoBoardStage.Soldering));
            Assert.That(circuit.Joints.Count, Is.EqualTo(fixedJoints));
            foreach (var key in new GizmoSolderPlan(circuit.Layout, prototypes).Sides.Keys)
                circuit.Joints[key] = 1;
            Finish();
            Assert.That(circuit.Stage, Is.EqualTo(GizmoBoardStage.Soldering));
            entities.EventBus.RaiseLocalEvent(bench, new InteractUsingEvent(user, Spawn("GizmoPartButton"), bench, map.GridCoords));
            Finish();
            Assert.That(circuit.Stage, Is.EqualTo(GizmoBoardStage.Soldered));
            Assert.That(circuit.Layout.Parts.Count(p => p.Part == "Button"), Is.EqualTo(2));
            Assert.That(State().Solder, Is.EqualTo(4));
            entities.EventBus.RaiseLocalEvent(bench, new GizmoBenchMessage(GizmoBenchAction.Edit, "") { Actor = user });
            Assert.That(circuit.Stage, Is.EqualTo(GizmoBoardStage.Drawn));
            Assert.That(circuit.Installed.Count, Is.EqualTo(5));
            entities.EventBus.RaiseLocalEvent(bench, new GizmoBenchMessage(GizmoBenchAction.Remove, "") { Actor = user });
            Assert.That(circuit.Installed, Is.Empty);
            Assert.That(circuit.Layout.Parts, Is.Empty);
            Assert.That(circuit.Joints, Is.Empty);
            var printer = Spawn("GizmoAdminTerminal");
            ui.OpenUi(printer, GizmoTemplateUiKey.Key, user);
            Assert.That(ui.IsUiOpen(printer, GizmoTemplateUiKey.Key, user), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoHubTestLegacyBenchMessagesCannotLoadLayouts()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var player = await server.AddDummySession();
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var ui = server.System<UserInterfaceSystem>();
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            server.System<MindSystem>().ControlMob(player.UserId, user);
            var layout = new GizmoBoardLayout();
            layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 1, 1, 1));
            layout.Traces.Add(new GizmoTrace(1, 4, 3, 5, 3));
            layout.Vias.Add(new Robust.Shared.Maths.Vector2i(4, 3));
            const string name = "Пробная плата";
            EntityUid Workbench(out GizmoBoardComponent board)
            {
                var bench = entities.SpawnAtPosition("GizmoWorkbench", map.GridCoords);
                var uid = entities.SpawnAtPosition("GizmoBoardSmall", map.GridCoords);
                board = entities.GetComponent<GizmoBoardComponent>(uid);
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(bench, "gizmo_board", uid, null), Is.True);
                ui.OpenUi(bench, GizmoWorkbenchUiKey.Key, user);
                return bench;
            }
            var disk = entities.SpawnAtPosition("GizmoDataDisk", map.GridCoords);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, disk), Is.True);
            var source = Workbench(out _);
            entities.EventBus.RaiseLocalEvent(source, new GizmoBenchMessage(GizmoBenchAction.Export, "", layout) { Actor = user });
            Assert.That(entities.GetComponent<GizmoDiskComponent>(disk).Schematic, Is.Null);
            ui.CloseUi(source, GizmoWorkbenchUiKey.Key, user);
            var dest = Workbench(out var copy);
            entities.EventBus.RaiseLocalEvent(dest, new GizmoBenchMessage(GizmoBenchAction.Import, "") { Actor = user });
            Assert.That(copy.Stage, Is.EqualTo(GizmoBoardStage.Blank));
            Assert.That(copy.Layout.Parts, Is.Empty);
            Assert.That(copy.Installed, Is.Empty);
            ui.CloseUi(dest, GizmoWorkbenchUiKey.Key, user);
            var first = Workbench(out _);
            entities.EventBus.RaiseLocalEvent(first, new GizmoBenchMessage(GizmoBenchAction.Save, name, layout) { Actor = user });
            ui.CloseUi(first, GizmoWorkbenchUiKey.Key, user);
            var next = Workbench(out var board);
            entities.EventBus.RaiseLocalEvent(next, new GizmoBenchMessage(GizmoBenchAction.Load, name) { Actor = user });
            Assert.That(board.Stage, Is.EqualTo(GizmoBoardStage.Blank));
            entities.EventBus.RaiseLocalEvent(next, new GizmoBenchMessage(GizmoBenchAction.Begin, "", layout) { Actor = user });
            Assert.That(board.Layout.Parts.Single().QuarterTurns, Is.EqualTo(1));
            Assert.That(board.Layout.Traces, Is.EqualTo(layout.Traces));
            Assert.That(board.Layout.Vias, Is.EqualTo(layout.Vias));
            Assert.That(board.Installed, Is.Empty);
            Assert.That(board.Joints, Is.Empty);
            Assert.That(board.Source, Is.Empty);
            entities.EventBus.RaiseLocalEvent(next, new GizmoBenchMessage(GizmoBenchAction.Begin, "", board.Layout) { Actor = user });
            Assert.That(board.Stage, Is.EqualTo(GizmoBoardStage.Soldering));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminPrintsFromAnotherTerminalAndLosesAccessOnDeadmin()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Fresh = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var admins = server.ResolveDependency<IAdminManager>();
        var player = await server.AddDummySession();
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() => admins.PromoteHost(player));
        await PoolManager.WaitUntil(server, () => admins.GetAdminData(player) != null);
        await server.WaitAssertion(() =>
        {
            var ui = server.System<UserInterfaceSystem>();
            var hands = server.System<SharedHandsSystem>();
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            server.System<MindSystem>().ControlMob(player.UserId, user);
            var original = entities.SpawnAtPosition("GizmoBoardLarge", map.GridCoords);
            var board = entities.GetComponent<GizmoBoardComponent>(original);
            board.Stage = GizmoBoardStage.Soldered;
            board.Layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 1, 1));
            board.Source = "on start\nend";
            foreach (var key in new GizmoSolderPlan(board.Layout, server.ResolveDependency<IPrototypeManager>()).Sides.Keys)
                board.Joints[key] = 0.8f;
            Assert.That(hands.TryPickupAnyHand(user, original), Is.True);
            var terminal = entities.SpawnAtPosition("GizmoAdminTerminal", map.GridCoords);
            Assert.That(ui.TryOpenUi(terminal, GizmoTemplateUiKey.Key, user), Is.True);
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTemplateSave("Судья") { Actor = user });
            entities.DeleteEntity(terminal);
            entities.DeleteEntity(original);
            var other = entities.SpawnAtPosition("GizmoAdminTerminal", map.GridCoords);
            Assert.That(ui.TryOpenUi(other, GizmoTemplateUiKey.Key, user), Is.True);
            Assert.That(ui.TryGetUiState<GizmoTemplateList>(other, GizmoTemplateUiKey.Key, out var state), Is.True);
            Assert.That(state.Names["Судья"], Is.EqualTo(1));
            void Print() => entities.EventBus.RaiseLocalEvent(other, new GizmoTemplatePrint("Судья") { Actor = user });
            Print();
            var copy = hands.GetActiveItem(user);
            Assert.That(copy, Is.Not.Null);
            var printed = entities.GetComponent<GizmoBoardComponent>(copy.Value);
            Assert.That(printed.MaxParts, Is.EqualTo(16));
            Assert.That(printed.Stage, Is.EqualTo(GizmoBoardStage.Soldered));
            Assert.That(printed.Source, Is.EqualTo("on start\nend"));
            var count = entities.Count<GizmoBoardComponent>();
            admins.DeAdmin(player);
            Print();
            Assert.That(entities.Count<GizmoBoardComponent>(), Is.EqualTo(count));
        });
        await pair.CleanReturnAsync();
    }

    private static EntityUid RemoveBoard(IEntityManager entities, ItemSlotsSystem slots, EntityUid item, EntityCoordinates at)
    {
        var user = entities.SpawnAtPosition("MobHuman", at);
        var card = entities.SpawnAtPosition("ResearchIDCard", at);
        entities.EventBus.RaiseLocalEvent(item, new InteractUsingEvent(user, card, item, at));
        Assert.That(slots.TryEject(item, "gizmo_board", user, out var board), Is.True);
        entities.DeleteEntity(user);
        entities.DeleteEntity(card);
        return board.Value;
    }

    [Test]
    public async Task GizmoHubTestAdminTemplatesAreRoundLocalAndBounded()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Fresh = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var admins = server.ResolveDependency<IAdminManager>();
        var player = await server.AddDummySession();
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() => admins.PromoteHost(player));
        await PoolManager.WaitUntil(server, () => admins.GetAdminData(player) != null);
        await server.WaitAssertion(() =>
        {
            const int limit = GizmoTemplateTerminalSystem.MaxDirectoryEntries;
            var data = server.ResolveDependency<IResourceManager>().UserData;
            var dir = new ResPath("/gizmo/board-templates");
            data.CreateDir(dir);
            var original = entities.SpawnAtPosition("GizmoBoardLarge", map.GridCoords);
            var board = entities.GetComponent<GizmoBoardComponent>(original);
            board.Stage = GizmoBoardStage.Soldered;
            board.Layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 1, 1));
            foreach (var key in new GizmoSolderPlan(board.Layout, server.ResolveDependency<IPrototypeManager>()).Sides.Keys)
                board.Joints[key] = 0.8f;
            for (var i = 0; i <= limit; i++)
            {
                using var file = data.OpenWriteText(dir / $"{i}.json");
                file.Write(GizmoBoardTemplate.Capture($"Board {i}", "GizmoBoardLarge", board).Encode());
            }

            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            server.System<MindSystem>().ControlMob(player.UserId, user);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, original), Is.True);
            var terminal = entities.SpawnAtPosition("GizmoAdminTerminal", map.GridCoords);
            var ui = server.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(terminal, GizmoTemplateUiKey.Key, user), Is.True);
            Assert.That(ui.TryGetUiState<GizmoTemplateList>(terminal, GizmoTemplateUiKey.Key, out var state), Is.True);
            Assert.That(state.Names, Is.Empty);
            for (var i = 0; i < limit; i++)
                entities.EventBus.RaiseLocalEvent(terminal, new GizmoTemplateSave($"Temp {i}") { Actor = user });
            Assert.That(ui.TryGetUiState<GizmoTemplateList>(terminal, GizmoTemplateUiKey.Key, out state), Is.True);
            Assert.That(state.Names.Count, Is.EqualTo(limit));
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTemplateSave("Extra") { Actor = user });
            Assert.That(data.DirectoryEntries(dir).Count(), Is.EqualTo(limit + 1));
            var before = entities.Count<GizmoBoardComponent>();
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTemplatePrint(state.Names.Keys.First()) { Actor = user });
            Assert.That(entities.Count<GizmoBoardComponent>(), Is.EqualTo(before + 1));
            entities.EventBus.RaiseEvent(EventSource.Local, new Content.Shared.GameTicking.RoundRestartCleanupEvent());
            user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            server.System<MindSystem>().ControlMob(player.UserId, user);
            var second = entities.SpawnAtPosition("GizmoAdminTerminal", map.GridCoords);
            Assert.That(ui.TryOpenUi(second, GizmoTemplateUiKey.Key, user), Is.True);
            Assert.That(ui.TryGetUiState<GizmoTemplateList>(second, GizmoTemplateUiKey.Key, out state), Is.True);
            Assert.That(state.Names, Is.Empty);
            ui.CloseUi(second, GizmoTemplateUiKey.Key, user);
            Assert.That(ui.TryGetUiState<GizmoTemplateList>(second, GizmoTemplateUiKey.Key, out _), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void TemplateReaderStopsAtSizeLimit()
    {
        const int limit = GizmoBoardTemplate.MaxEncodedLength;
        var json = new GizmoBoardTemplate { Name = "Судья" }.Encode().PadRight(limit);
        using var valid = new StringReader(json);
        Assert.That(GizmoBoardTemplate.Decode(valid)?.Name, Is.EqualTo("Судья"));

        using var oversized = new StringReader(json + "  ");
        Assert.That(GizmoBoardTemplate.Decode(oversized), Is.Null);
        Assert.That(oversized.Read(), Is.EqualTo((int) ' '));
    }

    [Test]
    public async Task ClientChecksResearchAccessAfterRevocation()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var card = EntityUid.Invalid;
        NetEntity itemNet = default;
        NetEntity userNet = default;
        NetEntity cardNet = default;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            var item = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            card = entities.SpawnAtPosition("ResearchIDCard", at);
            var board = Board(entities, at, "", ("Button", "button1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(item, "gizmo_board", board, user), Is.True);
            entities.EventBus.RaiseLocalEvent(item, new InteractUsingEvent(user, card, item, at));
            itemNet = entities.GetNetEntity(item);
            userNet = entities.GetNetEntity(user);
            cardNet = entities.GetNetEntity(card);
        });

        void CheckClient(bool allowed)
        {
            var entities = client.EntMan;
            var item = entities.GetEntity(itemNet);
            var user = entities.GetEntity(userNet);
            var body = entities.GetComponent<GizmoCaseComponent>(item);
            Assert.That(body.ServiceCard, Is.EqualTo(entities.GetEntity(cardNet)));
            Assert.That(client.System<GizmoCaseAccessSystem>().IsOpenFor(body, user), Is.EqualTo(allowed));
            var slots = client.System<ItemSlotsSystem>();
            Assert.That(slots.TryGetSlot(item, body.BoardSlot, out var slot), Is.True);
            Assert.That(slots.CanEject(item, user, slot), Is.EqualTo(allowed));
        }

        await pair.RunTicksSync(15);
        await client.WaitAssertion(() => CheckClient(true));
        await server.WaitAssertion(() => Assert.That(server.System<SharedAccessSystem>().TrySetTags(card, []), Is.True));
        await pair.RunTicksSync(15);
        await client.WaitAssertion(() => CheckClient(false));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CaseServiceRequiresResearchSwipeAndOnlyAllowsTheOpener()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var hands = server.System<SharedHandsSystem>();
            var at = map.GridCoords;
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, at);
            var user = Spawn("MobHuman");
            var visitor = Spawn("MobHuman");
            var item = Spawn("GizmoCaseHandheld");
            var card = Spawn("ResearchIDCard");
            var outsider = Spawn("PassengerIDCard");
            var pda = Spawn("SciencePDA");
            var board = Board(entities, at, "", ("Button", "button1"));
            var other = Spawn("GizmoBoardSmall");
            var body = entities.GetComponent<GizmoCaseComponent>(item);
            Assert.That(hands.TryPickupAnyHand(user, item), Is.True);
            Assert.That(slots.TryInsert(item, body.BoardSlot, board, visitor), Is.True);
            Assert.That(slots.TryGetSlot(item, body.BoardSlot, out var slot), Is.True);

            void Swipe(EntityUid actor, EntityUid id) =>
                entities.EventBus.RaiseLocalEvent(item, new InteractUsingEvent(actor, id, item, at));

            bool CanRename()
            {
                var verbs = new GetVerbsEvent<AlternativeVerb>(user, item, null, null, true, true, true, new());
                entities.EventBus.RaiseLocalEvent(item, verbs);
                return verbs.Verbs.Any(v => v.Text == Loc.GetString("gizmo-case-rename"));
            }

            Assert.That(CanRename(), Is.False);
            Assert.That(slots.TryEject(item, slot, null, out _), Is.False);
            Assert.That(slots.TryEject(item, slot, user, out _), Is.False);
            Assert.That(slots.CanInsert(item, other, user, slot, swap: true), Is.False);
            Swipe(user, outsider);
            Assert.That(slots.CanEject(item, user, slot), Is.False);
            Assert.That(CanRename(), Is.False);
            Swipe(user, card);
            Assert.That(CanRename(), Is.True);
            Assert.That(slots.CanEject(item, user, slot), Is.True);
            Assert.That(slots.TryEject(item, slot, visitor, out _), Is.False);
            Swipe(user, card);
            Assert.That(CanRename(), Is.False);
            Assert.That(slots.CanEject(item, user, slot), Is.False);
            Swipe(user, card);
            Assert.That(server.System<SharedAccessSystem>().TrySetTags(card, []), Is.True);
            Assert.That(CanRename(), Is.False);
            Assert.That(slots.CanEject(item, user, slot), Is.False);
            Swipe(user, pda);
            Assert.That(CanRename(), Is.True);
            Assert.That(slots.TryEject(item, slot, user, out var removed), Is.True);
            Assert.That(removed, Is.EqualTo(board));

            var chassis = Spawn("GizmoRobotChassis");
            Assert.That(slots.TryInsert(chassis, "gizmo_board", board, user), Is.True);
            entities.EventBus.RaiseLocalEvent(chassis, new UseInHandEvent(visitor));
            var robot = entities.GetComponent<TransformComponent>(board).ParentUid;
            Assert.That(entities.GetComponent<MetaDataComponent>(robot).EntityPrototype?.ID, Is.EqualTo("GizmoRobot"));
            Assert.That(slots.TryEject(robot, "gizmo_board", visitor, out _), Is.False);
            var fold = new GetVerbsEvent<AlternativeVerb>(visitor, robot, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(robot, fold);
            fold.Verbs.Single(v => v.Text == Loc.GetString("gizmo-robot-fold")).Act();
            var folded = entities.GetComponent<TransformComponent>(board).ParentUid;
            Assert.That(entities.GetComponent<MetaDataComponent>(folded).EntityPrototype?.ID, Is.EqualTo("GizmoRobotChassis"));
            Assert.That(slots.TryEject(folded, "gizmo_board", visitor, out _), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GizmoCaseMounted")]
    [TestCase("GizmoWallPanel")]
    public async Task MountedCaseWorksOnWallAndComesOff(string chassis)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var hands = server.System<SharedHandsSystem>();
            var slots = server.System<ItemSlotsSystem>();
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var user = entities.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid.Owner, 0.5f, -0.5f));
            var wall = entities.SpawnAtPosition("WallSolid", at);
            foreach (var prototype in new[] { "GizmoBoardSmall", "GizmoBoardLarge" })
            {
                var item = entities.SpawnAtPosition(chassis, at);
                var board = entities.SpawnAtPosition(prototype, at);
                var component = entities.GetComponent<GizmoBoardComponent>(board);
                component.Stage = GizmoBoardStage.Soldered;
                component.Layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 2, 1));
                component.Layout.Parts.Add(new GizmoPlacedPart("Button", "button1", 2, 2));
                component.Layout.Traces.Add(new GizmoTrace(0, 2, 1, 2, 2));
                Assert.That(slots.TryInsert(item, "gizmo_board", board, null), Is.True);
                Assert.That(hands.TryPickupAnyHand(user, item), Is.True);
                entities.EventBus.RaiseLocalEvent(item, new AfterInteractEvent(user, item, wall, at, true));
                Assert.That(entities.GetComponent<TransformComponent>(item).Anchored, Is.True);
                Assert.That(entities.HasComponent<WallMountComponent>(item), Is.True);
                entities.EventBus.RaiseLocalEvent(item, new ActivateInWorldEvent(user, item, true));
                if (chassis == "GizmoCaseMounted")
                    Assert.That(entities.GetComponent<GizmoRuntimeComponent>(item).Inputs["button1"], Is.EqualTo(1));
                else
                    Assert.That(entities.HasComponent<GizmoPanelComponent>(item), Is.True);
                server.System<SharedTransformSystem>().Unanchor(item);
                entities.EventBus.RaiseLocalEvent(item, new UserUnanchoredEvent(user, entities.SpawnAtPosition("Wrench", at)));
                Assert.That(hands.IsHolding(user, item), Is.True);
                entities.DeleteEntity(item);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TerminalViewIsReadOnlyAndFollowsTheOperator()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var ui = server.System<UserInterfaceSystem>();
            var terminal = entities.SpawnAtPosition("GizmoTerminal", map.GridCoords);
            var comp = entities.GetComponent<GizmoTerminalComponent>(terminal);
            var first = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var second = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var late = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            const GizmoTerminalUiKey key = GizmoTerminalUiKey.Key;
            var slots = server.System<ItemSlotsSystem>();
            var board = entities.SpawnAtPosition("GizmoBoardSmall", map.GridCoords);
            Assert.That(slots.TryInsert(terminal, "gizmo_board", board, null), Is.True);
            var epoch = comp.BoardEpoch;
            ui.OpenUi(terminal, key, first);
            ui.OpenUi(terminal, key, second);
            Assert.That(comp.Operator, Is.EqualTo(first));
            var draft = new GizmoTerminalView(1, "on start\nend", ":w", 1, 2, false, "test", false);
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTerminalViewMessage(draft) { Actor = second });
            Assert.That(comp.View, Is.Null);
            var oversized = draft with { Page = 0, Prompt = new string('x', 257) };
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTerminalViewMessage(oversized) { Actor = first });
            Assert.That(comp.View, Is.Null);
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTerminalViewMessage(draft) { Actor = first });
            ui.OpenUi(terminal, key, late);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(terminal, key, out var state), Is.True);
            Assert.That(state.Sharing, Is.True);
            Assert.That(state.View, Is.EqualTo(draft));
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoOsCommandMessage("boot") { Actor = second });
            Assert.That(comp.Booted, Is.False);
            ui.CloseUi(terminal, key, late);
            ui.CloseUi(terminal, key, first);
            Assert.That(comp.Operator, Is.EqualTo(second));
            Assert.That(comp.View, Is.Null);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(terminal, key, out _), Is.True);
            ui.CloseUi(terminal, key, second);
            Assert.That(comp.Operator, Is.Null);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(terminal, key, out _), Is.False);
            Assert.That(comp.BoardEpoch, Is.EqualTo(epoch));
            Assert.That(slots.TryEject(terminal, "gizmo_board", null, out _), Is.True);
            Assert.That(comp.BoardEpoch, Is.EqualTo(epoch + 1));
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(terminal, key, out _), Is.False);
            ui.OpenUi(terminal, key, first);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(terminal, key, out state), Is.True);
            Assert.That(state.HasBoard, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GateStopsAtSolidStructuresAndLetsPeoplePass()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid gate = default;
        EntityCoordinates Cell(int x) => new(map.Grid.Owner, x + 0.5f, 0.5f);
        await server.WaitAssertion(() =>
        {
            for (var x = 0; x < 5; x++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, Cell(x), map.Tile.Tile);
            entities.SpawnAtPosition("WallSolid", Cell(3));
            entities.SpawnAtPosition("Table", Cell(0));
            gate = entities.SpawnAtPosition("GizmoCaseGate", Cell(2));
            var body = entities.GetComponent<PhysicsComponent>(gate);
            var anchors = server.System<AnchorableSystem>();
            Assert.That(body.CanCollide && body.Hard, Is.True);
            Assert.That(anchors.TileFree(Cell(2), body), Is.True);
            Assert.That(anchors.TileFree(Cell(3), body), Is.False);
            Assert.That(anchors.TileFree(Cell(0), body), Is.False);
            var fixtures = entities.GetComponent<FixturesComponent>(gate).Fixtures;
            Assert.That(fixtures["gate"].Hard, Is.False);
            var frame = fixtures["fix1"];
            Assert.That(frame.Hard, Is.True);
            Assert.That(frame.CollisionMask & (int) CollisionGroup.MobLayer, Is.Zero);
            Assert.That(frame.CollisionLayer & (int) CollisionGroup.MobMask, Is.Zero);
            server.System<SharedPhysicsSystem>().SetLinearVelocity(gate, new System.Numerics.Vector2(5, 0));
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            var position = entities.GetComponent<TransformComponent>(gate).Coordinates;
            Assert.That(position.X, Is.LessThan(2.65f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GateScansCarriedEquipment()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var gates = new EntityUid[4];
        var people = new EntityUid[gates.Length];
        await server.WaitAssertion(() =>
        {
            var inventory = server.System<InventorySystem>();
            var storage = server.System<SharedStorageSystem>();
            var hands = server.System<SharedHandsSystem>();
            var slots = server.System<ItemSlotsSystem>();
            for (var x = 0; x < 3 * gates.Length; x++)
            {
                var tile = new EntityCoordinates(map.Grid.Owner, x + 0.5f, 0.5f);
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, tile, map.Tile.Tile);
            }
            for (var i = 0; i < gates.Length; i++)
            {
                var cell = new EntityCoordinates(map.Grid.Owner, i * 3 + 0.5f, 0.5f);
                EntityUid Spawn(string id) => entities.SpawnEntity(id, cell);
                gates[i] = Spawn("GizmoCaseGate");
                server.System<SharedTransformSystem>().AnchorEntity(gates[i]);
                var board = Board(entities, cell, """
                    on scan
                      crossings = crossings + 1
                      alarm = read(detector1, "weapon")
                      guns = read(detector1, "gun")
                      blades = read(detector1, "melee")
                      bombs = read(detector1, "explosive")
                      rounds = read(detector1, "ammo")
                      total = read(detector1, "count")
                      found = found + total
                    end
                    """, ("MetalDetector", "detector1"));
                Assert.That(slots.TryInsert(gates[i], "gizmo_board", board, null), Is.True);
                var person = people[i] = entities.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid.Owner, i * 3 + 1.5f, 0.5f));
                if (i == 0)
                {
                    Assert.That(hands.TryPickupAnyHand(person, Spawn("Wrench")), Is.True);
                    Assert.That(hands.TryPickupAnyHand(person, Spawn("MagazinePistolEmpty")), Is.True);
                }
                else if (i == 1)
                {
                    Assert.That(hands.TryPickupAnyHand(person, Spawn("WeaponPistolMk58")), Is.True);
                }
                else if (i == 2)
                {
                    Assert.That(inventory.TryEquip(person, Spawn("CartridgePistol"), "pocket1", force: true), Is.True);
                }
                else
                {
                    var pack = Spawn("ClothingBackpack");
                    var belt = Spawn("ClothingBeltSecurity");
                    Assert.That(inventory.TryEquip(person, pack, "back", force: true), Is.True);
                    Assert.That(inventory.TryEquip(person, belt, "belt", force: true), Is.True);
                    Assert.That(storage.Insert(pack, Spawn("ExGrenade"), out _), Is.True);
                    Assert.That(storage.Insert(pack, Spawn("MagazinePistol"), out _), Is.True);
                    Assert.That(storage.Insert(belt, Spawn("CombatKnife"), out _), Is.True);
                }
            }
        });
        await server.WaitRunTicks(5);
        await server.WaitAssertion(() =>
        {
            for (var i = 0; i < gates.Length; i++)
                server.System<SharedTransformSystem>().SetCoordinates(people[i], new EntityCoordinates(map.Grid.Owner, i * 3 + 0.5f, 0.5f));
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            void Check(int i, int alarm, int guns, int blades, int bombs, int rounds, int total)
            {
                var vm = entities.GetComponent<GizmoRuntimeComponent>(gates[i]).Vm;
                Assert.That(vm, Is.Not.Null);
                Assert.That(vm.Variables.ContainsKey("scanned"), Is.True, $"gate {i} missed a crossing");
                var fields = new[] { "alarm", "guns", "blades", "bombs", "rounds", "total" };
                Assert.That(fields.Select(field => vm.Variables[field].Number),
                    Is.EqualTo(new[] { alarm, guns, blades, bombs, rounds, total }), $"gate {i}");
            }
            Check(0, 0, 0, 0, 0, 0, 0);
            Check(1, 1, 1, 0, 0, 0, 1);
            Check(2, 0, 0, 0, 0, 1, 1);
            Check(3, 1, 0, 1, 1, 1, 3);

            var crossing = new EntityCoordinates(map.Grid.Owner, 9.5f, 0.5f);
            for (var i = 0; i < 2; i++)
            {
                server.System<Robust.Shared.Physics.Systems.SharedPhysicsSystem>().WakeBody(people[i]);
                server.System<SharedTransformSystem>().SetCoordinates(people[i], crossing);
            }
        });
        await server.WaitRunTicks(10);
        await server.WaitAssertion(() =>
        {
            var vm = entities.GetComponent<GizmoRuntimeComponent>(gates[3]).Vm;
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(gates[3]);
            Assert.That(vm.Variables["crossings"].Number, Is.EqualTo(3),
                $"target={runtime.Target} queued={runtime.Queued} dropped={runtime.Dropped} trace={string.Join(",", entities.GetComponent<GizmoBoardComponent>(runtime.Board).Trace)}");
            Assert.That(vm.Variables["found"].Number, Is.EqualTo(4));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoHubTestLegacySavesDisabled()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var data = server.ResolveDependency<IResourceManager>().UserData;
            var at = map.GridCoords;
            var user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            EntityUid Terminal()
            {
                var uid = entities.SpawnAtPosition("GizmoTerminal", at);
                var state = entities.GetComponent<GizmoTerminalComponent>(uid);
                state.Operator = user;
                state.Booted = true;
                return uid;
            }

            var terminal = Terminal();
            void Save(string key, string text) => entities.EventBus.RaiseLocalEvent(terminal,
                new GizmoOsSaveMessage(key, text, false) { Actor = user });
            Save("patrol", "on start end");
            Save("patrol_ui", GizmoExamples.BeaconPanel);
            Save("patrol", GizmoExamples.BeaconProgram);
            var file = new ResPath($"/gizmo/files/{pair.Player.UserId}.json");
            Assert.That(data.Exists(file), Is.False);
            var other = Terminal();
            entities.EventBus.RaiseLocalEvent(other, new GizmoOsCommandMessage("load patrol") { Actor = user });
            Assert.That(entities.GetComponent<GizmoTerminalComponent>(other).Files, Is.Empty);

            var bench = entities.SpawnAtPosition("GizmoWorkbench", at);
            var board = entities.SpawnAtPosition("GizmoBoardSmall", at);
            var slots = server.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(bench, "gizmo_board", board, user), Is.True);
            var layout = new GizmoBoardLayout();
            layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 7, 2));
            layout.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 7, 5));
            layout.Traces.Add(new GizmoTrace(1, 0, 2, 0, 3));
            layout.Vias.Add(new Robust.Shared.Maths.Vector2i(0, 3));
            entities.EventBus.RaiseLocalEvent(bench, new GizmoBenchMessage(GizmoBenchAction.Save, "Патруль", layout) { Actor = user });
            Assert.That(data.Exists(new ResPath($"/gizmo/schematics/{pair.Player.UserId}.json")), Is.False);
            var library = entities.SpawnAtPosition("GizmoWorkbench", at);
            var blank = entities.SpawnAtPosition("GizmoBoardSmall", at);
            Assert.That(slots.TryInsert(library, "gizmo_board", blank, user), Is.True);
            entities.EventBus.RaiseLocalEvent(library, new GizmoBenchMessage(GizmoBenchAction.Load, "Патруль") { Actor = user });
            var copy = entities.GetComponent<GizmoBoardComponent>(blank);
            Assert.That(copy.Stage, Is.EqualTo(GizmoBoardStage.Blank));
            Assert.That(copy.Layout.Parts, Is.Empty);
            Assert.That(copy.Source, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoUiFunctionalExampleHandlers()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            GizmoRuntimeComponent Load(string name, int x)
            {
                var demo = GizmoExamples.Library[name];
                var at = new EntityCoordinates(map.Grid.Owner, x + 0.5f, 0.5f);
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, at, map.Tile.Tile);
                var tile = entities.SpawnAtPosition("GizmoWallPanel", at);
                server.System<SharedTransformSystem>().AnchorEntity(tile);
                entities.EnsureComponent<WallMountComponent>(tile);
                var board = Board(entities, at, demo.Source, ("Wireless", "wifi1"));
                entities.GetComponent<GizmoBoardComponent>(board).Interface = demo.Layout;
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(tile, "gizmo_board", board, null), Is.True);
                var runtime = entities.GetComponent<GizmoRuntimeComponent>(tile);
                Assert.That(runtime.Vm, Is.Not.Null, runtime.LastError);
                Assert.That(runtime.Layout, Is.Not.Null);
                return runtime;
            }

            void Click(GizmoRuntimeComponent runtime, string id, string value, bool allowed = true)
            {
                var input = runtime.Layout.Inputs[id];
                Assert.That(input.Accepts(value, key => runtime.Vm.Variables[key].ToString()), Is.EqualTo(allowed), id);
                if (!allowed)
                    return;
                runtime.PanelInput = value;
                Assert.That(runtime.Vm.Fire(GizmoEventKind.Click, id), Is.Null);
                runtime.PanelInput = "";
            }

            var dispatch = Load("dispatch", 0);
            Click(dispatch, "accept", "1", false);
            Click(dispatch, "pick", "Ангар");
            Click(dispatch, "accept", "1");
            Assert.That(dispatch.Vm.Variables["entry"].ToString(), Is.EqualTo("В работе / Ангар"));
            Click(dispatch, "zone", "Медблок");
            Click(dispatch, "pick", "Ангар", false);
            Click(dispatch, "pick", "Химия");
            Assert.That(dispatch.Vm.Variables["chosen"].ToString(), Is.EqualTo("Химия"));

            var batch = Load("batch", 2);
            Click(batch, "digits", "1");
            Click(batch, "digits", "2");
            Click(batch, "digits", "enter");
            Assert.That(batch.Vm.Variables["total"].Number, Is.EqualTo(60));
            Click(batch, "qty", "100", false);
            Click(batch, "adjust", "6");
            Assert.That(batch.Vm.Variables["total"].Number, Is.EqualTo(72));
            Click(batch, "digits", "clear");
            Assert.That(batch.Vm.Variables["total"].Number, Is.Zero);

            var pilot = Load("pilot", 4);
            Click(pilot, "drive", "left");
            Assert.That(pilot.Vm.Variables["order"].ToString(), Is.EqualTo("left"));
            Assert.That(pilot.Recipient, Is.EqualTo("cart"));
        });
        await pair.CleanReturnAsync();
    }


    [Test]
    public async Task GizmoWikiCounterAnswersWallPanel()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid screen = default;
        await server.WaitAssertion(() =>
        {
            var samples = GizmoWikiSamples.Examples.Values.SelectMany(e => new[] { e.Source, e.Layout }).ToArray();
            EntityUid Panel(int x, string address, string button)
            {
                var coords = new EntityCoordinates(map.Grid.Owner, x + 0.5f, 0.5f);
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, coords, map.Tile.Tile);
                var panel = entities.SpawnAtPosition("GizmoWallPanel", coords);
                server.System<SharedTransformSystem>().AnchorEntity(panel);
                entities.EnsureComponent<WallMountComponent>(panel);
                var program = samples.Single(s => s.Contains($"write wifi1 \"address\" \"{address}\""));
                var board = Board(entities, coords, program, ("Wireless", "wifi1"));
                entities.GetComponent<GizmoBoardComponent>(board).Interface =
                    samples.Single(s => s.Contains($"<button id=\"{button}\""));
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(panel, "gizmo_board", board, null), Is.True);
                var live = entities.GetComponent<GizmoRuntimeComponent>(panel);
                Assert.That(live.Vm, Is.Not.Null, live.LastError);
                Assert.That(live.Address, Is.EqualTo(address));
                Assert.That(live.Channel, Is.EqualTo("cargo"));
                Assert.That(live.Layout.Inputs.ContainsKey(button), Is.True);
                return panel;
            }

            var warehouse = Panel(0, "store", "add");
            screen = Panel(4, "hall", "refresh");
            var source = entities.GetComponent<GizmoRuntimeComponent>(warehouse);
            for (var i = 0; i < 6; i++)
                Assert.That(source.Vm.Fire(GizmoEventKind.Click, "add"), Is.Null);
            Assert.That(source.Vm.Variables["count"].Number, Is.EqualTo(6));
            Assert.That(source.Vm.Variables["free"].Number, Is.EqualTo(4));
            var target = entities.GetComponent<GizmoRuntimeComponent>(screen);
            Assert.That(target.Vm.Fire(GizmoEventKind.Click, "refresh"), Is.Null);
        });
        await server.WaitRunTicks(8);
        await server.WaitAssertion(() =>
        {
            var target = entities.GetComponent<GizmoRuntimeComponent>(screen);
            Assert.That(target.Sender, Is.EqualTo("store"), target.LastError);
            Assert.That(target.Vm.Variables["count"].Number, Is.EqualTo(6));
            var face = GizmoWallFace.Read(target.Layout, "", key => target.Vm.Variables[key].ToString());
            Assert.That(face, Is.Not.Null);
            Assert.That(face.Value, Is.EqualTo("6"));
            Assert.That(face.Percent, Is.EqualTo(60));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoWikiNavigationAndLessons()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, PreloadClientResources = true });
        var client = pair.Client;
        await client.WaitAssertion(() =>
        {
            var prototypes = client.ResolveDependency<IPrototypeManager>();
            var catalog = new GizmoWikiCatalog(prototypes, []);
            foreach (var page in catalog.Pages.Values)
            {
                Assert.That(page.Title, Is.Not.Empty.And.Not.StartsWith("gizmo-"), page.Id);
                Assert.That(page.Body, Is.Not.Empty.And.Not.StartsWith("gizmo-"), page.Id);
                foreach (var target in page.Links)
                    Assert.That(catalog.Pages.ContainsKey(target), Is.True, $"{page.Id} -> {target}");
            }
            Assert.That(catalog.In("parts").Count(), Is.EqualTo(prototypes.EnumeratePrototypes<GizmoPartPrototype>().Count()));
            Assert.That(catalog.In("widgets").Count(), Is.EqualTo(GizmoPartHelp.Widgets.Count()));
            Assert.That(catalog.In("samples").Select(p => p.Id), Is.EquivalentTo(GizmoWikiSamples.Examples.Keys));
            Assert.That(catalog.In("lessons").Where(p => p.Category == 1).Select(p => p.Lesson),
                Is.EquivalentTo(GizmoExamples.Library.Keys));
            var modules = prototypes.EnumeratePrototypes<GizmoPartPrototype>().ToArray();
            var roles = modules.ToDictionary(p => p.Prefix + "1", p => p.Role);
            var harmful = modules.ToDictionary(p => p.Prefix + "1", p => p.Harmful);
            var reference = new GizmoWikiWindow();
            using (Assert.EnterMultipleScope())
            {
                foreach (var page in catalog.In("parts"))
                {
                    Assert.That(page.Body.Split('\n'), Has.Length.GreaterThanOrEqualTo(2), page.Id);
                    Assert.That(page.Component, Is.Not.Null, page.Id);
                    Assert.That(prototypes.HasIndex<EntityPrototype>(page.Component.Type.Item), Is.True, page.Id);
                    Assert.That(GizmoWikiWindow.ItemIcon(page.Component.Type.Item, out _), Is.Not.Null, page.Id);
                }
                foreach (var name in GizmoParser.Functions.Concat(GizmoParser.Extra))
                {
                    var page = catalog.Pages[catalog.Resolve(name + "()")];
                    Assert.That(page.Id, Is.EqualTo("fn-" + name));
                    Assert.That(page.Group, Is.EqualTo("functions"), name);
                    Assert.That(catalog.In(page.Family), Does.Contain(page), name);
                    Assert.That(page.Body.Split('\n'), Has.Length.GreaterThanOrEqualTo(2), name);
                    Assert.That(page.Signature, Does.StartWith(name + "("), name);
                    Assert.That(page.Source, Does.Contain(name + "("), name);
                    GizmoParser.Parse(page.Source, roles, harmful, out var errors);
                    Assert.That(errors, Is.Empty, $"{name}\n{page.Source}");
                }
                foreach (var page in catalog.In("widgets").Concat(catalog.In("ui")))
                {
                    Assert.That(page.Body.Split('\n').Any(line => line.Trim().StartsWith('<') && line.Trim().EndsWith('>')),
                        Is.False, page.Id);
                    var valid = GizmoLayout.TryParse(page.Layout, out var layout, out var lineNumber, true);
                    Assert.That(valid, Is.True, $"{page.Id}, line {lineNumber}\n{page.Layout}");
                    Assert.That(layout.Root.Children, Is.Not.Empty, page.Id);
                    reference.Navigate(page.Id);
                    Assert.That(reference.Current, Is.EqualTo(page.Id));
                }
            }
            Assert.That(catalog.Search("round").First().Id, Is.EqualTo("fn-round"));
            Assert.That(catalog.Search("round()").First().Id, Is.EqualTo("fn-round"));
            Assert.That(catalog.Resolve("ООП"), Is.EqualTo("oop"));
            Assert.That(catalog.Resolve("нагетсы"), Is.EqualTo("nuggets"));
            var library = catalog.Pages["nuggets"].Source;
            Assert.That(GizmoLibrary.Nugget("points", library), Is.True);
            foreach (var (id, variable, expected) in new (string, string, int)[]
                     {
                         ("procedures", "result", 15), ("scope", "result", 12), ("scope", "total", 10),
                         ("oop", "result", 2), ("records", "result", 0), ("states", "state", 1),
                         ("callbacks", "result", 2), ("include", "result", 10), ("versions", "result", 10),
                         ("libraries", "result", 10), ("loops", "result", 1), ("settings", "result", 2),
                         ("waiting", "result", 0), ("statemachine", "result", 2),
                     })
            {
                var source = GizmoLibrary.Pack(catalog.Pages[id].Source, [new("points", 3, "id", "A", "B", library)], false);
                var program = GizmoParser.Parse(source, roles, harmful, out var errors);
                Assert.That(errors, Is.Empty, $"{id}\n{source}");
                var vm = new GizmoInterpreter(program, new QuietHost());
                Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null, id);
                if (id == "statemachine")
                {
                    Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
                    Assert.That(vm.Variables[variable].AsNumber(), Is.EqualTo(1));
                    Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
                }
                Assert.That(vm.Variables[variable].AsNumber(), Is.EqualTo(expected), id);
                reference.Navigate(id);
            }
            Assert.That(catalog.In("gamequeries").Select(p => p.Id), Is.EquivalentTo(new[]
            {
                "fn-x", "fn-y", "fn-hit", "fn-partat", "fn-cargoat", "fn-turnat", "fn-floorat", "fn-valueat",
                "fn-selectedat", "fn-pathstate", "fn-visibleat", "fn-seenat",
            }));
            foreach (var page in catalog.In("gamequeries").Append(catalog.Pages["gamekeys"]))
            {
                var source = page.Source.StartsWith("on tap")
                    ? GizmoStudioExamples.TopBlank + "\n:script\n" + page.Source
                    : page.Source;
                Assert.That(GizmoProject.Check(source, prototypes), Is.Empty, $"{page.Id}\n{page.Source}");
                reference.Navigate(page.Id);
            }
            foreach (var page in catalog.In("lessons"))
            {
                var lesson = GizmoHubWindow.LessonData(page.Category, page.Lesson, []);
                Assert.That(lesson.Text, Is.Not.Empty, page.Id);
                if (page.Category != 0)
                    continue;
                var layout = lesson.Layout;
                Assert.That(layout, Is.Not.Null, page.Id);
                Assert.That(GizmoNetlist.Validate(layout, 16, 12, 120, 8, prototypes), Is.EqualTo(GizmoLayoutError.None), page.Id);
                var net = new GizmoNetlist(layout, 16, 12, prototypes);
                Assert.That(net.HasShort, Is.False, page.Id);
                Assert.That(net.Powered.Skip(1), Is.All.True, page.Id);
                for (var i = 2; i < layout.Parts.Count; i++)
                    Assert.That(net.LinkedToProcessor(i), Is.True, layout.Parts[i].Name);
                var installed = layout.Parts.ToDictionary(p => p.Name, p => prototypes.Index<GizmoPartPrototype>(p.Part));
                GizmoParser.Parse(lesson.Text, installed.ToDictionary(p => p.Key, p => p.Value.Role),
                    installed.ToDictionary(p => p.Key, p => p.Value.Harmful), out var errors);
                Assert.That(errors, Is.Empty, $"{page.Id}\n{lesson.Text}");
                reference.Navigate(page.Id);
            }
            Assert.That(catalog.Search("wifi1").First().Id, Is.EqualTo("part-wifi"));
            Assert.That(catalog.Search(":flash").First().Id, Is.EqualTo("flash"));
            Assert.That(catalog.Resolve("ui pilot"), Is.EqualTo("widget-pilot"));
            Assert.That(catalog.Resolve(":example remote"), Is.EqualTo("lesson-1-remote"));
            Assert.That(catalog.Search("offlamp").Select(p => p.Id), Does.Contain("delay"));
            Assert.That(catalog.Search("nosuchgizmo987654").Any(), Is.False);
            var wiki = new GizmoWikiWindow(topic: "vim");
            wiki.Navigate("editor");
            wiki.Move(-1);
            Assert.That(wiki.Current, Is.EqualTo("vim"));
            wiki.Move(1);
            Assert.That(wiki.Current, Is.EqualTo("editor"));
            wiki.Move(-1);
            wiki.Navigate("delay");
            wiki.Move(1);
            Assert.That(wiki.Current, Is.EqualTo("delay"));
            wiki.Navigate("?wifi1");
            wiki.Navigate("part-wifi");
            wiki.Move(-1);
            Assert.That(wiki.Current, Is.EqualTo("?wifi1"));
            foreach (var topic in new[] { "first", "wiring", "solder", "flash", "lesson-1-remote", "counter",
                         "saved", "parts", "lessons", "?nosuchgizmo987654" })
            {
                wiki.Navigate(topic);
                Assert.That(wiki.Current, Is.EqualTo(topic));
            }
            wiki.Dispose();
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RoboticsWikiExamples()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false });
        var server = pair.Server;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        await server.WaitAssertion(() =>
        {
            Assert.That(prototypes.Index(Robotics).StartingInventory.ContainsKey("BoxGizmoBooks"), Is.False);
            var sample = GizmoWikiSamples.Examples["lamp"].Source.ReplaceLineEndings("\n");
            var editor = new GizmoVimBuffer();
            Assert.That(editor.Load(sample), Is.True);
            Assert.That(editor.Ex("2"), Is.True);
            foreach (var key in "$r0")
                editor.Key(key);
            Assert.That(editor.Lines[1].Trim(), Is.EqualTo("out light1 0"));
            editor.Key('u');
            Assert.That(editor.Text, Is.EqualTo(sample));
            foreach (var key in "ggVGd")
                editor.Key(key);
            Assert.That(editor.Text, Is.Empty);
            editor.Key('u');
            Assert.That(editor.Text, Is.EqualTo(sample));
            Assert.That(editor.Ex("clear"), Is.True);
            Assert.That(editor.Text, Is.Empty);
            editor.Key('u');
            Assert.That(editor.Text, Is.EqualTo(sample));

            var modules = prototypes.EnumeratePrototypes<GizmoPartPrototype>().ToArray();
            var parts = modules.ToDictionary(p => p.Prefix + "1", p => p.Role);
            var harmful = modules.ToDictionary(p => p.Prefix + "1", p => p.Harmful);
            var builtins = GizmoParser.Functions.Concat(GizmoParser.Extra).ToHashSet();
            foreach (var module in modules)
            {
                var name = module.Prefix + "1";
                var part = new GizmoTerminalPartInfo(name, module.ID, module.Role, GizmoTerminalLink.Cold, module.Harmful);
                var help = GizmoPartHelp.Describe(name, [part], prototypes);
                Assert.That(help[0], Does.StartWith(name), module.ID);
                Assert.That(help[1], Does.Contain(Loc.GetString("gizmo-terminal-link-cold")), module.ID);
                var command = help.IndexOf(Loc.GetString("gizmo-guide-commands"));
                if (command >= 0)
                {
                    foreach (Match call in HelpCommandPattern().Matches(help[command + 1]))
                        Assert.That(builtins, Does.Contain(call.Value), module.ID);
                }
                var snippet = GizmoPartHelp.Example(module, name);
                if (snippet.Length == 0)
                    continue;
                GizmoParser.Parse(snippet, parts, harmful, out var issues);
                Assert.That(issues, Is.Empty, module.ID + " " + snippet);
            }
            var button = new GizmoTerminalPartInfo("button7", "Button", GizmoPartRole.Button, true, false);
            var led = new GizmoTerminalPartInfo("light3", "Light", GizmoPartRole.Light, true, false);
            var ui = GizmoPartHelp.Describe("ui", [], prototypes);
            Assert.That(ui, Is.EqualTo(GizmoPartHelp.Describe("GizmoUI", [], prototypes)));
            Assert.That(ui, Does.Contain("GizmoUI"));
            Assert.That(string.Join(" ", ui), Does.Contain("dpad"));
            foreach (var name in "screen page row column table scroll style heading text icon progress meter chart button switch input slider select id value max options name theme color size align gap background mode wall tiles glow marquee grid when number stepper dpad keypad tabs list lamp readout log cols weights height lines min step equals unit mount limits network".Split(' '))
            {
                var article = GizmoPartHelp.Describe("ui " + name, [], prototypes);
                Assert.That(article[0], Does.StartWith(name + " "), name);
                Assert.That(GizmoPartHelp.Shell("GizmoUI " + name + " 1", [], prototypes).First(), Is.EqualTo(article[0]));
                var snippet = string.Join("\n", article.Where(s => s.TrimStart().StartsWith('<')));
                if (snippet == "")
                    continue;
                if (!snippet.StartsWith("<screen", StringComparison.Ordinal))
                    snippet = "<screen>" + snippet + "</screen>";
                Assert.That(GizmoLayout.TryParse(snippet, out _, out _), Is.True, name + " " + snippet);
            }
            var guide = GizmoPartHelp.Describe("button7", [button, led], prototypes);
            Assert.That(guide, Does.Contain("on press button7"));
            Assert.That(guide, Does.Contain("  out light3 1"));
            Assert.That(GizmoPartHelp.Describe("button7", [button], prototypes), Does.Contain("  presses = presses + 1"));
            Assert.That(GizmoPartHelp.Describe("siren", [], prototypes), Does.Contain("siren(1)   siren(lights, sound, seconds)   siren(\"off\")"));
            var beacon = new GizmoTerminalPartInfo("siren3", "Siren", GizmoPartRole.Automation, true, false);
            var hints = string.Join("\n", GizmoPartHelp.Describe("siren3", [beacon], prototypes));
            Assert.That(hints, Does.Contain("sirensound=medical"));
            Assert.That(hints, Does.Contain("read(siren3,\"light\")"));
            Assert.That(hints, Does.Contain("read(siren3,\"sound\")"));
            foreach (var topic in new[] { "save", "hub", "nuggets", "bench", "siren", "robots", "eyes", "radio", "multitool", "editor",
                         "photo", "network", "motion", "dock", "machine", "station", "beacon-demo" })
            {
                var query = topic switch { "photo" => "picture", "motion" => "move", _ => topic };
                var help = GizmoPartHelp.Describe(query, [], prototypes);
                Assert.That(help.Count, Is.GreaterThan(1), topic);
                Assert.That(help.Any(x => x.Contains("gizmo-guide-")), Is.False, topic);
            }
            Assert.That(builtins.Select(GizmoPartHelp.Signature).Any(x => x.EndsWith("(...)")), Is.False);
            var signatures = GizmoPartHelp.Describe("functions", [], prototypes);
            var pages = new List<string>();
            for (var i = 1; i <= 20; i++)
            {
                var lines = GizmoPartHelp.Shell($"functions {i}", [], prototypes).ToArray();
                Assert.That(lines.Length, Is.LessThan(GizmoOs.MaxLog));
                Assert.That(lines.All(x => x.Length <= GizmoOs.MaxLine), Is.True);
                pages.AddRange(lines);
                if (lines.Last() != $"help functions {i + 1}")
                    break;
            }
            Assert.That(signatures.All(pages.Contains), Is.True);
            GizmoParser.Parse(GizmoExamples.BeaconProgram, parts, harmful, out var beaconErrors);
            Assert.That(beaconErrors, Is.Empty);
            Assert.That(GizmoLayout.TryParse(GizmoExamples.BeaconPanel, out _, out _), Is.True);
            var storage = new GizmoTerminalComponent { Booted = true };
            var log = new List<string>();
            storage.Files.Add(new GizmoOsFile { Name = "helpers", Source = "function f(x) return x end" });
            Assert.That(GizmoOs.Command(storage, log, "ls").Single(), Does.Not.Contain("helpers"));
            Assert.That(GizmoOs.Command(storage, log, "load helpers").Single(), Does.Not.Contain("Loaded"));
            Assert.That(storage.LoadedName, Is.Empty);
            Assert.That(GizmoOs.Find(storage, "helpers"), Does.Contain("function f"));
            Assert.That(GizmoExamples.Library.Count, Is.EqualTo(24));
            foreach (var (name, example) in GizmoExamples.Library)
            {
                GizmoParser.Parse(example.Source, parts, harmful, out var issues);
                Assert.That(issues, Is.Empty, name + " " + string.Join(", ", issues));
                Assert.That(GizmoLayout.TryParse(example.Layout, out _, out var atLine), Is.True, $"{name} {atLine}");
            }
            var examples = 0;
            var layouts = 0;
            foreach (var (source, layout) in GizmoWikiSamples.Examples.Values)
            {
                if (layout != "")
                {
                    Assert.That(GizmoLayout.TryParse(layout, out var panel, out var row), Is.True, $"{row} {layout}");
                    if (panel.Inputs.ContainsKey("add"))
                        Assert.That(panel.Bindings, Does.Contain("count"));
                    layouts++;
                }

                if (source == "")
                    continue;
                GizmoParser.Parse(source, parts, harmful, out var errors);
                Assert.That(errors, Is.Empty, source);
                Assert.That(GizmoSafety.Restricted(source), Is.False, source);
                examples++;
            }
            Assert.That(examples, Is.GreaterThanOrEqualTo(25));
            Assert.That(layouts, Is.EqualTo(5));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RoboticsFlatpacks()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var ground = server.System<SharedMapSystem>();
        var machines = new[] { "GizmoPrinter", "GizmoTerminal", "GizmoWorkbench" };

        await server.WaitAssertion(() =>
        {
            var job = prototypes.Index(Technician);
            Assert.That(job.SetPreference, Is.True);
            Assert.That(job.Access, Is.EquivalentTo(prototypes.Index(Scientist).Access));
            Assert.That(prototypes.HasIndex(TechnicianLoadout), Is.True);

            var gear = prototypes.Index(job.StartingGear!.Value);
            var headset = entities.SpawnEntity(gear.Equipment["ears"], map.GridCoords);
            var keys = entities.GetComponent<EncryptionKeyHolderComponent>(headset);
            Assert.That(keys.Channels.Select(channel => channel.Id), Is.EquivalentTo(new[] { "Science", "Common", "Engineering" }));
            Assert.That(keys.DefaultChannel, Is.EqualTo("Science"));

            var stock = prototypes.Index(Robotics).StartingInventory;
            Assert.That(stock["GizmoSolder"], Is.EqualTo(7));
            Assert.That(stock["GizmoSolderingIron"], Is.EqualTo(3));
            var user = entities.SpawnEntity("MobHuman", map.GridCoords);
            var tool = entities.SpawnEntity("Multitool", map.GridCoords);
            var occupied = new EntityCoordinates(grid.Owner, 0.5f, 0.5f);
            entities.SpawnEntity("WallSolid", occupied);
            var blocked = entities.SpawnEntity("GizmoPrinterFlatpack", occupied);
            entities.EventBus.RaiseLocalEvent(blocked, new InteractUsingEvent(user, tool, blocked, occupied));
            Assert.That(entities.IsQueuedForDeletion(blocked), Is.False);
            entities.DeleteEntity(blocked);

            for (var i = 0; i < machines.Length; i++)
            {
                var id = machines[i] + "Flatpack";
                Assert.That(stock[id], Is.EqualTo(1));
                var pos = new EntityCoordinates(grid.Owner, i + 1.5f, 0.5f);
                ground.SetTile(grid.Owner, grid.Comp, pos, map.Tile.Tile);
                var pack = entities.SpawnEntity(id, pos);
                var use = new InteractUsingEvent(user, tool, pack, pos);
                entities.EventBus.RaiseLocalEvent(pack, use);
                Assert.That(use.Handled, Is.True, id);
            }
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            var ids = entities.EntityQuery<MetaDataComponent>().Select(meta => meta.EntityPrototype?.ID).ToArray();
            foreach (var machine in machines)
            {
                Assert.That(ids, Does.Contain(machine));
                Assert.That(ids, Does.Not.Contain(machine + "Flatpack"));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ButtonsCargoAndPressurePlate()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var slots = server.System<ItemSlotsSystem>();
        var map = await pair.CreateTestMap();
        var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
        var pack = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var user = entities.SpawnEntity("MobHuman", pos);
            var remote = entities.SpawnAtPosition("GizmoCaseController", pos);
            var panel = Board(entities, pos, "", ("Button", "btn1"), ("Button", "btn2"));
            Assert.That(slots.TryInsert(remote, "gizmo_board", panel, user), Is.True);
            var keys = entities.GetComponent<GizmoRuntimeComponent>(remote).Inputs;
            entities.EventBus.RaiseLocalEvent(remote, new UseInHandEvent(user));
            Assert.That(keys["btn1"], Is.Zero);
            Assert.That(keys["btn2"], Is.Zero);
            var menu = new GetVerbsEvent<AlternativeVerb>(user, remote, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(remote, menu);
            menu.Verbs.Single(v => v.Text == Loc.GetString("gizmo-press-verb", ("button", "btn2"))).Act();
            Assert.That(keys["btn1"], Is.Zero);
            Assert.That(keys["btn2"], Is.EqualTo(1));
            pack = entities.SpawnEntity("GizmoCasePack", pos);
            var board = Board(entities, pos, "", ("Button", "btn1"), ("Button", "btn2"),
                ("Intake", "port1"), ("PressurePlate", "plate1"));
            Assert.That(slots.TryInsert(pack, "gizmo_board", board, null), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(pack);
            entities.EventBus.RaiseLocalEvent(pack, new UseInHandEvent(user));
            Assert.That(runtime.Inputs["btn1"], Is.EqualTo(1));
            Assert.That(runtime.Inputs["btn2"], Is.EqualTo(1));
            entities.EventBus.RaiseLocalEvent(pack, new ActivateInWorldEvent(user, pack, true));
            Assert.That(runtime.Inputs["btn1"], Is.Zero);
            Assert.That(runtime.Inputs["btn2"], Is.Zero);

            var first = entities.SpawnEntity("GizmoPartButton", pos);
            var second = entities.SpawnEntity("GizmoPartButton", pos);
            foreach (var item in new[] { first, second })
                entities.EventBus.RaiseLocalEvent(pack, new InteractUsingEvent(user, item, pack, pos));
            var verbs = new GetVerbsEvent<AlternativeVerb>(user, pack, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(pack, verbs);
            var press = Loc.GetString("gizmo-press-verb", ("button", "btn1"));
            verbs.Verbs.Single(v => v.Text == press).Act();
            Assert.That(runtime.Inputs["btn1"], Is.EqualTo(1));
            Assert.That(runtime.Inputs["btn2"], Is.Zero);
            var remove = verbs.Verbs.Single(v => v.IconEntity == entities.GetNetEntity(second));
            var body = entities.GetComponent<GizmoCaseComponent>(pack);
            body.Locked = true;
            remove.Act();
            Assert.That(entities.GetComponent<TransformComponent>(second).ParentUid, Is.EqualTo(pack));
            body.Locked = false;
            remove.Act();
            Assert.That(entities.GetComponent<TransformComponent>(second).ParentUid, Is.Not.EqualTo(pack));
            Assert.That(entities.GetComponent<TransformComponent>(first).ParentUid, Is.EqualTo(pack));
            Assert.That(body.Loaded, Is.True);

            var deleted = entities.SpawnEntity("GizmoPartButton", MapCoordinates.Nullspace);
            entities.DeleteEntity(deleted);
            runtime.Contacts.Add(deleted);
        });
        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(pack);
            Assert.That(runtime.Contacts.Any(uid => !entities.EntityExists(uid)), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GizmoCaseIndustrial")]
    [TestCase("GizmoCaseManipulator")]
    public async Task BoardWaitsForAnchorAndPower(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var slots = server.System<ItemSlotsSystem>();
        var transform = server.System<SharedTransformSystem>();
        var map = await pair.CreateTestMap();
        var pos = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
        var frame = EntityUid.Invalid;
        var board = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            frame = entities.SpawnEntity(prototype, pos);
            Assert.That(entities.GetComponent<TransformComponent>(frame).Anchored, Is.False);
            board = Board(entities, pos, "on start write mem1 \"started\" 1 end", ("Eeprom", "mem1"));
            Assert.That(slots.TryInsert(frame, "gizmo_board", board, null), Is.True);
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(frame).PendingStart, Is.True);
            transform.AnchorEntity(frame);
        });
        await server.WaitRunTicks(65);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoBoardComponent>(board).Memory, Is.Empty);
            entities.GetComponent<ApcPowerReceiverComponent>(frame).NeedsPower = false;
        });
        await server.WaitRunTicks(65);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(frame).PendingStart, Is.False);
            Assert.That(entities.GetComponent<GizmoBoardComponent>(board).Memory["mem1.started"], Is.EqualTo("1"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ExtensionCasesAndMemory()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var slots = server.System<ItemSlotsSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);

        await server.WaitAssertion(() =>
        {
            foreach (var part in prototypes.EnumeratePrototypes<GizmoPartPrototype>())
            {
                var item = entities.SpawnEntity(part.Item, MapCoordinates.Nullspace);
                Assert.That(entities.GetComponent<GizmoPartComponent>(item).Part.ToString(), Is.EqualTo(part.ID));
                entities.DeleteEntity(item);
                for (byte turn = 0; turn < 4; turn++)
                {
                    var layout = new GizmoBoardLayout();
                    var placed = new GizmoPlacedPart(part.ID, part.Prefix + "1", 1, 1, turn);
                    layout.Parts.Add(placed);
                    for (var i = 0; i < part.Pins.Count; i++)
                    {
                        var pin = placed.PinPosition(part, part.Pins[i]);
                        layout.Traces.Add(new GizmoTrace((byte) (i % 2), pin.X, pin.Y, 0, pin.Y));
                    }
                    var plan = new GizmoSolderPlan(layout, prototypes);
                    Assert.That(plan.Pads.Count, Is.EqualTo(part.Pins.Count), part.ID);
                    for (var i = 0; i < part.Pins.Count; i++)
                    {
                        var pin = placed.PinPosition(part, part.Pins[i]);
                        Assert.That(plan.Pads.ContainsKey((pin.X, pin.Y, (byte) (i % 2))), Is.True, part.ID);
                    }
                }
            }

            foreach (var model in new[] { "Wrist", "Glasses", "Earpiece", "Pack", "Embedded", "Industrial",
                         "Boots", "Mask", "Cart", "Ball", "Cassette", "Manipulator", "Turret", "DirectionalMine" })
            {
                var frame = entities.SpawnEntity("GizmoCase" + model, MapCoordinates.Nullspace);
                Assert.That(slots.TryGetSlot(frame, "gizmo_board", out _), Is.True, model);
                entities.DeleteEntity(frame);
            }

            var uid = Board(entities, Cell(0, 0),
                "on start write mem1 \"test\" num(read(mem1, \"test\")) + 1 end", ("Eeprom", "mem1"));
            var board = entities.GetComponent<GizmoBoardComponent>(uid);
            var body = entities.SpawnEntity("GizmoCaseHandheld", Cell(0, 0));
            Assert.That(slots.TryInsert(body, "gizmo_board", uid, null), Is.True);
            Assert.That(board.Memory["mem1.test"], Is.EqualTo("1"));
            Assert.That(RemoveBoard(entities, slots, body, Cell(0, 0)), Is.EqualTo(uid));
            Assert.That(slots.TryInsert(body, "gizmo_board", uid, null), Is.True);
            Assert.That(board.Memory["mem1.test"], Is.EqualTo("2"));
            entities.DeleteEntity(body);
        });
        var ground = server.System<SharedMapSystem>();
        var first = EntityUid.Invalid;
        var second = EntityUid.Invalid;
        var item = EntityUid.Invalid;
        var bench = EntityUid.Invalid;
        var feed = EntityUid.Invalid;
        var stop = EntityUid.Invalid;
        var door = EntityUid.Invalid;

        EntityUid Place(string prototype, int x, int y)
        {
            var uid = entities.SpawnEntity(prototype, Cell(x, y));
            if (!entities.GetComponent<TransformComponent>(uid).Anchored)
                server.System<SharedTransformSystem>().AnchorEntity(uid);
            entities.GetComponent<ApcPowerReceiverComponent>(uid).NeedsPower = false;
            return uid;
        }

        await server.WaitAssertion(() =>
        {
            var gravity = entities.EnsureComponent<GravityComponent>(grid);
            server.System<GravitySystem>().EnableGravity(grid, gravity);
            for (var x = -1; x <= 3; x++)
            {
                ground.SetTile(grid.Owner, grid.Comp, Cell(x, 0), map.Tile.Tile);
                ground.SetTile(grid.Owner, grid.Comp, Cell(x, -1), map.Tile.Tile);
            }
            for (var x = 5; x <= 7; x++)
                ground.SetTile(grid.Owner, grid.Comp, Cell(x, 0), map.Tile.Tile);
            door = Place("Airlock", 7, 0);
            var frame = entities.SpawnEntity("GizmoCaseHandheld", Cell(3, 0));
            var gun = entities.SpawnEntity("WeaponPistolMk58", Cell(3, 0));
            var spare = entities.SpawnEntity("MagazinePistol", Cell(3, 0));
            var operatorId = entities.SpawnEntity("GizmoPartButton", Cell(3, 0));
            var guns = server.System<GunSystem>();
            var total = guns.GetAmmoCount(gun);
            Assert.That(total, Is.GreaterThan(1));
            var circuit = Board(entities, Cell(3, 0), """
                on start reloadnow = 0 end
                on press btn1
                  if read(safety1,"armed") then
                    if reloadnow then
                      out ammo1 1
                    else
                      out trigger1 1
                      reloadnow = 1
                    end
                  else
                    fire
                    out safety1 1
                  end
                end
                """, ("WeaponMount", "mount1"), ("Trigger", "trigger1"), ("Safety", "safety1"),
                ("Ammo", "ammo1"), ("Button", "btn1"));
            void Insert(EntityUid uid)
            {
                var use = new InteractUsingEvent(operatorId, uid, frame, Cell(3, 0));
                entities.EventBus.RaiseLocalEvent(frame, use);
            }
            Assert.That(slots.TryInsert(frame, "gizmo_board", circuit, null), Is.True);
            Insert(gun);
            Assert.That(entities.GetComponent<TransformComponent>(gun).ParentUid, Is.Not.EqualTo(frame));
            Assert.That(RemoveBoard(entities, slots, frame, Cell(3, 0)), Is.EqualTo(circuit));
            entities.GetComponent<GizmoBoardComponent>(circuit).Harmful = true;
            Assert.That(slots.TryInsert(frame, "gizmo_board", circuit, null), Is.True);
            Insert(gun);
            Assert.That(entities.GetComponent<TransformComponent>(gun).ParentUid, Is.EqualTo(frame));
            Insert(spare);
            Assert.That(entities.GetComponent<TransformComponent>(spare).ParentUid, Is.EqualTo(frame));
            var previous = slots.GetItemOrNull(gun, "gun_magazine");
            Assert.That(slots.GetItemOrNull(gun, "gun_chamber"), Is.Not.Null, "chamber");
            entities.EventBus.RaiseLocalEvent(frame, new UseInHandEvent(operatorId));
            Assert.That(guns.GetAmmoCount(gun), Is.EqualTo(total), "safety");
            entities.EventBus.RaiseLocalEvent(frame, new UseInHandEvent(operatorId));
            Assert.That(guns.GetAmmoCount(gun), Is.EqualTo(total - 1), "shot");
            entities.EventBus.RaiseLocalEvent(frame, new UseInHandEvent(operatorId));
            Assert.That(slots.GetItemOrNull(gun, "gun_magazine"), Is.EqualTo(spare), "reload");
            Assert.That(guns.GetAmmoCount(previous!.Value), Is.EqualTo(total - 2), "spent round");
            Assert.That(RemoveBoard(entities, slots, frame, Cell(3, 0)), Is.EqualTo(circuit));
            Assert.That(entities.GetComponent<TransformComponent>(gun).ParentUid, Is.Not.EqualTo(frame));
            foreach (var spawned in new[] { gun, frame, previous.Value, operatorId, circuit })
                entities.DeleteEntity(spawned);

            Place("GizmoPrinter", -1, 0);
            first = Place("GizmoCaseManipulator", 0, 0);
            feed = Place("ConveyorBelt", 1, 0);
            stop = Place("ConveyorBelt", 1, -1);
            second = Place("GizmoCaseManipulator", 2, -1);
            bench = Place("GizmoWorkbench", 3, -1);
            item = entities.SpawnEntity("GizmoPartButton", Cell(-1, 0));
        });
        await server.WaitRunTicks(65);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<ConveyorComponent>(feed).Powered, Is.True);
            var forward = new SignalReceivedEvent("Forward", first);
            entities.EventBus.RaiseLocalEvent(feed, ref forward);
            var source = Board(entities, Cell(0, 0), """
                on start
                  out arm1 "west"
                end
                on rotated arm1
                  if read(arm1,"holding") then
                    out arm1 "drop"
                  else
                    out arm1 "take"
                  end
                end
                on grabbed arm1
                  out arm1 "east"
                end
                """, ("Arm", "arm1"));
            var receiver = Board(entities, Cell(2, -1), """
                on start
                  out arm1 "west"
                end
                on rotated arm1
                  if read(arm1,"holding") then
                    out arm1 "insert"
                  else
                    out belt1 "forward"
                  end
                end
                on enter detect1
                  if read(arm1,"direction") == "west" then
                    out belt1 "stop"
                    out arm1 "grab"
                  end
                end
                on grabbed arm1
                  out arm1 "east"
                end
                """, ("Arm", "arm1"), ("Presence", "detect1"), ("Conveyor", "belt1"));
            Assert.That(slots.TryInsert(first, "gizmo_board", source, null), Is.True);
            Assert.That(slots.TryInsert(second, "gizmo_board", receiver, null), Is.True);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(first).Moving, Is.True);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(second).Moving, Is.True);
        });
        await server.WaitRunTicks(300);
        await server.WaitAssertion(() =>
        {
            var location = entities.GetComponent<TransformComponent>(item);
            var physics = entities.GetComponent<Robust.Shared.Physics.Components.PhysicsComponent>(item);
            var message = $"{location.Coordinates} awake={physics.Awake} collides={physics.CanCollide} " +
                          $"feed={entities.GetComponent<ConveyorComponent>(feed).State}";
            Assert.That(entities.GetComponent<GizmoCaseComponent>(first).Facing, Is.EqualTo(3), message);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(first).Loaded, Is.False, message);
            Assert.That(entities.GetComponent<ConveyorComponent>(stop).State, Is.EqualTo(ConveyorState.Off), message);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(second).Facing, Is.EqualTo(3), message);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(second).Loaded, Is.False, message);
            Assert.That(location.ParentUid, Is.EqualTo(bench), message);
        });
        await server.WaitAssertion(() =>
        {
            var machine = Place("GizmoPrinter", 5, 0);
            foreach (var recipe in new[] { "GizmoPartButton", "GizmoPartCharge", "GizmoCaseGun",
                         "GizmoCaseGrenade", "GizmoCaseTurret", "GizmoCaseDirectionalMine" })
            {
                var log = new LatheQueueLogEvent(prototypes.Index<LatheRecipePrototype>(recipe));
                entities.EventBus.RaiseLocalEvent(machine, ref log);
                Assert.That(log.Impact, Is.EqualTo(recipe == "GizmoPartButton" ? LogImpact.Low : LogImpact.High), recipe);
            }

            var at = Cell(6, 0);
            var installer = entities.SpawnEntity("MobHuman", at);
            var card = entities.SpawnEntity("PassengerIDCard", at);
            var inventory = server.System<InventorySystem>();
            var readers = server.System<AccessReaderSystem>();
            var locks = server.System<LockSystem>();
            Assert.That(inventory.TryEquip(installer, card, "id", force: true), Is.True);
            var access = server.System<SharedAccessSystem>();
            var visitor = entities.SpawnEntity("GizmoPartButton", at);
            var receiver = entities.GetComponent<ApcPowerReceiverComponent>(machine);
            var reader = entities.EnsureComponent<AccessReaderComponent>(machine);
            readers.TrySetAccesses((machine, reader), ["Engineering"]);
            receiver.PowerDisabled = false;
            EntityUid Controller(string body, string action)
            {
                var controller = entities.SpawnEntity(body, at);
                var circuit = Board(entities, at, $"on press btn1 {action} end", ("Relay", "relay1"), ("Button", "btn1"));
                Assert.That(slots.TryInsert(controller, "gizmo_board", circuit, null), Is.True);
                return controller;
            }

            void Link(EntityUid control, EntityUid target, EntityUid actor) =>
                entities.EventBus.RaiseLocalEvent(control, new AfterInteractEvent(actor, control, target, at, true));

            void Press(EntityUid control)
            {
                entities.GetComponent<GizmoRuntimeComponent>(control).Cooldowns.Clear();
                entities.EventBus.RaiseLocalEvent(control, new UseInHandEvent(visitor));
            }

            var relay = Controller("GizmoCaseHandheld", "out relay1 0");
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.False, "No automatic power target");
            Link(relay, machine, installer);
            Assert.That(access.TrySetTags(card, ["Engineering"]), Is.True);
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.False, "Denied link must not become a grant");
            Link(relay, machine, installer);
            entities.EnsureComponent<LockComponent>(machine);
            locks.Lock(machine, null);
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.False, "Locked machine");
            locks.Unlock(machine, null);
            Assert.That(inventory.TryUnequip(installer, "id", force: true), Is.True);
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.False, "Dropped card cannot control power");
            Assert.That(inventory.TryEquip(installer, card, "id", force: true), Is.True);
            access.TrySetTags(card, []);
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.False, "Revoked access");
            access.TrySetTags(card, ["Engineering"]);
            Link(relay, machine, installer);
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.True, "Authorized autonomous relay");
            receiver.PowerDisabled = false;
            var removed = RemoveBoard(entities, slots, relay, at);
            Assert.That(slots.TryInsert(relay, "gizmo_board", removed, null), Is.True);
            Press(relay);
            Assert.That(receiver.PowerDisabled, Is.False, "Board swap invalidates the grant");

            var embedded = entities.SpawnEntity("GizmoCaseEmbedded", at);
            var usb = Board(entities, at, "on press btn1 out usb1 0 end", ("Usb", "usb1"), ("Button", "btn1"));
            Assert.That(slots.TryInsert(embedded, "gizmo_board", usb, null), Is.True);
            Assert.That(slots.TryInsert(machine, "gizmo_control", embedded, installer), Is.True);
            Press(embedded);
            Assert.That(receiver.PowerDisabled, Is.True, "USB with authorized installation");
            receiver.PowerDisabled = false;
            Assert.That(slots.TryEject(machine, "gizmo_control", null, out _), Is.True);
            Assert.That(slots.TryInsert(machine, "gizmo_control", embedded, null), Is.True);
            Press(embedded);
            Assert.That(receiver.PowerDisabled, Is.False, "Unattended reinsertion must not inherit the grant");

            var emitter = Place("MachineAPE", 6, 0);
            var switcher = Controller("GizmoCaseHandheld", "out relay1 1");
            var power = server.System<PowerStateSystem>();
            power.SetWorkingState(emitter, false);
            Link(switcher, emitter, installer);
            Press(switcher);
            Assert.That(power.GetWorkingState(emitter), Is.False, "Emitter requires Research");
            access.TrySetTags(card, ["Research"]);
            Link(switcher, emitter, installer);
            locks.Lock(emitter, null);
            Press(switcher);
            Assert.That(power.GetWorkingState(emitter), Is.False, "Locked emitter");
            locks.Unlock(emitter, null);
            Press(switcher);
            Assert.That(power.GetWorkingState(emitter), Is.True, "Authorized emitter");
            entities.DeleteEntity(emitter);
            access.TrySetTags(card, ["Engineering"]);

            Assert.That(entities.GetComponent<AirlockComponent>(door).Powered, Is.True);
            Assert.That(server.System<AccessReaderSystem>().GetMainAccessReader(door, out var electronics), Is.True);
            readers.TrySetAccesses(electronics.Value, ["Engineering"]);
            var doorState = entities.GetComponent<DoorComponent>(door);
            var opener = Controller("GizmoCaseAirlock", "door open");
            Link(opener, door, visitor);
            Press(opener);
            Assert.That(doorState.State, Is.EqualTo(DoorState.Closed), "No card");
            Link(opener, door, installer);
            access.TrySetTags(card, []);
            Press(opener);
            Assert.That(doorState.State, Is.EqualTo(DoorState.Closed), "Revoked door access");
            access.TrySetTags(card, ["Engineering"]);
            Link(opener, door, installer);
            Assert.That(readers.IsAllowed(card, door), Is.True);
            Assert.That(inventory.TryUnequip(installer, "id", force: true), Is.True);
            var other = entities.SpawnEntity("MobHuman", at);
            Assert.That(inventory.TryEquip(other, card, "id", force: true), Is.True);
            var replacement = entities.SpawnEntity("EngineeringIDCard", at);
            Assert.That(inventory.TryEquip(installer, replacement, "id", force: true), Is.True);
            Press(opener);
            Assert.That(doorState.State, Is.EqualTo(DoorState.Closed), "Only the original installer with the original ID may authorize");
            Assert.That(inventory.TryUnequip(other, "id", force: true), Is.True);
            Assert.That(inventory.TryUnequip(installer, "id", force: true), Is.True);
            Assert.That(inventory.TryEquip(installer, card, "id", force: true), Is.True);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(opener).LinkedDoor, Is.EqualTo(door));
            Press(opener);
            Assert.That(doorState.State, Is.Not.EqualTo(DoorState.Closed), "Authorized door");

            var bolts = entities.GetComponent<DoorBoltComponent>(door);
            var boltControl = Controller("GizmoCaseAirlock", "door bolt");
            readers.TryClearAccesses(electronics.Value);
            access.TrySetTags(card, []);
            Link(boltControl, door, installer);
            access.TrySetTags(card, ["Engineering"]);
            Press(boltControl);
            Assert.That(bolts.BoltsDown, Is.False, "Bolt rights must be granted at link time");
            Link(boltControl, door, installer);
            Press(boltControl);
            Assert.That(bolts.BoltsDown, Is.True, "Engineering may bolt");
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void RepeatedGizmoAlertsRespectOperatorTargetAndExpiry()
    {
        var alerts = new GizmoAlertComponent();
        var now = TimeSpan.FromSeconds(1);
        Assert.That(alerts.Impact(GizmoAlert.Attack, new EntityUid(1), "A", now), Is.EqualTo(LogImpact.Extreme));
        Assert.That(alerts.Impact(GizmoAlert.Attack, new EntityUid(1), "A", now), Is.EqualTo(LogImpact.Medium));
        Assert.That(alerts.Impact(GizmoAlert.Attack, new EntityUid(1), "B", now), Is.EqualTo(LogImpact.Extreme));
        Assert.That(alerts.Impact(GizmoAlert.Attack, new EntityUid(2), "B", now), Is.EqualTo(LogImpact.Extreme));
        Assert.That(alerts.Impact(GizmoAlert.Firmware, new EntityUid(2), "B", now), Is.EqualTo(LogImpact.Extreme));
        Assert.That(alerts.Impact(GizmoAlert.Attack, new EntityUid(2), "B", now + TimeSpan.FromMinutes(1)), Is.EqualTo(LogImpact.Extreme));
    }

    [Test]
    public async Task PrinterCombatUpgradeAndTerminalTreatment()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            var slots = server.System<ItemSlotsSystem>();
            var lathe = server.System<LatheSystem>();
            bool Offers(EntityUid machine, string recipe) =>
                lathe.TryGetAvailableRecipes(machine, out var list) && list.Any(r => r.Id == recipe);

            var user = Spawn("MobHuman");
            var printer = Spawn("GizmoPrinter");
            var upgrade = Spawn("GizmoCombatUpgrade");
            Assert.That(Offers(Spawn("SecurityTechFab"), "GizmoCombatUpgrade"), Is.True);
            Assert.That(Offers(printer, "GizmoCombatUpgrade"), Is.False);
            Assert.That(Offers(printer, "GizmoPartPointer"), Is.True);
            Assert.That(Offers(printer, "GizmoPartCharger"), Is.True);
            Assert.That(Offers(printer, "GizmoCaseController"), Is.True);
            Assert.That(Offers(printer, "GizmoPartStationRadio"), Is.True);
            foreach (var part in new[] { "PowerFeed", "AirFeed", "SecurityFeed", "ScienceFeed", "CrewFeed", "ShiftClock" })
                Assert.That(Offers(printer, "GizmoPart" + part), Is.True, part);
            Assert.That(Offers(printer, "GizmoPartCharge"), Is.False);
            Assert.That(slots.TryInsert(printer, "gizmo_combat", upgrade, user), Is.True);
            Assert.That(Offers(printer, "GizmoPartCharge"), Is.True);
            var jobs = entities.GetComponent<Content.Shared.Lathe.LatheComponent>(printer);
            jobs.Queue.AddLast(new Content.Shared.Lathe.LatheRecipeBatch("GizmoPartCharge", 0, 2));
            jobs.Queue.AddLast(new Content.Shared.Lathe.LatheRecipeBatch("GizmoPartPointer", 0, 1));
            Assert.That(slots.TryEject(printer, "gizmo_combat", user, out _), Is.True);
            Assert.That(jobs.Queue.Single().Recipe.Id, Is.EqualTo("GizmoPartPointer"));
            Assert.That(Offers(printer, "GizmoPartCharge"), Is.False);
            Assert.That(server.System<EmagSystem>().TryEmagEffect(Spawn("Emag"), user, printer), Is.True);
            Assert.That(Offers(printer, "GizmoPartCharge"), Is.True);

            var terminal = Spawn("GizmoTerminal");
            var disk = Spawn("GizmoDataDisk");
            var data = entities.GetComponent<GizmoDiskComponent>(disk);
            Assert.That(server.System<GizmoVirusSystem>().Infect(terminal, GizmoDiskKind.VirusGlitch), Is.True);
            Assert.That(slots.TryGetSlot(terminal, "gizmo_disk", out var slot), Is.True);
            Assert.That(slots.CanInsert(terminal, disk, user, slot), Is.True);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, disk), Is.True);
            data.UseDelay = 0;
            void Apply(GizmoDiskKind kind)
            {
                data.Kind = kind;
                Assert.That(slots.CanInsert(terminal, disk, user, slot), Is.False);
                var use = new AfterInteractEvent(user, disk, terminal, map.GridCoords, true);
                entities.EventBus.RaiseLocalEvent(disk, use);
                Assert.That(use.Handled, Is.True);
            }
            Apply(GizmoDiskKind.AntivirusSpider);
            Assert.That(entities.HasComponent<GizmoVirusComponent>(terminal), Is.True);
            Apply(GizmoDiskKind.AntivirusGlitch);
            Assert.That(entities.HasComponent<GizmoVirusComponent>(terminal), Is.False);
            Assert.That(slots.CanInsert(terminal, disk, user, slot), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OperatorSelectsCrateAndReleasesItByVoice()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid user = default, visitor = default, robot = default, crate = default;
        void Point(EntityUid source, EntityUid target)
        {
            var point = new AfterPointedAtEvent(target);
            entities.EventBus.RaiseLocalEvent(source, ref point);
        }
        void Release(EntityUid source)
        {
            var voice = new ListenEvent("Отпусти!", source, "GalacticCommon");
            entities.EventBus.RaiseLocalEvent(robot, voice);
        }
        await server.WaitAssertion(() =>
        {
            var grid = map.Grid;
            var gravity = entities.EnsureComponent<GravityComponent>(grid);
            server.System<GravitySystem>().EnableGravity(grid, gravity);
            var ground = server.System<SharedMapSystem>();
            EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);
            for (var x = -6; x <= 6; x++)
            for (var y = -2; y <= 2; y++)
                ground.SetTile(grid.Owner, grid.Comp, Cell(x, y), map.Tile.Tile);

            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, Cell(0, 0));
            user = Spawn("MobHuman");
            visitor = entities.SpawnAtPosition("MobHuman", Cell(0, 2));
            var board = Spawn("GizmoBoardSmall");
            var circuit = entities.GetComponent<GizmoBoardComponent>(board);
            circuit.Stage = GizmoBoardStage.Soldered;
            circuit.Source = """
                on point pointer1
                  if not read(grab1) and read(pointer1, "storage") and read(pointer1, "pullable") then
                    pickup = 1
                    target pointed
                    drive motor1 selected
                  end
                end

                on arrive motor1
                  if pickup and not read(grab1) then
                    pickup = 0
                    pull grab1
                  end
                end

                on grabbed grab1
                  target operator
                  drive motor1 selected
                end

                on hear mic1
                  if read(mic1, "operator") then
                    cmd = lower(heard)
                    if cmd == "отпусти" or cmd == "отпусти!" or cmd == "отпусти." then
                      pickup = 0
                      drive motor1 stop
                      release grab1
                    end
                  end
                end

                on failed grab1
                  drive motor1 stop
                end

                on released grab1
                  drive motor1 stop
                end

                on tick
                  if read(grab1) then
                    drive motor1 selected
                  end
                end
                """;
            var layout = circuit.Layout;
            layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 7, 1));
            layout.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 7, 5));
            layout.Parts.Add(new GizmoPlacedPart("Pointer", "pointer1", 2, 4));
            layout.Parts.Add(new GizmoPlacedPart("Puller", "grab1", 2, 8));
            layout.Parts.Add(new GizmoPlacedPart("Microphone", "mic1", 12, 8));
            layout.Parts.Add(new GizmoPlacedPart("Motor", "motor1", 7, 10));
            Wire(layout, 0, (7, 1), (7, 5));
            Wire(layout, 0, (2, 8), (2, 2), (12, 2), (12, 8));
            Wire(layout, 0, (2, 8), (1, 8), (1, 10), (7, 10));
            Wire(layout, 1, (8, 1), (9, 1), (9, 5));
            Wire(layout, 1, (3, 4), (3, 3), (13, 3), (13, 10), (9, 10));
            Wire(layout, 1, (3, 4), (3, 7), (4, 7), (4, 8));
            Wire(layout, 0, (7, 6), (4, 6), (4, 4));
            Wire(layout, 0, (7, 7), (5, 7), (5, 9), (4, 9));
            Wire(layout, 0, (9, 7), (11, 7), (11, 9), (12, 9));
            Wire(layout, 1, (8, 7), (8, 11));
            Assert.That(GizmoNetlist.Validate(layout, circuit.Width, circuit.Height, circuit.Copper, circuit.MaxParts,
                server.ResolveDependency<IPrototypeManager>()), Is.EqualTo(GizmoLayoutError.None));
            var chassis = Spawn("GizmoRobotChassis");
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(chassis, "gizmo_board", board, user), Is.True);
            entities.EventBus.RaiseLocalEvent(chassis, new UseInHandEvent(user));
            robot = entities.GetComponent<TransformComponent>(board).ParentUid;
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.Vm, Is.Not.Null);
            crate = entities.SpawnAtPosition("CrateGenericSteel", Cell(4, 0));
            var other = entities.SpawnAtPosition("CrateGenericSteel", Cell(0, -1));
            Point(visitor, other);
            Assert.That(runtime.Pointed, Is.Null);
            server.System<MetaDataSystem>().SetEntityName(crate, new string('x', 500));
            Point(user, crate);
            Assert.That(runtime.Pointed, Is.EqualTo(crate));
        });
        await server.WaitRunTicks(420);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.Vm.Variables["pointed"].Text, Is.EqualTo(new string('x', 200)));
            var robotPos = entities.GetComponent<TransformComponent>(robot).Coordinates;
            var cratePos = entities.GetComponent<TransformComponent>(crate).Coordinates;
            var state = $"robot {robotPos}, crate {cratePos}, drive {runtime.Drive}, target {runtime.Target}";
            Assert.That(server.System<PullingSystem>().GetPulling(robot), Is.EqualTo(crate), state);
            Assert.That(cratePos.X, Is.LessThan(3.5f), state);
            Assert.That(runtime.Target, Is.EqualTo(user));
            Assert.That(runtime.Drive, Is.EqualTo(GizmoDriveMode.Selected));
            Release(visitor);
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<PullingSystem>().GetPulling(robot), Is.EqualTo(crate));
            Release(user);
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<PullingSystem>().GetPulling(robot), Is.Null);
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Drive, Is.EqualTo(GizmoDriveMode.Stop));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoHubTestRobotServiceAndLegacyDiskCommands()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            var user = Spawn("MobHuman");
            var visitor = Spawn("MobHuman");
            var slots = server.System<ItemSlotsSystem>();
            var terminal = Spawn("GizmoTerminal");
            var disk = Spawn("GizmoDataDisk");
            const string source = "on start\n  test = 42\nend";
            var board = Board(entities, map.GridCoords, source);
            var b = entities.GetComponent<GizmoBoardComponent>(board);
            server.System<UserInterfaceSystem>().OpenUi(terminal, GizmoTerminalUiKey.Key, user);
            Assert.That(slots.TryInsert(terminal, "gizmo_board", board, user), Is.True);
            Assert.That(slots.TryInsert(terminal, "gizmo_disk", disk, user), Is.True);
            void Command(string line) => entities.EventBus.RaiseLocalEvent(terminal, new GizmoOsCommandMessage(line) { Actor = user });
            var data = entities.GetComponent<GizmoDiskComponent>(disk);
            Command("backup");
            Assert.That(data.ProgramSource, Is.Empty);
            data.ProgramSource = "on start end";
            Command("restore");
            Assert.That(b.Source, Is.EqualTo(source));
            Command("boot");
            Command("backup");
            Assert.That(data.ProgramSource, Is.EqualTo("on start end"));
            b.Source = "";
            Command("restore");
            Assert.That(b.Source, Is.Empty);

            var robot = Spawn("GizmoRobot");
            var circuit = Board(entities, map.GridCoords, "on start\n  p = read(charger1)\nend", ("Charger", "charger1"));
            var robotBoard = entities.GetComponent<GizmoBoardComponent>(circuit);
            for (var slot = 0; slot <= 32; slot++)
                robotBoard.Route[slot] = map.GridCoords;
            Assert.That(slots.TryInsert(robot, "gizmo_board", circuit, user), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.Beacons, Is.SameAs(robotBoard.Route));
            Assert.That(runtime.Beacons.Keys, Is.EquivalentTo(Enumerable.Range(1, 16)));
            runtime.Beacons.Clear();
            Assert.That(runtime.Vm.Variables["p"].AsNumber(), Is.EqualTo(100));
            Assert.That(entities.HasComponent<GizmoChargingComponent>(robot), Is.True);
            var charger = Spawn("BorgCharger");
            var storage = server.System<SharedEntityStorageSystem>();
            Assert.That(storage.CanInsert(robot, charger), Is.True);
            Assert.That(storage.Insert(robot, charger), Is.True);
            Assert.That(entities.HasComponent<Content.Shared.Power.Components.InsideChargerComponent>(robot), Is.True);
            storage.OpenStorage(charger);
            var verbs = new GetVerbsEvent<AlternativeVerb>(visitor, robot, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(robot, verbs);
            Assert.That(verbs.Verbs.Any(v => v.Text == Loc.GetString("gizmo-robot-fold")), Is.False);
            var card = Spawn("ResearchIDCard");
            entities.EventBus.RaiseLocalEvent(robot, new InteractUsingEvent(visitor, card, robot, map.GridCoords));
            verbs = new GetVerbsEvent<AlternativeVerb>(visitor, robot, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(robot, verbs);
            verbs.Verbs.Single(v => v.Text == Loc.GetString("gizmo-robot-halt")).Act();
            Assert.That(runtime.Suspended, Is.True);
            runtime.Beacons[2] = map.GridCoords;
            verbs.Verbs.Single(v => v.Text == Loc.GetString("gizmo-robot-fold")).Act();
            var folded = entities.GetComponent<TransformComponent>(circuit).ParentUid;
            entities.EventBus.RaiseLocalEvent(folded, new UseInHandEvent(user));
            var deployed = entities.GetComponent<TransformComponent>(circuit).ParentUid;
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(deployed).Beacons[2], Is.EqualTo(map.GridCoords));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RobotDoorRequiresInsertedCardWithLiveAccess()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var door = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var grid = map.Grid;
            var at = new EntityCoordinates(grid.Owner, 1.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, at, map.Tile.Tile);
            door = entities.SpawnAtPosition("Airlock", at);
            server.System<SharedTransformSystem>().AnchorEntity(door);
            entities.GetComponent<ApcPowerReceiverComponent>(door).NeedsPower = false;
        });
        await server.WaitRunTicks(5);
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var user = entities.SpawnAtPosition("MobHuman", at);
            var robot = entities.SpawnAtPosition("GizmoRobot", at);
            var card = entities.SpawnAtPosition("PassengerIDCard", at);
            var board = Board(entities, at, "on press btn1 door open end", ("DoorControl", "doorctl1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            live.Target = door;
            var readers = server.System<AccessReaderSystem>();
            Assert.That(readers.GetMainAccessReader(door, out var reader), Is.True);
            readers.TrySetAccesses(reader.Value, ["Engineering"]);
            var state = entities.GetComponent<DoorComponent>(door);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, card), Is.True);
            var verbs = new GetVerbsEvent<AlternativeVerb>(user, robot, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(robot, verbs);
            verbs.Verbs.Single(v => v.Text == Loc.GetString("gizmo-robot-load-id")).Act();
            Assert.That(entities.GetComponent<TransformComponent>(card).ParentUid, Is.EqualTo(robot));
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            Assert.That(state.State, Is.EqualTo(DoorState.Closed));
            server.System<SharedAccessSystem>().TrySetTags(card, ["Engineering"]);
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            Assert.That(state.State, Is.Not.EqualTo(DoorState.Closed));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneNavigatesAndBrakesInSpace()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var drone = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.MapUid, 50f, 50f);
            drone = entities.SpawnAtPosition("GizmoDrone", at);
            var user = entities.SpawnAtPosition("MobHuman", new EntityCoordinates(map.MapUid, 49f, 50f));
            var board = Board(entities, at, "on press btn1 drive motor1 selected end", ("Motor", "motor1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(drone, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(drone);
            live.Target = entities.SpawnAtPosition("Multitool", new EntityCoordinates(map.MapUid, 56f, 50f));
            entities.EventBus.RaiseLocalEvent(drone, new ActivateInWorldEvent(user, drone, true));
        });
        await server.WaitRunTicks(400);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(drone);
            var transform = entities.GetComponent<TransformComponent>(drone);
            Assert.That(transform.GridUid, Is.Null);
            Assert.That(live.Flying, Is.True);
            Assert.That(live.Arrived, Is.True, $"{transform.LocalPosition}, {live.NavigationError}");
            Assert.That(transform.LocalPosition.X, Is.InRange(54.8f, 57.2f));
            var physics = entities.GetComponent<Robust.Shared.Physics.Components.PhysicsComponent>(drone);
            Assert.That(physics.LinearVelocity.Length(), Is.LessThan(0.25f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ScopeStepsOneEventAndReleasesOnClose()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            var user = Spawn("MobHuman");
            var robot = Spawn("GizmoRobot");
            var scope = Spawn("HandheldOscilloscope");
            var board = Board(entities, map.GridCoords, "on press btn1 n = n + 1 end", ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            live.Operator = user;
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, scope), Is.True);
            var inspect = new AfterInteractEvent(user, scope, Spawn("Multitool"), map.GridCoords, true);
            entities.EventBus.RaiseLocalEvent(scope, inspect);
            Assert.That(inspect.Handled, Is.False);
            entities.EventBus.RaiseLocalEvent(robot, new InteractUsingEvent(user, scope, robot, map.GridCoords));
            Assert.That(live.DebugScope, Is.EqualTo(scope));
            void Press() => entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            entities.EventBus.RaiseLocalEvent(scope, new GizmoScopeCommand(false) { Actor = user });
            Press();
            Assert.That(live.Vm.Variables, Is.Empty);
            entities.EventBus.RaiseLocalEvent(scope, new GizmoScopeCommand(true) { Actor = user });
            Press();
            Press();
            Assert.That(live.Vm.Variables["n"].AsNumber(), Is.EqualTo(1));
            Assert.That(live.Vm.Trace.Last().Line, Is.EqualTo(1));
            server.System<UserInterfaceSystem>().CloseUi(scope, GizmoScopeKey.Monitor, user);
            Press();
            Assert.That(live.Vm.Variables["n"].AsNumber(), Is.EqualTo(2));
            var stored = entities.GetComponent<GizmoBoardComponent>(board);
            stored.Source = stored.Source.PadRight(GizmoTerminalComponent.BoardLimit + 1);
            entities.EventBus.RaiseLocalEvent(robot, new InteractUsingEvent(user, scope, robot, map.GridCoords));
            Assert.That(live.DebugScope, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void SchematicsRejectOversizedFilesBeforeDeserialization()
    {
        const int limit = GizmoBoardTemplate.MaxEncodedLength;
        var validJson = """{"bench":{"Parts":[],"Traces":[],"Vias":[]}}""".PadRight(limit);
        using var valid = new StringReader(validJson);
        Assert.That(GizmoWorkbenchSystem.ReadSchematics(valid)?.ContainsKey("bench"), Is.True);
        using var oversized = new StringReader(validJson + "  ");
        Assert.That(GizmoWorkbenchSystem.ReadSchematics(oversized), Is.Null);
        Assert.That(oversized.Read(), Is.EqualTo((int) ' '));
        using var invalid = new StringReader("""{"bench":null}""");
        Assert.That(GizmoWorkbenchSystem.ReadSchematics(invalid), Is.Null);
    }

    [Test]
    public async Task FlashAfterUnlockPreservesLayoutAndCompatibleSettings()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        const string layout = """<screen><heading>STATUS</heading></screen>""";
        const string code = """
            config number speedlimit = 2
            config bool enabled = true
            on start
              result = speedlimit
            end
            """;
        GizmoTerminalBoundUserInterfaceState hidden = null, unlocked = null;
        await server.WaitAssertion(() =>
        {
            var terminal = entities.SpawnAtPosition("GizmoTerminal", map.GridCoords);
            var controller = entities.GetComponent<GizmoTerminalComponent>(terminal);
            var user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            var circuit = Board(entities, map.GridCoords, "on start result = 0 end");
            var board = entities.GetComponent<GizmoBoardComponent>(circuit);
            board.Interface = layout;
            board.Harmful = true;
            board.Parameters["speedlimit"] = "7";
            board.Parameters["enabled"] = "42";
            board.Parameters["removed"] = "old";
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(terminal, "gizmo_board", circuit, null), Is.True);
            var ui = server.System<UserInterfaceSystem>();
            const GizmoTerminalUiKey key = GizmoTerminalUiKey.Key;
            ui.OpenUi(terminal, key, user);
            Assert.That(ui.TryGetUiState(terminal, key, out hidden), Is.True);
            Assert.That(hidden.Interface, Is.Null);
            controller.CombatUnlocked = true;
            var observer = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            ui.OpenUi(terminal, key, observer);
            Assert.That(ui.TryGetUiState(terminal, key, out unlocked), Is.True);
            Assert.That(unlocked.BoardEpoch, Is.EqualTo(hidden.BoardEpoch));
            Assert.That(unlocked.Interface, Is.EqualTo(layout));

            void Flash(string panel, bool clear = false)
            {
                controller.NextUpload = TimeSpan.Zero;
                entities.EventBus.RaiseLocalEvent(terminal, new GizmoTerminalUploadMessage(code, "")
                    { Actor = user, Layout = panel, ClearLayout = clear });
            }
            Flash("");
            Assert.That(board.Source, Is.EqualTo(code));
            Assert.That(board.Interface, Is.EqualTo(layout));
            Assert.That(board.Parameters, Has.Count.EqualTo(1));
            Assert.That(board.Parameters["speedlimit"], Is.EqualTo("7"));
            Flash(null);
            Assert.That(board.Interface, Is.EqualTo(layout));
            Flash("<screen><heading>NEW</heading></screen>");
            Assert.That(board.Interface, Does.Contain("NEW"));
            Flash("", clear: true);
            Assert.That(board.Interface, Is.Empty);
            Assert.That(board.Parameters["speedlimit"], Is.EqualTo("7"));
        });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GizmoTerminalWindow();
            window.UpdateState(hidden, false);
            Assert.That(window.LayoutUpload, Is.Null);
            window.UpdateState(unlocked, false);
            Assert.That(window.LayoutSource, Is.EqualTo(layout));
            Assert.That(window.LayoutUpload, Is.Null);
            window.UpdateState(hidden, false);
            Assert.That(window.LayoutSource, Is.Empty);
            Assert.That(window.LayoutUpload, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ProgrammedPatrolCrossesDoorsAndSkipsMissingFloor()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var transform = server.System<SharedTransformSystem>();
        var robots = new List<EntityUid>();
        EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);

        await server.WaitAssertion(() =>
        {
            server.System<GravitySystem>().EnableGravity(grid, entities.EnsureComponent<GravityComponent>(grid));
            for (var x = -1; x <= 27; x++)
            for (var y = -1; y <= 7; y++)
            {
                var cell = Cell(x, y);
                server.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, cell, map.Tile.Tile);
                if (y % 3 != 0)
                    entities.SpawnAtPosition("WallSolid", cell);
                else if (x is 6 or 21)
                {
                    var door = entities.SpawnAtPosition("AirlockGlass", cell);
                    transform.AnchorEntity(door);
                    entities.GetComponent<ApcPowerReceiverComponent>(door).NeedsPower = false;
                }
            }
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            for (var y = 0; y <= 6; y += 3)
            {
                var at = Cell(0, y);
                var robot = entities.SpawnAtPosition("GizmoRobot", at);
                robots.Add(robot);
                var home = transform.ToMapCoordinates(at).Position;
                var script = FormattableString.Invariant($"""
                    on start
                      write gps1 "grid:0" vector(2, 0)
                      write gps1 "grid:17" vector(1, 0)
                      write gps1 "grid:1" vector(25.5, {y + 0.5f})
                      write gps1 "grid:2" vector(120, 120)
                      write gps1 "map:3" vector({home.X}, {home.Y})
                      x = read(gps1, "gridx:1")
                      delta = distance(read(gps1, "grid:3"), vector(0.5, {y + 0.5f}))
                      drive motor1 patrol
                    end
                    on lost motor1
                      missed = missed + 1
                    end
                    on arrive motor1
                      if route < 100 then
                        route = route * 10 + read(gps1, "beacon")
                      end
                      if route == 1 then
                        write gps1 "grid:1" vector(5.5, {y + 0.5f})
                      elif route == 131 then
                        drive motor1 stop
                      end
                    end
                    """);
                var board = Board(entities, at, script, ("Motor", "motor1"));
                var layout = entities.GetComponent<GizmoBoardComponent>(board).Layout;
                layout.Parts.Add(new GizmoPlacedPart("Gps", "gps1", 0, 8));
                layout.Traces.Add(new GizmoTrace(1, 0, 0, 0, 8));
                layout.Traces.Add(new GizmoTrace(1, 1, 0, 1, 8));
                layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, 9));
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, null), Is.True);
                var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
                Assert.That(live.Vm, Is.Not.Null, live.LastError);
            }
        });
        var rate = server.ResolveDependency<Robust.Shared.Timing.IGameTiming>().TickRate;
        await server.WaitRunTicks(50 * rate);
        await server.WaitAssertion(() =>
        {
            foreach (var robot in robots)
            {
                var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
                var vars = live.Vm.Variables;
                var info = $"{transform.GetMoverCoordinates(robot)}, {live.NavigationError}, {live.LastError}, {live.Drive}, {live.BeaconIndex}";
                Assert.That(live.Beacons.Keys, Is.EquivalentTo(new[] { 1, 2, 3 }), info);
                Assert.That(vars["x"].AsNumber(), Is.EqualTo(25.5), info);
                Assert.That(vars["delta"].AsNumber(), Is.LessThan(0.01), info);
                Assert.That(vars.GetValueOrDefault("route").AsNumber(), Is.EqualTo(131), info);
                Assert.That(vars.GetValueOrDefault("missed").AsNumber(), Is.EqualTo(1), info);
                Assert.That(transform.GetMoverCoordinates(robot).Position.X, Is.EqualTo(5.5f).Within(1.2f), info);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RobotMovesToCoordinatesThroughGlassAirlock()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var transform = server.System<SharedTransformSystem>();
        var robot = EntityUid.Invalid;
        EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);

        await server.WaitAssertion(() =>
        {
            server.System<GravitySystem>().EnableGravity(grid, entities.EnsureComponent<GravityComponent>(grid));
            for (var x = -2; x <= 2; x++)
            for (var y = -1; y <= 8; y++)
            {
                var cell = Cell(x, y);
                server.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, cell, map.Tile.Tile);
                if (Math.Abs(x) == 2)
                    entities.SpawnAtPosition("WallSolid", cell);
                else if (y == 2)
                {
                    var door = entities.SpawnAtPosition("AirlockGlass", cell);
                    transform.AnchorEntity(door);
                    entities.GetComponent<ApcPowerReceiverComponent>(door).NeedsPower = false;
                    Assert.That(entities.GetComponent<DoorComponent>(door).State, Is.EqualTo(DoorState.Closed));
                }
            }
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            var user = entities.SpawnAtPosition("MobHuman", Cell(1, 0));
            robot = entities.SpawnAtPosition("GizmoRobotMedic", Cell(0, 0));
            var target = transform.ToMapCoordinates(Cell(0, 7)).Position;
            var script = FormattableString.Invariant($"on press btn1 ok = move(vector({target.X}, {target.Y})) end");
            var board = Board(entities, Cell(0, 0), script, ("Motor", "motor1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            Assert.That(server.System<SharedBuckleSystem>().TryBuckle(user, null, robot, popup: false), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            Assert.That(live.Vm.Fire(GizmoEventKind.Press, "btn1"), Is.Null);
            Assert.That(live.Destination, Is.Not.Null);
            Assert.That(transform.GetGrid(live.Destination.Value), Is.EqualTo(grid.Owner));
        });
        await server.WaitRunTicks(500);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            var position = transform.GetMoverCoordinates(robot).Position;
            Assert.That(live.Arrived, Is.True, $"{position}, {live.NavigationError}");
            Assert.That(position.Y, Is.GreaterThan(6f));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("GizmoRobot", "Airlock", 3)]
    [TestCase("GizmoRobot", "Airlock", 24)]
    [TestCase("GizmoDroneManta", "Railing", 3)]
    public async Task NavigatePastObstacle(string chassis, string obstacle, int barrierTile)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var robot = EntityUid.Invalid;
        var barrier = EntityUid.Invalid;
        var door = obstacle == "Airlock";
        EntityCoordinates Cell(int x, int y = 0) => new(grid.Owner, x + 0.5f, y + 0.5f);
        await server.WaitAssertion(() =>
        {
            server.System<GravitySystem>().EnableGravity(grid, entities.EnsureComponent<GravityComponent>(grid));
            for (var x = -1; x <= barrierTile + 4; x++)
            for (var y = -1; y <= 1; y++)
            {
                server.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, Cell(x, y), map.Tile.Tile);
                if (y != 0)
                    entities.SpawnAtPosition("WallSolid", Cell(x, y));
            }

            barrier = entities.SpawnAtPosition(obstacle, Cell(barrierTile));
            var transform = server.System<SharedTransformSystem>();
            transform.AnchorEntity(barrier);
            if (!door)
            {
                transform.SetLocalRotation(barrier, Robust.Shared.Maths.Angle.FromDegrees(90));
                return;
            }

            entities.GetComponent<ApcPowerReceiverComponent>(barrier).NeedsPower = false;
            var readers = server.System<AccessReaderSystem>();
            Assert.That(readers.GetMainAccessReader(barrier, out var reader), Is.True);
            readers.TrySetAccesses(reader.Value, ["Engineering"]);
        });
        await server.WaitRunTicks(20);
        await server.WaitAssertion(() =>
        {
            var user = entities.SpawnAtPosition("MobHuman", Cell(-1));
            robot = entities.SpawnAtPosition(chassis, Cell(0));
            var board = Board(entities, Cell(0), "on press btn1 drive motor1 selected end",
                ("Motor", "motor1"), ("DoorControl", "doorctl1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            if (barrierTile > 20)
                live.Destination = Cell(barrierTile + 3);
            else
                live.Target = entities.SpawnAtPosition("Multitool", Cell(barrierTile + 3));
            if (door)
            {
                var card = entities.SpawnAtPosition("PassengerIDCard", Cell(-1));
                server.System<SharedAccessSystem>().TrySetTags(card, ["Engineering"]);
                Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, card), Is.True);
                var verbs = new GetVerbsEvent<AlternativeVerb>(user, robot, null, null, true, true, true, new());
                entities.EventBus.RaiseLocalEvent(robot, verbs);
                verbs.Verbs.Single(v => v.Text == Loc.GetString("gizmo-robot-load-id")).Act();
                Assert.That(entities.GetComponent<DoorComponent>(barrier).State, Is.EqualTo(DoorState.Closed));
            }
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(user, robot, true));
            Assert.That(live.Drive, Is.EqualTo(GizmoDriveMode.Selected), live.LastError);
        });
        if (barrierTile > 20)
        {
            await server.WaitRunTicks(12);
            await server.WaitAssertion(() =>
            {
                var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
                Assert.That(runtime.Doors?.Values, Does.Contain(barrier), runtime.NavigationError);
            });
        }
        await server.WaitRunTicks(500 + 30 * (barrierTile - 3));
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            var position = entities.GetComponent<TransformComponent>(robot).LocalPosition;
            Assert.That(live.Arrived, Is.True, $"{position}, {live.NavigationError}, {live.Doors?.Count} doors");
            Assert.That(position.X, Is.GreaterThan(barrierTile + 2f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BoardRouteAndChargeSurviveGridSave()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var loader = server.System<Robust.Shared.EntitySerialization.Systems.MapLoaderSystem>();
            var board = entities.SpawnAtPosition("GizmoBoardSmall", map.GridCoords);
            var original = entities.GetComponent<GizmoBoardComponent>(board);
            foreach (var slot in new[] { -1, 0, 1, 16, 17, int.MaxValue })
                original.Route[slot] = map.GridCoords;
            original.Route[3] = new EntityCoordinates(map.Grid.Owner, 1.5f, 4.5f);
            original.StoredCharge = 123.5f;
            using var output = new StringWriter();
            Assert.That(loader.TrySaveGrid(map.Grid.Owner, output), Is.True);
            using var input = new StringReader(output.ToString());
            var mapId = entities.GetComponent<TransformComponent>(map.Grid.Owner).MapID;
            Assert.That(loader.TryLoadGrid(mapId, input, "robot-route", out var grid,
                offset: new System.Numerics.Vector2(20, 0)), Is.True);
            var (loaded, _) = entities.EntityQuery<GizmoBoardComponent, TransformComponent>(includePaused: true)
                .Single(pair => pair.Item2.GridUid == grid.Value.Owner);
            Assert.That(loaded.Route.Keys, Is.EquivalentTo(new[] { 1, 3, 16 }));
            Assert.That(loaded.StoredCharge, Is.EqualTo(123.5f));
            Assert.That(loaded.Route[3], Is.EqualTo(new EntityCoordinates(grid.Value.Owner, 1.5f, 4.5f)));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ViewNamesPreserveTargetOrderWithinTextLimit(bool longNames)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var device = entities.SpawnAtPosition("GizmoCaseHandheld", map.GridCoords);
            var metadata = server.System<MetaDataSystem>();
            string TargetName(int i) => longNames && i != 5
                ? i.ToString("D2") + new string('a', 18) + "🔧" + new string('b', 150)
                : $"m{i:D2}";

            for (var i = 1; i <= 13; i++)
            {
                var at = map.GridCoords.Offset(new System.Numerics.Vector2(i * 0.4f, 0));
                metadata.SetEntityName(entities.SpawnAtPosition("MobHuman", at), TargetName(i));
            }

            var board = Board(entities, map.GridCoords, """
                on start
                  rawlen = len(read(eye1, "names"))
                  roster = read(eye1, "names")
                  lastmob = read(eye1, "name:12")
                end
                """);
            var layout = entities.GetComponent<GizmoBoardComponent>(board).Layout;
            layout.Parts.Add(new GizmoPlacedPart("ViewSensor", "eye1", 0, 5));
            layout.Traces.Add(new GizmoTrace(1, 0, 0, 2, 5));
            layout.Traces.Add(new GizmoTrace(1, 1, 0, 1, 5));
            layout.Traces.Add(new GizmoTrace(0, 0, 2, 0, 5));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(device, "gizmo_board", board, null), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(device);
            Assert.That(runtime.Vm, Is.Not.Null, runtime.LastError);
            var values = runtime.Vm.Variables;
            var text = values["roster"].Text;
            Assert.That(values["rawlen"].AsNumber(), Is.EqualTo(text.Length));
            Assert.That(text.Length, Is.LessThanOrEqualTo(GizmoInterpreter.MaxText));
            Assert.That(values["lastmob"].Text, Is.EqualTo(TargetName(12)));
            var names = text.Split(',');
            Assert.That(names, Has.Length.EqualTo(12));
            for (var i = 1; i <= 12; i++)
            {
                var full = TargetName(i);
                Assert.That(names[i - 1], Is.EqualTo(longNames && i != 5 ? full[..20] + "…" : full));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CameraFollowsOperatorTransfer()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Fresh = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var player = await server.AddDummySession();
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            var user = Spawn("MobHuman");
            var recipient = Spawn("MobHuman");
            server.System<MindSystem>().ControlMob(player.UserId, recipient);
            var robot = Spawn("GizmoRobot");
            var board = Board(entities, map.GridCoords, "", ("RemoteCamera", "cam1"));
            entities.GetComponent<GizmoBoardComponent>(board).Layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, 6));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var terminal = Spawn("GizmoTerminal");
            var ui = server.System<UserInterfaceSystem>();
            ui.OpenUi(terminal, GizmoTerminalUiKey.Key, recipient);
            var camera = entities.GetComponent<Content.Shared.SurveillanceCamera.Components.SurveillanceCameraComponent>(robot);
            void Command(string line) => entities.EventBus.RaiseLocalEvent(terminal, new GizmoOsCommandMessage(line) { Actor = recipient });
            Command("cam 1");
            Assert.That(camera.ActiveViewers, Is.Empty);
            var menu = new GetVerbsEvent<AlternativeVerb>(user, robot, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(robot, menu);
            var name = entities.GetComponent<MetaDataComponent>(recipient).EntityName;
            menu.Verbs.Single(v => v.Text == Loc.GetString("gizmo-robot-transfer", ("name", name))).Act();
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Operator, Is.EqualTo(recipient));
            Command("cam 1");
            Assert.That(camera.ActiveViewers, Is.Empty);
            Command("boot");
            Command("cam 1");
            Assert.That(camera.ActiveViewers, Does.Contain(recipient));
            var live = entities.GetComponent<GizmoRuntimeComponent>(robot);
            live.Suspended = true;
            server.System<GizmoTerminalSystem>().Update(0f);
            Assert.That(camera.ActiveViewers, Is.Empty);
            live.Suspended = false;
            Command("cam 1");
            Assert.That(camera.ActiveViewers, Does.Contain(recipient));
            var transform = server.System<SharedTransformSystem>();
            transform.SetCoordinates(robot, map.GridCoords.Offset(new System.Numerics.Vector2(16, 0)));
            server.System<GizmoTerminalSystem>().Update(0f);
            Assert.That(camera.ActiveViewers, Is.Empty);
            Command("cam 1");
            Assert.That(camera.ActiveViewers, Is.Empty);
            transform.SetCoordinates(robot, map.GridCoords);
            Command("cam 1");
            Assert.That(camera.ActiveViewers, Does.Contain(recipient));
            ui.CloseUi(terminal, GizmoTerminalUiKey.Key, recipient);
            Assert.That(camera.ActiveViewers, Is.Empty);
            ui.OpenUi(terminal, GizmoTerminalUiKey.Key, recipient);
            Command("cam 1");
            Assert.That(player.ViewSubscriptions, Does.Contain(robot));
            server.System<MindSystem>().ControlMob(player.UserId, user);
            Assert.That(player.ViewSubscriptions, Does.Not.Contain(robot));
            Assert.That(camera.ActiveViewers, Is.Empty);
            Assert.That(camera.ActiveMonitors, Is.Empty);
            Assert.That(ui.IsUiOpen(terminal, GizmoTerminalUiKey.Key), Is.False);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(terminal, GizmoTerminalUiKey.Key, out _), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GpsSharesOnlyOptedInCoordinates()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid receiver = default;
        await server.WaitAssertion(() =>
        {
            EntityUid Device(string source)
            {
                var item = entities.SpawnAtPosition("GizmoCaseHandheld", map.GridCoords);
                var board = Board(entities, map.GridCoords, source);
                var layout = entities.GetComponent<GizmoBoardComponent>(board).Layout;
                layout.Parts.Add(new GizmoPlacedPart("Gps", "gps1", 0, 5));
                layout.Parts.Add(new GizmoPlacedPart("Wireless", "wifi1", 0, 8));
                foreach (var y in new[] { 5, 8 })
                {
                    layout.Traces.Add(new GizmoTrace(1, 0, 0, 0, y));
                    layout.Traces.Add(new GizmoTrace(1, 1, 0, 1, y));
                    layout.Traces.Add(new GizmoTrace(0, 2, 3, y == 5 ? 0 : 1, y + 1));
                }
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(item, "gizmo_board", board, null), Is.True);
                Assert.That(entities.GetComponent<GizmoRuntimeComponent>(item).Vm, Is.Not.Null);
                return item;
            }
            receiver = Device("""
                on signal wifi1
                  if signal == "here" then
                    write gps1 "receive" 2
                  else
                    write gps1 "receive" 3
                  end
                end
                """);
            Device("""
                on start
                  write wifi1 "gps" 1
                  send wifi1 "here"
                end
                """);
            Device("on start send wifi1 \"private\" end");
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(receiver);
            Assert.That(runtime.Beacons.Keys, Is.EquivalentTo(new[] { 2 }));
            Assert.That(runtime.Beacons[2].EntityId, Is.EqualTo(map.Grid.Owner));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StationRadioRequiresMatchingKey()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid device = default, user = default;

        void Receive(ProtoId<RadioChannelPrototype> channel, string message)
        {
            var proto = server.ResolveDependency<IPrototypeManager>().Index(channel);
            var ev = new RadioReceiveEvent(message, user, proto, user, default, default, new());
            entities.EventBus.RaiseLocalEvent(device, ref ev);
        }

        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => entities.SpawnAtPosition(id, map.GridCoords);
            user = Spawn("MobHuman");
            device = Spawn("GizmoCaseHandheld");
            const string program = """
                on start
                  write com1 "channel" "Engineering"
                end
                on signal com1
                  message = signal
                  send com1 "ACK"
                end
                """;
            var board = Board(entities, map.GridCoords, program, ("StationRadio", "com1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(device, "gizmo_board", board, user), Is.True);
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(device);
            Assert.That(runtime.Vm, Is.Not.Null);
            var keys = entities.GetComponent<EncryptionKeyHolderComponent>(device);
            Receive(EngineeringChannel, "blocked");
            Assert.That(runtime.Queued, Is.Zero);
            var key = entities.SpawnAtPosition("EncryptionKeyEngineering", map.GridCoords);
            var insert = new InteractUsingEvent(user, key, device, map.GridCoords);
            entities.EventBus.RaiseLocalEvent(device, insert);
            Assert.That(insert.Handled, Is.True);
            Assert.That(keys.KeyContainer.ContainedEntities, Does.Contain(key));
            Receive(ScienceChannel, "wrong");
            Assert.That(runtime.Queued, Is.Zero);
            server.System<MetaDataSystem>().SetEntityName(user, new string('a', 199) + "🔧" + new string('b', 300));
            Receive(EngineeringChannel, "test");
            Assert.That(runtime.Settings["com1.sender"].Text, Is.EqualTo(new string('a', 199)));
            Assert.That(runtime.Queued, Is.EqualTo(1));
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(device);
            Assert.That(runtime.Vm.Variables["message"].ToString(), Is.EqualTo("test"));
            Assert.That(runtime.Sender, Is.EqualTo(new string('a', 199)));
            Assert.That(runtime.Settings["com1.result"].Truthy, Is.True);
            var keys = entities.GetComponent<EncryptionKeyHolderComponent>(device);
            server.System<SharedContainerSystem>().EmptyContainer(keys.KeyContainer);
            Receive(EngineeringChannel, "revoked");
            Assert.That(runtime.Queued, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    private static void Wire(GizmoBoardLayout layout, byte layer, params (int X, int Y)[] points)
    {
        for (var i = 1; i < points.Length; i++)
        {
            var (x, y) = points[i - 1];
            var (tx, ty) = points[i];
            while (x != tx || y != ty)
            {
                var nx = x + Math.Sign(tx - x);
                var ny = y + Math.Sign(ty - y);
                layout.Traces.Add(new GizmoTrace(layer, x, y, nx, ny));
                (x, y) = (nx, ny);
            }
        }
    }

    [TestCase(1, 1)]
    [TestCase(2, 1)]
    [TestCase(1, 2)]
    [TestCase(2, 2)]
    [TestCase(3, 2)]
    [TestCase(4, 2)]
    public void WallSectionsFollowCameraAndGrid(int width, int height)
    {
        var eye = new Robust.Shared.Graphics.Eye { Scale = System.Numerics.Vector2.One };
        for (var grid = 0; grid < 360; grid += 90)
        for (var camera = 0; camera < 360; camera += 90)
        {
            var rotation = Robust.Shared.Maths.Angle.FromDegrees(grid);
            eye.Rotation = Robust.Shared.Maths.Angle.FromDegrees(camera);
            eye.GetViewMatrix(out var matrix, System.Numerics.Vector2.One);
            var view = new GizmoWallView(width, height, (rotation + eye.Rotation).GetCardinalDir());
            Assert.That(view.Size, Is.EqualTo((grid + camera) % 180 == 0 ? (width, height) : (height, width)));
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var cell = new System.Numerics.Vector2(x - (width - 1) / 2f, (height - 1) / 2f - y);
                var position = System.Numerics.Vector2.Transform(rotation.RotateVec(cell), matrix);
                var column = (int) MathF.Round(position.X + (view.Size.Width - 1) / 2f);
                var row = (int) MathF.Round((view.Size.Height - 1) / 2f - position.Y);
                Assert.That(view.Project(x, y), Is.EqualTo((column, row)));
            }
        }
    }

    [Test]
    public void WallSignUsesOnlyTheVisibleFullScreenBackground()
    {
        const string layout = """
            <screen>
              <when value="{lit}" equals="1">
                <column background="green"><text>GO</text></column>
              </when>
              <when value="{lit}" equals="0">
                <column><row background="red"><text>WAIT</text></row></column>
              </when>
            </screen>
            """;
        Assert.That(GizmoLayout.TryParse(layout, out var panel, out _), Is.True);
        Assert.That(GizmoWallFace.Read(panel, "", _ => "0").Background, Is.Empty);
        var pulse = GizmoWallFace.Read(panel, "", _ => "1");
        Assert.That(pulse.Background, Is.EqualTo("lit-green"));
        Assert.That(GizmoWallFace.Read(panel, "", _ => "0").Matches(pulse), Is.False);
        panel.Background = "blue";
        Assert.That(GizmoWallFace.Read(panel, "", _ => "1").Background, Is.EqualTo("blue"));
        panel.Background = "";
        panel.Root.Children[0].Children.Add(new GizmoWidget("text") { Caption = "footer" });
        Assert.That(GizmoWallFace.Read(panel, "", _ => "1").Background, Is.Empty);
    }

    [Test]
    public void WallSignPublishesOnlySharedVisibleLabels()
    {
        const string layout = """
            <screen theme="medical" background="green" tiles="4x2" glow="off" marquee="on">
              <page id="status">
                <icon name="heart"/>
                <heading>MED</heading>
                <text value="{n}"/>
                <input id="pass" value="{password}"/>
                <chart value="{progress}" max="200"/>
              </page>
              <page id="other"><text value="{hidden}"/></page>
            </screen>
            """;
        Assert.That(GizmoLayout.TryParse(layout, out var panel, out _), Is.True);
        string Read(string name) => name switch
        {
            "n" => "6",
            "progress" => "100",
            _ => throw new InvalidOperationException(name),
        };
        var face = GizmoWallFace.Read(panel, "status", Read);
        Assert.That(face, Is.Not.Null);
        Assert.That(face!.Heading, Is.EqualTo("MED"));
        Assert.That(face.Icon, Is.EqualTo("heart"));
        Assert.That(face.Value, Is.EqualTo("6"));
        Assert.That(face.Percent, Is.EqualTo(50));
        Assert.That(face.Chart && face.Marquee && !face.Glow, Is.True);
        Assert.That(face.Width * face.Height, Is.EqualTo(8));
        Assert.That(face.Matches(GizmoWallFace.Read(panel, "status", Read)), Is.True);
        foreach (var mode in new[] { "personal", "exclusive", "observe" })
        {
            panel.Mode = mode;
            Assert.That(GizmoWallFace.Read(panel, "status", Read), Is.Null);
        }
        panel.Mode = "shared";
        panel.PublicWall = false;
        Assert.That(GizmoWallFace.Read(panel, "status", Read), Is.Null);
        Assert.That(GizmoLayout.TryParse("<screen background=\"#ff00aa\"/>", out _, out _), Is.True);
        Assert.That(GizmoLayout.TryParse("<screen background=\"#ff00ag\"/>", out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse("<screen glow=\"maybe\"/>", out _, out _), Is.False);
    }

    [Test]
    public async Task WallPanelLoadsStaticLayoutOnEitherTileAndReopen()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid user = default, left = default, right = default;
        NetEntity controller = default;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var south = -System.Numerics.Vector2.UnitY;
            user = entities.SpawnAtPosition("MobHuman", origin.Offset(south));
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            EntityUid Display(EntityCoordinates at)
            {
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, at, map.Tile.Tile);
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, at.Offset(south), map.Tile.Tile);
                server.System<SharedTransformSystem>().SetCoordinates(user, at.Offset(south));
                var wall = entities.SpawnAtPosition("WallSolid", at);
                var tile = entities.SpawnAtPosition("GizmoWallPanel", at);
                Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, tile), Is.True);
                entities.EventBus.RaiseLocalEvent(tile, new AfterInteractEvent(user, tile, wall, at, true));
                Assert.That(entities.HasComponent<WallMountComponent>(tile), Is.True);
                return tile;
            }
            left = Display(origin);
            right = Display(origin.Offset(new System.Numerics.Vector2(1, 0)));
            controller = entities.GetNetEntity(left);
            var board = Board(entities, origin, """on start count = 17 ok = led("#32ae74") end""");
            entities.GetComponent<GizmoBoardComponent>(board).Interface =
                """<screen tiles="2x1"><heading>TEST</heading><text value="{count}"/></screen>""";
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(left, "gizmo_board", board, user), Is.True);
        });
        await pair.RunTicksSync(20);
        foreach (var tile in new[] { left, right, left })
        {
            NetEntity net = default;
            await server.WaitAssertion(() =>
            {
                var at = entities.GetComponent<TransformComponent>(tile).Coordinates;
                server.System<SharedTransformSystem>().SetCoordinates(user, at.Offset(-System.Numerics.Vector2.UnitY));
                net = entities.GetNetEntity(tile);
            });
            await pair.RunTicksSync(5);
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                await client.WaitPost(() =>
                {
                    var uid = client.EntMan.GetEntity(net);
                    var timing = client.ResolveDependency<Robust.Shared.Timing.IGameTiming>();
                    var key = ContentKeyFunctions.ActivateItemInWorld;
                    var fn = client.ResolveDependency<Robust.Client.Input.IInputManager>().NetworkBindMap.KeyFunctionID(key);
                    var msg = new ClientFullInputCmdMessage(timing.CurTick, timing.TickFraction, fn)
                    {
                        State = state,
                        Coordinates = client.EntMan.GetComponent<TransformComponent>(uid).Coordinates,
                        Uid = uid,
                        ScreenCoordinates = default,
                    };
                    client.System<Robust.Client.GameObjects.InputSystem>().HandleInputCommand(client.Session, key, msg);
                });
                await pair.RunTicksSync(1);
            }
            await pair.RunTicksSync(30);
            await client.WaitAssertion(() =>
            {
                var ui = client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>();
                var window = ui.WindowRoot.Children.OfType<GizmoPanelWindow>().Single();
                Assert.That(window.Title, Does.Contain("1280 × 360"));
                static bool HasReading(Robust.Client.UserInterface.Control node) =>
                    node is Robust.Client.UserInterface.Controls.Label { Text: "17" } || node.Children.Any(HasReading);
                Assert.That(HasReading(window), Is.True);
                var panel = client.EntMan.GetComponent<GizmoPanelComponent>(client.EntMan.GetEntity(controller));
                Assert.That(panel.Led, Is.EqualTo(Robust.Shared.Maths.Color.FromHex("#32ae74")));
            });
            await server.WaitAssertion(() =>
                server.System<UserInterfaceSystem>().CloseUi(tile, GizmoPanelKey.Screen, user));
            await pair.RunTicksSync(12);
            await client.WaitAssertion(() =>
            {
                var ui = client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>();
                Assert.That(ui.WindowRoot.Children.OfType<GizmoPanelWindow>(), Is.Empty);
            });
        }
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PanelLedWorksWithoutPublishingTheInterface()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid panel = default;
        NetEntity net = default;
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            panel = entities.SpawnAtPosition("GizmoWallPanel", at);
            server.System<SharedTransformSystem>().AnchorEntity(panel);
            entities.EnsureComponent<WallMountComponent>(panel);
            net = entities.GetNetEntity(panel);
            var board = Board(entities, at, """
                on start
                  ok = led("red")
                  invalid = led("oops")
                end
                on press btn1
                  ok = led("auto")
                end
                """, ("Button", "btn1"));
            entities.GetComponent<GizmoBoardComponent>(board).Interface =
                """<screen wall="off"><heading>PRIVATE</heading></screen>""";
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(panel, "gizmo_board", board, user), Is.True);
        });
        await pair.RunTicksSync(24);
        GizmoPanelComponent Display() => client.EntMan.GetComponent<GizmoPanelComponent>(client.EntMan.GetEntity(net));
        await client.WaitAssertion(() =>
        {
            Assert.That(Display().Face, Is.Null);
            Assert.That(Display().Led, Is.EqualTo(Robust.Shared.Maths.Color.FromHex("#ff514b")));
        });
        await server.WaitAssertion(() =>
        {
            var vm = entities.GetComponent<GizmoRuntimeComponent>(panel).Vm;
            Assert.That(vm.Variables["ok"].AsNumber(), Is.EqualTo(1));
            Assert.That(vm.Variables["invalid"].AsNumber(), Is.Zero);
            Assert.That(vm.Fire(GizmoEventKind.Press, "btn1"), Is.Null);
        });
        await pair.RunTicksSync(24);
        await client.WaitAssertion(() =>
        {
            Assert.That(Display().Face, Is.Null);
            Assert.That(Display().Led, Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(2, 1)]
    [TestCase(1, 2)]
    public async Task WallSignUpdatesWithoutOpeningAndResetsAfterRemoval(int width, int height)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var main = EntityUid.Invalid;
        var neighbor = EntityUid.Invalid;
        NetEntity net = default;
        await server.WaitAssertion(() =>
        {
            var a = new EntityCoordinates(grid.Owner, 0.5f, 0.5f);
            var b = a.Offset(new System.Numerics.Vector2(width - 1, 1 - height));
            server.System<SharedMapSystem>().SetTile(grid.Owner, grid.Comp, b, map.Tile.Tile);
            var user = entities.SpawnAtPosition("MobHuman", a);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            EntityUid Display(EntityCoordinates at)
            {
                var uid = entities.SpawnAtPosition("GizmoWallPanel", at);
                server.System<SharedTransformSystem>().AnchorEntity(uid);
                entities.EnsureComponent<WallMountComponent>(uid);
                return uid;
            }
            main = Display(a);
            neighbor = Display(b);
            net = entities.GetNetEntity(main);
            var board = Board(entities, a, """on start count = 17 ok = led("green") end on tick count = 18 ok = led(0) end""");
            entities.GetComponent<GizmoBoardComponent>(board).Interface = $$"""
                <screen tiles="{{width}}x{{height}}"><heading>TEST</heading><text value="{count}"/></screen>
                """;
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(main, "gizmo_board", board, user), Is.True);
        });
        await pair.RunTicksSync(16);
        GizmoWallFace Face() => entities.GetComponent<GizmoPanelComponent>(main).Face;
        await server.WaitAssertion(() =>
        {
            Assert.That(Face(), Is.Not.Null);
            Assert.That((Face().Width, Face().Height), Is.EqualTo((width, height)));
            Assert.That(Face().Value, Is.EqualTo("17"));
            Assert.That(entities.GetComponent<GizmoPanelComponent>(neighbor).Face, Is.Null);
            Assert.That(entities.GetComponent<GizmoPanelComponent>(neighbor).Led, Is.Null);
        });
        await client.WaitAssertion(() =>
        {
            var panel = client.EntMan.GetComponent<GizmoPanelComponent>(client.EntMan.GetEntity(net));
            Assert.That(panel.Led, Is.EqualTo(Robust.Shared.Maths.Color.FromHex("#62f6ac")));
            var face = panel.Face;
            Assert.That((face.Width, face.Height), Is.EqualTo((width, height)));
            Assert.That(face.Value, Is.EqualTo("17"));
        });
        await server.WaitAssertion(() => server.System<SharedTransformSystem>().Unanchor(neighbor));
        await pair.RunTicksSync(32);
        await server.WaitAssertion(() =>
        {
            Assert.That((Face().Width, Face().Height), Is.EqualTo((1, 1)));
            Assert.That(Face().Value, Is.EqualTo("18"));
            Assert.That(entities.GetComponent<GizmoPanelComponent>(main).Led, Is.EqualTo(Robust.Shared.Maths.Color.FromHex("#212330")));
            RemoveBoard(entities, server.System<ItemSlotsSystem>(), main, map.GridCoords);
        });
        await pair.RunTicksSync(16);
        await server.WaitAssertion(() => Assert.That(Face(), Is.Null));
        await client.WaitAssertion(() =>
        {
            var panel = client.EntMan.GetComponent<GizmoPanelComponent>(client.EntMan.GetEntity(net));
            Assert.That(panel.Face, Is.Null);
            Assert.That(panel.Led, Is.Null);
        });
        await server.WaitAssertion(() =>
        {
            var cart = entities.SpawnAtPosition("GizmoGameCartridge", map.GridCoords);
            entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source = GizmoGameDocument.Example;
            var user = pair.Player.AttachedEntity.Value;
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(main, "gizmo_game", cart, user), Is.True);
            entities.EventBus.RaiseLocalEvent(main, new ActivateInWorldEvent(user, main, true));
        });
        await pair.RunTicksSync(9);
        await server.WaitAssertion(() =>
        {
            Assert.That(Face()?.Figures, Has.Length.EqualTo(2));
            server.System<UserInterfaceSystem>().CloseUi(main, GizmoPanelKey.Screen, pair.Player.AttachedEntity.Value);
        });
        await pair.RunTicksSync(12);
        await server.WaitAssertion(() => Assert.That(Face(), Is.Null));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoSpeechAcrossCases()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var observer = server.System<GizmoSpeechObserverSystem>();
        var listener = client.System<GizmoSpeechObserverSystem>();
        var sources = new List<(EntityUid Id, NetEntity Net, string Name)>();
        var probe = ushort.TryParse(Environment.GetEnvironmentVariable("DS14_GIZMO_TTS_PROBE_PORT"), out var port) && port > 0;
        var expected = probe ? File.ReadAllBytes(Environment.GetEnvironmentVariable("DS14_GIZMO_TTS_FIXTURE")) : null;
        EntityUid user = default;
        await server.WaitAssertion(() =>
        {
            var cfg = server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>();
            cfg.SetCVar(TTSProviderCVars.Provider, TTSVoices.Silero);
            if (probe)
            {
                cfg.SetCVar(CCCVars.TTSApiToken, "");
                cfg.SetCVar(CCCVars.TTSApiUrl, $"http://127.0.0.1:{port}/");
            }
            cfg.SetCVar(CCCVars.TTSEnabled, probe);
            user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            foreach (var chassis in new[] { "GizmoRobot", "GizmoCaseHandheld", "GizmoCaseMounted" })
            {
                var uid = entities.SpawnAtPosition(chassis, map.GridCoords);
                if (chassis == "GizmoCaseMounted")
                    server.System<SharedTransformSystem>().AnchorEntity(uid);
                sources.Add((uid, entities.GetNetEntity(uid), chassis));
            }
        });
        await pair.RunTicksSync(15);
        await client.WaitAssertion(() => listener.Capture = probe);
        await server.WaitAssertion(() =>
        {
            observer.Capture = true;
            foreach (var (uid, _, chassis) in sources)
            {
                observer.Robot = uid;
                observer.LastVoice = null;
                var board = Board(entities, map.GridCoords, """
                    on start
                      say tts1 "Гизмос на связи. Проверка синтезатора речи."
                    end
                    on tick
                      write tts1 "mute" 1
                      say tts1 "Без звука"
                    end
                    """, ("SpeechSynthesizer", "tts1"));
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(uid, "gizmo_board", board, user), Is.True, chassis);
                var runtime = entities.GetComponent<GizmoRuntimeComponent>(uid);
                Assert.That(server.System<LanguageSystem>().KnowsLanguage(user, observer.Language), Is.True, chassis);
                Assert.That(observer.Language, Is.EqualTo("GeneralLanguage"), chassis);
                Assert.That(observer.LastVoice, Is.EqualTo("Glados"), chassis + " " + runtime.LastError);
                Assert.That(entities.GetComponent<TTSComponent>(uid).VoiceOverride, Is.Null);
            }
        });
        if (probe)
        {
            for (var i = 0; i < 100 && listener.Heard.Count < sources.Count; i++)
            {
                await pair.RunTicksSync(3);
                await Task.Delay(20);
            }
            await pair.RunTicksSync(2);
            await client.WaitAssertion(() =>
            {
                foreach (var (_, net, chassis) in sources)
                {
                    Assert.That(listener.Heard.TryGetValue(net, out var data), Is.True, chassis + " " + string.Join(", ", listener.Events));
                    Assert.That(data, Is.EqualTo(expected), chassis);
                    Assert.That(listener.Played.Contains(net), Is.True, chassis);
                    TestContext.Out.WriteLine($"GZMVOICE|{chassis}|{data.Length}|{listener.Played.Contains(net)}");
                }
            });
        }
        await pair.RunTicksSync(100);
        if (probe)
            Assert.That(listener.Events.Count, Is.EqualTo(3));
        await server.WaitAssertion(() =>
        {
            Assert.That(observer.LastVoice, Is.Null);
            Assert.That(observer.Muted, Is.SupersetOf(sources.Select(source => source.Id)));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task GizmoPrinterFiltersFollowAvailableRecipes()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        List<ProtoId<LatheRecipePrototype>> normal = [];
        List<ProtoId<LatheRecipePrototype>> unlocked = [];

        await server.WaitAssertion(() =>
        {
            var printer = server.EntMan.SpawnAtPosition("GizmoPrinter", map.GridCoords);
            var component = server.EntMan.GetComponent<Content.Shared.Lathe.LatheComponent>(printer);
            var system = server.System<LatheSystem>();
            normal = system.GetAvailableRecipes(printer, component);
            Assert.That(normal.Any(id => id.Id == "GizmoPartInjector"), Is.True);
            unlocked = system.GetAvailableRecipes(printer, component, getUnavailable: true);
        });

        await pair.Client.WaitAssertion(() =>
        {
            var prototypes = pair.Client.ResolveDependency<IPrototypeManager>();
            using var menu = new Content.Client.Lathe.UI.LatheMenu { Recipes = normal };
            menu.UpdateCategories();
            ProtoId<LatheCategoryPrototype> processors = "GizmoProcessors";
            ProtoId<LatheCategoryPrototype> weapons = "GizmoWeapons";
            Assert.That(menu.Categories, Does.Contain(processors));
            Assert.That(menu.Categories, Does.Not.Contain(weapons));
            foreach (var id in unlocked)
            {
                var recipe = prototypes.Index(id);
                Assert.That(recipe.Categories, Is.Not.Empty, id.Id);
                foreach (var category in recipe.Categories)
                    Assert.That(Loc.GetString(prototypes.Index(category).Name), Is.Not.Empty, category.Id);
            }

            menu.CurrentCategory = processors;
            menu.Recipes = unlocked;
            menu.UpdateCategories();
            Assert.That(menu.CurrentCategory, Is.EqualTo(processors));
            Assert.That(menu.Categories, Does.Contain(weapons));
            menu.CurrentCategory = weapons;
            menu.Recipes = normal;
            menu.UpdateCategories();
            Assert.That(menu.CurrentCategory, Is.Null);
            Assert.That(menu.Categories, Does.Not.Contain(weapons));

            var cost = Loc.GetString("hologram-lathe-cost-entry", ("material", "Steel"), ("amount", 0.3f));
            Assert.That(cost.Replace(',', '.'), Is.EqualTo("Steel 0.3"));
            var stock = Loc.GetString("hologram-lathe-amount", ("amount", 0.025f));
            Assert.That(stock.Replace(',', '.'), Is.EqualTo("0.025"));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RobotPatrolUsesOperatorTilesAndSpeechPresets()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var observer = server.System<GizmoSpeechObserverSystem>();
        EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);
        EntityUid user = default, robot = default;
        void Point(EntityUid source, int x, int y)
        {
            var ev = new AfterPointedAtTileEvent(Cell(x, y));
            entities.EventBus.RaiseLocalEvent(source, ref ev);
        }

        await server.WaitAssertion(() =>
        {
            var gravity = entities.EnsureComponent<GravityComponent>(grid);
            server.System<GravitySystem>().EnableGravity(grid, gravity);
            var ground = server.System<SharedMapSystem>();
            for (var x = -6; x <= 6; x++)
            for (var y = -3; y <= 3; y++)
                ground.SetTile(grid.Owner, grid.Comp, Cell(x, y), map.Tile.Tile);

            var printer = entities.SpawnAtPosition("GizmoPrinter", Cell(5, 3));
            Assert.That(server.System<LatheSystem>().TryGetAvailableRecipes(printer, out var recipes), Is.True);
            Assert.That(recipes.Any(r => r.Id == "GizmoPartSpeechSynthesizer"), Is.True);
            user = entities.SpawnAtPosition("MobHuman", Cell(0, -2));
            robot = entities.SpawnAtPosition("GizmoRobot", Cell(0, 0));
            observer.Robot = robot;
            var board = entities.SpawnAtPosition("GizmoBoardSmall", Cell(0, 0));
            var circuit = entities.GetComponent<GizmoBoardComponent>(board);
            circuit.Stage = GizmoBoardStage.Soldered;
            circuit.Source = """
                on start
                  write gps1 "save" 1
                  write gps1 "clear" 1
                  write gps1 "save" 17
                  say tts1 "Ready"
                end
                on point pointer1
                  if read(pointer1, "tile") then
                    n = read(gps1, "count") + 1
                    write gps1 "point" n
                    if n == 3 then
                      write tts1 "voice" "male"
                      write tts1 "voice" "not-a-preset"
                      write tts1 "whisper" 1
                      say tts1 "Starting patrol"
                      drive motor1 patrol
                    end
                  end
                end
                on arrive motor1
                  visits = visits + 1
                  if visits <= 4 then
                    route = route * 10 + read(gps1, "beacon")
                  end
                end
                """;
            var layout = circuit.Layout;
            layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 7, 1));
            layout.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 7, 5));
            layout.Parts.Add(new GizmoPlacedPart("ViewSensor", "eye1", 2, 4));
            layout.Parts.Add(new GizmoPlacedPart("IdReader", "id1", 2, 8));
            layout.Parts.Add(new GizmoPlacedPart("SpeechSynthesizer", "tts1", 12, 8));
            layout.Parts.Add(new GizmoPlacedPart("Motor", "motor1", 7, 10));
            layout.Parts.Add(new GizmoPlacedPart("Gps", "gps1", 10, 4));
            layout.Parts.Add(new GizmoPlacedPart("Pointer", "pointer1", 4, 5));
            Wire(layout, 0, (7, 1), (7, 5));
            Wire(layout, 0, (2, 8), (1, 8), (1, 2), (12, 2), (12, 8));
            Wire(layout, 0, (4, 2), (4, 4));
            Wire(layout, 0, (1, 8), (1, 11), (6, 11), (6, 10), (7, 10));
            Wire(layout, 0, (10, 2), (10, 4));
            Wire(layout, 0, (4, 4), (4, 5));
            Wire(layout, 1, (8, 1), (9, 1), (9, 5));
            Wire(layout, 1, (3, 4), (3, 3), (13, 3), (13, 8), (14, 8), (14, 10), (9, 10));
            Wire(layout, 1, (12, 10), (12, 9));
            Wire(layout, 1, (3, 4), (3, 7), (4, 7), (4, 8));
            Wire(layout, 1, (11, 4), (11, 3));
            Wire(layout, 1, (5, 5), (5, 3));
            Wire(layout, 0, (7, 6), (2, 6), (2, 4));
            Wire(layout, 0, (7, 7), (5, 7), (5, 10), (3, 10), (3, 9));
            Wire(layout, 0, (9, 7), (11, 7), (11, 10), (13, 10), (13, 9));
            Wire(layout, 1, (8, 7), (8, 11));
            Wire(layout, 0, (10, 5), (10, 6), (9, 6));
            Wire(layout, 0, (6, 5), (6, 6));
            Assert.That(GizmoNetlist.Validate(layout, circuit.Width, circuit.Height, circuit.Copper, circuit.MaxParts,
                server.ResolveDependency<IPrototypeManager>()), Is.EqualTo(GizmoLayoutError.None));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(robot, "gizmo_board", board, user), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.Vm, Is.Not.Null);
            Assert.That(runtime.Operator, Is.EqualTo(user));
            Assert.That(runtime.Beacons, Is.Empty);
            Assert.That(observer.LastVoice, Is.EqualTo("Glados"));
            Assert.That(observer.Whisper, Is.False);
            Assert.That(entities.GetComponent<TTSComponent>(robot).VoiceOverride, Is.Null);
            Point(entities.SpawnAtPosition("MobHuman", Cell(-1, -2)), 2, 0);
            Point(user, 25, 0);
            Assert.That(runtime.Queued, Is.Zero);
        });
        await server.WaitRunTicks(server.Timing.TickRate * GizmoCVars.TtsCooldown.DefaultValue + 1);
        await server.WaitAssertion(() =>
        {
            Point(user, 4, 0);
            Point(user, -4, 0);
            Point(user, 0, 2);
        });
        await server.WaitRunTicks(3);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(runtime.Beacons[1], Is.EqualTo(Cell(4, 0)));
            Assert.That(runtime.Beacons[2], Is.EqualTo(Cell(-4, 0)));
            Assert.That(runtime.Beacons[3], Is.EqualTo(Cell(0, 2)));
            Assert.That(runtime.Drive, Is.EqualTo(GizmoDriveMode.Patrol));
            Assert.That(observer.LastVoice, Is.EqualTo("Glowtron").Or.EqualTo("NTTSMisterHandyFl3"));
            Assert.That(observer.Whisper, Is.True);
            Assert.That(entities.GetComponent<TTSComponent>(robot).VoiceOverride, Is.Null);
        });
        await server.WaitRunTicks(600);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(robot);
            var pos = entities.GetComponent<TransformComponent>(robot).Coordinates;
            Assert.That(runtime.Vm.Variables.GetValueOrDefault("route").AsNumber(), Is.EqualTo(1231),
                $"At {pos} driving {runtime.Drive} to {runtime.BeaconIndex}");
            observer.Robot = default;
        });
        await pair.CleanReturnAsync();
    }
}

public sealed class GizmoSpeechObserverSystem : EntitySystem
{
    public EntityUid Robot;
    public string LastVoice;
    public bool Whisper;
    public string Language;
    public bool Capture;
    public readonly List<string> Events = new();
    public readonly HashSet<EntityUid> Muted = new();
    public readonly Dictionary<NetEntity, byte[]> Heard = new();
    public readonly HashSet<NetEntity> Played = new();

    public override void Update(float frameTime)
    {
        if (Heard.Count == 0)
            return;
        var query = EntityQueryEnumerator<AudioComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var transform))
        {
            if (!transform.ParentUid.IsValid())
                continue;
            var source = GetNetEntity(transform.ParentUid);
            if (Heard.ContainsKey(source))
                Played.Add(source);
        }
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<PlayTTSEvent>(ev =>
        {
            if (!Capture)
                return;
            Events.Add($"{ev.SourceUid} {ev.Data.Length} {ev.IsLexiconSound} {ev.LanguageId}");
            if (ev.SourceUid is { } source && ev.Data.Length > 0)
                Heard[source] = ev.Data;
        });
        SubscribeLocalEvent<EntitySpokeEvent>(ev =>
        {
            if (Capture && ev.Message.Contains("Без звука") && TryComp<TTSComponent>(ev.Source, out var profile) && profile.VoiceOverride == null)
                Muted.Add(ev.Source);
            if (ev.Source != Robot || !TryComp<TTSComponent>(Robot, out var speech))
                return;
            Language = ev.LanguageId;
            LastVoice = speech.VoiceOverride;
            Whisper = ev.ObfuscatedMessage != null;
        });
    }
}
