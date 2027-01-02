// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Player;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private readonly Dictionary<(EntityUid Robot, EntityUid User), ICommonSession> _watching = new();
    private readonly HashSet<(EntityUid Robot, EntityUid User)> _wanted = new();
    private TimeSpan _nextCamera;

    private Device? ControlledRobot(Device device)
    {
        if (Kind(device) == GizmoCaseKind.Robot && Online(device))
            return device;
        return Peer(device) is { } peer && Kind(peer) == GizmoCaseKind.Robot ? peer : null;
    }

    private EntityUid? VideoSource(EntityUid tile, Device device)
    {
        if (ControlledRobot(device) is not { } robot ||
            !Module(robot, GizmoPartRole.RemoteCamera, out _) ||
            !TryComp<SurveillanceCameraComponent>(robot, out var camera) || !camera.Active ||
            !_transform.GetMapCoordinates(tile).InRange(_transform.GetMapCoordinates(robot), 15f))
            return null;
        return robot.Owner;
    }

    private NetEntity? WallCamera(Device display, GizmoLayout layout)
    {
        if (!layout.PublicWall || layout.Mode != "shared" ||
            !layout.Elements.Any(n => n.Kind == "camera" && (n.Page == "" || n.Page == display.Comp.PanelPage) &&
                n.VisibleFor(key => PanelValue(display.Comp, key))) || VideoSource(display, display) is not { } robot)
            return null;
        return GetNetEntity(robot);
    }

    private EntityUid? PanelCamera(EntityUid tile, Viewer view, EntityUid user)
    {
        var device = view.Device;
        if (device.Comp.Layout is not { } layout)
            return null;
        var page = layout.Mode == "personal" ? view.Page : device.Comp.PanelPage;
        foreach (var item in layout.Elements)
        {
            if (!(item.Kind == "camera" || item.Kind == "pilot" && item.Direct && device.Comp.Operator == user) ||
                item.Page != "" && item.Page != page || !Permitted(device, user, item.Access) ||
                !item.VisibleFor(key => ViewerValue(view, key)))
                continue;
            return VideoSource(tile, device);
        }
        return null;
    }

    private void RefreshCameras(TimeSpan now)
    {
        if (now < _nextCamera)
            return;
        _nextCamera = now + TimeSpan.FromSeconds(0.25);
        _wanted.Clear();
        foreach (var ((tile, user), view) in _viewers)
        {
            if (view.Ready && HasComp<ActorComponent>(user) && TileOf(tile, view.Device) &&
                PanelAccess(tile, user) && _scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user) &&
                PanelCamera(tile, view, user) is { } robot)
                _wanted.Add((robot, user));
        }

        var query = EntityQueryEnumerator<GizmoPanelComponent>();
        while (query.MoveNext(out var uid, out var panel))
        {
            if (panel.Face?.Camera is not { } id || !panel.Wall || !PanelActive(uid) ||
                !TryComp<GizmoRuntimeComponent>(uid, out var source) || source.Layout is not { } layout ||
                !PanelPowered((uid, source)) || WallCamera((uid, source), layout) != id)
                continue;
            var robot = GetEntity(id);
            foreach (var actor in _lookup.GetEntitiesInRange<ActorComponent>(Transform(uid).Coordinates, 5))
            {
                if (_wanted.Count >= 128)
                    break;
                if (_interact.InRangeUnobstructed(actor.Owner, uid, 5f))
                    _wanted.Add((robot, actor.Owner));
            }
        }

        foreach (var (pair, session) in _watching)
            if (!_wanted.Contains(pair) || !TryComp<ActorComponent>(pair.User, out var actor) || actor.PlayerSession != session)
                StopWatching(pair, session);
        foreach (var pair in _wanted)
        {
            if (!TryComp<ActorComponent>(pair.User, out var actor) ||
                _watching.ContainsKey(pair) && TryComp<SurveillanceCameraComponent>(pair.Robot, out var camera) &&
                Enumerable.Contains(camera.ActiveViewers, pair.User))
                continue;
            _camera.AddActiveViewer(pair.Robot, pair.User);
            _watching[pair] = actor.PlayerSession;
        }
    }

    internal bool WatchingCamera(EntityUid robot, EntityUid user) => _watching.ContainsKey((robot, user));

    private void StopWatching((EntityUid Robot, EntityUid User) pair, ICommonSession session)
    {
        _watching.Remove(pair);
        if (TryComp<SurveillanceCameraComponent>(pair.Robot, out var camera) &&
            !EntityManager.System<GizmoTerminalSystem>().WatchingCamera(pair.Robot, pair.User))
            _camera.RemoveActiveViewer(pair.Robot, pair.User, component: camera, session: session);
    }

    private void RemoveCameraUser(EntityUid user)
    {
        foreach (var (pair, session) in _watching)
            if (pair.User == user)
                StopWatching(pair, session);
    }
}
