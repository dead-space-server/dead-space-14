// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo;

public sealed partial class GizmoCameraSystem : EntitySystem
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameTiming _clock = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private sealed class Feed
    {
        public readonly FixedEye Eye = new() { DrawFov = false };
        public IClydeViewport? View;
        public TimeSpan Last;
    }

    private readonly Dictionary<NetEntity, Feed> _streams = new();

    internal Texture? Image(NetEntity id)
    {
        if (!_streams.TryGetValue(id, out var feed))
        {
            if (_streams.Count >= 4)
                return null;
            _streams[id] = feed = new Feed();
        }
        feed.Last = _clock.RealTime;
        return feed.View?.RenderTarget.Texture;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        foreach (var (id, feed) in _streams)
        {
            var robot = GetEntity(id);
            if (_clock.RealTime - feed.Last > TimeSpan.FromSeconds(0.55) ||
                !TryComp<EyeComponent>(robot, out var eye) || !TryComp(robot, out TransformComponent? xform))
            {
                feed.View?.Dispose();
                _streams.Remove(id);
                continue;
            }

            feed.Eye.Position = _transform.GetMapCoordinates(robot, xform);
            feed.Eye.Offset = eye.Eye.Offset;
            feed.Eye.Rotation = xform.GridUid is { } grid ? -_transform.GetWorldRotation(grid) : Angle.Zero;
            feed.Eye.Zoom = eye.Eye.Zoom;
            if (feed.View != null)
                continue;
            feed.View = _clyde.CreateViewport(new Vector2i(320, 320), "gizmo-camera");
            feed.View.Eye = feed.Eye;
            feed.View.AutomaticRender = true;
        }
    }

    public override void Shutdown()
    {
        foreach (var feed in _streams.Values)
            feed.View?.Dispose();
        _streams.Clear();
        base.Shutdown();
    }
}
