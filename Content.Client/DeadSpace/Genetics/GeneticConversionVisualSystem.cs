// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticConversionVisualSystem : EntitySystem
{
    private const string Growth = "genetic-conversion-growth";
    private const string Rupture = "genetic-conversion-rupture";
    private static readonly ResPath Sheet = new("/Textures/_DeadSpace/Genetics/conversion.rsi");

    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IResourceCache _resources = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticConversionVisualComponent, ComponentShutdown>(OnShutdown);
    }

    public override void FrameUpdate(float frameTime)
    {
        var entities = EntityQueryEnumerator<GeneticConversionVisualComponent, SpriteComponent>();
        while (entities.MoveNext(out var uid, out var conversion, out var sprite))
        {
            var duration = conversion.EndsAt - conversion.StartsAt;
            if (duration <= TimeSpan.Zero)
                continue;

            var progress = (float) ((_timing.CurTime - conversion.StartsAt) / duration);
            if (progress < 0.12f)
                continue;

            var stage = progress < 0.24f ? 1 : progress < 0.40f ? 2 : progress < 0.56f ? 3 : progress < 0.73f ? 4 : 5;
            var growth = SetOverlay((uid, sprite), Growth, GetState(conversion, stage.ToString()), behindBody: true);
            var alpha = Math.Clamp((progress - 0.12f) * 8f, 0f, 1f);
            sprite[growth].Color = Color.White.WithAlpha(alpha);

            if (!conversion.Infector || progress < 0.7f)
                continue;

            var rupture = SetOverlay((uid, sprite), Rupture, GetState(conversion, "rupture"));
            var pulse = 0.7f + 0.3f * MathF.Sin(progress * 86f);
            sprite[rupture].Color = Color.White.WithAlpha(pulse);
        }
    }

    private string GetState(GeneticConversionVisualComponent conversion, string stage)
    {
        var rsi = _resources.GetResource<RSIResource>(Sheet).RSI;
        var state = $"{conversion.GrowthProfile}-{stage}";
        if (rsi.TryGetState(state, out _))
            return state;

        var fallback = $"{conversion.GrowthFallback}-{stage}";
        return rsi.TryGetState(fallback, out _) ? fallback : $"{GeneticConversionVisualComponent.DefaultProfile}-{stage}";
    }

    private int SetOverlay(Entity<SpriteComponent> sprite, string key, string state, bool behindBody = false)
    {
        if (!_sprites.LayerMapTryGet(sprite.AsNullable(), key, out var layer, false))
        {
            layer = _sprites.AddLayer(sprite.AsNullable(), new SpriteSpecifier.Rsi(Sheet, state), behindBody ? 0 : null);
            _sprites.LayerMapSet(sprite.AsNullable(), key, layer);
        }
        else if (sprite.Comp[layer].RsiState != state)
            _sprites.LayerSetRsiState(sprite.AsNullable(), layer, state);

        return layer;
    }

    private void OnShutdown(Entity<GeneticConversionVisualComponent> entity, ref ComponentShutdown args)
    {
        if (!TryComp<SpriteComponent>(entity, out var sprite))
            return;

        _sprites.RemoveLayer((entity.Owner, sprite), Rupture, false);
        _sprites.RemoveLayer((entity.Owner, sprite), Growth, false);
    }
}
