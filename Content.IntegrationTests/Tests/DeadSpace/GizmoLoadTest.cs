// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Linq;
using Content.Server.DeadSpace.Gizmo;
using Content.Server.Gravity;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Gravity;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test, Explicit]
    public async Task GizmoLoad()
    {
        await RunGizmoLoad(true);
        await RunGizmoLoad(false);
    }

    private static async Task RunGizmoLoad(bool addressed)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var grid = map.Grid;
        var sampler = server.System<GizmoTickSamplerSystem>();
        var rate = server.ResolveDependency<IGameTiming>().TickRate;
        var devices = new List<EntityUid>();
        var movers = new List<EntityUid>();
        var radios = new List<GizmoRuntimeComponent>();
        EntityCoordinates Cell(int x, int y) => new(grid.Owner, x + 0.5f, y + 0.5f);
        EntityUid user = default;
        await server.WaitAssertion(() =>
        {
            server.System<GravitySystem>().EnableGravity(grid, entities.EnsureComponent<GravityComponent>(grid));
            var ground = server.System<SharedMapSystem>();
            for (var x = -12; x <= 12; x++)
            for (var y = -12; y <= 12; y++)
                ground.SetTile(grid.Owner, grid.Comp, Cell(x, y), map.Tile.Tile);
            user = entities.SpawnAtPosition("MobHuman", Cell(0, 0));
        });
        foreach (var count in new[] { 0, 32, 64, 128, 256 })
        {
            await server.WaitAssertion(() =>
            {
                while (devices.Count < count)
                {
                    var i = devices.Count;
                    var slot = i % 8;
                    var at = Cell(i % 16 - 8, i / 16 - 8);
                    var chassis = slot switch
                    {
                        0 => "GizmoRobot",
                        1 => "GizmoDroneManta",
                        2 or 3 => "GizmoWallPanel",
                        4 => "GizmoCaseServer",
                        _ => "GizmoCaseHandheld",
                    };
                    var device = entities.SpawnAtPosition(chassis, at);
                    devices.Add(device);
                    if (slot is 2 or 3 or 4)
                        server.System<SharedTransformSystem>().AnchorEntity(device);
                    if (slot is 2 or 3)
                        entities.EnsureComponent<Content.Shared.Wall.WallMountComponent>(device);
                    const string clock = "on tick beats = beats + 1 ";
                    var next = slot == 6 ? i - 2 : i + 1;
                    var address = addressed ? $"on start write wifi1 \"address\" \"unit{i}\" write wifi1 \"to\" \"unit{next}\" end " : "";
                    var board = slot switch
                    {
                        0 or 1 => Board(entities, at, "on start drive motor1 wander end " + clock + "end", ("Motor", "motor1")),
                        2 or 3 => Board(entities, at, clock + "charge = beats % 100 end"),
                        4 or 5 or 6 => Board(entities, at, address + clock + "send wifi1 \"status\" end on signal wifi1 replies = replies + 1 end", ("Wireless", "wifi1")),
                        _ => Board(entities, at, clock + "roster = read(eye1, \"names\") end", ("ViewSensor", "eye1")),
                    };
                    if (slot is 2 or 3)
                        entities.GetComponent<GizmoBoardComponent>(board).Interface = GizmoLayout.Sample;
                    Assert.That(server.System<ItemSlotsSystem>().TryInsert(device, "gizmo_board", board, user), Is.True, chassis);
                    var runtime = entities.GetComponent<GizmoRuntimeComponent>(device);
                    Assert.That(runtime.Vm, Is.Not.Null, chassis + " " + runtime.LastError);
                    if (slot < 2)
                        movers.Add(device);
                    if (slot is 4 or 5 or 6)
                        radios.Add(runtime);
                }
            });
            await server.WaitRunTicks(rate * 3);
            var positions = new List<EntityCoordinates>();
            var replies = new List<double>();
            var baseline = new List<double>();
            var sent = 0;
            var dropped = 0;
            GizmoRuntimeComponent Runtime(EntityUid uid) => entities.GetComponent<GizmoRuntimeComponent>(uid);
            double Read(GizmoRuntimeComponent device, string key) => device.Vm.Variables.TryGetValue(key, out var value) ? value.AsNumber() : 0;
            await server.WaitAssertion(() =>
            {
                positions.AddRange(movers.Select(uid => entities.GetComponent<TransformComponent>(uid).Coordinates));
                baseline.AddRange(devices.Select(uid => Read(Runtime(uid), "beats")));
                replies.AddRange(radios.Select(device => Read(device, "replies")));
                sent = radios.Sum(device => device.Sent);
                dropped = devices.Sum(uid => Runtime(uid).Dropped);
                sampler.Begin();
            });
            await server.WaitRunTicks(rate * 15 + 1);
            await server.WaitAssertion(() =>
            {
                sampler.Active = false;
                var times = sampler.Times.Order().ToArray();
                var budget = 1000d / rate;
                double Percentile(double p) => times[(int) Math.Ceiling(p * times.Length) - 1];
                var moved = movers.Where((uid, i) => entities.GetComponent<TransformComponent>(uid).Coordinates != positions[i]).Count();
                var healthy = devices.Where((uid, i) => Read(Runtime(uid), "beats") > baseline[i] && Runtime(uid).LastError == "").Count();
                var received = radios.Select((device, i) => Read(device, "replies") - replies[i]).DefaultIfEmpty().ToArray();
                var tx = radios.Sum(device => device.Sent) - sent;
                var lost = devices.Sum(uid => Runtime(uid).Dropped) - dropped;
                var alloc = sampler.Bytes / times.Length;
                TestContext.Out.WriteLine(FormattableString.Invariant($"GZMLOAD|{addressed}|{count}|{rate}|{times.Length}|{times.Average():F4}|{Percentile(0.5):F4}|{Percentile(0.95):F4}|{Percentile(0.99):F4}|{times.Last():F4}|{times.Count(t => t > budget)}|{alloc}|{healthy}|{moved}|{tx}|{received.Sum()}|{received.Min()}|{received.Max()}|{lost}"));
                Assert.That(times.Length, Is.EqualTo(rate * 15));
                Assert.That(healthy, Is.EqualTo(count), string.Join(", ", devices.Select(uid => Runtime(uid).LastError).Distinct()));
                if (count > 0)
                {
                    Assert.That(moved, Is.Positive);
                    Assert.That(tx, Is.Positive);
                    Assert.That(received.Min(), Is.Positive, "No receiver should starve under sustained traffic");
                    if (addressed)
                    {
                        Assert.That(lost, Is.Zero);
                        Assert.That(received.Sum(), Is.EqualTo(tx).Within(radios.Count));
                    }
                }
            });
        }
        if (addressed)
        {
            await server.WaitAssertion(() =>
            {
                var prototypes = server.ResolveDependency<Robust.Shared.Prototypes.IPrototypeManager>();
                var games = Enumerable.Range(0, 8)
                    .Select(index => new GizmoMatch(entities.SpawnAtPosition("GizmoGameCartridge", map.GridCoords),
                        GizmoGameDocument.Example, prototypes, index))
                    .ToArray();
                var times = new double[240];
                var figures = 0;
                var start = GC.GetAllocatedBytesForCurrentThread();
                for (var frame = 0; frame < times.Length; frame++)
                {
                    var stamp = Stopwatch.GetTimestamp();
                    foreach (var game in games)
                    {
                        game.Advance();
                        for (var i = 1; i <= 8; i++)
                            figures += game.Snapshot(i <= 2 ? i : 0, 0).Figures.Length;
                    }
                    times[frame] = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                }
                var bytes = GC.GetAllocatedBytesForCurrentThread() - start;
                Array.Sort(times);
                TestContext.Out.WriteLine(FormattableString.Invariant($"GZMGAME|{times.Length}|{times.Average():F4}|{times[227]:F4}|{times[^1]:F4}|{bytes / times.Length}|{figures}"));
                Assert.That(games.Any(game => game.Failed), Is.False);
                Assert.That(figures, Is.EqualTo(times.Length * 8 * 8 * 2));
            });
        }
        await pair.CleanReturnAsync();
    }
}

public sealed class GizmoTickSamplerSystem : EntitySystem
{
    public readonly List<double> Times = new(2048);
    public bool Active;
    public long Bytes;
    private long _stamp;
    private long _allocated;

    public void Begin()
    {
        Times.Clear();
        _stamp = 0;
        Active = true;
    }

    public override void Update(float frameTime)
    {
        if (!Active)
            return;
        var stamp = Stopwatch.GetTimestamp();
        if (_stamp != 0)
            Times.Add(Stopwatch.GetElapsedTime(_stamp, stamp).TotalMilliseconds);
        else
            _allocated = GC.GetAllocatedBytesForCurrentThread();
        Bytes = GC.GetAllocatedBytesForCurrentThread() - _allocated;
        _stamp = stamp;
    }
}
