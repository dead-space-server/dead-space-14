// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using Content.Server.Radio;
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
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Shared.Construction.Components;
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
using Content.Shared.Research.Prototypes;
using Content.Shared.Lock;
using Content.Shared.Inventory;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Storage;
using Content.Shared.Paper;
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
public sealed class GizmoAssemblyTest
{
    private static readonly ProtoId<JobPrototype> Technician = "TechEngineer";
    private static readonly ProtoId<JobPrototype> Scientist = "Scientist";
    private static readonly ProtoId<RoleLoadoutPrototype> TechnicianLoadout = "JobTechEngineer";
    private static readonly ProtoId<VendingMachineInventoryPrototype> Robotics = "RoboticsInventory";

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
                board.Stage = GizmoBoardStage.Etched;
                board.EtchQuality = 0.9f;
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
            Assert.That(State().Stored.Count, Is.EqualTo(5));
            Finish();
            Assert.That(first.Stage, Is.EqualTo(GizmoBoardStage.Soldered));
            Assert.That(State().Stored, Is.Empty);
            Assert.That(State().Solder, Is.EqualTo(5));
            Assert.That(parts.All(id => !entities.EntityExists(id)), Is.True);
            Assert.That(slots.TryEject(bench, "gizmo_board", null, out _), Is.True);
            var second = Insert();
            Finish();
            Assert.That(second.Stage, Is.EqualTo(GizmoBoardStage.Etched));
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
            var printer = Spawn("GizmoAdminTerminal");
            ui.OpenUi(printer, GizmoTemplateUiKey.Key, user);
            Assert.That(ui.IsUiOpen(printer, GizmoTemplateUiKey.Key, user), Is.False);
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
            entities.EventBus.RaiseEvent(EventSource.Local, new Content.Shared.GameTicking.RoundRestartCleanupEvent());
            user = entities.SpawnAtPosition("MobHuman", map.GridCoords);
            server.System<MindSystem>().ControlMob(player.UserId, user);
            Assert.That(player.AttachedEntity, Is.EqualTo(user));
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
    public async Task FullTemplateDirectoryLimitsLoadingAndRejectsNewSaves()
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
            Assert.That(state.Names.Count, Is.EqualTo(limit));
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTemplateSave("Extra") { Actor = user });
            Assert.That(data.DirectoryEntries(dir).Count(), Is.EqualTo(limit + 1));
            var before = entities.Count<GizmoBoardComponent>();
            entities.EventBus.RaiseLocalEvent(terminal, new GizmoTemplatePrint(state.Names.Keys.First()) { Actor = user });
            Assert.That(entities.Count<GizmoBoardComponent>(), Is.EqualTo(before + 1));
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

    [Test]
    public async Task MountedCaseWorksOnWallAndComesOff()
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
                var item = entities.SpawnAtPosition("GizmoCaseMounted", at);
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
                Assert.That(entities.GetComponent<GizmoRuntimeComponent>(item).Inputs["button1"], Is.EqualTo(1));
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
            ui.CloseUi(terminal, key, second);
            Assert.That(comp.Operator, Is.Null);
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

            // A second group crosses the same gate in one tick. Only one of them carries a weapon.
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
    public async Task RoboticsBookSet()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false });
        var server = pair.Server;
        var entities = server.EntMan;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var stock = prototypes.Index(Robotics).StartingInventory;
            Assert.That(stock["BoxGizmoBooks"], Is.EqualTo(1));
            var box = entities.SpawnEntity("BoxGizmoBooks", map.GridCoords);
            var books = entities.GetComponent<StorageComponent>(box).Container.ContainedEntities;
            Assert.That(books.Select(id => entities.GetComponent<MetaDataComponent>(id).EntityPrototype?.ID),
                Is.EquivalentTo(new[] { "BookGizmoCircuits", "BookGizmoLanguage", "BookGizmoReference", "BookGizmoViruses" }));
            var modules = prototypes.EnumeratePrototypes<GizmoPartPrototype>().ToArray();
            var parts = modules.ToDictionary(p => p.Prefix + "1", p => p.Role);
            var harmful = modules.ToDictionary(p => p.Prefix + "1", p => p.Harmful);
            var examples = 0;
            foreach (var book in books)
            {
                var paper = entities.GetComponent<PaperComponent>(book);
                Assert.That(paper.Content.Length, Is.InRange(1000, paper.ContentSize),
                    entities.GetComponent<MetaDataComponent>(book).EntityName);
                foreach (var section in paper.Content.Split("[mono]").Skip(1))
                {
                    Assert.That(section, Does.Contain("[/mono]"));
                    var code = section.Split("[/mono]")[0];
                    GizmoParser.Parse(code, parts, harmful, out var errors);
                    Assert.That(errors, Is.Empty, code);
                    Assert.That(GizmoSafety.Restricted(code), Is.False, code);
                    examples++;
                }
            }
            Assert.That(examples, Is.GreaterThanOrEqualTo(6));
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
        var machines = new[] { "GizmoPrinter", "GizmoTerminal", "GizmoEtchBath", "GizmoWorkbench" };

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
            Assert.That(stock["GizmoSolder"], Is.EqualTo(5));
            Assert.That(stock["GizmoSolderingIron"], Is.EqualTo(1));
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
    public async Task RobotServiceAndDiskBackupRequireBoot()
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
            Assert.That(data.ProgramSource, Is.EqualTo(source));
            b.Source = "";
            Command("restore");
            Assert.That(b.Source, Is.EqualTo(source));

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
            void Receive(string channel, string message)
            {
                var proto = server.ResolveDependency<IPrototypeManager>().Index<RadioChannelPrototype>(channel);
                var ev = new RadioReceiveEvent(message, user, proto, user, default, default, new());
                entities.EventBus.RaiseLocalEvent(device, ref ev);
            }
            Receive("Engineering", "blocked");
            Assert.That(runtime.Queued, Is.Zero);
            var key = entities.SpawnAtPosition("EncryptionKeyEngineering", map.GridCoords);
            var insert = new InteractUsingEvent(user, key, device, map.GridCoords);
            entities.EventBus.RaiseLocalEvent(device, insert);
            Assert.That(insert.Handled, Is.True);
            Assert.That(keys.KeyContainer.ContainedEntities, Does.Contain(key));
            Receive("Science", "wrong");
            Assert.That(runtime.Queued, Is.Zero);
            server.System<MetaDataSystem>().SetEntityName(user, new string('a', 199) + "🔧" + new string('b', 300));
            Receive("Engineering", "test");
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
            var engineering = server.ResolveDependency<IPrototypeManager>().Index<RadioChannelPrototype>("Engineering");
            var ev = new RadioReceiveEvent("revoked", user, engineering, user, default, default, new());
            entities.EventBus.RaiseLocalEvent(device, ref ev);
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
        await server.WaitRunTicks(100);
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

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EntitySpokeEvent>(ev =>
        {
            if (ev.Source != Robot || !TryComp<TTSComponent>(Robot, out var speech))
                return;
            LastVoice = speech.VoiceOverride;
            Whisper = ev.ObfuscatedMessage != null;
        });
    }
}
