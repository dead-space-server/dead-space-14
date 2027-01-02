// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Reflection;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Administration.UI;
using Content.Server.Database;
using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Robust.Server.Console;
using Robust.Shared.Console;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Toolshed;
using Robust.Shared.Utility;
using AdminRank = Content.Server.Database.AdminRank;

namespace Content.IntegrationTests.Tests.DeadSpace.Administration;

[TestFixture]
public sealed class AccessPolicyTest
{
    [Test]
    public async Task RegisteredCommandsRespectDeclaredPermissions()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Destructive = true });
        var server = pair.Server;
        var manager = (AdminManager) server.ResolveDependency<IAdminManager>();
        var permissions = server.ResolveDependency<IConGroupController>();
        var console = server.ResolveDependency<IServerConsoleHost>();
        var toolshed = server.ResolveDependency<ToolshedManager>();
        var resources = server.ResolveDependency<IResourceManager>();
        var player = pair.Player;
        await server.WaitAssertion(() =>
        {
            manager.BlockExecution();
            manager.PromoteHost(player);
            var actor = manager.GetAdminData(player);
            var regular = ReadPolicy("/engineCommandPerms.yml");
            var tools = ReadPolicy("/toolshedEngineCommandPerms.yml");
            var commands = console.AvailableCommands;
            var specs = toolshed.DefaultEnvironment.AllCommands();
            Assert.That(commands.Count, Is.Positive);
            Assert.That(specs.Count, Is.Positive);

            var checks = 0;
            foreach (var role in AdminFlagsHelper.AllFlags.Append(AdminFlagsHelper.Everything).Append(AdminFlags.None))
            {
                actor.Active = role != AdminFlags.None;
                actor.Flags = actor.Active ? role : AdminFlagsHelper.Everything;
                foreach (var (name, command) in commands)
                {
                    MemberInfo member = command is ConsoleHost.RegisteredCommand callback
                        ? callback.Callback.Method
                        : command.GetType();
                    var expected = Allowed(name, member, regular);
                    Assert.That(permissions.CanCommand(player, name), Is.EqualTo(expected), $"{name} / {role}");
                    checks++;
                }

                foreach (var spec in specs)
                {
                    var expected = Allowed(spec.Cmd.Name, spec.Cmd.GetType(), tools);
                    Assert.That(permissions.CheckInvokable(spec, player, out _), Is.EqualTo(expected),
                        $"{spec.FullName()} / {role}");
                    checks++;
                }
            }

            TestContext.Out.WriteLine($"Policy coverage {commands.Count} console, {specs.Count} Toolshed, {checks} checks");

            AdminCommandPermissions ReadPolicy(string path)
            {
                var policy = new AdminCommandPermissions();
                using var stream = resources.ContentFileRead(new ResPath(path));
                policy.LoadPermissionsFromStream(stream);
                return policy;
            }

            bool Allowed(string name, MemberInfo member, AdminCommandPermissions policy)
            {
                return !AdminManager.BlockedCommands.Contains(name) &&
                       (member.IsDefined(typeof(AnyCommandAttribute)) ||
                        policy.CanCommand(name, actor) ||
                        member.GetCustomAttributes<AdminCommandAttribute>().Any(a => actor.HasFlag(a.Flags)));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TemporaryGrantEndsOnDisconnect()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Destructive = true,
            DummyTicker = false,
        });
        var server = pair.Server;
        var manager = (AdminManager) server.ResolveDependency<IAdminManager>();
        var permissions = server.ResolveDependency<IConGroupController>();
        var player = pair.Player;
        var id = player.UserId;
        var username = player.Name;

        await server.WaitAssertion(() =>
        {
            server.CfgMan.SetCVar(CCVars.ConsoleLoginLocal, false);
            manager.BlockExecution();
            manager.PromoteHost(player);
            Assert.That(permissions.CanCommand(player, "permissions"), Is.True);
            manager.DeAdmin(player);
            Assert.That(permissions.CanCommand(player, "permissions"), Is.False);
            manager.ReloadAdmin(player);
            Assert.That(permissions.CanCommand(player, "permissions"), Is.False);
            manager.ReAdmin(player);
            Assert.That(permissions.CanCommand(player, "permissions"), Is.True);
        });

        await pair.Disconnect();
        pair.Client.SetConnectTarget(server);
        await pair.Client.WaitPost(() => pair.Client.ResolveDependency<IClientNetManager>()
            .ClientConnect(null, 0, username));
        await pair.RunTicksSync(20);
        await server.WaitAssertion(() =>
        {
            var next = pair.Player;
            Assert.That(next.UserId, Is.EqualTo(id));
            Assert.That(manager.IsAdmin(next, true), Is.False);
            Assert.That(permissions.CanCommand(next, "permissions"), Is.False);
            Assert.That(permissions.CanCommand(next, "ooc"), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PermissionEditorCommitsOnlyAuthorizedRanks()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Destructive = true });
        var server = pair.Server;
        var db = server.ResolveDependency<IServerDbManager>();
        var manager = server.ResolveDependency<IAdminManager>();
        var player = pair.Player;
        var target = new NetUserId(Guid.NewGuid());
        var rank = new AdminRank
        {
            Name = "Review",
            Flags = [new AdminRankFlag { Flag = "LOGS" }],
        };
        await db.AddAdminRankAsync(rank);
        await db.AddAdminAsync(new Admin { UserId = target.UserId, Flags = [] });
        PermissionsEui editor = null;
        await server.WaitPost(() =>
        {
            manager.PromoteHost(player);
            manager.GetAdminData(player).Flags = AdminFlags.Permissions;
            editor = new PermissionsEui();
            server.ResolveDependency<EuiManager>().OpenEui(editor, player);
        });
        await PoolManager.WaitUntil(server, () => !editor.Busy);

        var update = new PermissionsEuiMsg.UpdateAdmin { UserId = target, RankId = rank.Id, Title = "Reviewer" };
        await server.WaitPost(() => editor.HandleMessage(update));
        await PoolManager.WaitUntil(server, () => !editor.Busy);
        var denied = await db.GetAdminDataForAsync(target);
        Assert.That(denied.AdminRankId, Is.Null);
        Assert.That(denied.Title, Is.Null);

        await server.WaitPost(() =>
        {
            manager.GetAdminData(player).Flags |= AdminFlags.Logs;
            editor.HandleMessage(update);
        });
        await PoolManager.WaitUntil(server, () => !editor.Busy);
        var allowed = await db.GetAdminDataForAsync(target);
        Assert.That(allowed.AdminRankId, Is.EqualTo(rank.Id));
        Assert.That(allowed.Title, Is.EqualTo("Reviewer"));

        var tooLong = new string('Я', PermissionsEuiMsg.MaxFieldLength + 1);
        await server.WaitPost(() => editor.HandleMessage(new PermissionsEuiMsg.UpdateAdmin
        {
            UserId = target,
            Title = tooLong,
            Suspended = true,
        }));
        await PoolManager.WaitUntil(server, () => !editor.Busy);
        var unchanged = await db.GetAdminDataForAsync(target);
        Assert.That(unchanged.Title, Is.EqualTo("Reviewer"));
        Assert.That(unchanged.AdminRankId, Is.EqualTo(rank.Id));
        Assert.That(unchanged.Suspended, Is.False);

        await server.WaitPost(() => editor.HandleMessage(new PermissionsEuiMsg.UpdateAdminRank
        {
            Id = rank.Id,
            Name = tooLong,
            Flags = AdminFlags.Logs,
        }));
        await PoolManager.WaitUntil(server, () => !editor.Busy);
        Assert.That((await db.GetAdminRankAsync(rank.Id)).Name, Is.EqualTo("Review"));
        await server.WaitPost(editor.Close);
        await pair.CleanReturnAsync();
    }
}
