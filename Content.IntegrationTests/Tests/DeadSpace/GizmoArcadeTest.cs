// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Server.DeadSpace.Gizmo;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Wall;
using Robust.Server.GameObjects;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test]
    public async Task ArcadeCartridgesReachWallAndClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        NetEntity net = default;
        var panel = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        var cartridges = new Dictionary<GizmoArcadeMap, string>
        {
            [GizmoArcadeMap.Hangar] = "GizmoGameCartridgeHangar",
            [GizmoArcadeMap.Castle] = "GizmoGameCartridgeCastle",
        };
        var saves = new List<GizmoArcadeFrame>();
        await server.WaitAssertion(() =>
        {
            var proto = server.ResolveDependency<IPrototypeManager>();
            var resources = server.ResolveDependency<IResourceManager>();
            var coords = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            user = ent.SpawnAtPosition("MobHuman", coords);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            panel = ent.SpawnAtPosition("GizmoWallPanel", coords);
            server.System<SharedTransformSystem>().AnchorEntity(panel);
            ent.EnsureComponent<WallMountComponent>(panel);
            net = ent.GetNetEntity(panel);
            foreach (var (level, id) in cartridges)
            {
                var cart = ent.SpawnAtPosition(id, coords);
                var source = ent.GetComponent<GizmoGameCartridgeComponent>(cart).Source;
                Assert.That(GizmoArcadeLevel.Identify(source), Is.EqualTo(level));
                GizmoParser.Parse(source, new Dictionary<string, GizmoPartRole>(),
                    new Dictionary<string, bool>(), out var errors, true);
                Assert.That(errors, Is.Empty);
                var game = new GizmoMatch(cart, source, proto, 6, resources);
                Assert.That(game.Failed, Is.False);
                var initial = game.Snapshot(1, 0).Arcade;
                Assert.That(initial, Is.Not.Null);
                saves.Add(initial);
                game.Seats[user] = 1;
                game.Seats[panel] = 0;
                game.Key(panel, "up", true, TimeSpan.Zero);
                game.Key(user, "bogus", true, TimeSpan.Zero);
                game.Advance();
                Assert.That(game.Snapshot(0, 0).Arcade, Is.SameAs(initial));
                game.Key(panel, "letters", true, TimeSpan.Zero);
                game.Advance();
                Assert.That(game.Snapshot(0, 0).Arcade.Letters, Is.False);
                game.Key(user, "letters", true, TimeSpan.Zero);
                game.Advance();
                game.Advance();
                Assert.That(game.Snapshot(0, 0).Arcade.Letters, Is.True);
                game.Key(user, "letters", false, TimeSpan.Zero);
                game.Key(user, "letters", true, TimeSpan.Zero);
                game.Advance();
                Assert.That(game.Snapshot(0, 0).Arcade.Letters, Is.False);
                game.Key(user, "letters", false, TimeSpan.Zero);
                game.Key(user, "up", true, TimeSpan.Zero);
                game.Key(user, "up", false, TimeSpan.Zero);
                game.Advance();
                var moved = game.Snapshot(1, 0).Arcade;
                Assert.That((moved.X, moved.Y), Is.Not.EqualTo((initial.X, initial.Y)));
                game.Key(user, "pause", true, TimeSpan.Zero);
                game.Advance();
                Assert.That(game.Snapshot(1, 0).Arcade.Status, Is.EqualTo(4));
                if (level != GizmoArcadeMap.Castle)
                    continue;
                Assert.That(server.System<ItemSlotsSystem>().TryInsert(panel, "gizmo_game", cart, user), Is.True);
                ent.EventBus.RaiseLocalEvent(panel, new ActivateInWorldEvent(user, panel, true));
            }
        });
        await pair.RunTicksSync(16);
        await client.WaitAssertion(() =>
        {
            var resources = client.ResolveDependency<IResourceManager>();
            var art = new GizmoArcadeArt(resources, client.ResolveDependency<GizmoStationSprites>());
            var wall = client.EntMan.GetComponent<GizmoPanelComponent>(client.EntMan.GetEntity(net)).Face;
            Assert.That(wall?.Arcade?.Map, Is.EqualTo(GizmoArcadeMap.Castle));
            foreach (var snapshot in saves)
            {
                foreach (var small in new[] { true, false })
                {
                    var renderer = new GizmoArcadeRenderer(snapshot.Map, art, resources, small);
                    var pixels = renderer.Render(snapshot);
                    Assert.That(pixels.Length, Is.EqualTo(small ? 96 * 54 : 320 * 180));
                    Assert.That(pixels.Distinct().Count(), Is.GreaterThan(15));
                    if (small)
                    {
                        var wallText = new Rgba32[192 * 108];
                        GizmoArcadeTexture.Letters(pixels, wallText);
                        Assert.That(wallText.Distinct().Count(), Is.GreaterThan(15));
                        continue;
                    }
                    var text = new Rgba32[672 * 378];
                    GizmoArcadeTexture.Letters(pixels, text);
                    Assert.That(text.Distinct().Count(), Is.GreaterThan(15));
                    var poses = new List<Rgba32[]>();
                    var weapons = snapshot.Map == GizmoArcadeMap.Castle ? new[] { 0, 1, 3 } : new[] { 0, 1, 2, 3, 4 };
                    foreach (var weapon in weapons)
                    {
                        var idle = snapshot with { Weapon = weapon, Effect = 0 };
                        var pose = renderer.Render(idle).ToArray();
                        foreach (var previous in poses)
                            Assert.That(pose.SequenceEqual(previous), Is.False);
                        poses.Add(pose);
                        var action = renderer.Render(idle with { Effect = 1 });
                        Assert.That(action.SequenceEqual(pose), Is.False);
                        Assert.That(renderer.Render(idle).SequenceEqual(pose), Is.True);
                    }
                }
            }
            var board = new GizmoGameBoard();
            Assert.That(board.Play("loadmap \"WL6\""), Is.Empty);
            Assert.That(board.Step("loadmap \"WL6\""), Is.EqualTo("tick"));
            Assert.That(board.Play("loadmap \"../WL6\""), Is.Not.Empty);
            Assert.That(board.Play("loadmap \"E1M1\"\non tick end"), Is.Not.Empty);
        });
        await server.WaitAssertion(() =>
            server.System<UserInterfaceSystem>().CloseUi(panel, GizmoPanelKey.Screen, user));
        await pair.RunTicksSync(12);
        await server.WaitAssertion(() => Assert.That(ent.GetComponent<GizmoPanelComponent>(panel).Face, Is.Null));
        await pair.CleanReturnAsync();
    }

    private static string FullProject()
    {
        var source = GizmoStudioExamples.Blackout;
        var rows = GizmoProject.MaxLines - 1 - source.Count(ch => ch == '\n');
        var extra = GizmoProject.MaxSource - source.Length;
        var pad = "\n" + new string(' ', extra / rows - 1);
        return source + string.Concat(Enumerable.Repeat(pad + " ", extra % rows)) +
            string.Concat(Enumerable.Repeat(pad, rows - extra % rows));
    }

    [Test]
    public async Task GizmoLargeProjectsAndPortraitAccess()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        var large = FullProject();
        await server.WaitAssertion(() =>
        {
            var coords = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var user = ent.SpawnAtPosition("MobHuman", coords);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            var rack = server.System<ItemSlotsSystem>();
            var emptyCart = ent.SpawnAtPosition("GizmoGameCartridge", coords);
            ent.GetComponent<GizmoGameCartridgeComponent>(emptyCart).Source = large;
            var ui = server.System<UserInterfaceSystem>();
            var regular = ent.SpawnAtPosition("GizmoTerminal", coords);
            var slot = ent.GetComponent<GizmoTerminalComponent>(regular).GameSlot;
            var key = GizmoTerminalUiKey.Key;
            ui.OpenUi(regular, key, user);
            Assert.That(rack.TryInsert(regular, slot, emptyCart, null), Is.True);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(regular, key, out var shown), Is.True);
            Assert.That(shown.GameSource, Is.EqualTo(large));
            Assert.That(rack.TryEject(regular, slot, null, out _), Is.True);
            var otherCart = ent.SpawnAtPosition("GizmoGameCartridge", coords);
            var otherGame = ent.GetComponent<GizmoGameCartridgeComponent>(otherCart);
            Assert.That(rack.TryInsert(regular, slot, otherCart, null), Is.True);
            void Flash(string value) =>
                ent.EventBus.RaiseLocalEvent(regular, new GizmoTerminalWriteGameMessage(value) { Actor = user });
            Flash(large + " ");
            Assert.That(otherGame.Source, Is.Empty);
            Flash(large);
            Assert.That(otherGame.Source, Is.EqualTo(large));
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(regular, key, out shown), Is.True);
            Assert.That(shown.GameSource, Is.EqualTo(large));
            Assert.That(rack.TryEject(regular, slot, null, out _), Is.True);
            otherGame.Source = large + " ";
            Assert.That(rack.TryInsert(regular, slot, otherCart, null), Is.True);
            Assert.That(ui.TryGetUiState<GizmoTerminalBoundUserInterfaceState>(regular, key, out shown), Is.True);
            Assert.That(shown.GameSource, Is.Empty);
            Assert.That(rack.TryEject(regular, slot, null, out _), Is.True);

            const string cast = "cast_abcdef012345abcdef012345";
            const string portraitGame = "on start\nsprite doc 70 60 " + cast + "\nend";
            var system = server.System<GizmoTerminalSystem>();
            var visitor = pair.Player.UserId;
            var creator = new Robust.Shared.Network.NetUserId(Guid.NewGuid());
            var outfit = system.TakeCostume(user);
            Assert.That(outfit, Is.Not.Null);
            var outfits = new Dictionary<string, string> { [cast] = System.Text.Json.JsonSerializer.Serialize(outfit) };
            system.RestoreCostumes(creator, portraitGame, outfits);
            Assert.That(system.Costumes(creator, portraitGame).Keys, Is.EquivalentTo(new[] { cast }));
            Assert.That(system.CanViewPortrait(user, visitor, cast), Is.False);
            Assert.That(system.Costumes(visitor, portraitGame), Is.Empty);
            var withPortrait = ent.SpawnAtPosition("GizmoGameCartridge", coords);
            var program = ent.GetComponent<GizmoGameCartridgeComponent>(withPortrait);
            Assert.That(rack.TryInsert(regular, slot, withPortrait, null), Is.True);
            Flash(portraitGame);
            Assert.That(program.Source, Is.EqualTo(portraitGame));
            Assert.That(program.Portraits, Is.Empty);
            Assert.That(system.CanViewPortrait(user, visitor, cast), Is.False);
            program.Portraits.Add(cast);
            Assert.That(system.CanViewPortrait(user, visitor, cast), Is.True);
            Assert.That(system.Costumes(visitor, portraitGame), Is.Empty);
            Assert.That(rack.TryEject(regular, slot, null, out _), Is.True);
            Assert.That(system.CanViewPortrait(user, visitor, cast), Is.False);
            system.RestoreCostumes(visitor, GizmoStudioExamples.Snake, outfits);
            Assert.That(system.CanViewPortrait(user, visitor, cast), Is.False);
            system.RestoreCostumes(visitor, portraitGame, outfits);
            Assert.That(system.CanViewPortrait(user, visitor, cast), Is.True);
            var fresh = ent.SpawnAtPosition("GizmoGameCartridge", coords);
            Assert.That(rack.TryInsert(regular, slot, fresh, null), Is.True);
            Flash(portraitGame);
            var savedGame = ent.GetComponent<GizmoGameCartridgeComponent>(fresh);
            Assert.That(savedGame.Portraits, Is.EquivalentTo(new[] { cast }));
            Flash("on start end");
            Assert.That(savedGame.Portraits, Is.Empty);
            ui.CloseUi(regular, key, user);
        });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GizmoTerminalWindow();
            var written = "";
            window.OnWriteGame += value => written = value;
            bool Load(string kind, string source) => window.LoadHubFile(new GizmoHubResult("take")
            {
                Item = new(kind, "large", 1, source.Length), Text = source,
            });
            foreach (var kind in new[] { "game", "map" })
            {
                Assert.That(Load(kind, large), Is.True);
                Assert.That(Load(kind, large + " "), Is.False);
                Assert.That(Load("code", large), Is.False);
                written = "";
                window.OnEditor("flashcart");
                Assert.That(written, Is.EqualTo(large));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ArcadeEditableMaps()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        NetEntity net = default;
        var wall = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        var text = GizmoStudioExamples.Sample + "\n:next\n" + GizmoStudioExamples.Platforms;
        await server.WaitAssertion(() =>
        {
            var proto = server.ResolveDependency<IPrototypeManager>();
            var resources = server.ResolveDependency<IResourceManager>();
            var coords = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            user = ent.SpawnAtPosition("MobHuman", coords);
            server.PlayerMan.SetAttachedEntity(pair.Player, user);
            wall = ent.SpawnAtPosition("GizmoWallPanel", coords);
            server.System<SharedTransformSystem>().AnchorEntity(wall);
            ent.EnsureComponent<WallMountComponent>(wall);
            net = ent.GetNetEntity(wall);
            var cart = ent.SpawnAtPosition("GizmoGameCartridgeHangar", coords);
            foreach (var kind in new[] { GizmoArcadeMap.Hangar, GizmoArcadeMap.Castle })
            {
                var source = GizmoArcadeLevel.Template(kind, resources);
                GizmoParser.Parse(source, new Dictionary<string, GizmoPartRole>(),
                    new Dictionary<string, bool>(), out var errors, true);
                Assert.That(errors, Is.Empty);
                var level = GizmoArcadeLevel.Compile(source, resources);
                var doom = kind == GizmoArcadeMap.Hangar;
                Assert.That(level.Map, Is.EqualTo(kind));
                Assert.That(level.Edges.Length, Is.EqualTo(doom ? 475 : 812));
                Assert.That(level.Sectors.Length, Is.EqualTo(doom ? 85 : 28));
                Assert.That(level.Props.Length, Is.EqualTo(doom ? 91 : 133));
                Assert.That(level.Secrets, Is.EqualTo(doom ? 3 : 5));
                Assert.That(level.High.Y, Is.EqualTo(level.Edges.Max(e => e.High.Y)));
                Assert.That(level.Low.Y, Is.EqualTo(level.Edges.Min(e => e.Low.Y)));
                Assert.That(level.Enemies, Is.EqualTo(doom ? 6 : 11));
                Assert.That((level.Start.X, level.Start.Y), Is.EqualTo(doom ? (1056f, -3616f) : (1888f, -3680f)));
                var match = new GizmoMatch(cart, source, proto, 4, resources);
                Assert.That(match.Failed, Is.False);
                Assert.That(match.Snapshot(1, 0).Arcade.Revision, Is.EqualTo(4));
            }
            var mod = GizmoArcadeLevel.Template(GizmoArcadeMap.Hangar, resources)
                .Replace(":objects", "paint BROWN1 TEKWALL1\n:objects\nimp 1056 -3456 80");
            var changed = GizmoArcadeLevel.Compile(mod, resources);
            Assert.That(changed.Enemies, Is.EqualTo(7));
            Assert.That(changed.Props[0].Health, Is.EqualTo(80));
            Assert.That(changed.Edges.Any(e => e.Front.Middle == "BROWN1"), Is.False);
            foreach (var bad in new[]
            {
                ":map\n###\n#P.\n#X#",
                ":map\n###\n#P#\n###",
                ":map\n####\n#PPX\n####",
                ":map\n#####\n#P##X\n#####",
                ":map\n######\n#PDD.X\n######",
                ":map\n#####\n#P?.X\n#####",
                ":map\n###\n#PX\n####",
                ":design\nbase ../hangar\n:objects\nstart 0 0 0",
                ":design\nbase E1M1\n:objects\nstart 999 500 0",
                ":design\nbase E1M1\n:objects\nstart 1056 -3616 90\nimp 0 0 65536",
                GizmoArcadeLevel.Example.Replace("STARTAN3", "../../texture"),
                GizmoArcadeLevel.Example.Replace("imp 60", "imp -1"),
                GizmoArcadeLevel.Example.Replace("imp 60", "imp 9999999999999999999999"),
                ":map\n" + new string('#', 65),
                ":map\n" + new string('#', 8000),
                ":map\n" + new string('#', 28) + "\n#P" + new string('E', 25) + "X\n" + new string('#', 28),
            })
            {
                GizmoParser.Parse(bad, new Dictionary<string, GizmoPartRole>(), new Dictionary<string, bool>(), out var errors, true);
                Assert.That(errors, Is.Not.Empty, bad);
                Assert.That(new GizmoMatch(cart, bad, proto, 2, resources).Failed, Is.True);
            }

            var corridor = GizmoArcadeLevel.Compile(":design\ntile P spawn east\n:map\n#######\n#PD...X\n#######");
            VerifySpritePrograms(proto, resources);
            VerifyStudio();
            VerifyGameUi(user, proto, resources);
            VerifyWorkshopGames(user, proto, resources);
            var wearer = ent.SpawnAtPosition("MobHuman", coords);
            var uniform = ent.SpawnAtPosition("ClothingUniformJumpsuitMedicalDoctor", coords);
            var inv = server.System<Content.Shared.Inventory.InventorySystem>();
            Assert.That(inv.TryEquip(wearer, uniform, "jumpsuit", force: true), Is.True);
            var idCard = ent.SpawnAtPosition("PassengerIDCard", coords);
            Assert.That(inv.TryEquip(wearer, idCard, "id", force: true), Is.True);
            var crewStation = ent.SpawnAtPosition("StandardStationArena", coords);
            ent.EnsureComponent<Content.Shared.Station.Components.StationMemberComponent>(map.Grid.Owner).Station = crewStation;
            var recordKey = server.System<Content.Server.StationRecords.Systems.StationRecordsSystem>().AddRecordEntry(
                crewStation, new Content.Shared.StationRecords.GeneralStationRecord
                {
                    Name = ent.GetComponent<MetaDataComponent>(wearer).EntityName,
                    JobPrototype = "MedicalDoctor",
                });
            ent.EnsureComponent<Content.Shared.StationRecords.StationRecordKeyStorageComponent>(idCard).Key = recordKey;
            Assert.That(server.System<Content.Server.CrewManifest.CrewManifestSystem>().TryGetRecordCharacter(
                recordKey, out var fromManifest), Is.True);
            Assert.That(fromManifest, Is.EqualTo(wearer));
            var costume = server.System<GizmoTerminalSystem>().TakeCostume(fromManifest)!;
            Assert.That(costume.Clothes.Keys, Is.EquivalentTo(new[] { "jumpsuit" }));
            ent.DeleteEntity(uniform);
            var bytes = System.Text.Json.JsonSerializer.Serialize(costume);
            var copy = System.Text.Json.JsonSerializer.Deserialize<GizmoTerminalSystem.Costume>(bytes)!.ToDoll();
            Assert.That(copy.Humanoid, Is.Not.Null);
            Assert.That(copy.Equipment.Single().Prototype.Id, Is.EqualTo("ClothingUniformJumpsuitMedicalDoctor"));
            Assert.That(GizmoSpriteCatalog.Find("cast_abcdef012345abcdef012345")?.Crew, Is.EqualTo(8));
            Assert.That(GizmoSpriteCatalog.Find("cast_../def012345abcdef012345"), Is.Null);
            Assert.That(new GizmoMatch(user, "on start\nsprite doc 70 60 cast_abcdef012345abcdef012345\nend",
                proto, 7, resources).Snapshot(1, 0).Figures.Single().Image, Is.EqualTo("cast_abcdef012345abcdef012345"));
            var data = resources.UserData;
            var slot0 = new ResPath($"/gizmo/studio/{pair.Player.UserId}_0.json");
            var slot1 = new ResPath($"/gizmo/studio/{pair.Player.UserId}_1.json");
            var studio = ent.SpawnAtPosition("GizmoArcadeTerminal", coords);
            var device = ent.GetComponent<GizmoTerminalComponent>(studio);
            Assert.That(device.ArcadeOnly, Is.True);
            server.System<UserInterfaceSystem>().OpenUi(studio, GizmoTerminalUiKey.Key, user);
            var emptyCart = ent.SpawnAtPosition("GizmoGameCartridge", coords);
            var cartComp = ent.GetComponent<GizmoGameCartridgeComponent>(emptyCart);
            var rack = server.System<ItemSlotsSystem>();
            Assert.That(rack.TryInsert(studio, device.GameSlot, emptyCart, null), Is.True);
            var epoch = device.CartridgeEpoch;
            void Write(string code, int expected, bool replace = false) =>
                ent.EventBus.RaiseLocalEvent(studio, new GizmoTerminalWriteGameMessage(code)
                {
                    CartridgeEpoch = expected,
                    Overwrite = replace,
                    Actor = user,
                });
            Write(GizmoStudioExamples.Snake, epoch - 1);
            Assert.That(cartComp.Source, Is.Empty);
            Write(new string('f', GizmoProject.MaxSource + 1), epoch);
            Assert.That(cartComp.Source, Is.Empty);
            var large = FullProject();
            Assert.That(large.Length, Is.EqualTo(GizmoProject.MaxSource));
            Assert.That(large.Count(ch => ch == '\n') + 1, Is.EqualTo(GizmoProject.MaxLines));
            Assert.That(large.Length, Is.GreaterThan(GizmoTerminalComponent.BoardLimit));
            Assert.That(GizmoProject.Check(large, proto), Is.Empty);
            Write(large, epoch);
            Assert.That(cartComp.Source, Is.EqualTo(large));
            Write(GizmoStudioExamples.Snake, device.CartridgeEpoch);
            Assert.That(cartComp.Source, Is.EqualTo(large));
            Assert.That(data.Exists(slot0) || data.Exists(slot1), Is.False);
            Assert.That(rack.TryEject(studio, device.GameSlot, null, out _), Is.True);
            server.System<UserInterfaceSystem>().CloseUi(studio, GizmoTerminalUiKey.Key, user);
            Assert.That(GizmoTerminalSystem.ValidProject("game", large), Is.True);
            Assert.That(GizmoTerminalSystem.ValidProject("game", new string('a', GizmoProject.MaxSource + 1)), Is.False);
            VerifyPlatformer(proto);
            VerifyProgrammableLevel(proto);
            var play = new GizmoArcadeGame(corridor);
            var keys = new HashSet<string> { "up", "use" };
            for (var t = 0; t < 35 && !play.Ended; t++)
                play.Advance(keys);
            Assert.That(play.Snapshot().Doors, Is.EqualTo(1));
            Assert.That(play.Won, Is.True);
            var terminal = ent.SpawnAtPosition("GizmoTerminal", coords);
            var slots = server.System<ItemSlotsSystem>();
            var slot = ent.GetComponent<GizmoTerminalComponent>(terminal).GameSlot;
            server.System<UserInterfaceSystem>().OpenUi(terminal, GizmoTerminalUiKey.Key, user);
            Assert.That(slots.TryInsert(terminal, slot, cart, null), Is.True);
            ent.EventBus.RaiseLocalEvent(terminal, new GizmoTerminalWriteGameMessage(text) { Actor = user });
            Assert.That(ent.GetComponent<GizmoGameCartridgeComponent>(cart).Source, Is.EqualTo(text));
            Assert.That(slots.TryEject(terminal, slot, null, out _), Is.True);
            server.System<UserInterfaceSystem>().CloseUi(terminal, GizmoTerminalUiKey.Key, user);
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(wall, "gizmo_game", cart, user), Is.True);
            ent.EventBus.RaiseLocalEvent(wall, new ActivateInWorldEvent(user, wall, true));
        });
        await pair.RunTicksSync(16);
        await client.WaitAssertion(() =>
        {
            using var window = new GizmoTerminalWindow();
            window.OnEditor("sprites fox");
            window.OnEditor("sprites ../");
            window.OnEditor("geo 40");
            var written = "";
            window.OnWriteGame += value => written = value;
            foreach (var name in new[] { "E1M1", "WL6", "" })
            {
                window.OnEditor(("map! " + name).Trim());
                window.OnEditor("make game");
                window.OnEditor("flashcart");
                var expected = name == "" ? GizmoArcadeLevel.Example : GizmoArcadeLevel.Template(
                    name == "WL6" ? GizmoArcadeMap.Castle : GizmoArcadeMap.Hangar, client.ResolveDependency<IResourceManager>());
                Assert.That(written, Is.EqualTo(expected));
            }
            Assert.That(string.Join(" ", GizmoPartHelp.Describe("rooms", [], client.ResolveDependency<IPrototypeManager>())),
                Does.Contain("room normal"));
            window.OnEditor("map WL6");
            window.OnEditor("flashcart");
            Assert.That(written, Is.EqualTo(GizmoArcadeLevel.Example));
            Assert.That(string.Join(" ", GizmoPartHelp.Describe("map", [], client.ResolveDependency<IPrototypeManager>())),
                Does.Contain(":map WL6"));
            window.OnEditor("hud");
            window.OnEditor("flashcart");
            Assert.That(written, Does.Contain(":hud"));
            window.OnEditor("sudoku!");
            window.OnEditor("flashcart");
            Assert.That(written, Is.EqualTo(GizmoStudioExamples.Sudoku));
            window.OnEditor("snake!");
            window.OnEditor("flashcart");
            Assert.That(written, Is.EqualTo(GizmoStudioExamples.Snake));
            Assert.That(string.Join(" ", GizmoPartHelp.Describe("hud", [], client.ResolveDependency<IPrototypeManager>())),
                Does.Contain(":crew"));
            var panel = client.EntMan.GetEntity(net);
            var frame = client.EntMan.GetComponent<GizmoPanelComponent>(panel).Face.Arcade;
            var source = client.EntMan.GetComponent<GizmoMapSourceComponent>(panel);
            Assert.That(source.Source, Is.EqualTo(text));
            Assert.That(source.Revision, Is.EqualTo(frame.Revision));
            Assert.That(source.Revision, Is.Not.Zero);
            var board = new GizmoGameBoard();
            Assert.That(board.Play(text), Is.Empty);
            Assert.That(board.Step(text), Is.EqualTo("tick"));
            Assert.That(board.Play(":map\n#"), Is.Not.Empty);
            const string fruit = """
                on start
                  sprite pet 60 80 fox
                  sprite prize 112 72 "Objects/Specific/Hydroponics/apple.rsi#produce"
                end

                on tick
                  if held left then
                    move pet -3 0
                  end
                  if held right then
                    move pet 3 0
                  end
                  if held up then
                    move pet 0 (-3)
                  end
                  if held down then
                    move pet 0 3
                  end
                  if hit(pet, prize) then
                    score 1
                    beep
                    place prize rand(8, 136) rand(8, 136)
                  end
                  if score > 4 then
                    win
                  end
                end
                """;
            Assert.That(board.Play(fruit), Is.Empty);
            Assert.That(board.Step(fruit), Is.EqualTo("tick"));
            const string platform = """
                :design
                theme doom
                tile P spawn east
                tile T decor plant 36
                tile R enemy guard 22 48
                tile G decor cleanbot 28
                tile C decor crate 28
                skin guard fox
                skin medkit apple
                :map
                ###########
                #..T..G...#
                #P...R..D.X
                #..C..+...#
                ###########
                """;
            Assert.That(board.Play(platform), Is.Empty);
            Assert.That(board.Step(platform), Is.EqualTo("tick"));
            var art = new GizmoArcadeArt(client.ResolveDependency<IResourceManager>(), client.ResolveDependency<GizmoStationSprites>());
            VerifyCameraAndCatalog(art);
            VerifyTopEditor(art);
            VerifyMapEditor(art);
            var platforms = GizmoArcadeLevel.Compile(GizmoStudioExamples.Platforms);
            var burst = new GizmoArcadeGame(platforms);
            burst.Advance(new HashSet<string> { "act" });
            foreach (var small in new[] { false, true })
            {
                var scene = new GizmoArcadeRenderer(platforms, art, small);
                var playfield = scene.Render(burst.Snapshot()).ToArray();
                Assert.That(playfield.Distinct().Count(), Is.GreaterThan(30));
                Assert.That(playfield.SequenceEqual(scene.Render(burst.Snapshot() with { Bursts = null })), Is.False);
            }
            Assert.That(GizmoMapDraft.TryRead(GizmoStudioExamples.Blackout, out var blackout), Is.True);
            Assert.That(blackout.Layer[28], Is.EqualTo("cell"));
            Assert.That(blackout.Lamps[28], Is.EqualTo("backup"));
            blackout.Rule("put sentry 10 3 guard crew_security", "sentry");
            Assert.That(GizmoArcadeLevel.Compile(blackout.Source).Enemies, Is.EqualTo(1));
            var puzzle = GizmoArcadeLevel.Compile(GizmoStudioExamples.Blackout);
            var view = new GizmoArcadeGame(puzzle).Snapshot();
            var lampRenderer = new GizmoArcadeRenderer(puzzle, art);
            var lit = lampRenderer.Render(view).ToArray();
            Assert.That(lit.SequenceEqual(lampRenderer.Render(view with { Scenario = view.Scenario with { Lamps = null } })), Is.False);
            var rooms = GizmoArcadeLevel.Compile(GizmoArcadeLevel.RoomExample);
            Assert.That(rooms.Props.Single(p => p.Art == "crew_doctor").Height, Is.EqualTo(54));
            using var workshop = new GizmoWorkshop();
            workshop.Begin(GizmoStudioExamples.Blackout, "blackout");
            workshop.SelectSection(1);
            Assert.That(workshop.ReplaceSection("lamp sun 2 3 120 90 mint"), Does.Contain(":rules\nlamp sun 2 3 120 90 mint\n:script"));
            workshop.SelectSection(0);
            var edited = workshop.ReplaceSection("on start\n  score 15\nend");
            Assert.That(edited, Does.Contain("enemy sentry"));
            Assert.That(edited, Does.Not.Contain("on think"));
            Assert.That(GizmoArcadeLevel.Compile(edited).Scenario.Lamps.Count, Is.EqualTo(3));
            foreach (var sample in new[] { GizmoStudioExamples.Platforms, GizmoArcadeLevel.RoomExample, text,
                         GizmoStudioExamples.Snake, GizmoStudioExamples.Sudoku, GizmoWorkshop.Counter, GizmoStudioExamples.Blackout,
                         GizmoStudioExamples.Factory, GizmoStudioExamples.TopBlank,
                         GizmoGameDocument.Example, GizmoStudioExamples.Sample,
                         GizmoStudioExamples.Rescue, GizmoStudioExamples.Picnic, GizmoStudioExamples.Pairs,
                         GizmoMapDraft.Blank(24, 10, "side") })
            {
                for (var page = 0; page < 3; page++)
                {
                    workshop.Begin(sample, "lab", page);
                    Assert.That(workshop.Source, Is.EqualTo(sample.Replace("\r\n", "\n")));
                }
                Assert.That(GizmoProject.Check(workshop.Source, client.ResolveDependency<IPrototypeManager>()), Is.Empty, sample);
            }
            VerifySectorEditor(art, client.ResolveDependency<IResourceManager>());
            Assert.That(new GizmoVimBuffer().Load(text), Is.True);
            Assert.That(string.Join(" ", GizmoPartHelp.Describe("rules", [], client.ResolveDependency<IPrototypeManager>())),
                Does.Contain(":mapedit"));
            Assert.That(frame.Scenario?.Readings, Does.Contain("ACCESS"));
            var renderer = new GizmoArcadeRenderer(GizmoArcadeLevel.Compile(source.Source), art);
            Assert.That(renderer.Render(frame).Distinct().Count(), Is.GreaterThan(15));
        });
        await server.WaitAssertion(() => server.System<UserInterfaceSystem>().CloseUi(wall, GizmoPanelKey.Screen, user));
        await pair.RunTicksSync(12);
        await server.WaitAssertion(() => Assert.That(ent.HasComponent<GizmoMapSourceComponent>(wall), Is.False));
        await pair.CleanReturnAsync();
    }

    private static void VerifySpritePrograms(IPrototypeManager prototypes, IResourceManager resources)
    {
        var ids = GizmoGamePictures.Collect(prototypes);
        var parts = new Dictionary<string, GizmoPartRole>();
        var harm = new Dictionary<string, bool>();
        Assert.That(GizmoSpriteCatalog.All.Count, Is.GreaterThan(100));
        Assert.That(GizmoSpriteCatalog.Search("fox", 0)?.Id, Is.EqualTo("fox"));
        Assert.That(GizmoSpriteCatalog.Search("..", 0), Is.Null);
        Assert.That(GizmoSpriteCatalog.Search("fox", int.MaxValue), Is.Null);
        foreach (var key in new[] { "fox", "\"Mobs/Animals/fox.rsi#fox\"" })
        {
            GizmoParser.Parse("on start\n sprite pet 60 80 " + key + "\nend", parts, harm, out var errors, true, ids);
            Assert.That(errors, Is.Empty, key);
        }
        foreach (var bad in new[]
        {
            "../fox", "Mobs/Animals/../Animals/fox.rsi#fox", "/Textures/Mobs/Animals/fox.rsi#fox",
            "C:\\folder\\fox", "https://example.invalid/fox", "Mobs/Animals/fox.rsi#fox_dead",
            "Mobs/Animals/fox.rsi#fox/../", "_DeadSpace/Gizmo/first_person.rsi#knife", "hangar.txt",
        })
        {
            Assert.That(GizmoSpriteCatalog.Find(bad), Is.Null);
            GizmoParser.Parse("on start\n sprite pet 60 80 \"" + bad + "\"\nend", parts, harm, out var errors, true, ids);
            Assert.That(errors, Is.Not.Empty, bad);
            GizmoParser.Parse(":design\nskin guard " + bad + "\n:map\n####\n#P.X\n####", parts, harm, out errors, true);
            Assert.That(errors, Is.Not.Empty, bad);
        }
        var original = GizmoArcadeLevel.Template(GizmoArcadeMap.Hangar, resources);
        var source = original.Replace(":objects",
            "sector 40 0 96 200\nvertex 1088 -3680 1096 -3680\nskin guard fox\n:objects\ndecor 1056 -3540 plant");
        var level = GizmoArcadeLevel.Compile(source, resources);
        Assert.That(level.Sectors[40].Ceiling, Is.EqualTo(96));
        Assert.That(level.Sectors[40].Light, Is.EqualTo(200));
        Assert.That(level.Edges[0].Start.X, Is.EqualTo(1096));
        Assert.That(level.Props.Any(p => p.Kind == "enemy" && p.Art == "fox"), Is.True);
        Assert.That(level.Props.Any(p => p.Kind == "decor" && p.Art == "plant"), Is.True);
        foreach (var bad in new[]
        {
            "sector 40 60 24 200", "sector 59 0 64 200", "sector 4 0 64 200",
            "vertex 1088 -3680 1024 -3680", "vertex 1088 -3680 9999 123", "vertex 121 131 141 151",
        })
        {
            GizmoParser.Parse(original.Replace(":objects", bad + "\n:objects"), parts, harm, out var errors, true);
            Assert.That(errors, Is.Not.Empty, bad);
        }
        foreach (var height in new[] { -64, 0, 64 })
        {
            var arena = GizmoArcadeLevel.Compile($":design\ntile P spawn east\ntile E enemy guard 1 {height}\n:map\n#######\n#P..E.X\n#.....#\n#######");
            var game = new GizmoArcadeGame(arena);
            game.Advance(new HashSet<string> { "act" });
            Assert.That(game.Snapshot().Kills, Is.EqualTo(1), $"floor {height}");
        }
        foreach (var obstruction in new[] { "#", "D" })
        {
            var arena = GizmoArcadeLevel.Compile(":design\ntile P spawn east\ntile E enemy guard 1 48\n:map\n#######\n#P" +
                obstruction + ".E.X\n#.....#\n#######");
            var game = new GizmoArcadeGame(arena);
            game.Advance(new HashSet<string> { "act" });
            Assert.That(game.Snapshot().Kills, Is.Zero);
            if (obstruction == "D")
            {
                for (var i = 0; i < 4; i++)
                    game.Advance(new HashSet<string> { "use", "act" });
                Assert.That(game.Snapshot().Kills, Is.EqualTo(1));
            }
        }
    }

    private static void VerifyCameraAndCatalog(GizmoArcadeArt art)
    {
        const string room = ":design\ntile P spawn east\n:map\n########\n#P.....X\n#......#\n########";
        var level = GizmoArcadeLevel.Compile(room);
        var game = new GizmoArcadeGame(level);
        var renderer = new GizmoArcadeRenderer(level, art);
        var withKit = GizmoArcadeLevel.Compile(room.Replace(":map", "tile T item medkit\n:map").Replace("#P.....X", "#P..T..X"));
        var props = new GizmoArcadeRenderer(withKit, art);
        var kit = new GizmoArcadeGame(withKit).Snapshot();
        int Footprint(float distance)
        {
            var pose = kit with { X = 288 - distance, Y = -110, Angle = 0 };
            var imageWithKit = props.Render(pose);
            var background = renderer.Render(pose);
            var count = 0;
            for (var i = 0; i < background.Length; i++)
            {
                if (!imageWithKit[i].Equals(background[i]))
                    count++;
            }
            return count;
        }
        var far = Footprint(150);
        var middle = Footprint(88);
        Assert.That(far, Is.Positive);
        Assert.That(middle, Is.GreaterThan(far));
        Assert.That(Footprint(48), Is.GreaterThan(middle));

        var strafe = new HashSet<string> { "run", "sl", "up" };
        for (var i = 0; i < 32; i++)
        {
            game.Advance(strafe);
            var pos = game.Snapshot();
            Assert.That(pos.X, Is.InRange(76f, 436f));
            Assert.That(pos.Y, Is.InRange(-180f, -76f));
        }
        var frame = game.Snapshot();
        var missing = new Rgba32(12, 14, 18, 255);
        foreach (var x in new[] { 95f, 131f, 348f, frame.X })
        for (var i = 0; i < 72; i++)
        {
            var view = renderer.Render(frame with { X = x, Y = -77, Angle = i * MathF.PI / 36 });
            Assert.That(Array.IndexOf(view, missing), Is.EqualTo(-1), $"gap at {x} angle {i * 5}");
        }
        var corridor = GizmoArcadeLevel.Compile(":design\ntile P spawn east\n:map\n#######\n#P.D..X\n#######");
        var gate = new GizmoArcadeRenderer(corridor, art);
        var facing = new GizmoArcadeGame(corridor).Snapshot();
        var image = gate.Render(facing);
        var header = image[20 * 320 + 145];
        Assert.That(header.G - header.B, Is.LessThan(40), "Wall panel above a single-tile airlock");
        var green = image[80 * 320 + 145];
        var grey = image[80 * 320 + 190];
        Assert.That(green.G - green.B, Is.GreaterThan(40));
        Assert.That(Math.Abs(grey.G - grey.B), Is.LessThan(15));
        Assert.That(gate.Render(facing with { Doors = 1u })[80 * 320 + 145], Is.Not.EqualTo(green));

        foreach (var sprite in GizmoSpriteCatalog.All)
        {
            var text = $":design\ntile P spawn east\ntile T decor {sprite.Id} 32\n:map\n#####\n#P.TX\n#####";
            var map = GizmoArcadeLevel.Compile(text);
            var view = new GizmoArcadeRenderer(map, art, true).Render(new GizmoArcadeGame(map).Snapshot());
            Assert.That(view.Length, Is.EqualTo(96 * 54), sprite.Id);
        }
    }

    private static void VerifyWorkshopGames(EntityUid user, IPrototypeManager proto, IResourceManager resources)
    {
        VerifyCampaign(user, proto, resources);
        VerifyTopGames(user, proto, resources);
        VerifySquad(user, proto, resources);
        foreach (var source in new[] { GizmoStudioExamples.Rescue, GizmoStudioExamples.Picnic, GizmoStudioExamples.Pairs })
            Assert.That(GizmoProject.Check(source, proto), Is.Empty, source);

        var rescue = new GizmoArcadeGame(GizmoArcadeLevel.Compile(GizmoStudioExamples.Rescue));
        void Walk(int ticks, string input)
        {
            for (var i = 0; i < ticks; i++)
                rescue.Advance(new HashSet<string> { input });
        }
        Walk(8, "up");
        Walk(4, "sr");
        Walk(1, "use");
        Assert.That(rescue.Snapshot().Doors, Is.Zero);
        Walk(8, "sl");
        Assert.That(rescue.Snapshot().Scenario.Bag, Does.Contain("kit"));
        Walk(8, "sr");
        Walk(1, "use");
        Assert.That(rescue.Snapshot().Doors, Is.EqualTo(1));
        Assert.That(rescue.Snapshot().Scenario.Bag, Is.Empty);
        Walk(4, "sl");
        Walk(23, "up");
        Walk(1, "use");
        Assert.That(rescue.Won, Is.True, rescue.Inspect());
        Assert.That(rescue.Score, Is.EqualTo(100));

        var picnic = new GizmoArcadeGame(GizmoArcadeLevel.Compile(GizmoStudioExamples.Picnic));
        var run = new HashSet<string> { "right", "run" };
        var jump = new HashSet<string> { "right", "run", "up" };
        for (var tick = 1; tick <= 40 && !picnic.Ended; tick++)
            picnic.Advance(tick is 2 or 13 ? jump : run);
        Assert.That(picnic.Won, Is.True, picnic.Inspect());
        Assert.That(picnic.Score, Is.EqualTo(100));

        var pairs = new GizmoMatch(user, GizmoStudioExamples.Pairs, proto, 7, resources);
        Assert.That(pairs.Failed, Is.False);
        pairs.Seats[user] = 1;
        var cards = pairs.HudFace(2, 1).Grid.Data;
        Assert.That(cards, Has.Length.EqualTo(36));
        var time = 0;
        void Click(string id, int value) =>
            Assert.That(pairs.Input(user, "@0" + id, value.ToString(), TimeSpan.FromMilliseconds(++time * 100)), Is.True);

        Click("cover", 1);
        Assert.That(pairs.HudFace(2, 1).Grid.Data, Is.EqualTo(new string('9', 36)));
        Click("pets", 0);
        Click("pets", 0);
        Click("pets", Enumerable.Range(1, 35).First(i => cards[i] != cards[0]));
        Assert.That(pairs.Score, Is.Zero);
        foreach (var group in Enumerable.Range(0, cards.Length).GroupBy(i => cards[i]))
        {
            Assert.That(group.Count() % 2, Is.Zero);
            foreach (var index in group)
                Click("pets", index);
        }
        Assert.That(pairs.Score, Is.EqualTo(180));
        Assert.That(pairs.Snapshot(1, 0).Won, Is.True);
        Assert.That(pairs.HudFace(2, 1).Grid.Data, Is.EqualTo(cards));
    }

    private static void VerifyTopEditor(GizmoArcadeArt art)
    {
        var squad = GizmoArcadeLevel.Compile(GizmoStudioExamples.Scouts);
        using var field = new GizmoTopCanvas(GizmoStudioExamples.Scouts);
        field.StartHere();
        var changes = GizmoArcadeLevel.Compile(field.Source);
        Assert.That(changes.Top.Squad && changes.Top.Parts[0].Controllable && changes.Top.Parts[1].Scout, Is.True);
        Assert.That(changes.Top.Fog, Is.EqualTo(4));
        var patrol = new GizmoArcadeGame(squad);
        var idle = patrol.Snapshot();
        Assert.That(patrol.BoardInput(0, "box", "2,3,5,7"), Is.True);
        patrol.Advance(new HashSet<string>());
        foreach (var wall in new[] { false, true })
        {
            var display = new GizmoArcadeRenderer(squad, art, wall);
            var prior = display.Render(idle).ToArray();
            Assert.That(display.Render(patrol.Snapshot()).SequenceEqual(prior), Is.False);
        }
        var source = GizmoStudioExamples.Factory;
        var level = GizmoArcadeLevel.Compile(source);
        var game = new GizmoArcadeGame(level);
        var initial = game.Snapshot();
        var view = initial.Top;
        Assert.That(view.Pick(110f / 320, 70f / 180, out var x, out var y), Is.True);
        Assert.That((x, y), Is.EqualTo((7, 8)));
        Assert.That(game.BoardInput(0, "add", "7,8"), Is.True);
        game.Advance(new HashSet<string>());
        foreach (var small in new[] { false, true })
        {
            var renderer = new GizmoArcadeRenderer(level, art, small);
            var pixels = renderer.Render(initial).ToArray();
            Assert.That(pixels.Distinct().Count(), Is.GreaterThan(20));
            Assert.That(renderer.Render(game.Snapshot()).SequenceEqual(pixels), Is.False);
        }
        using var canvas = new GizmoTopCanvas(source);
        canvas.Zoom(1);
        Assert.That(canvas.Source, Is.EqualTo(source));
        canvas.Layer = 1;
        canvas.Direction = 2;
        Assert.That(canvas.Paint(level.Top.At(7, 8)), Is.True);
        canvas.Layer = 2;
        canvas.Brush = 1;
        Assert.That(canvas.Paint(level.Top.At(7, 8)), Is.True);
        canvas.Layer = 0;
        canvas.Brush = 2;
        Assert.That(canvas.Paint(level.Top.At(7, 8)), Is.False);
        canvas.Brush = 4;
        Assert.That(canvas.Paint(level.Top.At(7, 8)), Is.True);
        var result = GizmoArcadeLevel.Compile(canvas.Source);
        var cell = result.Top.Cells[result.Top.At(7, 8)];
        Assert.That((cell.Floor, cell.Kind, cell.Turn, cell.Cargo), Is.EqualTo(((byte) 4, (byte) 1, (byte) 2, (byte) 2)));
        Assert.That(result.Scenario.Hud.Text, Is.EqualTo(level.Scenario.Hud.Text));
        Assert.That(canvas.Source, Does.Contain("on work drone"));
        canvas.ResizeGrid(64, 64);
        Assert.That(GizmoArcadeLevel.Compile(canvas.Source).Top.Width, Is.EqualTo(64));
        canvas.Undo(false);
        Assert.That(canvas.Columns, Is.EqualTo(32));
        canvas.Undo(true);
        Assert.That(canvas.Columns, Is.EqualTo(64));
    }

    private static void VerifyTopGames(EntityUid user, IPrototypeManager proto, IResourceManager resources)
    {
        var text = GizmoStudioExamples.Factory;
        var level = GizmoArcadeLevel.Compile(text);
        var game = new GizmoArcadeGame(level);
        var empty = new HashSet<string>();
        Assert.That(game.BoardInput(0, "add", "32,18"), Is.False);
        Assert.That(game.BoardInput(1, "add", "7,8"), Is.False);
        Assert.That(game.BoardInput(0, "add", "7,8"), Is.True);
        Assert.That(game.BoardInput(0, "add", "7,8"), Is.False);
        game.Advance(empty);
        Assert.That(game.Snapshot().Top.Funds, Is.EqualTo(119));
        Assert.That(game.Snapshot().Top.Count, Is.EqualTo(16));
        for (var i = 0; i < 54; i++)
            game.Advance(empty);
        Assert.That(game.Score, Is.EqualTo(40), game.Inspect());
        Assert.That(game.Save, Is.Not.Null);
        var continueGame = game.Save.Resume(GizmoArcadeLevel.Compile(text));
        Assert.That(continueGame.Snapshot().Top.Count, Is.EqualTo(16));
        foreach (var stage in new[] { game, continueGame })
        {
            for (var i = 0; i < 200 && !stage.Ended; i++)
                stage.Advance(new HashSet<string> { "right" });
            Assert.That(stage.Won, Is.True, stage.Inspect());
            Assert.That(stage.Score, Is.EqualTo(120));
        }
        var stalled = new GizmoArcadeGame(level);
        for (var i = 0; i < 40; i++)
            stalled.Advance(new HashSet<string> { "left" });
        Assert.That(stalled.Score, Is.Zero);
        Assert.That(stalled.Snapshot().Top.Tiles.Count(t => (t >> 10 & 15) > 0), Is.EqualTo(2));
        var match = new GizmoMatch(user, text, proto, 12, resources);
        match.Seats[user] = 0;
        Assert.That(match.Input(user, "@0#add", "7,8", TimeSpan.Zero), Is.False);
        match.Seats[user] = 1;
        Assert.That(match.Input(user, "@0#add", "7,8", TimeSpan.Zero), Is.True);
        match.Advance();
        Assert.That(match.Snapshot(1, 0).Arcade.Top.Count, Is.EqualTo(16));
        Assert.That(GizmoWallFace.Game(match.Snapshot(1, 0), 2, 1).Arcade.Top.Tiles.Length, Is.EqualTo(144));
        Assert.That(match.Input(user, "@0#del", "7,8", TimeSpan.FromSeconds(1)), Is.True);
        match.Advance();
        Assert.That(match.Snapshot(1, 0).Arcade.Top.Funds, Is.EqualTo(120));
        var blank = GizmoStudioExamples.TopBlank;
        var controls = new GizmoArcadeGame(GizmoArcadeLevel.Compile(blank));
        controls.Advance(new HashSet<string> { "rotate", "right", "gun2" });
        Assert.That(controls.Snapshot().Top.Direction, Is.EqualTo(1));
        Assert.That(controls.Snapshot().Top.Tool, Is.EqualTo(2));
        Assert.That(controls.Snapshot().Top.Left, Is.EqualTo(3));
        Assert.That(controls.BoardInput(0, "in", ""), Is.True);
        controls.Advance(empty);
        Assert.That(controls.Snapshot().Top.Size, Is.EqualTo(32));
        Assert.That(controls.BoardInput(0, "add", "10,9"), Is.True);
        controls.Advance(empty);
        Assert.That(controls.Snapshot().Top.Count, Is.Zero);
        var script = blank + "\n:script\non tap\nterrain selfx selfy 1\nconstruct drill selfx selfy 2\n" +
            "setvalue selfx selfy 73\nturn selfx selfy 3\nputcargo 11 9 2\n" +
            "if partat(10,9) == \"drill\" and valueat(10,9) == 73 and floorat(10,9) == 1 and turnat(10,9) == 3 and cargoat(11,9) == 2 then\nscore 9\nend\nend";
        var custom = new GizmoArcadeGame(GizmoArcadeLevel.Compile(script));
        Assert.That(custom.BoardInput(0, "add", "10,9"), Is.True);
        custom.Advance(empty);
        Assert.That(custom.Score, Is.EqualTo(9), custom.Inspect());
        var queue = blank.Replace("supplybot 6 5", "supplybot 6 1") + "\n" +
            string.Join("\n", Enumerable.Range(1, 12).Select(i => $"drone {i} 2 0")) +
            "\n:script\non work drone\nscore 1\nif selfx == 12 then\nscore 100\nend\nend";
        var actors = new GizmoArcadeGame(GizmoArcadeLevel.Compile(queue));
        actors.Advance(new HashSet<string> { "right" });
        Assert.That(actors.Score, Is.EqualTo(8), actors.Inspect());
        actors.Advance(empty);
        Assert.That(actors.Score, Is.EqualTo(116), actors.Inspect());
        var full = blank + "\n" + string.Join("\n", Enumerable.Range(0, 256).Select(i => $"belt {i % 32 + 1} {i / 32 + 1} 0"));
        Assert.That(new GizmoArcadeGame(GizmoArcadeLevel.Compile(full)).Snapshot().Top.Count, Is.EqualTo(256));
        var excess = blank + "\n" + string.Join("\n", Enumerable.Range(0, 257).Select(i => $"cargo {i % 32 + 1} {i / 32 + 1} 1"));
        foreach (var bad in new[] { excess, full + "\nbelt 1 9 0", blank + "\nbelt 0 1 0", blank + "\nbelt 1 1 4",
                     blank + "\ndrill 1 1 0", blank + "\ncargo 1 1 9", blank.Replace("pipe 1", "../pipe 1"),
                     blank + "\n:script\non tick\nconstruct absent 1 1 0\nend",
                     blank + "\n:script\non tick\nv = partat(1)\nend", blank.Replace("camera 10", "camera 60") })
            Assert.That(GizmoProject.Check(bad, proto), Is.Not.Empty, bad);
    }

    private static void VerifySquad(EntityUid user, IPrototypeManager proto, IResourceManager resources)
    {
        var text = GizmoStudioExamples.Scouts;
        Assert.That(GizmoProject.Check(text, proto), Is.Empty);
        var game = new GizmoArcadeGame(GizmoArcadeLevel.Compile(text));
        var empty = new HashSet<string>();
        var tiles = game.Snapshot().Top.Tiles;
        Assert.That(tiles[88], Is.EqualTo(GizmoTopView.Hidden));
        Assert.That(tiles[86] & 7, Is.EqualTo(3));
        Assert.That(tiles[87], Is.EqualTo(GizmoTopView.Hidden));
        Assert.That(game.BoardInput(1, "box", "3,4,3,4"), Is.False);
        Assert.That(game.BoardInput(0, "box", "3,4,99,4"), Is.False);
        Assert.That(game.BoardInput(0, "box", "3,4,2"), Is.False);
        Assert.That(game.BoardInput(0, "del", "3,4"), Is.False);
        Assert.That(game.BoardInput(0, "box", "3,4,3,4"), Is.True);
        Assert.That(game.BoardInput(0, "box", "2,2,2,2"), Is.False);
        game.Advance(empty);
        Assert.That(game.Snapshot().Top.Selected, Is.EqualTo(1));
        Assert.That(game.BoardInput(0, "plus", "5,7,2,5"), Is.True);
        game.Advance(empty);
        Assert.That(game.Snapshot().Top.Selected, Is.EqualTo(3));
        Assert.That(game.BoardInput(0, "box", "20,11,1,1"), Is.True);
        game.Advance(empty);
        Assert.That(game.Snapshot().Top.Selected, Is.EqualTo(3));
        Assert.That(game.BoardInput(0, "go", "17,5"), Is.True);
        game.Advance(empty);
        Assert.That(game.Snapshot().Top.TargetX, Is.EqualTo(17));
        for (var i = 0; i < 80 && game.Save == null; i++)
            game.Advance(empty);
        Assert.That(game.Save, Is.Not.Null, game.Inspect());
        var restore = game.Save.Resume(GizmoArcadeLevel.Compile(text));
        Assert.That(restore.Snapshot().Top.Tiles, Is.EqualTo(game.Snapshot().Top.Tiles));
        foreach (var runner in new[] { game, restore })
        {
            for (var i = 0; i < 100 && !runner.Ended; i++)
                runner.Advance(empty);
            Assert.That(runner.Won, Is.True, runner.Inspect());
            Assert.That(runner.Score, Is.EqualTo(100));
            var end = runner.Snapshot().Top;
            Assert.That(end.Selected, Is.EqualTo(3));
            Assert.That(end.Tiles[62], Is.EqualTo(GizmoTopView.Memory));
            Assert.That(end.Tiles.Count(t => t < GizmoTopView.Memory && (t & GizmoTopView.Chosen) != 0), Is.EqualTo(3));
        }
        var match = new GizmoMatch(user, text, proto, 12, resources);
        match.Seats[user] = 0;
        Assert.That(match.Input(user, "@0#box", "2,3,5,7", TimeSpan.Zero), Is.False);
        match.Seats[user] = 1;
        Assert.That(match.Input(user, "@0#box", "2,3,5,7", TimeSpan.Zero), Is.True);
        match.Advance();
        Assert.That(match.Input(user, "@0#go", "17,5", TimeSpan.FromSeconds(1)), Is.True);
        match.Advance();
        var world = GizmoWallFace.Game(match.Snapshot(1, 0), 2, 1).Arcade.Top;
        Assert.That(world.Selected, Is.EqualTo(3));
        Assert.That(world.Tiles[88], Is.EqualTo(GizmoTopView.Hidden));
        const string map = """
            :design
            theme top
            goods ore
            part bot actor supplybot 0 1
            part lamp decor light 0 1
            squad bot
            construction on
            fog 2
            :map
            ....#....
            ....#....
            ....#....
            ....#....
            .........
            :units
            bot 1 1 0
            lamp 2 1 0
            cargo 2 2 1
            :rules
            goal script
            :script
            on select
              if selectedat(1,1) and visibleat(1,1) and seenat(9,1) == 0 then
                score 1
              end
            end
            on order
              if orderx == 9 and ordery == 1 then
                score 2
              end
            end
            on tick
              if pathstate(9,1) == 2 and seenat(1,1) == 1 and visibleat(1,1) == 0 then
                win
              end
            end
            """;
        var small = new GizmoArcadeGame(GizmoArcadeLevel.Compile(map));
        Assert.That(small.BoardInput(0, "add", "9,1"), Is.False);
        Assert.That(small.BoardInput(0, "box", "1,1,1,1"), Is.True);
        small.Advance(empty);
        Assert.That(small.BoardInput(0, "go", "9,1"), Is.True);
        for (var i = 0; i < 35 && !small.Ended; i++)
            small.Advance(empty);
        Assert.That(small.Won, Is.True, small.Inspect());
        Assert.That(small.Score, Is.EqualTo(3));
        var orders = map.Split(":script")[0].Replace("....#....", ".........")
            .Replace("lamp 2 1 0", "bot 1 2 0\nbot 1 3 0\nbot 1 4 0\nbot 1 5 0")
            .Replace("cargo 2 2 1", "") + """

            :script
            on start
              pathto 1 1 9 1
              pathto 1 2 9 2
              pathto 1 3 9 3
              pathto 1 4 9 4
              pathto 1 5 9 5
              halt 1 5
            end
            on tick
              if pathstate(9,1) == 2 and pathstate(9,2) == 2 and pathstate(9,3) == 2 and pathstate(9,4) == 2 then
                if partat(1,5) == "bot" and pathstate(1,5) == 0 then
                  win
                end
              end
            end
            """;
        var traffic = new GizmoArcadeGame(GizmoArcadeLevel.Compile(orders));
        traffic.Advance(new HashSet<string> { "up" });
        for (var i = 0; i < 22 && !traffic.Ended; i++)
            traffic.Advance(empty);
        Assert.That(traffic.Won, Is.True, traffic.Inspect());
        var detour = map.Split(":script")[0].Replace("....#....", ".........").Replace("lamp 2 1 0", "") +
            "\n:script\non start\npathto 1 1 9 1\nend\non tick\nif ticks == 2 then\nterrain 4 1 3\nend\n" +
            "if pathstate(9,1) == 2 and floorat(4,1) == 3 then\nwin\nend\nend";
        var diversion = new GizmoArcadeGame(GizmoArcadeLevel.Compile(detour));
        diversion.Advance(new HashSet<string> { "up" });
        for (var i = 0; i < 24 && !diversion.Ended; i++)
            diversion.Advance(empty);
        Assert.That(diversion.Won, Is.True, diversion.Inspect());
        var closed = map.Split(":script")[0].Replace(".........", "....~....") +
            "\n:script\non start\npathto 1 1 9 1\nend\non tick\nif pathstate(1,1) == -1 then\nwin\nend\nend";
        var blocked = new GizmoArcadeGame(GizmoArcadeLevel.Compile(closed));
        blocked.Advance(new HashSet<string> { "up" });
        blocked.Advance(empty);
        Assert.That(blocked.Won, Is.True, blocked.Inspect());
        foreach (var bad in new[] { map.Replace("fog 2", "fog 9"), map.Replace("squad bot", "squad lamp"),
                     map.Replace("squad bot", "squad ghost"), map.Replace("seenat(9,1)", "seenat(9)") })
            Assert.That(GizmoProject.Check(bad, proto), Is.Not.Empty);
    }

    private static void VerifyCampaign(EntityUid user, IPrototypeManager proto, IResourceManager resources)
    {
        Assert.That(GizmoAudioCatalog.Entries.Count, Is.InRange(200, 255));
        foreach (var entry in GizmoAudioCatalog.Entries)
        {
            Assert.That(GizmoAudioCatalog.PathFor(GizmoAudioCatalog.Find(entry.Id)), Is.EqualTo(entry.Path));
            Assert.That(resources.ContentFileExists(new ResPath(entry.Path)), Is.True, entry.Path);
        }
        Assert.That(GizmoAudioCatalog.Find("attack"), Is.EqualTo(GizmoAudioCatalog.Find("shot")));
        Assert.That(GizmoAudioCatalog.PathFor(0), Is.Null);
        foreach (var bad in new[] { "../alert", "no_such_sound", "\"/Audio/Effects/beep1.ogg\"" })
            Assert.That(GizmoProject.Check("on start\nsound " + bad + "\nend", proto), Is.Not.Empty);
        var tone = new GizmoMatch(user, "on start\nsound gun_laser 500\nend", proto, 4, resources);
        Assert.That(tone.Failed, Is.False);
        Assert.That(tone.Snapshot(1, 0).Sound, Is.EqualTo(GizmoAudioCatalog.Find("gun_laser")));
        Assert.That(tone.Snapshot(1, 0).Volume, Is.EqualTo(100));
        var text = GizmoStudioExamples.King;
        Assert.That(GizmoProject.Check(text, proto), Is.Empty);
        Assert.That(GizmoProject.Check(text.Replace("travel core", "travel yard"), proto), Is.Not.Empty);
        var level = GizmoArcadeLevel.Compile(text);
        var game = new GizmoArcadeGame(level);
        var right = new HashSet<string> { "right" };
        var heard = false;
        for (var i = 0; i < 55 && game.Snapshot().Stage == 0; i++)
        {
            game.Advance(right);
            if (game.Snapshot().Scenario.Sound == GizmoAudioCatalog.Find("fx_double_beep"))
            {
                heard = true;
                Assert.That(game.Snapshot().Scenario.Volume, Is.EqualTo(65));
                Assert.That(game.Save, Is.Not.Null);
            }
        }
        Assert.That(heard, Is.True, game.Inspect());
        Assert.That(game.Snapshot().Stage, Is.EqualTo(1), game.Inspect());
        Assert.That(game.Snapshot().Score, Is.EqualTo(25));
        Assert.That(game.Snapshot().Armor, Is.EqualTo(40));
        Assert.That(game.Snapshot().Scenario.Bag, Does.Contain("cell"));
        Assert.That(game.Snapshot().Pawns[0].Scale, Is.EqualTo(210));
        var save = game.Save;
        Assert.That(save, Is.Not.Null);
        var shoot = new HashSet<string> { "act" };
        for (var i = 0; i < 12; i++)
            game.Advance(shoot);
        Assert.That(game.Snapshot().Strikes, Is.Not.Empty, game.Inspect());
        var phase = false;
        for (var i = 0; i < 110 && !game.Ended; i++)
        {
            game.Advance(shoot);
            phase |= game.Snapshot().Pawns[0].Shield;
        }
        Assert.That(phase, Is.True, game.Inspect());
        Assert.That(game.Snapshot().Ending, Does.Contain("Яблоко"), game.Inspect());
        var hungry = new GizmoArcadeGame(GizmoArcadeLevel.Compile(text.Split(GizmoProject.Separator)[1]));
        for (var i = 0; i < 110 && !hungry.Ended; i++)
            hungry.Advance(shoot);
        Assert.That(hungry.Snapshot().Ending, Does.Contain("Обед"), hungry.Inspect());
        var replay = save.Resume(GizmoArcadeLevel.Compile(text));
        Assert.That(replay.Snapshot().Tick, Is.Zero);
        Assert.That(replay.Snapshot().Armor, Is.EqualTo(40));
        Assert.That(replay.Snapshot().Scenario.Bag, Does.Contain("cell"));
        var match = new GizmoMatch(user, text, proto, 8, resources, save);
        Assert.That(match.Input(user, "!resume", "", TimeSpan.Zero), Is.False);
        match.Seats[user] = 1;
        Assert.That(match.Input(user, "!resume", "", TimeSpan.Zero), Is.True);
        Assert.That(match.Snapshot(1, 0).Arcade.Stage, Is.EqualTo(1));
        Assert.That(match.Input(user, "!new", "", TimeSpan.Zero), Is.False);
        Assert.That(match.Input(user, "!new", "", TimeSpan.FromSeconds(3)), Is.True);
        Assert.That(match.Snapshot(1, 0).Arcade.Stage, Is.Zero);
        const string grid = ":design\ntile P spawn east\n:map\n#####\n#P..X\n#####";
        var stages = string.Join("\n:next\n", Enumerable.Repeat(grid, 16));
        Assert.That(GizmoArcadeLevel.Compile(stages).At(15).Stage, Is.EqualTo(15));
        Assert.That(GizmoProject.Check(stages + "\n:next\n" + grid, proto), Is.Not.Empty);
        var side = text.Split(":rules")[0] + ":rules\ngoal script\n";
        var ride = new GizmoArcadeGame(GizmoArcadeLevel.Compile(side +
            "object taxi 4 8 vehicle medibot\nobject saw 7 8 trap medibot\nobject buddy 10 5 pet medibot\n" +
            "object guard 11 8 turret medibot\nobject bot 5 5 actor medibot\n:script\non touch saw\nscore 9\nend"));
        var use = new HashSet<string> { "use" };
        ride.Advance(use);
        Assert.That(ride.Snapshot().Riding, Is.EqualTo(0));
        Assert.That(ride.Snapshot().Strikes, Is.Not.Empty);
        for (var i = 0; i < 7; i++)
            ride.Advance(right);
        Assert.That(ride.Score, Is.EqualTo(9), ride.Inspect());
        ride.Advance(use);
        Assert.That(ride.Snapshot().Riding, Is.EqualTo(-1));
        var training = new GizmoArcadeGame(GizmoArcadeLevel.Compile(side +
            "object target 8 8 boss medibot\n:script\non start\nshield target 2\nscale target 350\n" +
            "attack target blast 80 10\nend\non think target\ndash target 12 1\nend"));
        Assert.That(training.Snapshot().Strikes.Single().Kind, Is.EqualTo(3));
        training.Advance(shoot);
        Assert.That(training.Snapshot().Pawns.Single().Scale, Is.EqualTo(350));
        Assert.That(training.Snapshot().Pawns.Single().Shield, Is.True);
        Assert.That(training.Snapshot().Pawns.Single().X, Is.LessThan(480));
    }

    private static void VerifyGameUi(EntityUid user, IPrototypeManager proto, IResourceManager resources)
    {
        var match = new GizmoMatch(user, GizmoStudioExamples.Sudoku, proto, 7, resources);
        Assert.That(match.Failed, Is.False, "sudoku");
        match.Seats[user] = 1;
        var now = 0;
        bool Click(string key, string value) =>
            match.Input(user, "@0" + key, value, TimeSpan.FromMilliseconds(++now * 100));
        Assert.That(match.Input(EntityUid.Invalid, "@0board", "0", TimeSpan.Zero), Is.False);
        Assert.That(Click("board", "81"), Is.False);
        Assert.That(Click("board", "1"), Is.True);
        Assert.That(Click("pad", "2"), Is.True);
        Assert.That(match.Snapshot(1, 0).Hud, Does.Contain("36"));
        var clues = GizmoStudioExamples.Sudoku.Split('"')[1];
        var solution = GizmoStudioExamples.Sudoku.Split('"')[3];
        for (var i = 0; i < clues.Length; i++)
        {
            if (clues[i] != '.')
                continue;
            Assert.That(Click("board", i.ToString()), Is.True);
            Assert.That(Click("pad", solution.Substring(i, 1)), Is.True);
        }
        Assert.That(match.HudFace(2, 1)?.Grid?.Data, Is.EqualTo(solution));
        Assert.That(match.Snapshot(1, 0).Won, Is.True);
        Assert.That(match.Snapshot(1, 0).Hud, Does.Contain(solution));
        Assert.That(Click("pad", "0"), Is.False);
        var parts = new Dictionary<string, GizmoPartRole>();
        var harm = new Dictionary<string, bool>();
        GizmoParser.Parse(GizmoStudioExamples.Snake, parts, harm, out var errors, true);
        Assert.That(errors, Is.Empty, string.Join(" ", errors));
        const string customPad = "<dpad id=\"pad\" up=\"W\" left=\"A\" stop=\"Пауза\" right=\"D\" down=\"S\" layout=\"line\"/>";
        var alternate = GizmoStudioExamples.Snake.Replace("<dpad id=\"pad\"/>", customPad);
        var customized = GizmoParser.Parse(alternate, parts, harm, out errors, true);
        Assert.That(errors, Is.Empty);
        var pad = customized.Hud!.Layout.Inputs["pad"];
        Assert.That(pad.InlinePad, Is.True);
        Assert.That(pad.Captions!["right"], Is.EqualTo("D"));
        Assert.That(pad.Accepts("D", _ => ""), Is.False);
        var snake = new GizmoMatch(user, alternate, proto, 3, resources);
        snake.Seats[user] = 1;
        Assert.That(snake.Input(user, "@0pad", "right", TimeSpan.Zero), Is.True);
        for (var i = 0; i < 12; i++)
            snake.Advance();
        Assert.That(snake.Snapshot(1, 0).Score, Is.EqualTo(1));
        Assert.That(snake.HudFace(1, 1)?.Grid?.Data.Length, Is.EqualTo(100));
        var scene = "loadmap \"E1M1\"\n:script\non click bonus\nscore 7\nend\n:hud\n" +
            GizmoStudioExamples.Dashboard.Replace("</screen>", "<button id=\"bonus\">OK</button></screen>");
        var game = new GizmoArcadeGame(GizmoArcadeLevel.Compile(scene, resources));
        Assert.That(game.Snapshot().Scenario!.Readings, Does.Contain("100"));
        Assert.That(game.Click(1, "bonus", "1"), Is.False);
        Assert.That(game.Click(0, "bonus", "1"), Is.True);
        Assert.That(game.Click(0, "bonus", "1"), Is.False);
        game.Advance(new HashSet<string>());
        Assert.That(game.Score, Is.EqualTo(7));
        const string config = """
            config number low = 10
            config number middle = 40
            config number high = 70
            on start
              Health = 100
            end
            on tick
              switch true
                case Health <= low
                  band = 1
                case Health <= middle
                  band = 2
                case Health <= high
                  band = 3
                else
                  band = 4
              end
            end
            """;
        var program = GizmoParser.Parse(config, parts, harm, out errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, match);
        var saved = new Dictionary<string, string>();
        Assert.That(vm.ApplySettings(vm.Settings(), ["20", "bad", "90"], 0, saved), Is.EqualTo("middle"));
        Assert.That(saved, Is.Empty);
        Assert.That(vm.ApplySettings(vm.Settings(), ["20", "50,5", "90"], 0, saved), Is.Empty);
        Assert.That(saved["middle"], Is.EqualTo("50.5"));
        Assert.That(vm.ApplySettings(vm.Settings(), ["20", "50", "90"], 7, saved), Is.Empty);
        Assert.That(saved, Is.Empty);
        Assert.That(vm.Settings()[0].Value, Is.EqualTo("10"));
        foreach (var (health, expected) in new[] { (10, 1), (11, 2), (40, 2), (41, 3), (70, 3), (71, 4) })
        {
            vm.Variables["health"] = new GizmoValue(health);
            vm.Variables["Health"] = new GizmoValue(health);
            Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
            Assert.That(vm.Variables["band"].Number, Is.EqualTo(expected));
        }
    }

    private static void VerifyStudio()
    {
        const string example = GizmoStudioExamples.Sample;
        foreach (var (hp, wanted) in new[] { (0, 1), (10, 1), (11, 2), (40, 2), (41, 3), (70, 3), (71, 4), (100, 4) })
        {
            var code = ":map\n###\n#PX\n###\n:script\non start\nHealth = " + hp +
                "\nif Health <= 10 then\nband = 1\nelif Health <= 40 then\nband = 2\nelif Health <= 70 then\nband = 3\nelse\nband = 4\nend\nscore band\nend";
            Assert.That(new GizmoArcadeGame(GizmoArcadeLevel.Compile(code)).Score, Is.EqualTo(wanted));
        }
        var cart = example + GizmoProject.Separator + GizmoStudioExamples.Platforms;
        Assert.That(GizmoTerminalSystem.ValidProject("map", example), Is.True);
        Assert.That(GizmoTerminalSystem.ValidProject("map", cart), Is.False);
        Assert.That(GizmoTerminalSystem.ValidProject("game", cart), Is.True);
        Assert.That(GizmoTerminalSystem.ValidProject("game",
            string.Join(GizmoProject.Separator, Enumerable.Repeat("x", GizmoProject.MaxStages + 1))), Is.False);
        var level = GizmoArcadeLevel.Compile(cart!);
        Assert.That(level.Next?.SideView, Is.True);
        var play = new GizmoArcadeGame(level, 79);
        var empty = new HashSet<string>();
        var use = new HashSet<string> { "use" };
        void Wait()
        {
            for (var i = 0; i < 4; i++)
                play.Advance(empty);
        }
        Assert.That(play.Snapshot().Scenario?.Readings, Does.Contain("ACCESS"));
        Assert.That(play.Snapshot().Scenario?.Message, Does.Contain("MEDIBOT"));
        Assert.That(play.TestAt(1, 1), Is.False);
        Assert.That(play.TestAt(4, 6), Is.True);
        play.Advance(use);
        Assert.That(play.Snapshot().Scenario?.Message, Does.Contain("PASS"));
        Wait();
        Assert.That(play.TestAt(8, 6), Is.True);
        play.Advance(use);
        Assert.That(play.Snapshot().Doors, Is.Zero);
        Assert.That(play.TestAt(7, 3), Is.True);
        Wait();
        Assert.That(play.Snapshot().Scenario?.Bag, Does.Contain("pass"));
        Assert.That(play.Snapshot().Scenario?.Readings, Does.Contain("POWER"));
        Assert.That(play.TestAt(8, 6), Is.True);
        play.Advance(use);
        Assert.That(play.Snapshot().Doors, Is.Not.Zero);
        Assert.That(play.TestAt(4, 7), Is.True);
        Wait();
        play.Advance(new HashSet<string> { "inventory", "consume", "torch" });
        Assert.That(play.Snapshot().Scenario?.Torch, Is.True);
        Assert.That(play.Snapshot().Health, Is.EqualTo(125));
        Assert.That(play.TestAt(11, 3), Is.True);
        play.Advance(use);
        Assert.That(play.Snapshot().Scenario?.Readings, Does.Contain("EXIT"));
        Assert.That(play.Snapshot().Score, Is.EqualTo(100));
        Assert.That(play.TestAt(18, 6), Is.True);
        Wait();
        play.Advance(use);
        Assert.That(play.Snapshot().Stage, Is.EqualTo(1));
        Assert.That(play.Snapshot().Revision, Is.EqualTo(79));
        Assert.That(play.Snapshot().Score, Is.EqualTo(600));
        Assert.That(play.Inspect(), Does.Contain("L2"));
        const string grid = ":design\ntile P spawn east\n:map\n#####\n#P..X\n#####";
        var shot = new GizmoArcadeGame(GizmoArcadeLevel.Compile(grid +
            "\n:rules\nput rat 3 2 imp fox\nenemy rat 60 0 0 100 9 passive\nweapon 2 80 2 3 mk58\ngoal script\n:script\non death rat\nwin\nend"));
        shot.Advance(new HashSet<string> { "act" });
        Assert.That(shot.Won, Is.True);
        Assert.That(shot.Snapshot().Ammo, Is.EqualTo(2));
        var loop = new GizmoArcadeGame(GizmoArcadeLevel.Compile(grid + "\n:script\non tick\nwhile 1\na = a + 1\nend\nend"));
        loop.Advance(use);
        Assert.That(loop.Ended && !loop.Won, Is.True);
        foreach (var bad in new[]
                 {
                     grid + "\n:script\n" + grid,
                     grid + "\n:rules\nput name 3 2 npc ../texture",
                     grid + "\n:rules\nput name 1 1 npc battery",
                     grid + "\n:script\non start\nsound ../attack\nend",
                     grid + "\n:script\non start\nopen bogus\nend",
                     grid + "\n:rules\nzone room 2 2 99999 1",
                     grid + "\n:next",
                     string.Join("\n:next\n", Enumerable.Repeat(grid, GizmoProject.MaxStages + 1)),
                     grid + "\n:rules\nweapon 8 100 0 3 mk58",
                 })
            Assert.Throws<GizmoScriptException>(() => GizmoArcadeLevel.Compile(bad), bad);
    }

    private static void VerifyProgrammableLevel(IPrototypeManager prototypes)
    {
        var text = GizmoStudioExamples.Blackout;
        var level = GizmoArcadeLevel.Compile(text);
        var game = new GizmoArcadeGame(level);
        void Do(params string[] buttons) => game.Advance(new HashSet<string>(buttons));
        Assert.That(game.Snapshot().Scenario.Lamps, Is.EqualTo(new byte[] { 90, 0, 0 }));
        Do("act");
        Assert.That(game.Snapshot().Doors, Is.Zero);
        for (var i = 0; i < 9; i++)
            Do("up");
        Assert.That(game.Snapshot().Scenario.Bag, Does.Contain("cell"));
        Do("consume");
        Assert.That(game.Snapshot().Scenario.Message, Does.Contain("пульт"));
        Do("use");
        Assert.That(game.Snapshot().Scenario.Bag, Is.Empty);
        Assert.That(game.Snapshot().Scenario.Lamps[1], Is.EqualTo(100));
        var origin = game.Snapshot().Pawns.Single().X;
        Do("act");
        Assert.That(game.Snapshot().Doors, Is.EqualTo(1));
        Assert.That(game.Snapshot().Scenario.Lamps[2], Is.EqualTo(95));
        Assert.That(game.Snapshot().Pawns.Single().X, Is.LessThan(origin));
        for (var i = 0; i < 9; i++)
            Do("act");
        var retreat = game.Snapshot().Pawns.Single().X;
        Do();
        Assert.That(game.Snapshot().Pawns.Single().X, Is.GreaterThan(retreat));
        for (var i = 0; i < 8; i++)
            Do("act");
        Assert.That(game.Snapshot().Kills, Is.EqualTo(1));
        Assert.That(game.Snapshot().Scenario.Lamps[2], Is.Zero);
        for (var i = 0; i < 36; i++)
            Do("up");
        Do("use");
        Assert.That(game.Won, Is.True, game.Inspect());
        foreach (var bad in new[] { text.Replace("sentry hunt", "sentry bogus"), text.Replace("light main", "light missing"),
                     text.Replace("on think sentry", "on think cell"), text.Replace("240 0 red", "650 0 red"),
                     text.Replace("put cell 3", "put cell 300"), text.Replace("seal 8 3", "seal 6 3") })
            Assert.That(GizmoProject.Check(bad, prototypes), Is.Not.Empty);
        Assert.That(GizmoProject.Fits(string.Join("\n", Enumerable.Repeat("x", GizmoProject.MaxLines))), Is.True);
        Assert.That(GizmoProject.Fits(new string('x', GizmoProject.MaxSource + 1)), Is.False);
        var full = string.Concat(Enumerable.Repeat("1234567890123456789\n", 1599)) + "12345678901234567890";
        Assert.That(GizmoProject.Fits(full), Is.True);
        Assert.That(GizmoProject.Fits(full + "x"), Is.False);
        const string portable = """
            import tools v2
            enum stance idle active end
            struct guard hp attack end
            on start
              actor1 = guard(7, 2)
              actor1.hp = actor1.hp + stance.active
              scores = filter(set(1,2,3),high)
              for n in scores
                score n
              end
              emit bonus(actor1.hp)
            end
            on event bonus(n) priority 2
              score n
            end
            :lib tools_v2
            function high(n)
              return n > 1
            end
            :endlib
            """;
        var logic = GizmoStudioExamples.Platforms.Split(":rules")[0] + ":script\n" + portable;
        Assert.That(GizmoProject.Check(logic, prototypes), Is.Empty);
        var simulation = new GizmoArcadeGame(GizmoArcadeLevel.Compile(logic));
        Assert.That(simulation.Score, Is.EqualTo(13));
        var buttonLogic = GizmoStudioExamples.Platforms.Split(":rules")[0] +
            ":script\non press right score 10 end\non tick if held right then score 1 end end";
        var buttons = new GizmoArcadeGame(GizmoArcadeLevel.Compile(buttonLogic));
        var right = new HashSet<string> { "right" };
        buttons.Advance(right);
        buttons.Advance(right);
        buttons.Advance(new HashSet<string>());
        buttons.Advance(right);
        Assert.That(buttons.Score, Is.EqualTo(23));
        Assert.That(GizmoProject.Check("import tools\non start invalid() end\n:lib tools\nfunction f() return 1 end\n:endlib",
            prototypes), Does.StartWith("2:"));
        Assert.That(GizmoProject.Check("import tools\non start score 1 end\n:lib tools\nfunction f() return missing() end\n:endlib",
            prototypes), Does.StartWith("4:"));
        Assert.That(GizmoProject.Check("import tools\non start score 1 end\n:lib tools\nimport missing\n:endlib",
            prototypes), Does.StartWith("4:"));
        foreach (var bad in new[] { "import nonexistent\non start score 1 end", "import ../secret",
                     "import a\n:lib a\nimport a\n:endlib", "on start a = station(1) end",
                     "on start drive motor1 follow end", "on start door open end", "on start dispense end",
                     "on start fire end", "on scan score 1 end", portable + "\n:lib tools_v2\non start score 8 end\n:endlib" })
            Assert.That(GizmoProject.Check(GizmoStudioExamples.Platforms.Split(":rules")[0] + ":script\n" + bad,
                prototypes), Is.Not.Empty, bad);
    }

    private static void VerifyPlatformer(IPrototypeManager prototypes)
    {
        const string room = """
            :design
            theme side
            :map
            ############
            #..........#
            #..........#
            #..........#
            #.====.....#
            #..P...$...X
            ############
            """;
        GizmoArcadeGame Load(string s) => new(GizmoArcadeLevel.Compile(s));
        var game = Load(room);
        var idle = new HashSet<string>();
        var up = new HashSet<string> { "up" };
        var right = new HashSet<string> { "right" };
        game.Advance(up);
        for (var i = 0; i < 16; i++)
            game.Advance(up);
        Assert.That(game.Snapshot().Y, Is.EqualTo(-228f).Within(1));
        game.Advance(new HashSet<string> { "down" });
        for (var i = 0; i < 12; i++)
            game.Advance(idle);
        Assert.That(game.Snapshot().Y, Is.EqualTo(-356f).Within(1));
        for (var i = 0; i < 35; i++)
            game.Advance(right);
        Assert.That(game.Won, Is.True);
        Assert.That(game.Score, Is.EqualTo(525));
        var spring = Load(room.Replace("====", "....").TrimEnd('#') + "#..^.......#\n############");
        spring.Advance(right);
        for (var i = 0; i < 5; i++)
            spring.Advance(idle);
        Assert.That(spring.Snapshot().Y, Is.GreaterThan(-185));
        var demo = Load(GizmoStudioExamples.Platforms);
        demo.Advance(new HashSet<string> { "act" });
        Assert.That(demo.Snapshot().Kills, Is.EqualTo(1));
        Assert.That(demo.Snapshot().Bursts!.Any(e => e.Kind == 1), Is.True);
        for (var i = 0; i < 7; i++)
            demo.Advance(idle);
        Assert.That(demo.Snapshot().Bursts, Is.Null);

        var route = Load(GizmoStudioExamples.Platforms);
        var run = new HashSet<string> { "right", "run" };
        var jump = new HashSet<string> { "right", "run", "up" };
        route.Advance(new HashSet<string> { "right", "run", "act" });
        for (var tick = 2; tick <= 80 && !route.Ended; tick++)
            route.Advance(tick is 2 or 15 or 28 or 41 or 57 ? jump : run);
        var end = route.Snapshot();
        Assert.That(route.Won, Is.True, $"Orbit stopped at {end.X} {end.Y}");
        var spam = Load(room + "\n:script\non tick\nfx blast 5 5\nfx smoke 4 5\nfx dust 3 5\nend");
        for (var i = 0; i < 15; i++)
            spam.Advance(up);
        Assert.That(spam.Snapshot().Bursts, Has.Length.EqualTo(8));
        Assert.Throws<GizmoScriptException>(() => Load(room + "\n:script\non tick\nfx path 2 3\nend"));
        Assert.That(GizmoProject.Check(room + "\n:next\n" + GizmoStudioExamples.Platforms, prototypes), Is.Empty);
        Assert.That(GizmoProject.Check(room + "\n:next\n:map\n##", prototypes), Is.Not.Empty);
        Assert.That(GizmoProject.Check(room + "\n:hud\n<bad/>", prototypes), Is.Not.Empty);
        Assert.That(GizmoProject.Fits(new string('a', 201)), Is.False);
        Assert.That(GizmoProject.Fits(string.Join("\n", Enumerable.Repeat("x", GizmoProject.MaxLines + 1))), Is.False);
        Assert.That(GizmoProject.Fits(string.Join("\n:next\n", Enumerable.Repeat("x", GizmoProject.MaxStages + 1))), Is.False);
        foreach (var sample in new[] { GizmoStudioExamples.Snake, GizmoStudioExamples.Sudoku, room })
        {
            var (body, hud) = GizmoProject.Separate(sample);
            Assert.That(GizmoProject.Combine(body, hud), Is.EqualTo(sample));
        }
    }

    private static void VerifySectorEditor(GizmoArcadeArt art, IResourceManager resources)
    {
        const string example = GizmoArcadeLevel.RoomExample;
        var level = GizmoArcadeLevel.Compile(example, resources);
        Assert.That(level.Sectors, Has.Length.EqualTo(5));
        Assert.That(level.Locate(new Vector2(344, -160))?.Door, Is.EqualTo(0));
        Assert.That(level.Locate(new Vector2(512, -352))?.Special, Is.EqualTo(5));
        Assert.That(level.Edges.Count(e => e.Action == 1), Is.EqualTo(2));
        var demo = new GizmoArcadeGame(level);
        var pixels = new GizmoArcadeRenderer(level, art).Render(demo.Snapshot());
        Assert.That(pixels.Distinct().Count(), Is.GreaterThan(15));
        Assert.That(demo.TestAt(144, -384), Is.True);
        Assert.That(demo.TestAt(344, -160), Is.False);
        Assert.That(demo.TestAt(800, 88), Is.False);
        var game = new GizmoArcadeGame(GizmoArcadeLevel.Compile(example.Replace("guard 600 -200", "")));
        var walk = new HashSet<string> { "up", "use" };
        for (var i = 0; i < 60 && !game.Ended; i++)
            game.Advance(walk);
        Assert.That(game.Snapshot().Doors, Is.EqualTo(1));
        Assert.That(game.Won, Is.True);

        GizmoSectorDraft Open(string code) => new(code, resources);
        var blank = Open(GizmoSectorDraft.Blank);
        var drawn = Open(blank.AddRoom("normal 0 128 210 STARTAN3",
            [new(-128, 128), new(-128, -128), new(128, -128), new(128, 0), new(64, 128)]));
        var exit = Open(drawn.Exit(drawn.Level!.OuterSides.Keys.First()));
        var ready = Open(exit.Place("start", Vector2.Zero, "90"));
        Assert.That(new GizmoArcadeGame(GizmoArcadeLevel.Compile(ready.Source)).TestAt(0, 0), Is.True);
        Assert.That(Open(ready.Remove(ready.Things[0])).Source, Is.EqualTo(exit.Source));
        Assert.That(Open(drawn.Delete(0)).Source, Is.EqualTo(GizmoSectorDraft.Blank));
        Assert.Throws<GizmoScriptException>(() => GizmoArcadeLevel.Compile(exit.Source));
        Assert.Throws<GizmoScriptException>(() => GizmoArcadeLevel.Compile(example.Replace("!704", "704")));
        Assert.Throws<GizmoScriptException>(() => GizmoArcadeLevel.Compile(example.Replace("16 160", "48 160")));
        Assert.Throws<GizmoScriptException>(() => GizmoArcadeLevel.Compile(example.Replace("0 112", "0 52")));
        Assert.Throws<GizmoScriptException>(() => Open(drawn.AddRoom("acid 0 120 200 BROWN1",
            [new(0, 0), new(40, 0), new(0, 48)])));
        Assert.Throws<GizmoScriptException>(() => Open(blank.AddRoom("normal 0 120 200 BROWN1",
            [new(0, 0), new(112, 80), new(0, 72), new(80, 0)])));
        Assert.Throws<GizmoScriptException>(() => Open(example.Replace("256,0", "4097,0")));
        const string suffix = "\n:script\non start\nscore 15\nend\n:hud\n" + GizmoStudioExamples.Dashboard;
        var draft = Open(example + suffix);
        var junction = Open(draft.Move(new(320, -112), new(304, -112)));
        Assert.That(junction.Level!.Edges.Count(edge => edge.Action == 1), Is.EqualTo(2));
        Assert.That(GizmoArcadeLevel.Compile(junction.Source).Sectors.Length, Is.EqualTo(5));
        var changed = Open(draft.Apply(0, "normal 8 176 172 TEKWALL1"));
        changed = Open(changed.Move(new(256, 0), new(272, 0)));
        Assert.That(changed.Attributes(0), Is.EqualTo("normal 8 176 172 TEKWALL1"));
        Assert.That(changed.Source, Does.EndWith(suffix));
        var second = Open(changed.Shift(changed.Things[0], new(96, -160)));
        Assert.That(new GizmoArcadeGame(GizmoArcadeLevel.Compile(second.Source)).Score, Is.EqualTo(15));
        var hangar = GizmoSectorDraft.Expand("loadmap \"E1M1\"" + suffix, resources);
        var original = Open(hangar);
        Assert.That(original.Hangar, Is.True);
        var moved = Open(original.Move(new(1088, -3680), new(1096, -3680)));
        var resized = Open(moved.Apply(40, "normal 0 96 200 STARTAN3"));
        Assert.That(resized.Source, Does.EndWith(suffix));
        Assert.That(GizmoArcadeLevel.Compile(resized.Source, resources).Sectors[40].Ceiling, Is.EqualTo(96));
        Assert.That(Open(resized.Delete(40)).Move(new(1096, -3680), new(1088, -3680)), Is.EqualTo(hangar));
        Assert.Throws<GizmoScriptException>(() => Open(original.Move(new(1088, -3680), new(1504, -3680))));
        foreach (var source in new[] { blank.Source, second.Source, resized.Source })
        {
            using var window = new GizmoMapWindow(source);
            Assert.That(window.CurrentSource, Is.EqualTo(source));
        }
    }

    private static void VerifyMapEditor(GizmoArcadeArt art)
    {
        Assert.That(GizmoMapDraft.TryRead(GizmoStudioExamples.Sample, out var draft), Is.True);
        Assert.That(draft.Source, Is.EqualTo(GizmoStudioExamples.Sample));
        draft.Paint(2, 1, 'P', "pen", 0, 0);
        Assert.That(draft.Rows.SelectMany(row => row).Count(c => c == 'P'), Is.EqualTo(1));
        draft.Rule("put doc 6 6 npc medibot", "doc");
        var level = GizmoArcadeLevel.Compile(draft.Source);
        var unsupported = draft.Source.Replace("theme doom", "theme unknown");
        Assert.That(GizmoMapDraft.TryRead(unsupported, out _), Is.False);
        Assert.Throws<GizmoScriptException>(() => GizmoArcadeLevel.Compile(unsupported));
        var canvas = new GizmoMapCanvas { Map = draft };
        canvas.TraceRoute(level);
        Assert.That(canvas.Route.Count, Is.GreaterThan(10));
        var board = new GizmoGameBoard();
        foreach (var sample in new[] { draft.Source, GizmoStudioExamples.Sample })
        {
            Assert.That(board.Play(sample), Is.Empty);
            Assert.That(board.TestAt(1, 1), Is.False);
            Assert.That(board.TestAt(4, 6), Is.True);
            Assert.That(board.InspectScenario(), Does.Contain("task=ACCESS"));
            var map = GizmoArcadeLevel.Compile(sample);
            var view = new GizmoArcadeRenderer(map, art, true).Render(new GizmoArcadeGame(map).Snapshot());
            Assert.That(view.Distinct().Count(), Is.GreaterThan(15));
        }
    }
}
