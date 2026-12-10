using System.Linq;
using Content.Server.GameTicking;
using Content.Server.DeadSpace.CentComm;
using Content.Server.DeadSpace.RoundEnd.Credits; //DS-14
using Content.Server.Screens.Components; //DS-14
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Server.StationEvents.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.CCVar;
using Content.Shared.DeadSpace.CCCCVars; //DS-14
using Content.Shared.DeadSpace.RoundEnd.Credits; //DS-14
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Content.Shared.TextScreen; //DS-14
using Robust.Shared.GameObjects;
using Robust.Shared.Localization; //DS-14
using Robust.Shared.Map.Components;
using Robust.Shared.Timing; //DS-14

namespace Content.IntegrationTests.Tests.Station;

[TestFixture]
[TestOf(typeof(EmergencyShuttleSystem))]
public sealed class EvacShuttleTest
{
    /// <summary>
    /// Ensure that the emergency shuttle can be called, and that it will travel to centcomm
    /// </summary>
    [TestCase(false, true)] //DS-14
    [TestCase(true, true)] //DS-14
    [TestCase(true, false)] //DS-14
    public async Task EmergencyEvacTest(bool creditsEnabled, bool centCommEnabled) //DS-14
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { DummyTicker = true, Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var ticker = server.System<GameTicker>();

        // Dummy ticker tests should not have centcomm
        Assert.That(entMan.Count<StationCentcommComponent>(), Is.Zero);

        Assert.That(pair.Server.CfgMan.GetCVar(CCVars.GridFill), Is.False);
        pair.Server.CfgMan.SetCVar(CCVars.EmergencyShuttleEnabled, true);
        pair.Server.CfgMan.SetCVar(CCVars.GameDummyTicker, false);
        //DS-14 start
        var oldCentCommEnabled = server.CfgMan.GetCVar(CCCCVars.CentCommEnabled);
        server.CfgMan.SetCVar(CCCCVars.CentCommEnabled, centCommEnabled);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsEnabled, creditsEnabled);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsShuttleDelay, 4f);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsFadeTime, 0.1f);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsVoteTime, 0f);
        //DS-14 end
        var gameMap = pair.Server.CfgMan.GetCVar(CCVars.GameMap);
        pair.Server.CfgMan.SetCVar(CCVars.GameMap, "Saltern");

        await server.WaitPost(() => ticker.RestartRound());
        await pair.RunTicksSync(25);
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        // Find the station, centcomm, and shuttle, and ftl map.

        Assert.That(entMan.Count<StationCentcommComponent>(), Is.EqualTo(1));
        Assert.That(entMan.Count<StationEmergencyShuttleComponent>(), Is.EqualTo(1));
        Assert.That(entMan.Count<EmergencyShuttleComponent>(), Is.EqualTo(1));
        Assert.That(entMan.Count<FTLMapComponent>(), Is.EqualTo(0));

        var station = (Entity<StationCentcommComponent>) entMan.AllComponentsList<StationCentcommComponent>().Single();
        var data = entMan.GetComponent<StationDataComponent>(station);
        var shuttleData = entMan.GetComponent<StationEmergencyShuttleComponent>(station);

        // DS14-start: auxiliary grids may be added to a station.
        // var saltern = data.Grids.Single();
        var saltern = server.System<StationSystem>().GetLargestGrid((station.Owner, data))!.Value;
        // DS14-end
        Assert.That(entMan.HasComponent<MapGridComponent>(saltern));

        var shuttle = shuttleData.EmergencyShuttle!.Value;
        Assert.That(entMan.HasComponent<EmergencyShuttleComponent>(shuttle));
        Assert.That(entMan.HasComponent<MapGridComponent>(shuttle));

        var centcommMap = station.Comp.MapEntity!.Value;
        Assert.That(entMan.HasComponent<MapComponent>(centcommMap));

        // DS14-start
        if (centCommEnabled)
        {
            var centcomm = station.Comp.Entity!.Value;
            Assert.That(entMan.HasComponent<MapGridComponent>(centcomm));
            Assert.That(server.Transform(centcomm).MapUid, Is.EqualTo(centcommMap));

            var centralStation = entMan.GetComponent<StationMemberComponent>(centcomm).Station;
            Assert.That(entMan.HasComponent<CentCommStationComponent>(centralStation), Is.True);
            Assert.That(entMan.HasComponent<StationEventEligibleComponent>(centralStation), Is.False);
            Assert.That(server.System<ShuttleSystem>().CanFTLTo(saltern, server.Transform(centcomm).MapID, saltern), Is.False,
                "Normal CentComm loading must not allow FTL from the station without a coordinate disk.");
            await pair.WaitCommand("addgamerulecentcomm MassHallucinations");
            var rule = entMan.AllComponentsList<GameRuleTargetStationComponent>().Single(entry => entry.Component.Station == centralStation);
            Assert.That(rule.Component.Station, Is.EqualTo(centralStation));
            Assert.That(entMan.HasComponent<MassHallucinationsRuleComponent>(rule.Uid), Is.True);
            await pair.WaitCommand($"endgamerule {entMan.GetNetEntity(rule.Uid)}");
            Assert.That(entMan.GetComponent<MetaDataComponent>(centcomm).EntityLifeStage, Is.EqualTo(EntityLifeStage.MapInitialized));
        }
        else
        {
            Assert.That(station.Comp.Entity, Is.Null);
        }
        // DS14-end

        var salternXform = server.Transform(saltern);
        Assert.That(salternXform.MapUid, Is.Not.Null);
        Assert.That(salternXform.MapUid, Is.Not.EqualTo(centcommMap));

        var shuttleXform = server.Transform(shuttle);
        Assert.That(shuttleXform.MapUid, Is.Not.Null);
        Assert.That(shuttleXform.MapUid, Is.EqualTo(centcommMap));

        // All of these should have been map-initialized.
        var mapSys = entMan.System<SharedMapSystem>();
        Assert.That(mapSys.IsInitialized(centcommMap), Is.True);
        Assert.That(mapSys.IsInitialized(salternXform.MapUid), Is.True);
        Assert.That(mapSys.IsPaused(centcommMap), Is.False);
        Assert.That(mapSys.IsPaused(salternXform.MapUid!.Value), Is.False);

        EntityLifeStage LifeStage(EntityUid uid) => entMan.GetComponent<MetaDataComponent>(uid).EntityLifeStage;
        Assert.That(LifeStage(saltern), Is.EqualTo(EntityLifeStage.MapInitialized));
        Assert.That(LifeStage(shuttle), Is.EqualTo(EntityLifeStage.MapInitialized));
        Assert.That(LifeStage(centcommMap), Is.EqualTo(EntityLifeStage.MapInitialized));
        Assert.That(LifeStage(salternXform.MapUid.Value), Is.EqualTo(EntityLifeStage.MapInitialized));

        // Set up shuttle timing
        var shuttleSys = server.System<ShuttleSystem>();
        var evacSys = server.System<EmergencyShuttleSystem>();
        evacSys.TransitTime = shuttleSys.DefaultTravelTime; // Absolute minimum transit time, so the test has to run for at least this long
        // TODO SHUTTLE fix spaghetti

        var dockTime = server.CfgMan.GetCVar(CCVars.EmergencyShuttleDockTime);
        server.CfgMan.SetCVar(CCVars.EmergencyShuttleDockTime, 2);

        // Call evac shuttle.
        await pair.WaitCommand("callshuttle 0:02");
        await pair.RunSeconds(3);

        // Shuttle should have arrived on the station
        Assert.That(shuttleXform.MapUid, Is.EqualTo(salternXform.MapUid));

        await pair.RunSeconds(2);

        // Shuttle should be FTLing back to centcomm
        //DS-14 start
        var ftl = shuttleXform.MapUid!.Value;
        Assert.That(entMan.HasComponent<FTLMapComponent>(ftl), Is.True);
        Assert.That(entMan.HasComponent<RoundEndCreditsFlightMapComponent>(ftl), Is.EqualTo(creditsEnabled));
        var departurePosition = shuttleXform.LocalPosition;
        //DS-14 end
        Assert.That(entMan.HasComponent<MapComponent>(ftl));
        Assert.That(ftl, Is.Not.EqualTo(centcommMap)); //DS-14
        Assert.That(ftl, Is.Not.EqualTo(salternXform.MapUid)); //DS-14

        //DS-14 start
        var screen = default(EntityUid);
        var appearance = entMan.System<SharedAppearanceSystem>();
        var timing = server.ResolveDependency<IGameTiming>();
        if (creditsEnabled)
        {
            screen = entMan.AllComponentsList<ScreenComponent>()
                .First(entry => server.Transform(entry.Uid).GridUid == shuttle).Uid;

            await pair.RunTicksSync(4);
            await server.WaitAssertion(() =>
            {
                Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
                AssertScreen("shuttle-timer-round-end", running: true);
                Assert.That(appearance.TryGetData<TimeSpan>(screen, TextScreenVisuals.TargetTime, out var end), Is.True);
                Assert.That(end - timing.CurTime, Is.LessThanOrEqualTo(TimeSpan.FromSeconds(4)));
            });

            await pair.WaitCommand("delayroundend");
            await pair.RunSeconds(5);
            await server.WaitAssertion(() =>
            {
                Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
                AssertScreen("shuttle-timer-round-paused", running: false);
            });

            await pair.WaitCommand("delayroundend");
            await pair.RunTicksSync(4);
            await server.WaitAssertion(() => AssertScreen("shuttle-timer-round-end", running: true));
        }
        //DS-14 end

        await pair.RunSeconds(shuttleSys.DefaultTravelTime);
        //DS-14 start
        if (creditsEnabled)
        {
            Assert.That(server.System<RoundEndCreditsSystem>().CreditsStarted, Is.True);
            Assert.That(shuttleXform.MapUid, Is.EqualTo(ftl));
            Assert.That(shuttleXform.LocalPosition.Y, Is.GreaterThan(departurePosition.Y));
            Assert.That(mapSys.IsPaused(ftl), Is.False);
            Assert.That(mapSys.IsPaused(salternXform.MapUid.Value), Is.True);
            await server.WaitAssertion(() => AssertScreen("shuttle-timer-round-restart", running: true));
        }
        else
        {
            Assert.That(shuttleXform.MapUid, Is.EqualTo(centcommMap));
        }
        //DS-14 end

        // Round should be ending now
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));

        server.CfgMan.SetCVar(CCVars.EmergencyShuttleDockTime, dockTime);
        pair.Server.CfgMan.SetCVar(CCVars.EmergencyShuttleEnabled, false);
        pair.Server.CfgMan.SetCVar(CCVars.GameMap, gameMap);
        //DS-14 start
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsEnabled, false);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsShuttleDelay, CCCCVars.RoundEndCreditsShuttleDelay.DefaultValue);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsFadeTime, CCCCVars.RoundEndCreditsFadeTime.DefaultValue);
        server.CfgMan.SetCVar(CCCCVars.RoundEndCreditsVoteTime, CCCCVars.RoundEndCreditsVoteTime.DefaultValue);
        server.CfgMan.SetCVar(CCCCVars.CentCommEnabled, oldCentCommEnabled);
        //DS-14 end
        await pair.CleanReturnAsync();

        //DS-14 start
        void AssertScreen(string text, bool running)
        {
            Assert.That(appearance.TryGetData<string>(screen, TextScreenVisuals.ScreenText, out var label), Is.True);
            Assert.That(label, Is.EqualTo(Loc.GetString(text)));
            Assert.That(appearance.TryGetData<TimeSpan>(screen, TextScreenVisuals.TargetTime, out var deadline), Is.True);
            Assert.That(deadline > timing.CurTime, Is.EqualTo(running));
        }
        //DS-14 end
    }
}
