// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Power.Components;
using Content.Shared.Power;

namespace Content.Server.Power.EntitySystems;

internal sealed partial class PowerMonitoringConsoleSystem
{
    internal sealed class GridReading
    {
        public double Generation;
        public double Consumption;
        public double Discharge;
        public int Apcs;
        public int Overloaded;
        public double Charge;
        public int Batteries;
    }

    private readonly Dictionary<EntityUid, GridReading> _gizmoGrids = new();
    private TimeSpan _gizmoRefresh;

    internal GridReading? ReadGizmoGrid(EntityUid grid, TimeSpan now)
    {
        if (now < _gizmoRefresh)
            return _gizmoGrids.GetValueOrDefault(grid);
        _gizmoRefresh = now + TimeSpan.FromSeconds(2);
        _gizmoGrids.Clear();
        GridReading Reading(EntityUid id)
        {
            if (!_gizmoGrids.TryGetValue(id, out var reading))
                _gizmoGrids[id] = reading = new GridReading();
            return reading;
        }

        var consumers = EntityQueryEnumerator<PowerConsumerComponent, TransformComponent>();
        while (consumers.MoveNext(out var uid, out var consumer, out var transform))
        {
            if (transform.Anchored && transform.GridUid is { } id && !HasComp<PowerMonitoringDeviceComponent>(uid))
                Reading(id).Consumption += consumer.DrawRate;
        }

        var devices = EntityQueryEnumerator<PowerMonitoringDeviceComponent, TransformComponent>();
        while (devices.MoveNext(out var uid, out var device, out var transform))
        {
            if (!transform.Anchored || transform.GridUid is not { } id ||
                device.IsCollectionMasterOrChild && !device.IsCollectionMaster)
                continue;
            var reading = Reading(id);
            var stats = GetPowerStats(uid, device);
            reading.Generation += stats.PowerSupplied;
            reading.Consumption += stats.PowerUsage;
            reading.Discharge += stats.BatteryUsage;
        }

        var controllers = EntityQueryEnumerator<ApcComponent, TransformComponent>();
        while (controllers.MoveNext(out var uid, out var controller, out var transform))
        {
            if (!transform.Anchored || transform.GridUid is not { } id)
                continue;
            var reading = Reading(id);
            reading.Apcs++;
            if (controller.TripFlag || controller.TripStartTime.HasValue)
                reading.Overloaded++;
            if (GetBatteryLevel(uid) is not { } level)
                continue;
            reading.Charge += level * 100;
            reading.Batteries++;
        }
        return _gizmoGrids.GetValueOrDefault(grid);
    }
}
