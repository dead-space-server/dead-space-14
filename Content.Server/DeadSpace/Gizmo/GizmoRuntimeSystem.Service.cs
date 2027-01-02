// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Access.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Doors.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Power.Components;
using Content.Shared.SurveillanceCamera.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Robot = Robust.Shared.GameObjects.Entity<Content.Shared.DeadSpace.Gizmo.Components.GizmoCaseComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private SharedToolSystem _tools = default!;
    private const string PulseTool = "Pulsing";
    private const string RobotCard = "gizmo_robot_id";

    private bool Researcher(Robot robot, EntityUid user) =>
        _caseAccess.IsOpenFor(robot.Comp, user) ||
        _idCard.TryFindIdCard(user, out var card) && _caseAccess.HasResearchAccess(card.Owner);

    private bool MayFold(Robot robot, EntityUid user) =>
        !TerminatingOrDeleted(robot) && InReach(user, robot) &&
        (!TryComp<Content.Shared.Buckle.Components.StrapComponent>(robot, out var strap) || strap.BuckledEntities.Count == 0) &&
        _itemSlots.GetItemOrNull(robot, robot.Comp.MmiSlot) == null &&
        (!TryComp<GizmoRuntimeComponent>(robot, out var runtime) ||
            !PilotedByMind(robot) && (runtime.Operator == user || Researcher(robot, user)));

    private void AddCardControls(Robot robot, GizmoRuntimeComponent runtime, GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;
        bool CanService() => !TerminatingOrDeleted(robot) && TryComp<GizmoRuntimeComponent>(robot, out var current) &&
            current == runtime && InReach(user, robot) && (runtime.Operator == user || _caseAccess.IsOpenFor(robot.Comp, user));

        if (CanService() && (Attached(robot, RobotCard) != null ||
            robot.Comp.Kind == GizmoCaseKind.Robot && Has((robot, runtime), GizmoPartRole.DoorControl, out _) ||
            Has((robot, runtime), GizmoPartRole.Machine, out _) || Has((robot, runtime), GizmoPartRole.StationLink, out _)))
        {
            if (Attached(robot, RobotCard) is { } inserted)
            {
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("gizmo-robot-eject-id"),
                    Act = () =>
                    {
                        if (CanService() && Attached(robot, RobotCard) == inserted &&
                            _container.TryGetContainer(robot, RobotCard, out var bin) && _container.Remove(inserted, bin))
                            _hands.TryPickupAnyHand(user, inserted);
                    },
                });
            }
            else if (_hands.GetActiveItem(user) is { } held && HasComp<IdCardComponent>(held))
            {
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("gizmo-robot-load-id"),
                    Act = () =>
                    {
                        if (CanService() && _hands.GetActiveItem(user) == held && Attached(robot, RobotCard) == null)
                            _container.Insert(held, _container.EnsureContainer<ContainerSlot>(robot, RobotCard));
                    },
                });
            }
        }
    }

    private void AddRobotControls(Robot robot, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryComp<GizmoRuntimeComponent>(robot, out var runtime))
            return;
        var user = args.User;
        if (Researcher(robot, user))
        {
            var stop = !runtime.Suspended;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString(stop ? "gizmo-robot-halt" : "gizmo-robot-resume"),
                Act = () =>
                {
                    if (!Researcher(robot, user) || !InReach(user, robot) ||
                        !TryComp<GizmoRuntimeComponent>(robot, out var live) || live != runtime || live.Suspended == stop)
                        return;
                    live.Suspended = stop;
                    if (stop)
                        HaltRobot((robot, live));
                    else
                        live.PendingStart = true;
                    _adminLog.Add(LogType.Action, LogImpact.Medium,
                        $"{ToPrettyString(user):user} set emergency stop on {ToPrettyString(robot):robot} to {stop}");
                },
            });
        }
        if (runtime.Operator != user && !_caseAccess.IsOpenFor(robot.Comp, user))
            return;

        if (Attached(robot, RobotCard) != null)
            return;
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(robot).Coordinates, 2f, _mobs);
        foreach (var mob in _mobs)
        {
            var recipient = mob.Owner;
            if (recipient == robot.Owner || recipient == runtime.Operator || !HasComp<ActorComponent>(recipient) ||
                !_mobState.IsAlive(recipient) || !InReach(robot, recipient))
                continue;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-robot-transfer", ("name", Name(recipient))),
                Act = () =>
                {
                    if (!CanService() || !HasComp<ActorComponent>(recipient) || !_mobState.IsAlive(recipient) ||
                        !InReach(robot, recipient) || Attached(robot, RobotCard) != null)
                        return;
                    HaltRobot((robot, runtime));
                    runtime.Operator = recipient;
                    runtime.Pointed = null;
                    runtime.PointLocation = null;
                    runtime.Target = null;
                    runtime.PendingStart = true;
                    _popup.PopupEntity(Loc.GetString("gizmo-robot-control"), robot, recipient);
                    _adminLog.Add(LogType.Action, LogImpact.Medium,
                        $"{ToPrettyString(user):user} transferred {ToPrettyString(robot):robot} to {ToPrettyString(recipient):recipient}");
                },
            });
        }

        bool CanService() => !TerminatingOrDeleted(robot) && TryComp<GizmoRuntimeComponent>(robot, out var current) &&
            current == runtime && InReach(user, robot) && (runtime.Operator == user || _caseAccess.IsOpenFor(robot.Comp, user));
    }

    private void HaltRobot(Device ent)
    {
        var r = ent.Comp;
        r.Drive = GizmoDriveMode.Stop;
        r.Arrived = false;
        r.Timers.Clear();
        r.Delays.Clear();
        r.Blink = 0;
        _light.SetEnabled(r.Beam ?? ent.Owner, false);
        r.ArmAction = "";
        r.FinishArm = TimeSpan.Zero;
        _steering.Unregister(ent);
        if (_pulling.GetPulling(ent) is { } item && TryComp<PullableComponent>(item, out var pullable))
            _pulling.TryStopPull(item, pullable, ent);
        _queue.RemoveAll(e => e.Runtime == r);
        r.Queued = 0;
    }

    private void DiagnoseRobot(Robot robot, EntityUid user)
    {
        if (!TryComp<GizmoRuntimeComponent>(robot, out var r))
        {
            _popup.PopupEntity(Loc.GetString("gizmo-case-no-board"), robot, user);
            return;
        }

        string Describe(EntityUid? uid) => uid is { } id && !TerminatingOrDeleted(id) ? Name(id) : "-";
        var condition = Comp<GizmoBoardComponent>(r.Board).Condition;
        var parts = string.Join(", ", r.Parts.Select(p => p.Key +
            (condition.TryGetValue(p.Key, out var health) ? $" ({health}%)" : "") + (!r.Net.Powered[p.Value] ? " (0V)" :
            r.Net.Protos[p.Value]?.Role is GizmoPartRole.Battery or GizmoPartRole.Processor ||
            r.Net.LinkedToProcessor(p.Value) ? "" : " (-)")));
        var status = r.Suspended ? "STOP" : r.OutOfPower ? "0%" : r.Tripped ? "FUSE" :
            r.Faults > MaxFaults ? "HALT" : r.Drive.ToString();
        _popup.PopupEntity(Loc.GetString("gizmo-robot-report", ("mode", status), ("owner", Describe(r.Operator)),
            ("target", Describe(r.Target)), ("point", r.BeaconIndex), ("parts", parts),
            ("charge", HasComp<GizmoChargingComponent>(robot) ? ReadCharge((robot, r), "").ToString() + "%" : "-"),
            ("error", r.LastError.Length > 0 ? r.LastError : r.Error.Length > 0 ? r.Error : "-")), robot, user);
    }

    private void UseRobotCard(Device ent, EntityUid card, string mode)
    {
        if (mode is not ("open" or "close" or "toggle") ||
            !Has(ent, GizmoPartRole.DoorControl, out var module) || !ent.Comp.Net.LinkedToProcessor(ent.Comp.Parts[module]) ||
            !TryComp<AccessComponent>(card, out var access) || !access.Enabled ||
            ValidTarget(ent, TouchRange) is not { } target || !InReach(ent, target) ||
            !TryComp<DoorComponent>(target, out var door) || !_access.IsAllowed(card, target) || !Ready(ent, "door", 0.5f))
            return;
        var open = mode == "open" || mode == "toggle" && door.State == DoorState.Closed;
        if (open ? _doors.TryOpen(target, door, card) : _doors.TryClose(target, door, card))
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(ent):robot} used {mode} on {ToPrettyString(target):door} with {ToPrettyString(card):card}");
    }

    private void InstallRobotEquipment(Device ent)
    {
        var body = Comp<GizmoCaseComponent>(ent);
        if (body.Kind != GizmoCaseKind.Robot || body.Deploys != null)
            return;
        InstallRobotArm(ent);
        if (!body.FlightEngine && !ent.Comp.Roles.ContainsKey(GizmoPartRole.Charger) || HasComp<BatteryComponent>(ent))
            return;
        var cell = EnsureComp<BatteryComponent>(ent);
        EnsureComp<GizmoChargingComponent>(ent);
        _battery.SetMaxCharge((ent, cell), body.ChargeCapacity);
        var charge = Comp<GizmoBoardComponent>(ent.Comp.Board).StoredCharge ?? body.ChargeCapacity;
        _battery.SetCharge((ent, cell), charge);
        ent.Comp.OutOfPower = charge <= 0;
    }

    private void RemoveRobotEquipment(Device ent)
    {
        SetFlight(ent, false);
        RemoveRobotArm(ent);
        if (_container.TryGetContainer(ent, RobotCard, out var bin))
            _container.EmptyContainer(bin);
        if (!RemComp<GizmoChargingComponent>(ent))
            return;
        if (TryComp<GizmoBoardComponent>(ent.Comp.Board, out var board) && TryComp<BatteryComponent>(ent, out var cell))
            board.StoredCharge = _battery.GetCharge((ent, cell));
        RemComp<BatteryComponent>(ent);
    }

    private void UpdateCharge(Device ent, TimeSpan now)
    {
        var r = ent.Comp;
        if (now < r.NextDrain || !HasComp<GizmoChargingComponent>(ent) || !TryComp<BatteryComponent>(ent, out var cell))
            return;
        r.NextDrain = now + TimeSpan.FromSeconds(1);
        if (!r.Suspended && !HasComp<InsideChargerComponent>(ent) && (r.Flying || r.Drive != GizmoDriveMode.Stop))
            _battery.UseCharge((ent, cell), (r.Flying ? r.Drive == GizmoDriveMode.Stop ? 0.35f : 1.5f : 1f) * r.Efficiency);
        var charge = _battery.GetCharge((ent, cell));
        if (TryComp<GizmoBoardComponent>(r.Board, out var board))
            board.StoredCharge = charge;
        if (charge <= 0 && !r.ReserveUsed && r.Hardware.Contains("BackupCell") &&
            TryComp<GizmoBoardComponent>(r.Board, out var saved) && !saved.BackupUsed)
        {
            saved.BackupUsed = r.ReserveUsed = true;
            _battery.SetCharge((ent, cell), 60f);
            saved.StoredCharge = charge = 60f;
        }
        if (_battery.GetChargeLevel((ent, cell)) > 0.95f && TryComp<GizmoBoardComponent>(r.Board, out var charged))
            charged.BackupUsed = r.ReserveUsed = false;
        var empty = charge <= 0;
        if (empty == r.OutOfPower)
            return;
        r.OutOfPower = empty;
        if (empty)
            HaltRobot(ent);
        else
            r.PendingStart = true;
    }

    private GizmoValue ReadCharge(Device ent, string field)
    {
        if (!HasComp<GizmoChargingComponent>(ent) || !TryComp<BatteryComponent>(ent, out var cell))
            return GizmoValue.Zero;
        return field == "docked" ? Flag(HasComp<InsideChargerComponent>(ent)) :
            new GizmoValue(Math.Ceiling(_battery.GetChargeLevel((ent, cell)) * 100));
    }
}
