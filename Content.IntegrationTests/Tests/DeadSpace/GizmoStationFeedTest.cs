// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.AlertLevel;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.CrewManifest;
using Content.Server.DeadSpace.Gizmo;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Research.Components;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test]
    public async Task StationFeedsMountedPanelLosesAccess()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid panel = default, card = default;
        string expected = "";
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var front = new EntityCoordinates(map.Grid.Owner, 0.5f, -0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, front, map.Tile.Tile);
            var user = entities.SpawnAtPosition("MobHuman", front);
            card = entities.SpawnAtPosition("PassengerIDCard", front);
            Assert.That(server.System<InventorySystem>().TryEquip(user, card, "id", force: true), Is.True);
            Assert.That(server.System<SharedAccessSystem>().TrySetTags(card, ["Engineering"]), Is.True);
            var apc = entities.SpawnAtPosition("APCBasic", front);
            server.System<SharedTransformSystem>().AnchorEntity(apc);
            expected = entities.GetComponent<ApcComponent>(apc).MaxLoad.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var wall = entities.SpawnAtPosition("WallSolid", at);
            panel = entities.SpawnAtPosition("GizmoWallPanel", front);
            var board = Board(entities, front, """
                on tick
                  if read(grid1,"ready") then
                    data = read(grid1,"limit")
                  else
                    data = read(grid1,"status")
                  end
                end
                """, ("PowerFeed", "grid1"));
            entities.GetComponent<GizmoBoardComponent>(board).Interface = """
                <screen mode="shared"><heading>APC</heading><text value="{data}"/></screen>
                """;
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(panel, "gizmo_board", board, user), Is.True);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, panel), Is.True);
            entities.EventBus.RaiseLocalEvent(panel, new AfterInteractEvent(user, panel, apc, front, true));
            entities.EventBus.RaiseLocalEvent(panel, new AfterInteractEvent(user, panel, wall, at, true));
            Assert.That(entities.GetComponent<TransformComponent>(panel).Anchored, Is.True);
        });
        await server.WaitRunTicks(100);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<GizmoPanelComponent>(panel).Face?.Value, Is.EqualTo(expected));
            Assert.That(server.System<SharedAccessSystem>().TrySetTags(card, ["Research"]), Is.True);
        });
        await server.WaitRunTicks(100);
        await server.WaitAssertion(() =>
            Assert.That(entities.GetComponent<GizmoPanelComponent>(panel).Face?.Value, Is.EqualTo("denied")));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StationFeedsReadLiveSourcesAndCheckCredentials()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = map.GridCoords;
            var transforms = server.System<SharedTransformSystem>();
            var access = server.System<SharedAccessSystem>();
            var station = entities.SpawnAtPosition("StandardStationArena", at);
            entities.EnsureComponent<StationMemberComponent>(map.Grid.Owner).Station = station;
            entities.EnsureComponent<AlertLevelComponent>(station).CurrentLevel = "red";
            server.System<StationRecordsSystem>().AddRecordEntry(station, new GeneralStationRecord
                { JobPrototype = "Scientist", Name = "Private" });
            Assert.That(server.System<StationJobsSystem>().TrySetJobSlot(station, "Scientist", 3, createSlot: true), Is.True);

            EntityUid Source()
            {
                var id = entities.SpawnAtPosition(null, at);
                transforms.AnchorEntity(id);
                return id;
            }

            EntityUid user = default, device = default, card = default;
            void Reader(string part, string name, string program, bool wireless = false)
            {
                user = entities.SpawnAtPosition("MobHuman", at);
                card = entities.SpawnAtPosition("PassengerIDCard", at);
                Assert.That(server.System<InventorySystem>().TryEquip(user, card, "id", force: true), Is.True);
                Assert.That(access.TrySetTags(card, ["Engineering", "Security", "Research", "Command", "Atmospherics"]), Is.True);
                device = entities.SpawnAtPosition("GizmoCaseHandheld", at);
                var code = $"on press btn1 {program} end";
                var board = wireless
                    ? Board(entities, at, code, (part, name), ("Wireless", "wifi1"), ("Button", "btn1"))
                    : Board(entities, at, code, (part, name), ("Button", "btn1"));
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(device, "gizmo_board", board, user), Is.True);
                Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, device), Is.True);
            }

            void Link(EntityUid source) =>
                entities.EventBus.RaiseLocalEvent(device, new AfterInteractEvent(user, device, source, at, true));

            GizmoRuntimeComponent Press()
            {
                var runtime = entities.GetComponent<GizmoRuntimeComponent>(device);
                runtime.Cooldowns.Clear();
                entities.EventBus.RaiseLocalEvent(device, new UseInHandEvent(user));
                Assert.That(runtime.LastError, Is.Null.Or.Empty);
                return runtime;
            }

            Reader("ShiftClock", "shift1", "clocktext = read(shift1,\"time\") lefts = read(shift1,\"shuttle\")");
            var clock = Press().Vm.Variables;
            Assert.That(clock["clocktext"].Text, Does.Match(@"^\d\d:\d\d:\d\d$"));
            Assert.That(clock["lefts"].AsNumber(), Is.EqualTo(-1));

            Reader("SecurityFeed", "sec1", "threat = read(sec1,\"code\") doorstate = read(sec1,\"state\")");
            Assert.That(Press().Vm.Variables["threat"].Text, Is.EqualTo("red"));
            var door = Source();
            entities.EnsureComponent<DoorComponent>(door);
            Link(door);
            Assert.That(Press().Vm.Variables["doorstate"].Text, Is.EqualTo("closed"));

            Reader("PowerFeed", "grid1", "fault = read(grid1,\"overload\") watts = read(grid1,\"limit\") devices = read(grid1,\"apcs\")");
            var apc = entities.SpawnAtPosition("APCBasic", at);
            transforms.AnchorEntity(apc);
            var controller = entities.GetComponent<ApcComponent>(apc);
            controller.TripFlag = true;
            Link(apc);
            var power = Press().Vm.Variables;
            Assert.That(power["fault"].Truthy, Is.True);
            Assert.That(power["watts"].AsNumber(), Is.EqualTo(controller.MaxLoad));
            controller.TripFlag = false;
            Assert.That(Press().Vm.Variables["fault"].Truthy, Is.False);

            var console = entities.SpawnAtPosition("ComputerPowerMonitoring", at);
            transforms.AnchorEntity(console);
            entities.GetComponent<ApcPowerReceiverComponent>(console).Powered = true;
            Link(console);
            Assert.That(Press().Vm.Variables["devices"].AsNumber(), Is.GreaterThanOrEqualTo(1));

            Reader("AirFeed", "air1", "temp = read(air1,\"temperature\") oxy = read(air1,\"oxygen\")");
            var sensor = Source();
            var gas = new GasMixture(2500) { Temperature = 293.15f };
            gas.SetMoles(Gas.Oxygen, 21);
            gas.SetMoles(Gas.Nitrogen, 79);
            entities.EnsureComponent<AtmosMonitorComponent>(sensor).TileGas = gas;
            Link(sensor);
            var air = Press().Vm.Variables;
            Assert.That(air["temp"].AsNumber(), Is.EqualTo(20).Within(0.01));
            Assert.That(air["oxy"].AsNumber(), Is.EqualTo(21).Within(0.01));

            Reader("ScienceFeed", "sci1", "score = read(sci1,\"points\") info = read(sci1,\"status\")");
            var lab = Source();
            entities.EnsureComponent<ResearchServerComponent>(lab).Points = 456;
            Link(lab);
            Assert.That(Press().Vm.Variables["score"].AsNumber(), Is.EqualTo(456));
            transforms.SetCoordinates(user, new EntityCoordinates(map.Grid.Owner, 8.5f, 0.5f));
            Assert.That(Press().Vm.Variables["info"].Text, Is.EqualTo("range"));

            Reader("ScienceFeed", "sci1", "labmode = read(sci1,\"mode\") info = read(sci1,\"status\")", wireless: true);
            var main = entities.SpawnAtPosition("ResearchAndDevelopmentServer", at);
            transforms.AnchorEntity(main);
            var powerSupply = entities.GetComponent<ApcPowerReceiverComponent>(main);
            powerSupply.Powered = true;
            Link(main);
            Assert.That(Press().Vm.Variables["labmode"].Text, Is.EqualTo("data"));
            powerSupply.Powered = false;
            Assert.That(Press().Vm.Variables["info"].Text, Is.EqualTo("offline"));
            powerSupply.Powered = true;
            transforms.SetCoordinates(user, new EntityCoordinates(map.Grid.Owner, 8.5f, 0.5f));
            Assert.That(Press().Vm.Variables["info"].Text, Is.EqualTo("range"));
            var rack = entities.SpawnAtPosition("GizmoCaseServer", at);
            transforms.AnchorEntity(rack);
            var service = Board(entities, at, "on start alive = 1 end");
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(rack, "gizmo_board", service, user), Is.True);
            Assert.That(Press().Vm.Variables["labmode"].Text, Is.EqualTo("data"));
            transforms.Unanchor(rack);
            Assert.That(Press().Vm.Variables["info"].Text, Is.EqualTo("range"));

            Reader("CrewFeed", "crew1", """
                headcount = read(crew1,"total")
                freejobs = read(crew1,"vacant:Science")
                staffing = read(crew1,"fill:Science")
                info = read(crew1,"status")
                privatefield = read(crew1,"name")
                """);
            var manifest = Source();
            entities.EnsureComponent<CrewManifestViewerComponent>(manifest);
            Assert.That(access.TrySetTags(card, ["Research"]), Is.True);
            Link(manifest);
            Assert.That(Press().Vm.Variables["info"].Text, Is.EqualTo("unlinked"));
            Assert.That(access.TrySetTags(card, ["Command"]), Is.True);
            Link(manifest);
            var crew = Press().Vm.Variables;
            Assert.That(crew["headcount"].AsNumber(), Is.EqualTo(1));
            Assert.That(crew["freejobs"].AsNumber(), Is.EqualTo(3));
            Assert.That(crew["staffing"].AsNumber(), Is.EqualTo(25));
            Assert.That(crew["privatefield"].Truthy, Is.False);
            Assert.That(access.TrySetTags(card, ["Research"]), Is.True);
            crew = Press().Vm.Variables;
            Assert.That(crew["info"].Text, Is.EqualTo("denied"));
            Assert.That(crew["headcount"].AsNumber(), Is.Zero);
        });
        await pair.CleanReturnAsync();
    }
}
