// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.Wall;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo;

internal readonly record struct GizmoWallView(int Width, int Height, Direction Facing)
{
    public (int Width, int Height) Size =>
        Facing is Direction.East or Direction.West ? (Height, Width) : (Width, Height);

    public (int X, int Y) Project(int x, int y) => Facing switch
    {
        Direction.East => (y, Width - 1 - x),
        Direction.North => (Width - 1 - x, Height - 1 - y),
        Direction.West => (Height - 1 - y, x),
        _ => (x, y),
    };
}

internal sealed class GizmoWallSurface : IDisposable
{
    public static readonly GizmoWallFace IndicatorOnly =
        new("", "", true, false, "", "", "", "", "", "", -1, false, 1, 1);
    private readonly IRenderTexture _target;
    private GizmoArcadeTexture? _game;
    private readonly Texture[] _sections;
    private readonly List<int> _history;
    private GizmoWallFace? _painted;
    private Color? _paintedLed;
    private int _step = -1;
    public EntityUid Panel;
    public GizmoWallFace Face;
    public Color? Led;
    public bool Visible;
    public bool Ready => _step >= 0;
    public readonly (int Width, int Height) Size;

    public GizmoWallSurface(IClyde clyde, GizmoWallFace face, (int Width, int Height)? dimensions = null,
        GizmoWallSurface? previous = null)
    {
        Face = face;
        Size = dimensions ?? (face.Width, face.Height);
        _history = previous?._history ?? new List<int>(32);
        _painted = previous?._painted;
        const int size = GizmoWallPainter.Cell;
        _target = clyde.CreateRenderTarget((Size.Width * size + 1, Size.Height * size + 1),
            new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb), name: "gizmo-display");
        _sections = new Texture[Size.Width * Size.Height];
        for (var y = 0; y < Size.Height; y++)
        for (var x = 0; x < Size.Width; x++)
            _sections[y * Size.Width + x] = new AtlasTexture(_target.Texture,
                new UIBox2(x * size, y * size, (x + 1) * size, (y + 1) * size));
    }

    public Texture Section(int x, int y) => _sections[y * Size.Width + x];

    public void Render(DrawingHandleScreen handle, GizmoWallPainter painter, int step)
    {
        if (Ready && ReferenceEquals(Face, _painted) && _paintedLed == Led && ((!Face.Marquee && Face.Camera == null) || _step == step))
            return;
        if (!Face.Chart || _painted?.Heading != Face.Heading)
            _history.Clear();
        if (Face.Chart && Face.Percent >= 0 && !Face.Matches(_painted))
        {
            if (_history.Count == 32)
                _history.RemoveAt(0);
            _history.Add(Face.Percent);
        }
        Texture? view = null;
        if (Face.Camera is { } camera)
            view = IoCManager.Resolve<IEntityManager>().System<GizmoCameraSystem>().Image(camera);
        if (_game != null && (_game.Level.Stage != Face.Arcade?.Stage || _game.Level.Map != Face.Arcade?.Map || _game.Revision != Face.Arcade?.Revision))
        {
            _game.Dispose();
            _game = null;
        }
        if (Face.Arcade is { } arcade)
        {
            _game ??= IoCManager.Resolve<GizmoArcadeGraphics>().Create(Panel, arcade, true);
            if (_game == null)
                return;
            view = _game.Update(arcade, arcade.Letters);
        }
        handle.RenderInRenderTarget(_target, () =>
        {
            var w = Size.Width * GizmoWallPainter.Cell;
            var h = Size.Height * GizmoWallPainter.Cell;
            if (Face.Camera != null)
            {
                handle.DrawRect(new UIBox2(6, 8, w - 6, h - 14), Color.Black);
                if (view != null)
                {
                    var side = Math.Min(w - 12, h - 22);
                    var x = (w - side) / 2;
                    var y = (h - side) / 2 - 3;
                    handle.DrawTextureRect(view, new UIBox2(x, y, x + side, y + side));
                }
                GizmoWallPainter.Frame(handle, w / 2, h / 2, Led ?? Color.Aquamarine);
                return;
            }
            if (ReferenceEquals(Face, IndicatorOnly))
            {
                if (Led is { } led)
                    handle.DrawRect(new UIBox2(30, 48, 34, 50), led);
                return;
            }
            if (view == null)
            {
                painter.Paint(handle, Face, Size, step, _history, Led);
                return;
            }
            handle.DrawRect(new UIBox2(0, 0, w, h), Color.Black);
            var height = MathF.Min(h - 4, (w - 4) * 0.75f);
            var width = MathF.Min(w - 4, height * 16f / 9);
            handle.DrawTextureRect(view, new UIBox2((w - width) / 2, (h - height) / 2,
                (w + width) / 2, (h + height) / 2));
        }, Color.Transparent);
        _painted = Face;
        _paintedLed = Led;
        _step = step;
    }

    public void Dispose()
    {
        _game?.Dispose();
        _target.Dispose();
    }
}

