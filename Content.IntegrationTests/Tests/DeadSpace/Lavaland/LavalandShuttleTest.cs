// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Lavaland;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.GameTicking;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Systems;
using Content.Shared.CCVar;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.DeadSpace.Lavaland;

[TestFixture]
[TestOf(typeof(LavalandShuttleSystem))]
public sealed class LavalandShuttleTest
{
    private static readonly ResPath Outpost = new("/Maps/_DeadSpace/Lavaland/LavaLandBase.yml");

    /// <summary>
    /// The shuttle starts at its reserved station dock, flies to the outpost's reserved dock and back, and nowhere else.
    /// </summary>
    [Test]
    [Ignore("The expedition shuttle is disabled in BaseStationShuttles for now.")]
    public async Task FliesOnlyBetweenStationAndOutpost()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { DummyTicker = true, Dirty = true, Destructive = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = server.System<SharedMapSystem>();
        var docking = server.System<DockingSystem>();
        var shuttles = server.System<ShuttleSystem>();

        server.CfgMan.SetCVar(CCVars.GameDummyTicker, false);
        server.CfgMan.SetCVar(CCVars.GameMap, "Saltern");
        server.CfgMan.SetCVar(CCVars.GridFill, true);
        await server.WaitPost(() => server.System<GameTicker>().RestartRound());
        await pair.RunTicksSync(25);

        EntityUid shuttle = default, home = default, console = default, outpost = default, beacon = default;
        MapId lava = default, other = default;

        await server.WaitAssertion(() =>
        {
            var station = entMan.AllComponentsList<StationLavalandShuttleComponent>().Single();
            shuttle = station.Component.Shuttle!.Value;
            home = server.System<StationSystem>().GetLargestGrid(station.Uid)!.Value;
            console = entMan.AllComponentsList<ShuttleConsoleComponent>()
                .Single(entry => server.Transform(entry.Uid).GridUid == shuttle).Uid;
            AssertDockedAtReservedDock(home);

            var lavaMap = map.CreateMap(out lava);
            entMan.AddComponent<LavalandMapComponent>(lavaMap);
            Assert.That(server.System<MapLoaderSystem>().TryLoadGrid(lava, Outpost, out var grid));
            outpost = grid!.Value.Owner;
            shuttles.TryAddFTLDestination(lava, true, false, true, out _);

            beacon = entMan.SpawnEntity(null, new EntityCoordinates(lavaMap, new Vector2(0, -180)));
            entMan.AddComponent<FTLBeaconComponent>(beacon);
            entMan.AddComponent<FTLDockingBeaconComponent>(beacon).TargetGrid = outpost;

            map.CreateMap(out other);
            shuttles.TryAddFTLDestination(other, true, false, false, out _);
        });

        // Somewhere off the route: refused.
        await server.WaitAssertion(() =>
        {
            RequestPosition(other);
            Assert.That(entMan.HasComponent<FTLComponent>(shuttle), Is.False);

            entMan.EventBus.RaiseLocalEvent(console, new ShuttleConsoleFTLBeaconMessage
            {
                UiKey = ShuttleConsoleUiKey.Key,
                Beacon = entMan.GetNetEntity(beacon),
                Angle = Angle.Zero,
                Actor = console,
            });
            Assert.That(entMan.HasComponent<FTLComponent>(shuttle), Is.True);
        });

        await WaitForArrival();
        await server.WaitAssertion(() =>
        {
            AssertDockedAtReservedDock(outpost);
            RequestPosition(server.Transform(home).MapID);
            Assert.That(entMan.HasComponent<FTLComponent>(shuttle), Is.True);
        });

        await WaitForArrival();
        await server.WaitAssertion(() => AssertDockedAtReservedDock(home));

        await pair.CleanReturnAsync();
        return;

        void RequestPosition(MapId target)
        {
            entMan.EventBus.RaiseLocalEvent(console, new ShuttleConsoleFTLPositionMessage
            {
                UiKey = ShuttleConsoleUiKey.Key,
                // In FTL range of wherever the shuttle is, so only the route can refuse it.
                Coordinates = new MapCoordinates(server.Transform(shuttle).Coordinates.Position, target),
                Angle = Angle.Zero,
                Actor = console,
            });
        }

        async Task WaitForArrival()
        {
            for (var i = 0; i < 120 && entMan.HasComponent<FTLComponent>(shuttle); i++)
            {
                await pair.RunSeconds(1);
            }

            Assert.That(entMan.HasComponent<FTLComponent>(shuttle), Is.False);
        }

        void AssertDockedAtReservedDock(EntityUid grid)
        {
            var docks = docking.GetDocks(shuttle)
                .Where(dock => dock.Comp.DockedWith != null)
                .Select(dock => dock.Comp.DockedWith!.Value)
                .ToList();

            Assert.That(docks, Is.Not.Empty);
            Assert.That(docks.All(dock => server.Transform(dock).GridUid == grid));
            Assert.That(docks.Any(dock =>
                entMan.TryGetComponent<PriorityDockComponent>(dock, out var priority) &&
                priority.Tag == LavalandShuttleSystem.DockTag.Id));
        }
    }
}
