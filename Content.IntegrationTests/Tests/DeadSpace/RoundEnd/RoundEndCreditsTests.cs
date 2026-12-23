// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Client.DeadSpace.RoundEnd.Credits;
using Content.Client.Parallax;
using Content.Client.Parallax.Data;
using Content.Server.DeadSpace.RoundEnd.Credits;
using Content.Server.GameTicking;
using Content.Server.RoundEnd;
using Content.Shared.CCVar;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.RoundEnd.Credits;
using Content.Shared.Players;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.RoundEnd;

[TestFixture]
[NonParallelizable]
[TestOf(typeof(RoundEndCreditsSystem))]
public sealed class RoundEndCreditsTests
{
    [TestCase(CCCCVars.RoundEndCreditsClassic)]
    [TestCase("tactical", TestName = "RetiredTacticalStyleFallsBackToClassic")]
    [TestCase(CCCCVars.RoundEndCreditsSpotlight)]
    public async Task EndRoundRollsCreditsAndFreezesMaps(string style)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Dirty = true,
            DummyTicker = false,
        });
        var server = pair.Server;
        var client = pair.Client;
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var timing = server.ResolveDependency<IGameTiming>();
        var players = server.ResolveDependency<IPlayerManager>();
        var ticker = server.System<GameTicker>();
        var roundEnd = server.System<RoundEndSystem>();
        var credits = server.System<RoundEndCreditsSystem>();
        var stats = server.System<RoundEndCreditsStatsSystem>();

        await client.WaitPost(() => client.CfgMan.SetCVar(CCCCVars.RoundEndCreditsStyle, style));
        await server.WaitPost(() =>
        {
            cfg.SetCVar(CCCCVars.RoundEndCreditsEnabled, true);
            cfg.SetCVar(CCCCVars.RoundEndCreditsFadeTime, 0.1f);
            cfg.SetCVar(CCCCVars.RoundEndCreditsVoteTime, 0f);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            Assert.That(credits.GetShuttleRoundEndDelay(TimeSpan.FromMinutes(5)),
                Is.EqualTo(TimeSpan.FromSeconds(cfg.GetCVar(CCCCVars.RoundEndCreditsShuttleDelay))));

            var mind = players.Sessions.Select(s => s.GetMind()).FirstOrDefault(m => m != null);
            Assert.That(mind, Is.Not.Null);
            stats.AddStat(mind!.Value, RoundEndCreditsStat.Slips, 7);

            roundEnd.EndRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
        });

        await pair.RunTicksSync((int) Math.Ceiling(timing.TickRate * 0.5f));

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(credits.CreditsStarted, Is.True);
                Assert.That(credits.Credits, Is.Not.Null);
                Assert.That(credits.Credits!.ContentDuration, Is.GreaterThan(RoundEndCreditsOverlay.IntroSeconds));
                Assert.That(credits.Credits.Nominations.Any(a => a.Prototype == "CreditsFunSlips" && a.Value >= 7), Is.True);
                Assert.That(credits.Credits.Outcome.Headline, Is.EqualTo(RoundEndCreditsHeadline.Calm));
            });

            var maps = server.EntMan.AllEntityQueryEnumerator<MapComponent>();
            var count = 0;
            while (maps.MoveNext(out _, out var map))
            {
                count++;
                Assert.That(map.MapPaused, Is.True);
            }

            Assert.That(count, Is.GreaterThan(0));
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
        });

        var ui = client.ResolveDependency<IUserInterfaceManager>();
        var controller = ui.GetUIController<RoundEndCreditsUIController>();
        var showing = false;
        for (var i = 0; i < timing.TickRate * 5 && !showing; i++)
        {
            await pair.RunTicksSync(1);
            await client.WaitPost(() => showing = controller.ShowingCredits);
        }

        Assert.That(showing, Is.True);

        var input = client.ResolveDependency<IInputManager>();
        var left = new KeyEventArgs(Keyboard.Key.MouseLeft, false, false, false, false, false, 0);
        var classic = style != CCCCVars.RoundEndCreditsSpotlight;
        var progressBeforeHold = 0f;
        var parallax = string.Empty;
        var roundId = 0;
        await client.WaitAssertion(() =>
        {
            var overlay = ui.RootControl.Children.OfType<RoundEndCreditsOverlay>().Single();
            var scrollHost = overlay.Children.OfType<CreditsScrollHost>().Single();
            Assert.That(overlay.Children.OfType<Button>().Single().Visible, Is.True);
            Assert.That(overlay.Children.OfType<ParallaxControl>().Count(), Is.EqualTo(classic ? 0 : 1));
            if (classic)
            {
                Assert.That(scrollHost.Children.Single().Visible, Is.False);
            }
            else
            {
                roundId = overlay.RoundId;
                parallax = overlay.Children.OfType<ParallaxControl>().Single().ParallaxPrototype;
                Assert.That(client.ResolveDependency<IPrototypeManager>().HasIndex<ParallaxPrototype>(parallax), Is.True);
                Assert.That(controller.GetGalleryParallax(roundId), Is.EqualTo(parallax));
                Assert.That(scrollHost.ChildCount, Is.Zero);
                var presentation = overlay.Children.OfType<BoxContainer>().Single();
                Assert.That(presentation.Visible, Is.True);
                Assert.That(presentation.Children.OfType<LayoutContainer>().Single().ChildCount, Is.EqualTo(1));
                progressBeforeHold = GetPresentationProgress(presentation);
            }
            input.KeyDown(left);
            ui.ControlFocused = overlay;
        });

        await pair.RunSeconds(2f);
        var contentDuration = 1f;
        await server.WaitPost(() => contentDuration = credits.Credits!.ContentDuration);

        await client.WaitAssertion(() =>
        {
            input.KeyUp(left);
            var overlay = ui.RootControl.Children.OfType<RoundEndCreditsOverlay>().Single();
            if (classic)
            {
                Assert.That(overlay.Children.OfType<CreditsScrollHost>().Single().Children.Single().Visible, Is.True);
            }
            else
            {
                var presentation = overlay.Children.OfType<BoxContainer>().Single();
                Assert.That(GetPresentationProgress(presentation) - progressBeforeHold, Is.GreaterThan(6f / contentDuration));
                Assert.That(controller.GetGalleryParallax(roundId + 1), Is.Not.EqualTo(parallax));
            }
            client.CfgMan.SetCVar(CCCCVars.RoundEndCreditsStyle, CCCCVars.RoundEndCreditsClassic);
        });

        await server.WaitPost(() =>
        {
            cfg.SetCVar(CCCCVars.RoundEndCreditsEnabled, false);
            cfg.SetCVar(CCCCVars.RoundEndCreditsFadeTime, CCCCVars.RoundEndCreditsFadeTime.DefaultValue);
            cfg.SetCVar(CCCCVars.RoundEndCreditsVoteTime, CCCCVars.RoundEndCreditsVoteTime.DefaultValue);
            ticker.RestartRound();
        });

        await pair.CleanReturnAsync();

        static float GetPresentationProgress(BoxContainer presentation)
        {
            return presentation.Children.SelectMany(child => child.Children).OfType<CreditsProgressBar>().Single().Value;
        }
    }

    [Test]
    public async Task DisabledCreditsKeepRestartTime()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
        });
        var server = pair.Server;
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var credits = server.System<RoundEndCreditsSystem>();
        var roundEnd = server.System<RoundEndSystem>();

        await server.WaitAssertion(() =>
        {
            var fallback = TimeSpan.FromSeconds(42);
            Assert.That(credits.GetShuttleRoundEndDelay(fallback), Is.EqualTo(fallback));

            roundEnd.EndRound();
            Assert.That(credits.Credits, Is.Null);
            Assert.That(credits.GetPlannedRestartDelay(), Is.Null);
            Assert.That(cfg.GetCVar(CCVars.RoundRestartTime), Is.GreaterThan(0));
        });

        await pair.CleanReturnAsync();
    }
}
