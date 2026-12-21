// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Genetics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticFormVisualSystem : EntitySystem
{
    private static readonly ProtoId<ShaderPrototype> MouseGrowthShader = "GeneticMouseGrowth";
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly Dictionary<EntityUid, float> _previousAlpha = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticFormVisualComponent, ComponentStartup>(OnStart);
        SubscribeLocalEvent<GeneticFormVisualComponent, ComponentShutdown>(OnEnd);
    }

    public override void FrameUpdate(float frameTime)
    {
        var now = _timing.CurTime;
        var motions = EntityQueryEnumerator<GeneticsAnimationComponent, SpriteComponent>();
        while (motions.MoveNext(out var uid, out var motion, out var motionSprite))
        {
            if (motion.Length <= 0f || motion.State.Length == 0)
                continue;

            if (motionSprite[0].RsiState != motion.State)
                _sprites.LayerSetRsiState((uid, motionSprite), 0, motion.State);
            if (motionSprite[0].AutoAnimated)
                _sprites.LayerSetAutoAnimated((uid, motionSprite), 0, false);
            var elapsed = Math.Clamp((float) (now - motion.StartedAt).TotalSeconds, 0f, motion.Length - 0.001f);
            if (HasComp<GeneticMouseGrowthComponent>(uid))
                DrawMouseGrowth(uid, motionSprite, elapsed / motion.Length);
            else
                _sprites.LayerSetAnimationTime((uid, motionSprite), 0, elapsed);
        }

        var reveals = EntityQueryEnumerator<GeneticFormVisualComponent, SpriteComponent>();
        while (reveals.MoveNext(out var uid, out var reveal, out var body))
        {
            if (reveal.FullOpacityAt <= reveal.RevealAt || !_previousAlpha.TryGetValue(uid, out var alpha))
                continue;

            var fraction = (float) Math.Clamp((now - reveal.RevealAt) / (reveal.FullOpacityAt - reveal.RevealAt), 0d, 1d);
            _sprites.SetColor((uid, body), body.Color.WithAlpha(alpha * fraction));
        }
    }

    private void DrawMouseGrowth(EntityUid uid, SpriteComponent sprite, float progress)
    {
        var recipient = Transform(uid).ParentUid;
        var tint = CompOrNull<GeneticPhenotypeComponent>(recipient)?.SkinTint ?? Color.Transparent;
        var swell = GrowthPhase(progress, 0.03f, 0.54f);
        var mouseScale = new Vector2(1f + 0.86f * swell, 1f + 0.64f * swell);
        var mouseOpacity = 1f - GrowthPhase(progress, 0.43f, 0.72f);
        _sprites.LayerSetScale((uid, sprite), 0, mouseScale);
        _sprites.LayerSetOffset((uid, sprite), 0, new Vector2(0f, (mouseScale.Y - 1f) * 0.15625f));
        sprite[0].Color = Color.InterpolateBetween(Color.White, tint, 0.24f * tint.A * swell).WithAlpha(mouseOpacity);
        sprite[0].Visible = mouseOpacity > 0;

        var ratGrowth = GrowthPhase(progress, 0.18f, 0.91f);
        var ratScale = new Vector2(0.56f + 0.64f * ratGrowth, 0.6f + 0.6f * ratGrowth);
        var ratOffset = new Vector2(0f, 0.12f * (1f - ratGrowth));
        _sprites.LayerSetScale((uid, sprite), 1, ratScale);
        _sprites.LayerSetOffset((uid, sprite), 1, ratOffset);
        sprite[1].Color = GeneticAnatomySystem.MouseSkin(tint).WithAlpha(GrowthPhase(progress, 0.22f, 0.44f));
        sprite[1].Visible = progress > 0.22f;

        var body = (SpriteComponent.Layer) sprite[1];
        if (body.Shader is not { } shader)
        {
            shader = _prototypes.Index(MouseGrowthShader).InstanceUnique();
            sprite.LayerSetShader(1, shader, MouseGrowthShader.Id);
        }
        shader.SetParameter("growth", 1.06f * GrowthPhase(progress, 0.22f, 0.76f));

        _sprites.LayerSetScale((uid, sprite), 2, ratScale);
        _sprites.LayerSetOffset((uid, sprite), 2, ratOffset);
        sprite[2].Visible = progress > 0.53f;
        sprite[2].Color = Color.White.WithAlpha(GrowthPhase(progress, 0.53f, 0.79f));
    }

    private static float GrowthPhase(float progress, float start, float end)
    {
        var fraction = Math.Clamp((progress - start) / (end - start), 0f, 1f);
        return fraction * fraction * (3f - 2f * fraction);
    }

    private void OnStart(Entity<GeneticFormVisualComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        _previousAlpha[ent] = sprite.Color.A;
        _sprites.SetColor((ent.Owner, sprite), sprite.Color.WithAlpha(0f));
    }

    private void OnEnd(Entity<GeneticFormVisualComponent> ent, ref ComponentShutdown args)
    {
        if (_previousAlpha.Remove(ent, out var alpha) && TryComp<SpriteComponent>(ent, out var sprite))
            _sprites.SetColor((ent.Owner, sprite), sprite.Color.WithAlpha(alpha));
    }
}
