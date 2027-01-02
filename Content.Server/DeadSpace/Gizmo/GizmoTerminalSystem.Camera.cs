// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.SurveillanceCamera;
using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTerminalSystem
{
    private const float CameraRange = 15f;

    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SurveillanceCameraSystem _cameras = default!;

    private readonly Dictionary<EntityUid, (EntityUid User, EntityUid Robot)> _feeds = new();

    private readonly List<EntityUid> _staleFeeds = new();

    internal bool WatchingCamera(EntityUid robot, EntityUid user) =>
        _feeds.Values.Any(feed => feed.Robot == robot && feed.User == user);

    private bool CanWatch(EntityUid terminal, EntityUid user, EntityUid robot) =>
        !TerminatingOrDeleted(robot) && HasComp<ActorComponent>(user) &&
        TryComp<GizmoRuntimeComponent>(robot, out var r) && r.Operator == user &&
        !r.Suspended && !r.OutOfPower && !r.Tripped && r.Roles.ContainsKey(GizmoPartRole.RemoteCamera) &&
        TryComp<GizmoCaseComponent>(robot, out var body) && body.Kind == GizmoCaseKind.Robot &&
        TryComp<SurveillanceCameraComponent>(robot, out var camera) && camera.Active &&
        _transform.GetMapCoordinates(terminal).InRange(_transform.GetMapCoordinates(robot), CameraRange);

    private void CameraCommand(Entity<GizmoTerminalComponent> ent, EntityUid user, string arg, List<string> log)
    {
        if (arg == "off")
        {
            StopFeed(ent, true);
            return;
        }
        var robots = new List<EntityUid>();
        var query = EntityQueryEnumerator<GizmoRuntimeComponent>();
        while (query.MoveNext(out var robot, out var runtime))
        {
            if (runtime.Operator == user && CanWatch(ent, user, robot))
                robots.Add(robot);
        }
        robots.Sort();
        if (!int.TryParse(arg, out var number) || number < 1 || number > robots.Count)
        {
            Push(log, robots.Count == 0 ? "No active robot cameras." : "cam <number> | cam off");
            for (var i = 0; i < robots.Count; i++)
                Push(log, $"{i + 1}  {MetaData(robots[i]).EntityName}");
            return;
        }

        StopFeed(ent, false);
        var target = robots[number - 1];
        _cameras.AddActiveViewer(target, user, ent.Owner);
        _feeds[ent.Owner] = (user, target);
        _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, new GizmoCameraFeedMessage(GetNetEntity(target)), user);
    }

    private void StopFeed(EntityUid terminal, bool notify, ICommonSession? session = null)
    {
        if (!_feeds.Remove(terminal, out var feed))
            return;
        if (TryComp<SurveillanceCameraComponent>(feed.Robot, out var camera))
        {
            _cameras.RemoveActiveViewer(feed.Robot, feed.User, terminal, camera, session: session);
            if (HasComp<ActorComponent>(feed.User) && (WatchingCamera(feed.Robot, feed.User) ||
                EntityManager.System<GizmoRuntimeSystem>().WatchingCamera(feed.Robot, feed.User)))
                _cameras.AddActiveViewer(feed.Robot, feed.User);
        }
        if (notify && !TerminatingOrDeleted(terminal) && HasComp<ActorComponent>(feed.User))
            _ui.ServerSendUiMessage(terminal, GizmoTerminalUiKey.Key, new GizmoCameraFeedMessage(null), feed.User);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_feeds.Count == 0)
            return;
        _staleFeeds.Clear();
        foreach (var (uid, feed) in _feeds)
        {
            if (!TryComp<GizmoTerminalComponent>(uid, out var terminal) || !terminal.Booted || terminal.Operator != feed.User ||
                !CanWatch(uid, feed.User, feed.Robot))
                _staleFeeds.Add(uid);
        }

        foreach (var uid in _staleFeeds)
            StopFeed(uid, true);
    }
}
