// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Server.DeadSpace.Gizmo;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.Buckle;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Light.Components;
using Content.Shared.Research.Prototypes;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test]
    public void PlatformMarkupRejectsInvalidInputs()
    {
        const string layout = """
            <screen title="Dispatch" mode="personal" accent="#93F0FF">
              <component id="box"><column><heading>$label</heading><button id="$id">Go</button></column></component>
              <use component="box" prefix="one" label="Left"/>
              <use component="box" prefix="two" label="Right"/>
              <row access="Engineering"><palette id="lamp"/><input id="name"/></row>
              <map id="goal"/>
              <dialog id="ask">Ask</dialog>
              <dialog id="choose" options="A|B">Choose</dialog>
              <drag id="src">A</drag><drop id="dst" options="src">B</drop>
              <inspect value="{state}">Mode</inspect>
            </screen>
            """;
        Assert.That(GizmoLayout.TryParse(layout, out var panel, out var line), Is.True, line.ToString());
        Assert.That(panel.PublicWall, Is.False);
        Assert.That(panel.Inputs["name"].Access, Is.EqualTo("Engineering"));
        Assert.That(panel.Inputs.ContainsKey("one") && panel.Inputs.ContainsKey("two"), Is.True);
        Assert.That(panel.Inputs["lamp"].Accepts("#C08010", _ => ""), Is.True);
        Assert.That(panel.Inputs["lamp"].Accepts("#ABCXYZ", _ => ""), Is.False);
        Assert.That(panel.Inputs["goal"].Accepts("-14,37", _ => ""), Is.True);
        Assert.That(panel.Inputs["goal"].Accepts("10000,0", _ => ""), Is.False);
        Assert.That(panel.Inputs["dst"].Accepts("src", _ => ""), Is.True);
        Assert.That(panel.Inputs["dst"].Accepts("fake", _ => ""), Is.False);
        Assert.That(panel.Inputs["ask"].Accepts("", _ => ""), Is.True);
        Assert.That(panel.Inputs["choose"].Accepts("C", _ => ""), Is.False);
        foreach (var invalid in new[]
                 {
                     """<screen><slot id="a" source="gizmo_board"/></screen>""",
                     """<screen><component id="r"><use component="r" prefix="x"/></component></screen>""",
                     """<screen><drop id="a" options="nowhere">A</drop></screen>""",
                     """<screen><action id="no"/></screen>""",
                     layout.Replace("prefix=\"two\"", "prefix=\"one\""),
                 })
            Assert.That(GizmoLayout.TryParse(invalid, out _, out _), Is.False, invalid);
    }

    [Test]
    public async Task PlatformProductionTracksTheStationRecipes()
    {
        ProtoId<LatheRecipePrototype> wrench = "Wrench";
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var system = server.System<GizmoRuntimeSystem>();
            var materials = server.System<Content.Server.Materials.MaterialStorageSystem>();
            var furnace = entities.SpawnAtPosition("OreProcessor", map.GridCoords);
            var forge = entities.GetComponent<Content.Shared.Lathe.LatheComponent>(furnace);
            Assert.That(system.ProductionState(furnace, forge, wrench, false), Is.EqualTo("unavailable"));
            Assert.That(materials.TryChangeMaterialAmount(furnace, "RawIron", 1000), Is.True);
            Assert.That(system.ProductionState(furnace, forge, "SheetSteel", false), Is.EqualTo("missing:Coal"));
            Assert.That(materials.TryChangeMaterialAmount(furnace, "Coal", 1000), Is.True);
            Assert.That(system.ProductionState(furnace, forge, "SheetSteel", true), Is.EqualTo("blocked"));
            Assert.That(system.ProductionState(furnace, forge, "SheetSteel", false), Is.EqualTo("idle"));
            var printer = entities.SpawnAtPosition("Autolathe", map.GridCoords);
            var lathe = entities.GetComponent<Content.Shared.Lathe.LatheComponent>(printer);
            Assert.That(system.ProductionState(printer, lathe, wrench, false), Is.EqualTo("missing:Steel"));
            Assert.That(materials.TryChangeMaterialAmount(printer, "Steel", 1000), Is.True);
            Assert.That(system.ProductionState(printer, lathe, wrench, false), Is.EqualTo("idle"));
            Assert.That(server.System<Content.Server.Lathe.LatheSystem>().TryAddToQueue(printer,
                server.ResolveDependency<IPrototypeManager>().Index(wrench), 1), Is.True);
            Assert.That(system.ProductionState(printer, lathe, wrench, false), Is.EqualTo("waiting"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlatformLampSwitchesBetweenConeAndAmbient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid shell = default, user = default, beam = default;
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            user = entities.SpawnAtPosition("MobHuman", at);
            shell = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            var board = Board(entities, at, """
                on start
                  out light1 2
                  write light1 "direction" 0
                  write light1 "direction" 90
                  write light1 "brightness" 2.5
                end
                on press btn1
                  write light1 "direction" "center"
                end
                """, ("Light", "light1"), ("Button", "btn1"));
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(shell, "gizmo_board", board, user), Is.True);
        });
        await pair.RunTicksSync(25);
        await server.WaitAssertion(() =>
        {
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(shell);
            Assert.That(runtime.Vm, Is.Not.Null, runtime.LastError);
            Assert.That(runtime.Beam, Is.Not.Null, runtime.LastError);
            beam = runtime.Beam.Value;
            var transform = entities.GetComponent<TransformComponent>(beam);
            Assert.That(transform.ParentUid, Is.EqualTo(shell));
            Assert.That(transform.LocalRotation.Degrees, Is.EqualTo(90).Within(0.01));
            Assert.That(entities.GetComponent<PointLightComponent>(shell).Enabled, Is.False);
            Assert.That(entities.GetComponent<PointLightComponent>(beam).Enabled, Is.True);
            Assert.That(entities.GetComponent<PointLightComponent>(beam).Energy, Is.EqualTo(2.5f));
            entities.EventBus.RaiseLocalEvent(shell, new ActivateInWorldEvent(user, shell, true));
        });
        await pair.RunTicksSync(12);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(shell).Beam, Is.Null);
            Assert.That(entities.EntityExists(beam), Is.False);
            var light = entities.GetComponent<PointLightComponent>(shell);
            Assert.That(light.Enabled, Is.True);
            Assert.That(light.Energy, Is.EqualTo(2.5f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlatformFillStopsOnTankSwap()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var system = server.System<GizmoRuntimeSystem>();
        await server.WaitAssertion(() =>
        {
            var slots = server.System<ItemSlotsSystem>();
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var machine = entities.SpawnAtPosition("OxygenCanister", at);
            var source = entities.GetComponent<GasCanisterComponent>(machine);
            var first = entities.SpawnAtPosition("OxygenTank", at);
            var second = entities.SpawnAtPosition("OxygenTank", at);
            var controller = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            Assert.That(slots.TryInsert(controller, "gizmo_board", Board(entities, at, "on start ok=1 end"), null), Is.True);
            var r = entities.GetComponent<GizmoRuntimeComponent>(controller);
            var target = entities.GetComponent<GasTankComponent>(second);
            V Gas(string key, params V[] values) => system.GasControl((controller, r), machine, [new V(key), ..values]);
            Assert.That(slots.TryInsert(machine, source.ContainerName, first, null), Is.True);
            var selected = Gas("tank");
            Assert.That(selected.Object, Is.EqualTo(first));
            Assert.That(slots.TryEject(machine, source.ContainerName, null, out _), Is.True);
            Assert.That(Gas("fill", new V(300), selected).ToString(), Is.EqualTo("removed"));
            Assert.That(slots.TryInsert(machine, source.ContainerName, second, null), Is.True);
            var before = target.Air.Pressure;
            Assert.That(Gas("fill", new V(300), selected).ToString(), Is.EqualTo("refused"));
            Assert.That(target.Air.Pressure, Is.EqualTo(before));
            var moles = source.Air.TotalMoles + target.Air.TotalMoles;
            Assert.That(Gas("fill", new V(300), Gas("tank")).ToString(), Is.AnyOf("filling", "full"));
            Assert.That(target.Air.Pressure, Is.GreaterThan(before).And.LessThanOrEqualTo(301));
            Assert.That(source.Air.TotalMoles + target.Air.TotalMoles, Is.EqualTo(moles).Within(0.01));
            Assert.That(source.ReleaseValve, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlatformLoansAreBoundToPhysicalCopies()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var system = server.System<GizmoRuntimeSystem>();
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, at, map.Tile.Tile);
            var locker = entities.SpawnAtPosition("GizmoCaseSafe", at);
            server.System<SharedTransformSystem>().AnchorEntity(locker);
            var a = entities.SpawnAtPosition("MobHuman", at);
            var b = entities.SpawnAtPosition("MobHuman", at);
            var first = entities.SpawnAtPosition("Wrench", at);
            var second = entities.SpawnAtPosition("Wrench", at);
            var board = Board(entities, at, GizmoExamples.Library["locker"].Source);
            entities.GetComponent<GizmoBoardComponent>(board).Interface = """
                <screen mode="personal">
                  <slot id="one" source="bay1">A</slot>
                  <slot id="two" source="bay2">B</slot>
                  <slot id="restricted" access="Engineering" source="bay3">C</slot>
                  <ledger/>
                </screen>
                """;
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(locker, "gizmo_board", board, null), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(locker);
            Assert.That(runtime.Layout, Is.Not.Null, runtime.LastError);
            bool Transfer(EntityUid user, string id, string expected = "") =>
                system.TransferSlot((locker, runtime), user, runtime.Layout.Inputs[id], expected);
            var hands = server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickup(a, first), Is.True);
            Assert.That(hands.TryPickup(b, second), Is.True);
            Assert.That(Transfer(a, "restricted"), Is.False);
            Assert.That(Transfer(a, "one"), Is.True);
            Assert.That(Transfer(b, "two"), Is.True);
            var firstId = entities.GetNetEntity(first).ToString();
            var secondId = entities.GetNetEntity(second).ToString();
            Assert.That(Transfer(a, "one", firstId), Is.True);
            Assert.That(Transfer(b, "one", firstId), Is.False);
            Assert.That(Transfer(b, "two", secondId), Is.True);
            Assert.That(system.Ledger((locker, runtime), a), Does.Contain("#" + firstId).And.Not.Contain("#" + secondId));
            Assert.That(system.Ledger((locker, runtime), b), Does.Contain("#" + secondId));
            Assert.That(Transfer(a, "one"), Is.True);
            Assert.That(system.Ledger((locker, runtime), a), Does.Contain("✓"));
            Assert.That(system.Ledger((locker, runtime), b), Does.Not.Contain("✓"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlatformFlashlightSlots()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var slots = server.System<ItemSlotsSystem>();
        await server.WaitAssertion(() =>
        {
            foreach (var id in new[] { "FlashlightLantern", "FlashlightSeclite", "EmptyFlashlightLantern" })
            {
                var host = entities.SpawnAtPosition(id, map.GridCoords);
                Assert.That(entities.HasComponent<GizmoHostComponent>(host), Is.True, id);
                Assert.That(slots.TryGetSlot(host, "cell_slot", out var cell), Is.True, id);
                Assert.That(cell.Item.HasValue, Is.EqualTo(id != "EmptyFlashlightLantern"), id);
                Assert.That(slots.TryGetSlot(host, "gizmo_control", out _), Is.True, id);
                var controller = entities.SpawnAtPosition("GizmoCaseEmbedded", map.GridCoords);
                Assert.That(slots.TryInsert(host, "gizmo_control", controller, null), Is.True, id);
                Assert.That(slots.TryEject(host, "gizmo_control", null, out var item), Is.True, id);
                Assert.That(item, Is.EqualTo(controller), id);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlatformEmbeddedLightAndSleep()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var slots = server.System<ItemSlotsSystem>();
        var hands = server.System<SharedHandsSystem>();
        EntityUid user = default, host = default, controller = default;
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, at, map.Tile.Tile);
            user = entities.SpawnAtPosition("MobHuman", at);
            host = entities.SpawnAtPosition("FlashlightLantern", at);
            controller = entities.SpawnAtPosition("GizmoCaseEmbedded", at);
            var board = Board(entities, at, """
                on start
                  ok=sleep("pickup")
                end
                on tick
                  ticks=ticks+1
                end
                on event "pickup"
                  held=eventitem()
                  source=eventuser()
                  out usb1 1
                end
                on event "drop"
                  out usb1 0
                end
                """, ("Usb", "usb1"));
            Assert.That(slots.TryInsert(controller, "gizmo_board", board, null), Is.True);
            Assert.That(slots.TryInsert(host, "gizmo_control", controller, user), Is.True);
        });
        await pair.RunTicksSync(85);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(controller);
            Assert.That(live.Vm, Is.Not.Null, live.LastError);
            Assert.That(live.WakeOn, Does.Contain("pickup"));
            Assert.That(live.Vm.Variables.ContainsKey("ticks"), Is.False);
            Assert.That(hands.TryPickupAnyHand(user, host), Is.True);
        });
        await pair.RunTicksSync(50);
        await server.WaitAssertion(() =>
        {
            var live = entities.GetComponent<GizmoRuntimeComponent>(controller);
            Assert.That(live.WakeOn, Is.Null);
            Assert.That(live.Vm.Variables["held"].Object, Is.EqualTo(host));
            Assert.That(live.Vm.Variables["source"].Object, Is.EqualTo(user));
            Assert.That(entities.GetComponent<HandheldLightComponent>(host).Activated, Is.True);
            Assert.That(hands.TryDrop(user, host), Is.True);
        });
        await pair.RunTicksSync(45);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<HandheldLightComponent>(host).Activated, Is.False);
            Assert.That(slots.TryEject(host, "gizmo_control", null, out var item), Is.True);
            Assert.That(item, Is.EqualTo(controller));
            Assert.That(hands.TryPickupAnyHand(user, host), Is.True);
        });
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
            Assert.That(entities.GetComponent<HandheldLightComponent>(host).Activated, Is.False));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DisplayOpensGizmoUiOnlyOnDemand()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var slots = server.System<ItemSlotsSystem>();
        var hands = server.System<SharedHandsSystem>();
        var ui = server.System<UserInterfaceSystem>();
        EntityUid user = default, body = default, mounted = default;
        const string layout = """
            <screen title="Pocket" skin="orbit" wall="on">
              <heading>TEST</heading>
              <sprite source="GizmoRobotWalker" height="128"/>
              <meter value="{count}" max="10"/>
              <button id="go" color="green">Go</button>
            </screen>
            """;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, origin, map.Tile.Tile);
            user = entities.SpawnAtPosition("MobHuman", origin);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            body = entities.SpawnAtPosition("GizmoCaseHandheld", origin);
            mounted = entities.SpawnAtPosition("GizmoCaseMounted", origin);
            server.System<SharedTransformSystem>().AnchorEntity(mounted);
            foreach (var target in new[] { body, mounted })
            {
                var board = Board(entities, origin, "on start count = 0 ok = led(\"red\") end on event \"use\" count = count + 1 end",
                    ("Display", "display1"));
                entities.GetComponent<GizmoBoardComponent>(board).Interface = layout;
                Assert.That(slots.TryInsert(target, "gizmo_board", board, user), Is.True);
                var panel = entities.GetComponent<GizmoPanelComponent>(target);
                Assert.That(panel.FromDisplay && !panel.Wall, Is.True);
            }
            Assert.That(hands.TryPickupAnyHand(user, body), Is.True);
        });
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            foreach (var target in new[] { body, mounted })
            {
                Assert.That(ui.IsUiOpen(target, GizmoPanelKey.Screen, user), Is.False);
                Assert.That(entities.GetComponent<GizmoPanelComponent>(target).Face, Is.Null);
                Assert.That(entities.GetComponent<GizmoPanelComponent>(target).Led, Is.Null);
                Assert.That(entities.GetComponent<GizmoRuntimeComponent>(target).Vm.Variables["ok"].AsNumber(), Is.Zero);
            }
            var other = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            entities.EventBus.RaiseLocalEvent(body, new ActivateInWorldEvent(other, body, true));
            Assert.That(ui.IsUiOpen(body, GizmoPanelKey.Screen, other), Is.False);
            entities.EventBus.RaiseLocalEvent(body, new UseInHandEvent(user));
            Assert.That(ui.IsUiOpen(body, GizmoPanelKey.Screen, user), Is.True);
        });
        async Task Window()
        {
            await pair.RunTicksSync(30);
            await client.WaitAssertion(() =>
            {
                var window = client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>()
                    .WindowRoot.Children.OfType<GizmoPanelWindow>().Single();
                Assert.That(window.Title, Is.EqualTo("Pocket"));
            });
        }
        await Window();
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(body).Vm.Variables["count"].AsNumber(), Is.EqualTo(1));
            Assert.That(entities.GetComponent<GizmoPanelComponent>(body).Face, Is.Null);
            Assert.That(hands.TryDrop(user, body), Is.True);
            Assert.That(ui.IsUiOpen(body, GizmoPanelKey.Screen, user), Is.False);
            entities.EventBus.RaiseLocalEvent(mounted, new ActivateInWorldEvent(user, mounted, true));
        });
        await Window();
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoPanelComponent>(mounted).Face, Is.Null);
            RemoveBoard(entities, slots, mounted, map.GridCoords);
            Assert.That(ui.IsUiOpen(mounted, GizmoPanelKey.Screen, user), Is.False);
            Assert.That(entities.HasComponent<GizmoPanelComponent>(mounted), Is.False);
            var legacy = Board(entities, map.GridCoords, "on start show display1 \"OK\" end", ("Display", "display1"));
            Assert.That(slots.TryInsert(mounted, "gizmo_board", legacy, user), Is.True);
            Assert.That(entities.GetComponent<GizmoCaseComponent>(mounted).Display, Is.EqualTo("OK"));
            Assert.That(entities.HasComponent<GizmoPanelComponent>(mounted), Is.False);
            foreach (var remove in new[] { 0, 1, 2 })
            {
                var shell = entities.SpawnAtPosition("GizmoCaseHandheld", map.GridCoords);
                var board = Board(entities, map.GridCoords, "on start count = 0 end", ("Display", "display1"));
                var data = entities.GetComponent<GizmoBoardComponent>(board);
                data.Interface = layout;
                data.Layout.Traces.RemoveAt(2 + remove);
                Assert.That(slots.TryInsert(shell, "gizmo_board", board, user), Is.True);
                Assert.That(entities.HasComponent<GizmoPanelComponent>(shell), Is.False);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlatformHandheldCartridgeAndControls()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var slots = server.System<ItemSlotsSystem>();
        var hands = server.System<SharedHandsSystem>();
        var ui = server.System<UserInterfaceSystem>();
        EntityUid user = default, console = default, robot = default, other = default;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, origin, map.Tile.Tile);
            user = entities.SpawnAtPosition("MobHuman", origin);
            other = entities.SpawnAtPosition("MobHuman", origin);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            console = entities.SpawnAtPosition("GizmoCaseController", origin);
            var cart = entities.SpawnAtPosition("GizmoGameCartridge", origin);
            entities.GetComponent<GizmoGameCartridgeComponent>(cart).Source = GizmoGameDocument.Example;
            Assert.That(slots.TryInsert(console, "gizmo_game", cart, user), Is.True);
            Assert.That(hands.TryPickupAnyHand(user, console), Is.True);
            robot = entities.SpawnAtPosition("GizmoRobotMedic", origin);
        });
        await pair.RunTicksSync(18);
        await server.WaitAssertion(() =>
        {
            entities.EventBus.RaiseLocalEvent(console, new UseInHandEvent(user));
            Assert.That(ui.IsUiOpen(console, GizmoPanelKey.Screen, user), Is.True);
        });
        await pair.RunTicksSync(36);
        await client.WaitAssertion(() =>
        {
            var window = client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>()
                .WindowRoot.Children.OfType<GizmoPanelWindow>().Single();
            Assert.That(window.Title, Is.Not.EqualTo("GizmoUI"));
        });
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoPanelComponent>(console).Face, Is.Null);
            Assert.That(hands.TryDrop(user, console), Is.True);
            Assert.That(ui.IsUiOpen(console, GizmoPanelKey.Screen, user), Is.False);
            server.PlayerMan.SetAttachedEntity(pair.Player, other);
            Assert.That(hands.TryPickupAnyHand(other, console), Is.True);
            entities.EventBus.RaiseLocalEvent(console, new UseInHandEvent(other));
            Assert.That(ui.IsUiOpen(console, GizmoPanelKey.Screen, other), Is.True);
            Assert.That(ui.IsUiOpen(console, GizmoPanelKey.Screen, user), Is.False);
        });
        await pair.RunTicksSync(18);
        await server.WaitAssertion(() =>
        {
            Assert.That(ui.IsUiOpen(console, GizmoPanelKey.Screen, user), Is.False);
            Assert.That(slots.TryEject(console, "gizmo_game", null, out _), Is.True);
            Assert.That(ui.IsUiOpen(console, GizmoPanelKey.Screen, other), Is.False);
            Assert.That(hands.TryDrop(other, console), Is.True);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var board = Board(entities, at, "on start count = 17 end");
            entities.GetComponent<GizmoBoardComponent>(board).Interface =
                """<screen title="Remote"><palette id="color"/><notice value="{count}"/><button id="send" confirm="Sure?">Go</button></screen>""";
            Assert.That(slots.TryInsert(console, "gizmo_board", board, user), Is.True);
            Assert.That(hands.TryPickupAnyHand(user, console), Is.True);
            entities.EventBus.RaiseLocalEvent(console, new UseInHandEvent(user));
        });
        await pair.RunTicksSync(30);
        await client.WaitAssertion(() =>
        {
            var window = client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>()
                .WindowRoot.Children.OfType<GizmoPanelWindow>().Single();
            Assert.That(window.Title, Is.EqualTo("Remote"));
            Assert.That(window.MinSize.Y, Is.EqualTo(426));
        });
        await server.WaitAssertion(() =>
        {
            ui.CloseUi(console, GizmoPanelKey.Screen, user);
            var board = Board(entities, new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f),
                "on event \"buckle\" sat = 1 end on event \"unbuckle\" sat = 0 end");
            entities.GetComponent<GizmoBoardComponent>(board).Interface =
                """<screen title="Cab"><action id="stop" icon="motor" access="passenger">Stop</action><switch id="lamps">Lights</switch></screen>""";
            Assert.That(slots.TryInsert(robot, "gizmo_board", board, user), Is.True);
            Assert.That(server.System<SharedBuckleSystem>().TryBuckle(user, null, robot, popup: false), Is.True);
            entities.EventBus.RaiseLocalEvent(robot, new ActivateInWorldEvent(other, robot, true));
            Assert.That(ui.IsUiOpen(robot, GizmoPanelKey.Screen, other), Is.False);
            Assert.That(ui.IsUiOpen(robot, GizmoPanelKey.Screen, user), Is.True);
        });
        await pair.RunTicksSync(25);
        await client.WaitAssertion(() =>
        {
            var window = client.ResolveDependency<Robust.Client.UserInterface.IUserInterfaceManager>()
                .WindowRoot.Children.OfType<GizmoPanelWindow>().Single();
            Assert.That(window.Title, Is.EqualTo("Cab"));
        });
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Vm.Variables["sat"].AsNumber(), Is.EqualTo(1));
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Actions.ContainsKey("stop"), Is.True);
            Assert.That(server.System<SharedBuckleSystem>().TryUnbuckle(user, user, popup: false), Is.True);
            Assert.That(ui.IsUiOpen(robot, GizmoPanelKey.Screen, user), Is.False);
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Actions, Is.Empty);
        });
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
            Assert.That(entities.GetComponent<GizmoRuntimeComponent>(robot).Vm.Variables["sat"].AsNumber(), Is.Zero));
        await pair.CleanReturnAsync();
    }
}
