// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.Atmos.Piping.Unary.Components;
using Content.Server.Cargo.Components;
using Content.Server.Power.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Monitor;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Disposal.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Labels.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Pinpointer;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Maths;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed record GizmoCycle(EntityUid Door, EntityUid Other, EntityUid Pump, bool Enabled, float Pressure,
    VentPumpDirection Direction, VentPressureBound Checks, TimeSpan Deadline);

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private EmergencyShuttleSystem _evacuation = default!;
    private readonly Dictionary<EntityUid, EntityUid> _busyVents = new();

    private string ShuttlePhase(string last)
    {
        if (_evacuation.GizmoDeparted)
            return "departed";
        if (_evacuation.EmergencyShuttleArrived)
            return "boarding";
        if (_round.ShuttleTimeLeft != null)
            return "called";
        return last is "called" or "cancelled" ? "cancelled" : "idle";
    }

    private static string OrderState(CargoOrderData order) =>
        order.NumDispatched >= order.OrderQuantity ? "fulfilled" : order.NumDispatched > 0 ? "partial" :
            order.Approved ? "approved" : "pending";

    private string RoomLabel(EntityUid id)
    {
        var transform = Transform(id);
        var position = _transform.GetWorldPosition(id);
        var marker = _lookup.GetEntitiesInRange<NavMapBeaconComponent>(transform.Coordinates, 12f)
            .Where(b => b.Comp.Enabled && Transform(b).GridUid == transform.GridUid)
            .MinBy(b => Vector2.DistanceSquared(_transform.GetWorldPosition(b), position));
        var label = marker.Comp?.Text ?? $"{Name(id)} {transform.LocalPosition.X:F0} {transform.LocalPosition.Y:F0}";
        return GizmoInterpreter.Clip(label);
    }

    private string FireState(EntityUid id) =>
        TryComp<AtmosAlarmableComponent>(id, out var receiver) && _alarmNetwork.TryGetHighestAlert(id, out var level, receiver)
            ? level.Value.ToString().ToLowerInvariant() : "normal";

    private string MailRecipient(DisposalUnitComponent disposal)
    {
        var address = "";
        foreach (var item in disposal.Container.ContainedEntities)
        {
            if (HasComp<MobStateComponent>(item) || !TryComp<LabelComponent>(item, out var label) ||
                !label.Examinable || label.CurrentLabel?.Trim() is not { Length: > 0 and <= 64 } text ||
                address != "" && text != address)
                return "";
            address = text;
        }
        return address;
    }

    private bool Watchable(Device dev, EntityUid id, EntityUid? card)
    {
        if (TerminatingOrDeleted(id) || Restricted(dev, "station") || !InReach(dev, id) ||
            _container.IsEntityInContainer(id) || TryComp<ApcPowerReceiverComponent>(id, out var power) && !power.Powered)
            return false;
        var access = card is { } key && _access.IsAllowed(key, id) && TryComp<AccessComponent>(key, out var data) &&
            data.Enabled ? data : null;
        if (HasComp<AccessReaderComponent>(id) && access == null)
            return false;
        if (HasComp<DisposalUnitComponent>(id))
            return Module(dev, Role.Machine, out _);
        return Module(dev, Role.StationLink, out _) && access != null &&
            (HasComp<FireAlarmComponent>(id) && access.Tags.Contains("Engineering") ||
             HasComp<CargoOrderConsoleComponent>(id) && access.Tags.Contains("Cargo"));
    }

    private void MachineTick(Device dev)
    {
        var r = dev.Comp;
        if (r.LastShuttle != "" && !Restricted(dev, "station") && Module(dev, Role.StationLink, out _))
        {
            var phase = ShuttlePhase(r.LastShuttle);
            if (phase != r.LastShuttle)
                Enqueue(dev, Ev.Event, "evac", "value", new V(r.LastShuttle = phase));
        }
        if (r.WatchedMachine is not { } target || !SpendGlobal(ref _scansRemaining))
            return;
        if (!Watchable(dev, target, Attached(dev, RobotCard)))
        {
            r.WatchedMachine = null;
            r.SeenOrders = null;
            Enqueue(dev, Ev.Event, "offline");
            return;
        }
        if (TryComp<DisposalUnitComponent>(target, out var unit))
        {
            var next = unit.Container.ContainedEntities.FirstOrDefault().ToString() + "/" + unit.Container.ContainedEntities.Count;
            if (next != r.LastSignal && unit.Container.ContainedEntities.Count > 0)
                Enqueue(dev, Ev.Event, "arrival", "value", new V(MailRecipient(unit)), target);
            r.LastSignal = next;
            return;
        }
        if (HasComp<FireAlarmComponent>(target))
        {
            var next = FireState(target);
            if (next != r.LastSignal && (next != "normal" || r.LastSignal != ""))
                Enqueue(dev, Ev.Event, next == "normal" ? "clear" : "fire", "value", new V(RoomLabel(target)), target);
            r.LastSignal = next;
            return;
        }
        if (!TryComp<StationCargoOrderDatabaseComponent>(_station.GetOwningStation(target), out var db))
            return;
        var orders = new Dictionary<int, string>();
        var tracked = new Dictionary<int, CargoOrderData>();
        foreach (var order in db.AllOrders.Take(128))
        {
            tracked[order.OrderId] = order;
            orders[order.OrderId] = OrderState(order);
        }
        if (r.SeenOrders is { } previous)
        {
            foreach (var (number, state) in orders)
                if (previous.GetValueOrDefault(number) != state)
                    Enqueue(dev, Ev.Event, "order", "value", new V($"{number} {state}"));
            foreach (var (number, state) in previous)
                if (!orders.ContainsKey(number) && state != "fulfilled")
                {
                    var final = r.TrackedOrders.TryGetValue(number, out var item) && OrderState(item) == "fulfilled"
                        ? "fulfilled" : "removed";
                    Enqueue(dev, Ev.Event, "order", "value", new V($"{number} {final}"));
                }
        }
        r.SeenOrders = orders;
        r.TrackedOrders = tracked;
    }

    private bool BeginCycle(Device dev, EntityUid first, EntityUid other, EntityUid vent, bool exit)
    {
        if (dev.Comp.Cycle != null || first == other || !TryComp<DoorComponent>(other, out _) ||
            !TryComp<GasVentPumpComponent>(vent, out var pump) || !InReach(dev, vent) || !InReach(dev, other) ||
            !Transform(vent).Anchored || Transform(vent).GridUid is not { } grid ||
            Transform(first).GridUid != grid || Transform(other).GridUid != grid ||
            !_busyVents.TryAdd(vent, dev.Owner))
            return false;
        dev.Comp.Cycle = new GizmoCycle(exit ? other : first, exit ? first : other, vent, pump.Enabled,
            pump.ExternalPressureBound, pump.PumpDirection, pump.PressureChecks, _timing.CurTime + TimeSpan.FromSeconds(45));
        dev.Comp.CycleState = "closing";
        return true;
    }

    private void EndCycle(Device dev, string state)
    {
        if (dev.Comp.Cycle is not { } cycle)
            return;
        _busyVents.Remove(cycle.Pump);
        if (TryComp<GasVentPumpComponent>(cycle.Pump, out var vent) && dev.Comp.CycleState == "equalizing")
        {
            vent.Enabled = cycle.Enabled;
            vent.ExternalPressureBound = cycle.Pressure;
            vent.PumpDirection = cycle.Direction;
            vent.PressureChecks = cycle.Checks;
            vent.IsDirty = true;
        }
        dev.Comp.Cycle = null;
        dev.Comp.CycleState = state;
        Enqueue(dev, Ev.Event, "cycle", "value", new V(state));
    }

    private void CycleTick(Device dev)
    {
        if (dev.Comp.Cycle is not { } job || !Ready(dev, "cycle.step", 0.3f))
            return;
        if (_timing.CurTime > job.Deadline || Restricted(dev, "station") || !Module(dev, Role.StationLink, out _) ||
            Attached(dev, RobotCard) is not { } key || !TryComp<AccessComponent>(key, out var card) ||
            !card.Enabled || !card.Tags.Contains("Atmospherics") || !_access.IsAllowed(key, job.Pump) ||
            !TryComp<GasVentPumpComponent>(job.Pump, out var vent) ||
            !TryComp<DoorComponent>(job.Door, out var door) || !TryComp<DoorComponent>(job.Other, out var opposite) ||
            !InReach(dev, job.Pump) || !InReach(dev, job.Door) || !InReach(dev, job.Other) ||
            !Transform(job.Pump).Anchored || Transform(job.Pump).GridUid is not { } grid ||
            Transform(job.Door).GridUid != grid || Transform(job.Other).GridUid != grid ||
            RouteKey(dev, job.Door, door) is not { } user || RouteKey(dev, job.Other, opposite) is not { } actor)
        {
            EndCycle(dev, "failed");
            return;
        }
        if (opposite.State != DoorState.Closed || door.State != DoorState.Closed)
        {
            if (dev.Comp.CycleState == "equalizing")
            {
                EndCycle(dev, "failed");
                return;
            }
            if (opposite.State == DoorState.Open)
                _doors.TryClose(job.Other, opposite, actor);
            if (door.State == DoorState.Open)
                _doors.TryClose(job.Door, door, user);
            return;
        }
        var xform = Transform(job.Door);
        var tile = xform.LocalPosition.Floored();
        var delta = tile - Transform(job.Pump).LocalPosition.Floored();
        if (Math.Abs(delta.X) + Math.Abs(delta.Y) != 1)
        {
            EndCycle(dev, "failed");
            return;
        }
        var pressure = _atmos.GetTileMixture(grid, xform.MapUid, tile + delta, false)?.Pressure ?? 0;
        var inside = _atmos.GetContainingMixture(job.Pump)?.Pressure ?? 0;
        if (Math.Abs(pressure - inside) <= 5)
        {
            EndCycle(dev, _doors.TryOpen(job.Door, door, user, quiet: true) ? "done" : "failed");
            return;
        }
        dev.Comp.CycleState = "equalizing";
        vent.Enabled = true;
        vent.PumpDirection = inside < pressure ? VentPumpDirection.Releasing : VentPumpDirection.Siphoning;
        vent.PressureChecks = VentPressureBound.ExternalBound;
        vent.ExternalPressureBound = pressure;
        vent.IsDirty = true;
    }
}
