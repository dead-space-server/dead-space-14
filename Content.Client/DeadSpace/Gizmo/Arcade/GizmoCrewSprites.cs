// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.RoundEnd;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.GameTicking;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.Utility;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;
using PortraitImage = Content.Client.DeadSpace.Gizmo.Arcade.GizmoArcadeArt.Image;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoCrewSprites : EntitySystem
{
    [Dependency] private GizmoStationSprites _station = default!;
    [Dependency] private RoundEndDollPreviewSystem _dolls = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<string, PortraitImage> _images = new();
    private readonly Dictionary<string, OwnedTexture> _textures = new();
    private readonly Queue<string> _queue = new();
    private readonly Queue<(string Key, EntityUid Doll, int Owner)> _bake = new();
    private readonly HashSet<int> _owners = new();
    private Preview? _preview;
    private TimeSpan _next;
    private string? _pending;
    private int _attempt;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<GizmoPortraitReply>(OnReply);
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(_ => Clear());
    }

    private void Clear()
    {
        _pending = null;
        _next = TimeSpan.Zero;
        _attempt = 0;
        _queue.Clear();
        _bake.Clear();
        foreach (var owner in _owners)
            _dolls.Cancel(owner);
        _owners.Clear();
        _images.Clear();
        foreach (var texture in _textures.Values)
            texture.Dispose();
        _textures.Clear();
        _preview?.Orphan();
        _preview = null;
    }

    public override void Shutdown()
    {
        Clear();
        base.Shutdown();
    }

    internal PortraitImage Portrait(string key)
    {
        if (_images.TryGetValue(key, out var value))
            return value;
        var fallback = _station.CrewPicture(1);
        if (!GizmoSpriteCatalog.Portrait(key) || _images.Count >= 128)
            return fallback;
        var image = fallback with { Pixels = (Rgba32[]) fallback.Pixels.Clone() };
        _images.Add(key, image);
        _queue.Enqueue(key);
        return image;
    }

    public static Texture Icon(GizmoSpriteCatalog.Entry entry) =>
        entry.Crew == 8 ? IoCManager.Resolve<IEntityManager>().System<GizmoCrewSprites>().TextureFor(entry) :
        IoCManager.Resolve<GizmoStationSprites>().CrewIcon(entry.Crew);

    private Texture TextureFor(GizmoSpriteCatalog.Entry entry)
    {
        if (_textures.TryGetValue(entry.Id, out var old))
            return old;
        var image = Portrait(entry.Id);
        if (!_images.ContainsKey(entry.Id))
            return _station.CrewIcon(1);
        var size = new Vector2i(32, 32);
        var texture = _clyde.CreateBlankTexture<Rgba32>(size, "gizmo-costume");
        texture.SetSubImage<Rgba32>((0, 0), size, image.Pixels);
        _textures.Add(entry.Id, texture);
        return texture;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        var now = _timing.RealTime;
        if (now < _next || _owners.Count >= 4)
            return;
        if (_pending != null && _attempt >= 2)
            _pending = null;
        if (_pending == null)
        {
            if (!_queue.TryDequeue(out _pending))
                return;
            _attempt = 0;
        }
        _attempt++;
        RaiseNetworkEvent(new GizmoPortraitRequest(_pending));
        _next = now + TimeSpan.FromSeconds(2);
    }

    private void OnReply(GizmoPortraitReply msg)
    {
        if (msg.Key != _pending)
            return;
        _pending = null;
        _next = _timing.RealTime + TimeSpan.FromSeconds(0.25);
        if (msg.Doll == null)
            return;
        var owner = _dolls.CreateOwner();
        _owners.Add(owner);
        _dolls.Request(owner, msg.Doll, doll =>
        {
            if (doll == null)
            {
                _owners.Remove(owner);
                _dolls.Cancel(owner);
                return;
            }
            _bake.Enqueue((msg.Key, doll.Value, owner));
            if (_preview == null)
            {
                _preview = new Preview(this) { MinSize = Vector2.One, MouseFilter = Control.MouseFilterMode.Ignore };
                _ui.RootControl.AddChild(_preview);
            }
        });
    }

    private sealed class Preview(GizmoCrewSprites system) : Control
    {
        protected override void Draw(DrawingHandleScreen handle) => system.Bake(handle);
    }

    private void Bake(DrawingHandleScreen handle)
    {
        if (!_bake.TryDequeue(out var job))
            return;
        if (Deleted(job.Doll) || !_images.TryGetValue(job.Key, out var target))
        {
            _owners.Remove(job.Owner);
            _dolls.Cancel(job.Owner);
            return;
        }
        var size = new Vector2i(32, 32);
        var texture = _clyde.CreateRenderTarget(size,
            new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb), name: "gizmo-cast");
        handle.RenderInRenderTarget(texture, () =>
            handle.DrawEntity(job.Doll, size / 2, Vector2.One, Angle.Zero, overrideDirection: Direction.South),
            Color.Transparent);
        texture.CopyPixelsToMemory<Rgba32>(image =>
        {
            using (texture)
            using (image)
            {
                if (!_owners.Remove(job.Owner))
                    return;
                _dolls.Cancel(job.Owner);
                if (!ReferenceEquals(_images.GetValueOrDefault(job.Key), target))
                    return;
                image.GetPixelSpan().CopyTo(target.Pixels);
                if (_textures.TryGetValue(job.Key, out var icon))
                    icon.SetSubImage<Rgba32>((0, 0), size, target.Pixels);
            }
        });
    }
}
