// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.NewYear;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client.DeadSpace.NewYear;

public sealed partial class NewYearLightsSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    private readonly LightsOverlay _overlay = new();

    public override void Initialize()
    {
        SubscribeNetworkEvent<NewYearLightsEvent>(_ =>
        {
            _overlay.Elapsed = 0;
            if (!_overlays.HasOverlay<LightsOverlay>())
                _overlays.AddOverlay(_overlay);
        });
    }

    public override void FrameUpdate(float frameTime)
    {
        if (_overlay.Elapsed >= 4f)
            return;

        _overlay.Elapsed += frameTime;
        if (_overlay.Elapsed >= 4f)
            _overlays.RemoveOverlay<LightsOverlay>();
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<LightsOverlay>();
    }

    private sealed class LightsOverlay : Overlay
    {
        public float Elapsed = 4;
        public override OverlaySpace Space => OverlaySpace.WorldSpace;

        protected override void Draw(in OverlayDrawArgs args)
        {
            var alpha = 0.23f * MathF.Sin(Math.Clamp(Elapsed / 4f, 0f, 1f) * MathF.PI);
            args.WorldHandle.DrawRect(args.WorldBounds, new Color(0.04f, 0.07f, 0.14f, alpha));
        }
    }
}
