// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticSightSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    private static readonly ProtoId<ShaderPrototype> Tint = "DesaturateFullscreen";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GeneticSightComponent, ComponentStartup>(OnChanged);
        SubscribeLocalEvent<GeneticSightComponent, ComponentShutdown>(OnChanged);
        SubscribeLocalEvent<GeneticSightComponent, LocalPlayerAttachedEvent>(OnChanged);
        SubscribeLocalEvent<GeneticSightComponent, LocalPlayerDetachedEvent>(OnChanged);
    }

    private void OnChanged<T>(Entity<GeneticSightComponent> ent, ref T args)
    {
        if (args is LocalPlayerDetachedEvent || args is ComponentShutdown && _player.LocalEntity == ent.Owner)
            _overlays.RemoveOverlay<SightOverlay>();
        else if (_player.LocalEntity == ent.Owner && !_overlays.HasOverlay<SightOverlay>())
            _overlays.AddOverlay(new SightOverlay(this));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<SightOverlay>();
        base.Shutdown();
    }

    private sealed class SightOverlay(GeneticSightSystem system) : Overlay
    {
        private readonly ShaderInstance _shader = system._prototypes.Index(Tint).InstanceUnique();
        public override OverlaySpace Space => OverlaySpace.WorldSpace;
        public override bool RequestScreenTexture => true;
        protected override bool BeforeDraw(in OverlayDrawArgs args) =>
            system.TryComp<EyeComponent>(system._player.LocalEntity, out var eye) && args.Viewport.Eye == eye.Eye &&
            system.TryComp<GeneticSightComponent>(system._player.LocalEntity, out var sight) &&
            (sight.Covered || sight.Glare >= 3);

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (ScreenTexture == null || !system.TryComp<GeneticSightComponent>(system._player.LocalEntity, out var sight))
                return;
            var handle = args.WorldHandle;
            _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
            _shader.SetParameter("Desaturation", sight.Covered ? 0.8f : sight.Glare * 0.045f);
            handle.UseShader(_shader);
            handle.DrawRect(args.WorldBounds, Color.White);
            handle.UseShader(null);
            if (!sight.Covered && sight.Glare >= 3)
                handle.DrawRect(args.WorldBounds, Color.White.WithAlpha(sight.Glare * 0.023f));
        }
    }
}
