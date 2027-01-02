// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Movement.Components;
using Robust.Shared.Map;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private sealed class Pilot(GizmoWidget input, Device? robot, int revision)
    {
        public readonly GizmoWidget Input = input;
        public readonly Device? Robot = robot;
        public readonly int Revision = revision;
        public NoRotateOnMoveComponent? Lock;
        public TimeSpan Until;
        public int Keys;
        public int Angle = -1;
        public bool Moving;
    }

    private readonly Dictionary<EntityUid, Pilot> _pilots = new();
    private readonly List<(Viewer View, EntityUid User)> _expiredControls = new();
    private TimeSpan _nextControl;

    private bool CanDrive(Device robot, EntityUid user) =>
        robot.Comp.Operator == user && !PilotedByMind(robot) && !Restricted(robot, "move") &&
        !robot.Comp.DebugPaused && !Transform(robot).Anchored && Module(robot, GizmoPartRole.Motor, out _);

    private void PilotInput(EntityUid tile, Viewer view, EntityUid user, GizmoWidget input, string text)
    {
        if (text == "stop")
        {
            StopPilot(view, user);
            return;
        }

        var now = _timing.CurTime;
        if (view.NextPilot > now)
            return;
        view.NextPilot = now + TimeSpan.FromSeconds(0.05);
        var parts = text.Split(',');
        if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var keys) ||
            keys < 0 || keys >= 1 << GizmoRemote.Keys.Length ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var angle) || angle is < 0 or >= 360)
            return;

        if (view.Control == null)
        {
            Device? target = null;
            if (input.Direct)
            {
                if (ControlledRobot(view.Device) is not { } robot || !CanDrive(robot, user) || _pilots.ContainsKey(robot.Owner))
                    return;
                target = robot;
            }
            var control = new Pilot(input, target, view.Revision);
            view.Control = control;
            if (target is { } unit)
            {
                _pilots[unit.Owner] = control;
                Halt(unit);
                if (!HasComp<NoRotateOnMoveComponent>(unit))
                    control.Lock = AddComp<NoRotateOnMoveComponent>(unit);
            }
        }
        var state = view.Control;
        if (state.Input != input || !PilotAllowed(tile, view, user, state))
        {
            StopPilot(view, user);
            return;
        }
        state.Until = now + TimeSpan.FromSeconds(0.55);
        var old = state.Keys;
        state.Keys = keys;
        if (state.Robot is { } controlled)
            Steer(controlled, state, angle);
        Edges(view.Device, user, input.Id, old, keys);
        if (state.Angle != angle)
        {
            state.Angle = angle;
            PanelClick(view.Device, user, input.Id, "aim:" + angle.ToString(CultureInfo.InvariantCulture));
        }
    }

    private void Edges(Device device, EntityUid user, string id, int before, int after)
    {
        for (var i = 0; i < GizmoRemote.Keys.Length; i++)
        {
            var bit = 1 << i;
            if (((before ^ after) & bit) != 0)
                PanelClick(device, user, id, GizmoRemote.Keys[i] + ((after & bit) == 0 ? ":up" : ":down"));
        }
    }

    private void Steer(Device robot, Pilot state, int degrees)
    {
        var grid = Transform(robot).GridUid;
        var basis = grid is { } id ? _transform.GetWorldRotation(id) : Angle.Zero;
        var aim = basis + Angle.FromDegrees(degrees + 90);
        _transform.SetWorldRotation(robot.Owner, aim);
        var keys = state.Keys;
        var dir = new Vector2(((keys >> 3) & 1) - ((keys >> 1) & 1), (keys & 1) - ((keys >> 2) & 1));
        if (dir == Vector2.Zero)
        {
            if (state.Moving || robot.Comp.Drive != GizmoDriveMode.Stop)
                Halt(robot);
            state.Moving = false;
            return;
        }
        var move = basis.RotateVec(Vector2.Normalize(dir));
        var point = _transform.GetWorldPosition(robot) + move * 1.8f;
        MoveTo(robot, null, NavigationPoint(new MapCoordinates(point, Transform(robot).MapID)),
            Vector2.Dot(move, aim.ToWorldVec()) < -0.5f);
        state.Moving = true;
    }

    private void Halt(Device robot)
    {
        robot.Comp.Destination = null;
        robot.Comp.Drive = GizmoDriveMode.Stop;
        _steering.Unregister(robot);
        SetMedicReverse(robot, false);
    }

    private bool PilotAllowed(EntityUid tile, Viewer view, EntityUid user, Pilot state)
    {
        var dev = view.Device;
        var input = state.Input;
        return !view.Locked && state.Revision == view.Revision && dev.Comp.Layout is { } layout &&
            !TerminatingOrDeleted(tile) && !TerminatingOrDeleted(user) && !TerminatingOrDeleted(dev) &&
            TileOf(tile, dev) && PanelAccess(tile, user) && _panelBlocker.CanInteract(user, tile) &&
            _scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user) && Permitted(dev, user, input.Access) &&
            (input.Page == "" || input.Page == (layout.Mode == "personal" ? view.Page : dev.Comp.PanelPage)) &&
            input.VisibleFor(key => ViewerValue(view, key)) &&
            (state.Robot is not { } robot || ControlledRobot(dev) is { } current &&
                current.Comp == robot.Comp && CanDrive(robot, user));
    }

    private void StopPilot(Viewer view, EntityUid user)
    {
        if (view.Control is not { } state)
            return;
        view.Control = null;
        if (state.Robot is { } robot)
        {
            _pilots.Remove(robot.Owner);
            if (!TerminatingOrDeleted(robot))
            {
                Halt(robot);
                if (state.Lock is { Deleted: false } rotation)
                    RemComp(robot.Owner, rotation);
            }
        }
        if (!TerminatingOrDeleted(view.Device) && !TerminatingOrDeleted(user) &&
            TryComp<GizmoRuntimeComponent>(view.Device.Owner, out var live) && live == view.Device.Comp &&
            Permitted(view.Device, user, state.Input.Access))
            Edges(view.Device, user, state.Input.Id, state.Keys, 0);
    }

    private void CloseViewer(EntityUid tile, EntityUid user)
    {
        if (_viewers.Remove((tile, user), out var viewer))
            StopPilot(viewer, user);
    }

    private void ReleaseDevice(EntityUid uid)
    {
        foreach (var ((_, user), view) in _viewers.ToArray())
            if (view.Device.Owner == uid || view.Control?.Robot?.Owner == uid)
                StopPilot(view, user);
    }

    private void UpdateRemotes(TimeSpan now)
    {
        if (now < _nextControl)
            return;
        _nextControl = now + TimeSpan.FromSeconds(0.05);
        if (_viewers.Count > 0)
        {
            _expiredControls.Clear();
            foreach (var ((tile, user), view) in _viewers)
                if (view.Control is { } pilot && (pilot.Until <= now || !PilotAllowed(tile, view, user, pilot)))
                    _expiredControls.Add((view, user));
            foreach (var (view, user) in _expiredControls)
                StopPilot(view, user);
            _expiredControls.Clear();
        }
        RefreshCameras(now);
    }
}
