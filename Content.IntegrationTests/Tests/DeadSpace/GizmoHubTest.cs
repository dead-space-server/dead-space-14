// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Server.Database;
using Content.Server.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.Roles;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test]
    public async Task GizmoHubTestNoWritesFromUnverifiedSession()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var map = await pair.CreateTestMap();
        var ent = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var player = ent.SpawnAtPosition("MobHuman", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(pair.Player, player);
            var ui = server.System<UserInterfaceSystem>();
            foreach (var id in new[] { "GizmoTerminal", "GizmoArcadeTerminal", "GizmoWorkbench" })
            {
                var terminal = ent.SpawnAtPosition(id, map.GridCoords);
                Enum key = id == "GizmoWorkbench" ? GizmoWorkbenchUiKey.Key : GizmoTerminalUiKey.Key;
                ui.OpenUi(terminal, key, player);
                Assert.That(ui.IsUiOpen(terminal, key, player), Is.True);
                ent.EventBus.RaiseLocalEvent(terminal, new GizmoHubRequest("new") { Name = id, Actor = player });
            }
        });
        await pair.RunTicksSync(16);
        var result = await db.GizmoHubAsync(pair.Player.UserId.UserId, "Test", new("mine"));
        Assert.That(result.Cards, Is.Empty);
        await pair.CleanReturnAsync();
    }

    [Test]
    public void GizmoHubTestNuggets()
    {
        const string lib = "function score(n)\n  return n * 2\nend";
        const string main = "on start\n  a = score(4)\nend";
        Assert.That(GizmoLibrary.Nugget("../file", lib), Is.False);
        Assert.That(GizmoLibrary.Nugget("score", lib + "\n:next"), Is.False);
        var package = new GizmoNugget("points", 3, "id", "Author", "Math", lib);
        Assert.That(GizmoLibrary.Pack(main, [package], false), Is.EqualTo(main));
        var input = "include points\n" + main;
        var code = GizmoLibrary.Pack(input, [package], false);
        Assert.That(code, Does.StartWith(input));
        Assert.That(GizmoLibrary.Resolve(code, _ => "", out var linked, out _), Is.True);
        Assert.That(linked, Does.Contain("function score(n)"));
        Assert.That(GizmoLibrary.Pack(code, [package], false), Is.EqualTo(code));
        Assert.That(GizmoLibrary.Resolve("include cycle", _ => "include cycle", out _, out _), Is.False);
        Assert.That(GizmoLibrary.Resolve(GizmoLibrary.Pack("include points v2", [package], false), _ => "", out _, out _), Is.False);
        Assert.That(GizmoLibrary.Pack("include points v3\n" + main, [package], true), Does.Contain(":lib points_v3"));
        Assert.That(GizmoLibrary.Pack(input, [package], true), Is.EqualTo(code));
    }

    [Test]
    public async Task GizmoHubTestRepositories()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var layout = new GizmoBoardLayout();
        layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 1, 1));
        await server.WaitAssertion(() =>
        {
            var proto = server.ResolveDependency<IPrototypeManager>();
            var raw = GizmoStudioExamples.Blackout.Replace(":script\n", ":script\ninclude points\n");
            var packed = GizmoLibrary.Pack(raw, [new("points", 3, "id", "A", "B",
                "function award(n)\n  return n * 2\nend")], true);
            Assert.That(packed, Does.Contain(":lib points"));
            Assert.That(GizmoProject.Check(packed, proto), Is.Empty);
            var torch = GizmoHubWindow.Flashlight();
            Assert.That(GizmoNetlist.Validate(torch, 16, 12, 120, 8, proto), Is.EqualTo(GizmoLayoutError.None));
            var net = new GizmoNetlist(torch, 16, 12, proto);
            Assert.That(net.ShortNets, Is.Empty);
            Assert.That(net.Powered[1] && net.Powered[2] && net.Powered[3], Is.True);
            Assert.That(net.LinkedToProcessor(2) && net.LinkedToProcessor(3), Is.True);
            var department = new ProtoId<DepartmentPrototype>("Science");
            var jobs = proto.Index(department).Roles.Select(j => proto.Index(j).PlayTimeTracker).Distinct().Take(2).ToArray();
            var times = new Dictionary<string, TimeSpan>
            {
                ["Overall"] = TimeSpan.FromHours(100),
                [jobs[0]] = TimeSpan.FromHours(6),
                [jobs[1]] = TimeSpan.FromHours(4) - TimeSpan.FromSeconds(1),
            };
            var system = server.System<GizmoHubSystem>();
            Assert.That(system.Rules.HasScienceTime(proto, times), Is.False);
            times[jobs[1]] += TimeSpan.FromSeconds(1);
            Assert.That(system.Rules.HasScienceTime(proto, times), Is.True);
            Assert.That(GizmoHubSystem.Design(layout, proto), Is.True);
            Assert.That(GizmoHubSystem.Valid(new("mine") { Page = -1 }), Is.False);
            Assert.That(GizmoHubSystem.Valid(new("new") { Name = "[color]" }), Is.False);
            Assert.That(GizmoHubSystem.Valid(new("open") { Repo = "etc" }), Is.False);
            Assert.That(GizmoHubSystem.Valid(new("feed") { Text = "injected" }), Is.False);
        });
        await pair.Client.WaitAssertion(() =>
        {
            GizmoHubRequest request = new("mine");
            using var hub = new GizmoHubWindow("code", "test", msg => request = msg, _ => null, _ => false);
            var card = new GizmoHubCard("r", "Test", "Test", "Test", true, false, 0, false, 2, 1, ",lib,ui,code,scheme,");
            foreach (var kind in new[] { "code", "scheme", "lib", "ui", "map", "game" })
            {
                hub.Start(kind);
                var item = new GizmoHubFile(kind, "demo", 2, 32);
                var response = new GizmoHubResult(request.Action)
                {
                    Token = request.Token,
                    Cards = [card],
                    Item = item,
                    Files = [item],
                    Layout = kind == "scheme" ? layout : null,
                    Text = kind switch
                    {
                        "ui" => GizmoExamples.Library["dispatch"].Layout,
                        "map" => GizmoStudioExamples.Sample,
                        "game" => GizmoStudioExamples.Snake,
                        _ => "function twice(x) return x * 2 end",
                    },
                };
                hub.Receive(response);
            }
            hub.Start();
            hub.Receive(new GizmoHubResult("mine", "discord") { Token = request.Token });
            hub.Start();
            hub.Receive(new GizmoHubResult("mine") { Token = request.Token });
        });
        await pair.Client.WaitAssertion(CheckShellImports);
        var owner = Guid.NewGuid();
        var visitor = Guid.NewGuid();
        Task<GizmoHubResult> Send(Guid actor, GizmoHubRequest request, GizmoHubContent content = null) =>
            db.GizmoHubAsync(actor, actor == owner ? "Farmer" : "Miner", request, content);
        var created = await Send(owner, new("new") { Name = "Фабрика", Description = "Конвейер" });
        var repo = created.Cards.Single();
        Assert.That(repo.Shared, Is.False);
        GizmoHubRequest Act(string action) => new(action) { Repo = repo.Id, Version = repo.Version };
        Assert.That((await Send(visitor, Act("open"))).Error, Is.EqualTo("missing"));
        Assert.That((await Send(owner, Act("publish"))).Error, Is.EqualTo("empty"));
        var outdated = Act("delete");
        async Task Commit(string kind, string name, GizmoHubContent content)
        {
            var q = Act("commit");
            q.Name = name;
            q.Kind = kind;
            var saved = await Send(owner, q, content);
            Assert.That(saved.Error, Is.Empty);
            repo = saved.Cards.Single();
        }
        await Commit("board", "bot", new() { Layout = layout, Text = "import test\non start end", Panel = "panel" });
        await Commit("ui", "bot", new() { Text = "ui" });
        await Commit("game", "lab", new() { Text = GizmoStudioExamples.Snake });
        for (var i = 0; i < 6; i++)
            await Commit("code", "test", new() { Text = $"test{i}" });
        Assert.That((await Send(owner, outdated)).Error, Is.EqualTo("stale"));
        repo = (await Send(owner, Act("publish"))).Cards.Single();
        Assert.That(repo.Files, Is.EqualTo(4));
        var found = await Send(visitor, new("feed") { Kind = "ui", Name = "bot" });
        Assert.That(found.Item.Kind, Is.EqualTo("ui"));
        Assert.That(found.Text, Is.EqualTo("ui"));
        Assert.That((await Send(visitor, new("feed") { Kind = "lib" })).Cards, Is.Empty);
        Assert.That((await Send(visitor, new("feed") { Name = "КОНВЕЙЕР" })).Cards.Single().Id, Is.EqualTo(repo.Id));
        Assert.That((await Send(visitor, Act("delete"))).Error, Is.EqualTo("denied"));
        Assert.That((await Send(owner, Act("like"))).Error, Is.EqualTo("denied"));
        await Send(visitor, Act("like"));
        var liked = await Send(visitor, Act("like"));
        Assert.That(liked.Cards.Single().Likes, Is.EqualTo(1));
        Assert.That((await Send(visitor, new("liked"))).Cards.Single().Id, Is.EqualTo(repo.Id));
        Assert.That((await Send(visitor, Act("unlike"))).Cards.Single().Likes, Is.Zero);
        var preview = Act("preview");
        preview.Kind = "code";
        preview.Name = "test";
        var history = (await Send(visitor, preview)).History;
        Assert.That(history.Length, Is.EqualTo(6));
        GizmoHubRequest Take(GizmoHubFile item) => new("take")
        {
            Repo = repo.Id, Version = repo.Version, Kind = item.Kind, Name = item.Name, Revision = item.Revision,
        };
        Assert.That((await Send(visitor, Take(history.Last()))).Text, Is.EqualTo("test0"));
        var libraries = new GizmoHubContent();
        var chip = await Send(visitor, Take(liked.Files.Single(i => i.Kind == "board")), libraries);
        Assert.That(chip.Panel, Is.EqualTo("panel"));
        Assert.That(chip.Layout.Parts.Single().Part, Is.EqualTo("Battery"));
        Assert.That(libraries.Libraries.Single().Text, Is.EqualTo("test5"));
        var fork = Act("fork");
        fork.Name = "Копия";
        var copy = await Send(visitor, fork);
        Assert.That(copy.Cards.Single().Shared, Is.False);
        Assert.That(copy.Files.Length, Is.EqualTo(4));
        repo = (await Send(owner, Act("private"))).Cards.Single();
        Assert.That((await Send(visitor, Take(history.First()))).Error, Is.EqualTo("missing"));
        Assert.That((await Send(owner, Act("delete"))).Error, Is.Empty);
        Assert.That((await Send(owner, new("mine"))).Cards, Is.Empty);
        Assert.That((await Send(visitor, new("mine"))).Cards.Single().Id, Is.EqualTo(copy.Cards.Single().Id));
        await CheckPublicCatalog(db);
        for (var i = 0; i < 16; i++)
            Assert.That((await Send(owner, new("new") { Name = "R" + i })).Error, Is.Empty);
        Assert.That((await Send(owner, new("new") { Name = "overflow" })).Error, Is.Empty);
        Assert.That((await Send(owner, new("new") { Name = "overflow" })).Error, Is.EqualTo("quota"));
        Assert.That((await Send(owner, new("mine"))).Cards.Length, Is.EqualTo(7));
        Assert.That((await Send(owner, new("mine") { Page = 2 })).Cards.Length, Is.EqualTo(3));
        await pair.CleanReturnAsync();
    }

    private static void CheckShellImports()
    {
        using var terminal = new GizmoTerminalWindow();
        GizmoHubRequest sent = null;
        terminal.OnHub += q => sent = q;
        const string broken = "on start\n  a = @\nend";
        const string good = "on start\n  a = score(4)\nend";
        const string lib = "function score(n)\n  return n * 2\nend";
        void Load(string data)
        {
            Assert.That(terminal.LoadHubFile(new("take")
            {
                Item = new("code", "main", 1, data.Length), Text = data,
            }), Is.True);
        }
        string Check(string data)
        {
            Load(data);
            terminal.OnEditor("make");
            Assert.That(terminal.Diagnostics, Is.Not.Empty);
            return terminal.Diagnostics[0];
        }
        Assert.That(GizmoLibrary.HasImports("# import foo\n/*\ninclude missing\n*/\non start\n s = \"import text\"\nend"), Is.False);
        Assert.That(Check("# import foo\n" + broken), Does.StartWith("3:"));
        Assert.That(Check("/*\nimport foo\n*/\n" + broken), Does.StartWith("5:"));
        Assert.That(Check("import missing\n" + good), Does.Contain("missing"));
        Assert.That(Check("import math # shared\n" + broken + "\n:lib math\n" + lib + "\n:endlib"), Does.StartWith("3:"));
        Assert.That(Check("import math\n" + good + "\n:lib math\n" + lib.Replace("* 2", "* @") + "\n:endlib"), Does.StartWith("7:"));
        Assert.That(Check("import math\n" + good + "\n:lib math\n" + lib + "\n:endlib"), Is.EqualTo("no errors"));
        terminal.HubResult(new("take") { Imports = new() { ["math"] = lib } });
        Assert.That(Check("import math\n" + broken), Does.StartWith("3:"));
        Assert.That(Check("import math\n" + good), Is.EqualTo("no errors"));
        Assert.That(terminal.GitCommand("init rover"), Is.True);
        Assert.That(sent.Action, Is.EqualTo("new"));
        var card = new GizmoHubCard(Guid.NewGuid().ToString("N"), "rover", "", "user", true, false, 0, false, 1, 0);
        terminal.HubResult(new("new") { Token = sent.Token, Cards = [card] });
        var source = "include points\n" + good;
        Load(source);
        terminal.GitCommand("add main");
        Load(broken);
        terminal.GitCommand("push");
        Assert.That(sent.Action, Is.EqualTo("push"));
        Assert.That(sent.Changes.Single().Text, Is.EqualTo(source));
        Assert.That(GizmoHubSystem.Valid(sent), Is.True);
        terminal.HubResult(new("push") { Token = sent.Token, Cards = [card with { Version = 2 }] });
        Load(source);
        terminal.GitCommand("pull Astra/math points v3");
        Assert.That(sent.Action, Is.EqualTo("fetch"));
        Assert.That(sent.Revision, Is.EqualTo(3));
        Assert.That(sent.Kind, Is.EqualTo("lib"));
        terminal.HubResult(new("fetch") { Token = sent.Token, Packages = [new("points", 3, "id", "Astra", "math", lib)] });
        terminal.OnEditor("make");
        Assert.That(terminal.Diagnostics.Single(), Is.EqualTo("no errors"));
        terminal.GitCommand("add another");
        terminal.GitCommand("push");
        Assert.That(sent.Changes.Single().Text, Is.EqualTo(source));
    }

    [Test]
    public async Task GizmoHubTestMapIndex()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        await server.WaitAssertion(() =>
        {
            var resources = server.ResolveDependency<Robust.Shared.ContentPack.IResourceManager>();
            var proto = server.ResolveDependency<IPrototypeManager>();
            foreach (var id in new[] { "CorvaxSpectrum", "Omega", "Packed" })
            {
                var station = proto.Index<Content.Shared.Maps.GameMapPrototype>(id);
                using var stream = resources.ContentFileRead(station.MapPath);
                var markers = GizmoHubSystem.ReadMarkers(stream);
                Assert.That(markers.Length, Is.GreaterThan(10), id);
                Assert.That(markers.Select(p => p.Parent).Distinct().Count(), Is.EqualTo(1));
                var bar = markers.First(p => p.Prototype == "DefaultStationBeaconBar");
                Assert.That(float.IsFinite(bar.X) && float.IsFinite(bar.Y), Is.True);
                var points = server.System<GizmoHubSystem>().Labels(markers);
                Assert.That(points.Length, Is.GreaterThan(10));
                Assert.That(points.Any(p => p.X == bar.X && p.Y == bar.Y && p.Label.Length > 0), Is.True);
            }
        });
        Assert.That(await db.GizmoMapAsync("Test", "v1", "[]"), Is.EqualTo("[]"));
        Assert.That(await db.GizmoMapAsync("Test", "v1"), Is.EqualTo("[]"));
        Assert.That(await db.GizmoMapAsync("Test", "v2"), Is.Null);
        Assert.That(await db.GizmoMapAsync("Test", "v2", "updated"), Is.EqualTo("updated"));
        Assert.That(await db.GizmoMapAsync("Test", "v1"), Is.Null);
        await pair.CleanReturnAsync();
    }

    private static async Task CheckPublicCatalog(IServerDbManager db)
    {
        var owner = Guid.NewGuid();
        var visitor = Guid.NewGuid();
        Task<GizmoHubResult> Send(Guid actor, GizmoHubRequest request, GizmoHubContent content = null) =>
            db.GizmoHubAsync(actor, actor == owner ? "Farmer" : "Miner", request, content);
        var fresh = await Send(owner, new("new") { Name = "Math" });
        var repo = fresh.Cards.Single();
        GizmoHubRequest Act(string action) => new(action) { Repo = repo.Id, Version = repo.Version };
        const string helper = "function score(n) return n * 2 end";
        var changes = new GizmoHubContent { Changes = [new() { Name = "points", Kind = "lib", Text = helper },
            new() { Name = "main", Kind = "code", Text = "on start end" }] };
        var firstPush = Act("push");
        repo = (await Send(owner, firstPush, changes)).Cards.Single();
        Assert.That(repo.Files, Is.EqualTo(2));
        Assert.That((await Send(owner, firstPush, changes)).Error, Is.EqualTo("stale"));
        var fetch = new GizmoHubRequest("fetch") { Author = "Farmer", Remote = "Math", Kind = "lib", Name = "points", Revision = 2 };
        Assert.That((await Send(visitor, fetch)).Error, Is.EqualTo("missing"));
        Assert.That((await Send(visitor, Act("issues"))).Error, Is.EqualTo("missing"));
        var curate = new GizmoHubContent { CanCurate = true };
        GizmoHubRequest Feature() => new("feature") { Repo = repo.Id, Version = repo.Version, Name = "points", Kind = "lib", Revision = 2 };
        Assert.That((await Send(owner, Feature(), curate)).Error, Is.EqualTo("denied"));
        repo = (await Send(owner, Act("publish"))).Cards.Single();
        Assert.That((await Send(visitor, fetch)).Packages.Single().Text, Is.EqualTo(helper));
        Assert.That((await Send(owner, new("libs"))).Packages, Is.Empty);
        var describe = Act("describe");
        describe.Description = "Setup\nFive points";
        Assert.That(GizmoHubSystem.Valid(describe), Is.True);
        Assert.That((await Send(visitor, describe)).Error, Is.EqualTo("denied"));
        repo = (await Send(owner, describe)).Cards.Single();
        Assert.That(repo.Description, Is.EqualTo(describe.Description));
        Assert.That((await Send(visitor, new("feed") { Name = "five points" })).Cards.Single().Id, Is.EqualTo(repo.Id));
        describe.Description = new string('a', 801);
        Assert.That(GizmoHubSystem.Valid(describe), Is.False);
        var report = Act("report");
        report.Name = "Incorrect score";
        report.Description = "Double bonus";
        Assert.That(GizmoHubSystem.Valid(report), Is.True);
        var ticket = await Send(visitor, report);
        Assert.That(ticket.Issues.Single().State, Is.EqualTo("open"));
        Assert.That(ticket.Cards.Single().OpenIssues, Is.EqualTo(1));
        Assert.That((await Send(visitor, report)).Error, Is.EqualTo("issue-limit"));
        var status = new GizmoHubRequest("resolve") { Repo = repo.Id, Number = 1, State = "closed", Version = 1 };
        Assert.That((await Send(visitor, status)).Error, Is.Not.Empty);
        foreach (var state in new[] { "closed", "open", "rejected" })
        {
            status.State = state;
            var changed = await Send(owner, status);
            Assert.That(changed.Issues.Single().State, Is.EqualTo(state));
            Assert.That(changed.Cards.Single().Version, Is.EqualTo(repo.Version));
            Assert.That((await Send(owner, status)).Error, Is.EqualTo("stale"));
            status.Version++;
        }
        status.State = "unknown";
        Assert.That(GizmoHubSystem.Valid(status), Is.False);
        Assert.That((await Send(visitor, Feature())).Error, Is.EqualTo("denied"));
        Assert.That((await Send(visitor, Feature(), curate)).Error, Is.Empty);
        Assert.That((await Send(visitor, Feature(), curate)).Error, Is.EqualTo("duplicate"));
        var selected = await Send(owner, new("featured") { Kind = "lib" });
        var popular = selected.Cards.Single();
        Assert.That(popular.Featured && popular.CanResolve, Is.True);
        Assert.That(selected.Files.Length, Is.EqualTo(1));
        Assert.That(selected.Text, Is.EqualTo(helper));
        Assert.That((await Send(owner, new("delete") { Repo = popular.Id, Version = popular.Version })).Error, Is.EqualTo("denied"));
        var update = Act("commit");
        update.Kind = "lib";
        update.Name = "points";
        repo = (await Send(owner, update, new() { Text = helper.Replace("2", "3") })).Cards.Single();
        fetch.Revision = 0;
        Assert.That((await Send(visitor, fetch)).Error, Is.EqualTo("conflict"));
        fetch.Replace = true;
        Assert.That((await Send(visitor, fetch)).Packages.Single().Text, Does.Contain("3"));
        repo = (await Send(owner, Act("private"))).Cards.Single();
        Assert.That((await Send(visitor, Act("issues"))).Error, Is.EqualTo("missing"));
        Assert.That((await Send(visitor, report)).Error, Is.Not.Empty);
        Assert.That((await Send(owner, Act("delete"))).Error, Is.Empty);
        Assert.That((await Send(visitor, new("featured"))).Text, Is.EqualTo(helper));
        Assert.That((await Send(visitor, new("libs"))).Packages.Single().Text, Does.Contain("3"));
        Assert.That((await Send(visitor, new("drop") { Name = "points" })).Packages, Is.Empty);
        var undo = new GizmoHubRequest("unfeature") { Repo = popular.Id, Version = popular.Version };
        Assert.That((await Send(visitor, undo)).Error, Is.EqualTo("denied"));
        Assert.That((await Send(visitor, undo, curate)).Error, Is.Empty);
        Assert.That((await Send(visitor, new("featured"))).Cards, Is.Empty);
    }
}