public sealed partial class GizmoWallSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IClyde _clyde = default!;

    private const string Layer = "gizmo-wall-display";
    private readonly Dictionary<EntityUid, GizmoWallSurface> _screens = new();
    private readonly Dictionary<EntityUid, (Texture Texture, bool Glow)> _bound = new();
    private readonly HashSet<EntityUid> _seen = new();
    private readonly List<EntityUid> _remove = new();
    private readonly List<GizmoWallSurface> _retired = new();
    private TimeSpan _next;

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new WallOverlay(this, new GizmoWallPainter(_resources, _prototypes)));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<WallOverlay>();
        foreach (var uid in _bound.Keys)
            Hide(uid);
        foreach (var screen in _screens.Values)
            screen.Dispose();
        _screens.Clear();
        _bound.Clear();
        base.Shutdown();
    }

    private sealed class WallOverlay(GizmoWallSystem system, GizmoWallPainter painter) : Overlay
    {
        protected override void Draw(in OverlayDrawArgs args)
        {
            var step = (int) (system._timing.RealTime.TotalSeconds * 4);
            foreach (var surface in system._screens.Values)
                surface.Render(args.ScreenHandle, painter, step);
        }
    }

    private void Hide(EntityUid uid)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite) ||
            !_sprites.LayerMapTryGet((uid, sprite), Layer, out var layer, false))
            return;
        _sprites.LayerSetVisible((uid, sprite), layer, false);
        _sprites.LayerSetTexture((uid, sprite), layer, (Texture?) null);
    }

    private void Bind(EntityUid uid, GizmoWallSurface surface, (int X, int Y) section)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;
        var texture = surface.Section(section.X, section.Y);
        _seen.Add(uid);
        if (_bound.TryGetValue(uid, out var last) && last.Texture == texture && last.Glow == surface.Face.Glow)
            return;
        _bound[uid] = (texture, surface.Face.Glow);
        Entity<SpriteComponent?> entity = (uid, sprite);
        var layer = _sprites.LayerMapReserve(entity, Layer);
        _sprites.LayerSetTexture(entity, layer, texture);
        _sprites.LayerSetScale(entity, layer, new Vector2(32f / GizmoWallPainter.Cell));
        if (surface.Face.Glow)
            sprite.LayerSetShader(layer, "unshaded");
        else
            sprite.LayerSetShader(layer, null, null);
        _sprites.LayerSetVisible(entity, layer, true);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        var now = _timing.RealTime;
        if (_next > now)
            return;
        _next = now + TimeSpan.FromSeconds(0.08);
        _seen.Clear();
        foreach (var surface in _screens.Values)
            surface.Visible = false;
        var bounds = _eye.GetWorldViewport().Enlarged(4);
        var query = EntityQueryEnumerator<GizmoPanelComponent, TransformComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var panel, out var transform, out var sprite))
        {
            var face = panel.Face ?? (panel.Wall && panel.Led != null ? GizmoWallSurface.IndicatorOnly : null);
            if (face == null || !transform.Anchored || transform.MapID != _eye.CurrentEye.Position.MapId ||
                !sprite.Visible || panel.Wall && !HasComp<WallMountComponent>(uid) ||
                !bounds.Contains(_transform.GetWorldPosition(transform)))
                continue;
            var single = face.Width == 1 && face.Height == 1;
            var facing = !single && transform.GridUid is { } parent
                ? (_transform.GetWorldRotation(parent) + _eye.CurrentEye.Rotation).GetCardinalDir()
                : Direction.South;
            var view = new GizmoWallView(face.Width, face.Height, facing);
            if (!_screens.TryGetValue(uid, out var surface) || surface.Size != view.Size)
            {
                if (surface != null)
                    _retired.Add(surface);
                else if (_screens.Count >= 128)
                    continue;
                _screens[uid] = surface = new GizmoWallSurface(_clyde, face, view.Size, surface);
            }
            surface.Visible = true;
            surface.Panel = uid;
            surface.Face = face;
            surface.Led = panel.Led;
            if (!surface.Ready)
            {
                _next = now;
                continue;
            }
            Bind(uid, surface, view.Project(0, 0));
            if (single || transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var map))
                continue;
            for (var y = 0; y < face.Height; y++)
            for (var x = 0; x < face.Width; x++)
            {
                if (x == 0 && y == 0)
                    continue;
                var at = transform.Coordinates.Offset(new Vector2(x, -y));
                foreach (var tile in _map.GetAnchoredEntities(grid, map, at))
                {
                    if (TryComp<GizmoPanelComponent>(tile, out var neighbor) && neighbor.Wall &&
                        neighbor.Face == null && HasComp<WallMountComponent>(tile))
                        Bind(tile, surface, view.Project(x, y));
                }
            }
        }

        _remove.Clear();
        foreach (var uid in _bound.Keys)
        {
            if (_seen.Contains(uid))
                continue;
            Hide(uid);
            _remove.Add(uid);
        }
        foreach (var uid in _remove)
            _bound.Remove(uid);
        _remove.Clear();
        foreach (var (uid, screen) in _screens)
        {
            if (screen.Visible)
                continue;
            _retired.Add(screen);
            _remove.Add(uid);
        }
        foreach (var uid in _remove)
            _screens.Remove(uid);
        foreach (var screen in _retired)
            screen.Dispose();
        _retired.Clear();
    }
}
