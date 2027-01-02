// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Server.CartridgeLoader;
using Content.Server.DeadSpace.Gizmo;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test]
    public void RemoteMarkupAndPrivateVideo()
    {
        foreach (var example in new[] { "remote", "video", "pda" })
            Assert.That(GizmoLayout.TryParse(GizmoExamples.Library[example].Layout, out _, out _), Is.True, example);
        foreach (var invalid in new[]
                 {
                     """<pilot id="p" mode="auto"/>""", """<pilot id="a"/><pilot id="b"/>""",
                     """<camera/><camera/>""",
                 })
            Assert.That(GizmoLayout.TryParse("<screen>" + invalid + "</screen>", out _, out _), Is.False, invalid);
        Assert.That(GizmoLayout.TryParse("""<screen><camera access="Medical"/></screen>""",
            out var restricted, out _), Is.True);
        Assert.That(restricted.PublicWall, Is.False);
        Assert.That(GizmoWallFace.Read(restricted, "", _ => "", default(NetEntity)), Is.Null);
    }

    [Test]
    public async Task RemotePilotPairsByTouchStreamsAndStops()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var slots = server.System<ItemSlotsSystem>();
        var hands = server.System<SharedHandsSystem>();
        var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
        EntityUid user = default, pad = default, robot = default, wall = default;
        GizmoRuntimeComponent motor = default, console = default;
        void Input(string value) => entities.EventBus.RaiseLocalEvent(pad, new GizmoPanelInput("drive", value, 1) { Actor = user });
        void Touch(EntityUid item, EntityUid target) =>
            entities.EventBus.RaiseLocalEvent(target, new InteractUsingEvent(user, item, target, at));
        await server.WaitAssertion(() =>
        {
            for (var x = -1; x <= 2; x++)
            for (var y = -1; y <= 2; y++)
                server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, at.Offset(new Vector2(x, y)), map.Tile.Tile);
            user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            pad = entities.SpawnAtPosition("GizmoCaseController", at);
            var remote = GizmoExamples.Library["remote"];
            var board = Board(entities, at, remote.Source, ("Wireless", "wifi1"));
            entities.GetComponent<GizmoBoardComponent>(board).Interface = remote.Layout;
            Assert.That(slots.TryInsert(pad, "gizmo_board", board, user), Is.True);
            Assert.That(hands.TryPickupAnyHand(user, pad), Is.True);
            robot = entities.SpawnAtPosition("GizmoRobot", at.Offset(Vector2.UnitX));
            board = Board(entities, at, "on signal wifi1 msg = signal end",
                ("Wireless", "wifi1"), ("Motor", "motor1"), ("RemoteCamera", "cam1"));
            entities.GetComponent<GizmoBoardComponent>(board).Layout.Traces.Add(new GizmoTrace(0, 2, 3, 0, 10));
            Assert.That(slots.TryInsert(robot, "gizmo_board", board, user), Is.True);
            console = entities.GetComponent<GizmoRuntimeComponent>(pad);
            motor = entities.GetComponent<GizmoRuntimeComponent>(robot);
            Assert.That(console.Vm, Is.Not.Null, console.LastError);
            Assert.That(motor.Vm, Is.Not.Null, motor.LastError);
            var other = entities.SpawnAtPosition("MobHuman", at);
            motor.Operator = other;
            Touch(pad, robot);
            Assert.That(console.PairedDevice, Is.Null);
            motor.Operator = user;
            Touch(pad, robot);
            Assert.That(console.PairedDevice, Is.EqualTo(robot));
            motor.Channel = "robot";
            console.Channel = "pad";
            entities.EventBus.RaiseLocalEvent(pad, new UseInHandEvent(user));
            Assert.That(server.System<UserInterfaceSystem>().IsUiOpen(pad, GizmoPanelKey.Screen, user), Is.True);
        });
        await pair.RunTicksSync(36);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<SurveillanceCameraComponent>(robot).ActiveViewers, Does.Contain(user));
            Input("17,90");
            Assert.That(motor.Drive, Is.EqualTo(GizmoDriveMode.Selected));
            Assert.That(motor.Destination, Is.Not.Null);
            Assert.That(console.Vm.Variables["last"].ToString(), Is.EqualTo("aim:90"));
        });
        await pair.RunTicksSync(8);
        await server.WaitAssertion(() =>
        {
            Assert.That(motor.Vm.Variables["msg"].ToString(), Is.EqualTo("action"));
            Input("0,0");
            Assert.That(motor.Drive, Is.EqualTo(GizmoDriveMode.Stop));
            Assert.That(server.System<SharedTransformSystem>().GetWorldRotation(robot).ToWorldVec().X, Is.GreaterThan(0.99f));
        });
        await pair.RunTicksSync(6);
        await server.WaitAssertion(() => Input("2,0"));
        await pair.RunTicksSync(45);
        await server.WaitAssertion(() =>
        {
            Assert.That(motor.Drive, Is.EqualTo(GizmoDriveMode.Stop));
            Assert.That(console.Vm.Variables["last"].ToString(), Is.EqualTo("a:up"));
            Input("1,90");
            Assert.That(motor.Drive, Is.EqualTo(GizmoDriveMode.Selected));
            server.System<UserInterfaceSystem>().CloseUi(pad, GizmoPanelKey.Screen, user);
            Assert.That(motor.Drive, Is.EqualTo(GizmoDriveMode.Stop));
            var pos = at.Offset(Vector2.UnitY);
            var backing = entities.SpawnAtPosition("WallSolid", pos);
            wall = entities.SpawnAtPosition("GizmoWallPanel", pos);
            Assert.That(hands.TryPickupAnyHand(user, wall), Is.True);
            entities.EventBus.RaiseLocalEvent(wall, new AfterInteractEvent(user, wall, backing, pos, true));
            var video = GizmoExamples.Library["video"];
            var board = Board(entities, at, video.Source, ("Wireless", "wifi1"));
            entities.GetComponent<GizmoBoardComponent>(board).Interface = video.Layout;
            Assert.That(slots.TryInsert(wall, "gizmo_board", board, user), Is.True);
            Touch(pad, wall);
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(wall).PairedDevice, Is.EqualTo(robot));
        });
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoPanelComponent>(wall).Face?.Camera, Is.EqualTo(entities.GetNetEntity(robot)));
            Assert.That(entities.GetComponent<SurveillanceCameraComponent>(robot).ActiveViewers, Does.Contain(user));
            server.System<SharedTransformSystem>().SetCoordinates(robot, at.Offset(new Vector2(18, 0)));
        });
        await pair.RunTicksSync(35);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoPanelComponent>(wall).Face?.Camera, Is.Null);
            Assert.That(entities.GetComponent<SurveillanceCameraComponent>(robot).ActiveViewers, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RemotePdaOpensOwnAppAndDisconnects()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var at = map.GridCoords;
        EntityUid user = default, device = default, pda = default;
        await server.WaitAssertion(() =>
        {
            user = entities.SpawnAtPosition("MobHuman", at);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            pda = entities.SpawnAtPosition("PassengerPDA", at);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, pda), Is.True);
            device = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            var app = GizmoExamples.Library["pda"];
            var board = Board(entities, at, app.Source, ("PdaLink", "pda1"));
            entities.GetComponent<GizmoBoardComponent>(board).Interface = app.Layout;
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(device, "gizmo_board", board, user), Is.True);
            entities.EventBus.RaiseLocalEvent(device, new InteractUsingEvent(user, pda, device, at));
            var loader = server.System<CartridgeLoaderSystem>();
            Assert.That(loader.TryGetProgram<GizmoProgramComponent>(pda, out var program, true), Is.True);
            entities.EventBus.RaiseLocalEvent<Content.Shared.CartridgeLoader.CartridgeMessageEvent>(program.Value,
                new GizmoProgramMessage(entities.GetNetEntity(device)) { Actor = user, LoaderUid = entities.GetNetEntity(pda) });
            Assert.That(server.System<UserInterfaceSystem>().IsUiOpen(pda, GizmoPanelKey.Screen, user), Is.True);
        });
        await pair.RunTicksSync(36);
        await pair.Client.WaitAssertion(() =>
        {
            var window = pair.Client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>()
                .WindowRoot.Children.OfType<GizmoPanelWindow>().Single();
            Assert.That(window.Title, Is.EqualTo("Счётчик заказов"));
        });
        await server.WaitAssertion(() =>
        {
            entities.EventBus.RaiseLocalEvent(pda, new GizmoPanelInput("add", "1", 1) { Actor = user });
            var live = entities.GetComponent<GizmoRuntimeComponent>(device);
            Assert.That(live.Vm.Variables["count"].ToString(), Is.EqualTo("1"));
            live.Operator = null;
        });
        await pair.RunTicksSync(18);
        await server.WaitAssertion(() => Assert.That(server.System<UserInterfaceSystem>().IsUiOpen(pda, GizmoPanelKey.Screen, user), Is.False));
        await pair.CleanReturnAsync();
    }
}
