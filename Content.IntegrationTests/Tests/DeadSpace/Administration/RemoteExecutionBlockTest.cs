// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
#nullable enable
using Content.IntegrationTests.Pair;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Robust.Client.Console;
using Robust.Server.Console;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Prototypes;
using Robust.Shared.Upload;

namespace Content.IntegrationTests.Tests.DeadSpace.Administration;

/// <summary>
/// Sends the same messages a modified client could send, so the client-side checks do not matter.
/// </summary>
[TestFixture, TestOf(typeof(AdminManager))]
public sealed class RemoteExecutionBlockTest
{
    private const string ScriptMarker = "DS14_REMOTE_EXECUTION_TEST";

    [Test]
    public async Task HostCannotExecuteAnything()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Destructive = true });
        var server = pair.Server;
        var client = pair.Client;
        var player = pair.Player!;
        var admin = (AdminManager) server.ResolveDependency<IAdminManager>();
        var controller = server.ResolveDependency<IConGroupController>();
        var console = client.ResolveDependency<IClientConsoleHost>();

        await server.WaitPost(() => admin.PromoteHost(player));
        await PoolManager.WaitUntil(server, () => admin.GetAdminData(player)?.HasFlag(AdminFlags.Host) == true);

        // Release builds are blocked from the start. Otherwise prove that the attempts work before blocking them.
        if (!admin.ExecutionBlocked)
        {
            Assert.That(await TryScript(pair, "Allowed", 1, 300), Is.True);
            Assert.That(await TryPrototype(pair, "Allowed"), Is.True);

            await client.WaitPost(() =>
            {
                console.RemoteExecuteCommand(null, $"cvar {CCVars.ConsoleLoginHostUser.Name} Allowed");
                console.RemoteExecuteCommand(null, $"sudo cvar {CCVars.ServerId.Name} Allowed");
            });
            await pair.RunTicksSync(10);
            Assert.That(server.CfgMan.GetCVar(CCVars.ConsoleLoginHostUser), Is.EqualTo("Allowed"));
            Assert.That(server.CfgMan.GetCVar(CCVars.ServerId), Is.EqualTo("Allowed"));

            await server.WaitPost(admin.BlockExecution);
        }
        else
        {
            await TestContext.Out.WriteLineAsync("Execution was already blocked at startup.");
        }

        // The server console asks CanCommand before running anything. Rejected commands cannot be sent here,
        // because the testing console host fails the test on any console error.
        Assert.That(admin.GetAdminData(player)!.HasFlag(AdminFlags.Host), Is.True);
        Assert.That(controller.CanScript(player), Is.False);
        Assert.That(controller.CanAdminReloadPrototypes(player), Is.False);
        Assert.That(controller.CanCommand(player, "uploadfile"), Is.False);
        Assert.That(controller.CanCommand(player, "uploadfolder"), Is.False);
        Assert.That(controller.CanCommand(player, "promotehost"), Is.False);
        Assert.That(controller.CanCommand(player, "permissions"), Is.True);
        foreach (var command in AdminManager.BlockedCommands)
        {
            Assert.That(controller.CanCommand(player, command), Is.False, command);
        }

        Assert.That(await TryScript(pair, "Blocked", 2, 150), Is.False);
        // Last, because the server disconnects a client that is not allowed to do this.
        Assert.That(await TryPrototype(pair, "Blocked"), Is.False);

        await pair.CleanReturnAsync();
    }

    private static async Task<bool> TryScript(TestPair pair, string value, int scriptSession, int attempts)
    {
        var net = pair.Client.ResolveDependency<IClientNetManager>();
        await pair.Client.WaitPost(() =>
        {
            net.ClientSendMessage(new MsgScriptStart { ScriptSession = scriptSession });
            net.ClientSendMessage(new MsgScriptEval
            {
                ScriptSession = scriptSession,
                Code = $"System.Environment.SetEnvironmentVariable(\"{ScriptMarker}\", \"{value}\");",
            });
        });

        // The script is compiled on another thread, which takes several seconds the first time.
        for (var i = 0; i < attempts; i++)
        {
            await pair.RunTicksSync(2);
            if (Environment.GetEnvironmentVariable(ScriptMarker) == value)
                return true;

            await Task.Delay(100);
        }

        return false;
    }

    private static async Task<bool> TryPrototype(TestPair pair, string value)
    {
        var id = $"RemoteExecutionTest{value}";
        await pair.Client.WaitPost(() => pair.Client.ResolveDependency<IGamePrototypeLoadManager>()
            .SendGamePrototype($"- type: entity\n  id: {id}\n"));
        await pair.RunTicksSync(10);

        return pair.Server.ProtoMan.HasIndex<EntityPrototype>(id);
    }
}
