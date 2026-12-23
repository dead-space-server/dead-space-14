// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Gizmo;
using Content.Server.Gravity;
using Content.Server.Lathe;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.Lock;
using Content.Shared.Inventory;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Gravity;
using Content.Shared.Conveyor;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace;

[TestFixture]
public sealed class GizmoAssemblyTest
{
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
            if (id == "Usb")
            {
                board.Layout.Traces.Add(new GizmoTrace(1, 0, 0, 1, y));
                board.Layout.Traces.Add(new GizmoTrace(1, 1, 0, 2, y));
                board.Layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, y));
                y++;
                continue;
            }
            board.Layout.Traces.Add(new GizmoTrace(1, 0, 0, 0, y));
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
            Assert.That(slots.TryEject(body, "gizmo_board", null, out _), Is.True);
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
            Assert.That(slots.TryEject(frame, "gizmo_board", null, out _), Is.True);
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
            Assert.That(slots.TryEject(frame, "gizmo_board", null, out _), Is.True);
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
            Assert.That(slots.TryEject(relay, "gizmo_board", null, out var removed), Is.True);
            Assert.That(slots.TryInsert(relay, "gizmo_board", removed.Value, null), Is.True);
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
}
