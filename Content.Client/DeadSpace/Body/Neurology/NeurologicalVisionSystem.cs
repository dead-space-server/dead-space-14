// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.IoC;
using Content.Shared.DeadSpace.Body.Neurology;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;

namespace Content.Client.DeadSpace.Body.Neurology;

public sealed partial class NeurologicalVisionSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _players = default!;

    public override void Initialize()
    {
        base.Initialize();
        var vision = new VisionLossOverlay(EntityManager, _players);
        _overlays.AddOverlay(vision);
        _overlays.AddOverlay(new ProcessorVisionOverlay(EntityManager, _players, vision));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<ProcessorVisionOverlay>();
        _overlays.RemoveOverlay<VisionLossOverlay>();
        base.Shutdown();
    }
}

public sealed class VisionLossOverlay(IEntityManager entities, IPlayerManager players) : Overlay
{
    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    private TimeSpan _until;
    private EntityUid? _subject;
    private readonly Robust.Shared.Timing.IGameTiming _time = IoCManager.Resolve<Robust.Shared.Timing.IGameTiming>();

    internal bool Flickering => _time.CurTime < _until && players.LocalEntity == _subject;

    internal static bool Active(IEntityManager entities, EntityUid uid)
        => entities.TryGetComponent<MobStateComponent>(uid, out var mob) && mob.CurrentState != MobState.Dead;

    private bool _digital;
    internal bool DigitalFlicker => Flickering && _digital;

    public void Flicker(bool digital)
    {
        _digital = digital;
        _subject = players.LocalEntity;
        _until = _time.CurTime + TimeSpan.FromSeconds(0.15);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (players.LocalEntity is not { } uid || !Active(entities, uid) ||
            !entities.TryGetComponent<EyeComponent>(uid, out var eye) || eye.Eye != args.Viewport.Eye)
            return;

        entities.TryGetComponent<NeurologicalComponent>(uid, out var loss);
        if (DigitalFlicker || loss is { Processor: true })
            return;

        if (Flickering)
            args.ScreenHandle.DrawRect(args.ViewportBounds, new Color(0.02f, 0.02f, 0.08f, 0.3f));
        if (loss == null)
            return;

        var bounds = args.ViewportBounds;
        var mid = (bounds.Left + bounds.Right) * 0.5f;
        for (var side = 0; side < 2; side++)
        {
            var severity = loss.Severity(BrainFunction.Vision, side == 0);
            var extent = bounds.Width * (severity switch { 1 => 0.12f, 2 => 0.29f, 3 => 0.5f, _ => 0f });
            if (extent <= 0f)
                continue;
            var edge = side == 0 ? bounds.Left : bounds.Right;
            var limit = side == 0 ? Math.Min(mid, edge + extent) : Math.Max(mid, edge - extent);
            args.ScreenHandle.DrawRect(new UIBox2(Math.Min(edge, limit), bounds.Top, Math.Max(edge, limit), bounds.Bottom), Color.Black);
        }

        if (loss.Pressure >= 40 || loss.Worst(BrainFunction.Fear) > 0)
        {
            var amount = Math.Max(loss.Pressure / 300f, loss.Worst(BrainFunction.Fear) * 0.08f);
            args.ScreenHandle.DrawRect(bounds, new Color(0.25f, 0.02f, 0.05f, amount));
        }
    }
}

public sealed class ProcessorVisionOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Optics = "DeadSpaceProcessorVision";
    private readonly ShaderInstance _shader;
    private readonly IEntityManager _entities;
    private readonly IPlayerManager _players;
    private readonly VisionLossOverlay _vision;
    private int _severity;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    public ProcessorVisionOverlay(IEntityManager entities, IPlayerManager players, VisionLossOverlay vision)
    {
        _entities = entities;
        _players = players;
        _vision = vision;
        _shader = IoCManager.Resolve<IPrototypeManager>().Index(Optics).InstanceUnique();
        ZIndex = 240;
    }

    internal static int Severity(NeurologicalComponent loss, bool flicker)
    {
        if (!loss.Processor)
            return 0;

        var optics = loss.Severity(BrainFunction.Vision, true) + loss.Severity(BrainFunction.Vision, false);
        var noise = Math.Max(flicker ? 2 : 0, loss.Worst(BrainFunction.Fear) > 0 ? 1 : 0);
        return Math.Clamp(Math.Max(optics, noise), 0, 4);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (_players.LocalEntity is not { } uid ||
            !VisionLossOverlay.Active(_entities, uid) ||
            !_entities.TryGetComponent<EyeComponent>(uid, out var eye) || eye.Eye != args.Viewport.Eye)
            return false;

        _severity = _entities.TryGetComponent<NeurologicalComponent>(uid, out var loss)
            ? Severity(loss, _vision.DigitalFlicker)
            : _vision.DigitalFlicker ? 2 : 0;
        return _severity > 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("Fault", (float) _severity);
        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
