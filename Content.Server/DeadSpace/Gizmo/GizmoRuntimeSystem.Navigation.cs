// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Power.Components;
using Content.Shared.Access.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Doors.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Power.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    private void SetMedicReverse(Device ent, bool reverse)
    {
        if (reverse)
        {
            if (HasComp<GizmoMedicComponent>(ent) && !HasComp<NoRotateOnMoveComponent>(ent))
                ent.Comp.ReverseLock = AddComp<NoRotateOnMoveComponent>(ent);
            return;
        }

        if (ent.Comp.ReverseLock is not { } rotation)
            return;
        ent.Comp.ReverseLock = null;
        if (!rotation.Deleted)
            RemComp(ent.Owner, rotation);
    }

    private void OnFlightMovement(Device ent, ref RefreshWeightlessModifiersEvent args)
    {
        if (!ent.Comp.Flying)
            return;

        args.WeightlessModifier = ent.Comp.Speed * (Comp<GizmoCaseComponent>(ent).Guard ? 0.5f : 1f);
        args.WeightlessAcceleration = 12f;
        args.WeightlessFriction = 15f;
        args.WeightlessFrictionNoInput = 40f;
    }

    private void UpdateFlight(Device ent, GizmoCaseComponent body)
    {
        if (body.Deploys != null)
            return;
        var r = ent.Comp;
        SetFlight(ent, r.Motor != "" && !r.Tripped && !r.Suspended && !r.OutOfPower &&
            !HasComp<InsideChargerComponent>(ent) && _mobState.IsAlive(ent));
    }

    private void SetFlight(Device ent, bool flying)
    {
        var r = ent.Comp;
        if (r.Flying == flying || !TryComp<PhysicsComponent>(ent, out var physics) ||
            !TryComp<FixturesComponent>(ent, out var fixtures))
            return;

        r.Flying = flying;
        if (flying)
        {
            EnsureComp<CanMoveInAirComponent>(ent);
            EnsureComp<MovementAlwaysTouchingComponent>(ent);
        }
        else
        {
            RemComp<CanMoveInAirComponent>(ent);
            RemComp<MovementAlwaysTouchingComponent>(ent);
        }
        _movement.RefreshWeightlessModifiers(ent);
        _physics.SetBodyStatus(ent, physics, flying ? BodyStatus.InAir : BodyStatus.OnGround);
        foreach (var (id, fixture) in fixtures.Fixtures)
        {
            if (!fixture.Hard)
                continue;
            if (flying)
                r.GroundCollision[id] = (fixture.CollisionLayer, fixture.CollisionMask);
            if (!r.GroundCollision.TryGetValue(id, out var ground))
                continue;
            _physics.SetCollisionMask(ent, id, fixture, flying ? (int) CollisionGroup.FlyingMobMask : ground.Mask, fixtures, physics);
            _physics.SetCollisionLayer(ent, id, fixture, flying ? (int) CollisionGroup.FlyingMobLayer : ground.Layer, fixtures, physics);
        }
        if (!flying)
            r.GroundCollision.Clear();
        _steering.Unregister(ent);
        r.NextDrive = TimeSpan.Zero;
    }

    private EntityUid? RouteKey(Device ent, EntityUid target, DoorComponent door)
    {
        if (Restricted(ent, "station"))
            return null;
        if (door.BumpOpen && _doors.HasAccess(target, ent.Owner, door))
            return ent.Owner;
        if (!Has(ent, GizmoPartRole.DoorControl, out var module) || !ent.Comp.Net.LinkedToProcessor(ent.Comp.Parts[module]) ||
            Attached(ent, RobotCard) is not { } card || !TryComp<AccessComponent>(card, out var access) || !access.Enabled ||
            !_access.IsAllowed(card, target))
            return null;
        return card;
    }

    private readonly Dictionary<EntityUid, List<Entity<DoorComponent>>> _routeDoors = new();
    private TimeSpan _refreshRouteDoors;

    private void RefreshRouteDoors(TimeSpan now)
    {
        if (now < _refreshRouteDoors)
            return;
        _refreshRouteDoors = now + TimeSpan.FromSeconds(1);
        _routeDoors.Clear();
        var doors = EntityQueryEnumerator<DoorComponent, TransformComponent>();
        while (doors.MoveNext(out var uid, out var door, out var transform))
        {
            if (!transform.Anchored || transform.GridUid is not { } grid)
                continue;
            if (!_routeDoors.TryGetValue(grid, out var list))
                _routeDoors[grid] = list = new();
            list.Add((uid, door));
        }
    }

    private void ScanDoors(Device ent)
    {
        var r = ent.Comp;
        var now = _timing.CurTime;
        if (now < r.NextDoorScan)
            return;
        r.NextDoorScan = now + TimeSpan.FromSeconds(1);
        r.Doors = null;
        if (!r.AutoDoors || Transform(ent).GridUid is not { } grid)
            return;
        RefreshRouteDoors(now);
        var usable = new Dictionary<(EntityUid, Vector2i), EntityUid>();
        if (_routeDoors.TryGetValue(grid, out var doors) && !Restricted(ent, "station"))
        {
            foreach (var target in doors)
            {
                if (target.Comp.Deleted || TerminatingOrDeleted(target))
                    continue;
                var xform = Transform(target);
                if (xform.GridUid != grid || !xform.Anchored || target.Comp.State == DoorState.Welded ||
                    TryComp<DoorBoltComponent>(target, out var bolts) && _doors.IsBolted(target, bolts) ||
                    TryComp<ApcPowerReceiverComponent>(target, out var power) && !power.Powered ||
                    RouteKey(ent, target, target.Comp) == null)
                    continue;
                usable[(grid, xform.LocalPosition.Floored())] = target.Owner;
            }
        }
        r.Doors = usable;
    }

    private void OpenRouteDoor(Device ent)
    {
        var r = ent.Comp;
        var target = r.WaitingDoor;
        r.WaitingDoor = null;
        if (!r.AutoDoors || r.Drive == GizmoDriveMode.Stop || r.Tripped || target is not { } uid ||
            !TryComp<DoorComponent>(uid, out var door) || door.State is DoorState.Open or DoorState.Opening)
            return;
        if (RouteKey(ent, uid, door) is { } key && _interact.InRangeUnobstructed(ent.Owner, uid) &&
            _doors.TryOpen(uid, door, key, quiet: true))
        {
            r.NavigationError = "";
            return;
        }
        r.NavigationError = "NO_ACCESS";
        r.NextDoorScan = r.NextDrive = TimeSpan.Zero;
        r.Doors = null;
        _steering.Unregister(ent);
    }
}
