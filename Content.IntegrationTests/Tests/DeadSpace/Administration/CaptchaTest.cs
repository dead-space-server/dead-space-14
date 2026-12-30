// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
#nullable enable
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Content.Client.DeadSpace.Captcha;
using Content.IntegrationTests.Pair;
using Content.Server.Corvax.JoinQueue;
using Content.Server.DeadSpace.Captcha;
using Content.Shared.Corvax.CCCVars;
using Content.Shared.DeadSpace.CCCCVars;
using Robust.Client.State;
using Robust.Server.Console;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using ClientCaptcha = Content.Client.DeadSpace.Captcha.CaptchaManager;
using ServerCaptcha = Content.Server.DeadSpace.Captcha.CaptchaManager;

namespace Content.IntegrationTests.Tests.DeadSpace.Administration;

[TestFixture, TestOf(typeof(ServerCaptcha))]
public sealed class CaptchaTest
{
    // The pictures contain only letters.
    private const string WrongAnswer = "00000";

    [Test]
    public void AcceptsBothKeyboardLayouts()
    {
        Assert.That(CaptchaImage.IsRight("ABCEHKMPTXY", "abcehkmptxy"), Is.True, "Latin");
        Assert.That(CaptchaImage.IsRight("ABCEHKMPTXY", " авсенкмртху "), Is.True, "Cyrillic");
        Assert.That(CaptchaImage.IsRight("ABCEH", "ABCEK"), Is.False);
        Assert.That(CaptchaImage.IsRight("ABCEH", ""), Is.False);
    }

    [Test]
    public async Task OnlySolvedCaptchaLetsIntoTheGame()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Destructive = true,
            DummyTicker = false, // The dummy one does not clean up the player data, so nobody can join twice.
        });
        var server = pair.Server;
        var commands = server.ResolveDependency<IConGroupController>();
        var queue = server.ResolveDependency<JoinQueueManager>();
        var captcha = server.ResolveDependency<ServerCaptcha>();

        // No answer: the player waits outside of the game, cannot use commands and is kicked.
        await pair.Disconnect();
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCCCVars.CaptchaTime, 1);
            server.CfgMan.SetCVar(CCCCVars.CaptchaEnabled, true);
        });
        await Connect(pair);
        Assert.That(Session(pair)!.Status, Is.EqualTo(SessionStatus.Connected));
        Assert.That(commands.CanCommand(Session(pair)!, "ooc"), Is.False);
        Assert.That(queue.ActualPlayersCount, Is.Zero, "An unsolved captcha takes a slot");
        await WaitForKick(pair);
        Assert.That(Session(pair), Is.Null);
        Assert.That(pair.Client.NetMan.IsConnected, Is.False);

        // Wrong answers: a new picture each time, then a kick.
        await server.WaitPost(() => server.CfgMan.SetCVar(CCCCVars.CaptchaTime, 300));
        await Connect(pair);
        for (var i = 0; i < ServerCaptcha.MaxAttempts; i++)
        {
            Assert.That(Session(pair)?.Status, Is.EqualTo(SessionStatus.Connected));
            await WaitForPicture(pair);
            await Answer(pair, WrongAnswer);
        }
        Assert.That(Session(pair), Is.Null);

        // Never ready for the captcha: kicked as well, instead of holding the slot forever.
        await server.WaitPost(() => captcha.ReadyTimeout = TimeSpan.FromSeconds(2));
        await Connect(pair);
        await server.WaitPost(() => server.PlayerMan.SetStatus(Session(pair)!, SessionStatus.Connecting));
        await WaitForKick(pair);
        Assert.That(Session(pair), Is.Null);
        await server.WaitPost(() => captcha.ReadyTimeout = TimeSpan.FromMinutes(2));

        // Right answer.
        await Connect(pair);
        var answer = await WaitForPicture(pair);
        Assert.That(pair.Client.ResolveDependency<IStateManager>().CurrentState, Is.TypeOf<CaptchaState>());
        await Answer(pair, answer);
        Assert.That(Session(pair)?.Status, Is.EqualTo(SessionStatus.InGame));
        Assert.That(commands.CanCommand(Session(pair)!, "ooc"), Is.True);
        Assert.That(queue.ActualPlayersCount, Is.EqualTo(1));

        // The same account is not asked again.
        await pair.Disconnect();
        Assert.That(queue.ActualPlayersCount, Is.Zero, "The slot was not freed");
        await Connect(pair);
        Assert.That(Session(pair)?.Status, Is.EqualTo(SessionStatus.InGame));

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task UnlinkedDiscordIsKickedAfterTimeout()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Destructive = true,
            DummyTicker = false,
        });
        var server = pair.Server;

        // An API that takes the connection and never answers. Left open: closing it would throw in the waiting request.
        var api = new TcpListener(IPAddress.Loopback, 0);
        api.Start();

        await pair.Disconnect();
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCCVars.DiscordAuthApiUrl, $"http://127.0.0.1:{((IPEndPoint) api.LocalEndpoint).Port}");
            server.CfgMan.SetCVar(CCCVars.DiscordAuthEnabled, true);
            server.CfgMan.SetCVar(CCCCVars.DiscordAuthTime, 3);
        });

        await Connect(pair);
        Assert.That(Session(pair)?.Status, Is.EqualTo(SessionStatus.Connected));
        await WaitForKick(pair);
        Assert.That(Session(pair), Is.Null);
        Assert.That(pair.Client.NetMan.IsConnected, Is.False);

        await pair.CleanReturnAsync();
    }

    private static ICommonSession? Session(TestPair pair)
    {
        return pair.Server.PlayerMan.Sessions.SingleOrDefault();
    }

    /// <summary>
    /// The deadlines are in real time, ticks do not bring them closer.
    /// </summary>
    private static async Task WaitForKick(TestPair pair)
    {
        for (var i = 0; i < 100 && Session(pair) != null; i++)
        {
            await Task.Delay(100);
            await pair.RunTicksSync(1);
        }

        await pair.RunTicksSync(5);
    }

    private static async Task Connect(TestPair pair)
    {
        pair.Client.SetConnectTarget(pair.Server);
        await pair.Client.WaitPost(() =>
            pair.Client.ResolveDependency<IClientNetManager>().ClientConnect(null!, 0, "captcha"));
        await pair.RunTicksSync(20);
    }

    private static async Task Answer(TestPair pair, string answer)
    {
        await pair.Client.WaitPost(() => pair.Client.ResolveDependency<ClientCaptcha>().SendAnswer(answer));
        await pair.RunTicksSync(20);
    }

    private static async Task<string> WaitForPicture(TestPair pair)
    {
        var captcha = pair.Server.ResolveDependency<ServerCaptcha>();
        for (var i = 0; i < 500; i++)
        {
            await pair.RunTicksSync(1);
            if (Session(pair) is { } session && captcha.GetAnswer(session) is { } answer)
            {
                await pair.RunTicksSync(5);
                return answer;
            }

            // Pictures are drawn on another thread, in real time.
            await Task.Delay(10);
        }

        throw new TimeoutException("The server did not send a picture.");
    }
}
