// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DamageState;
using Content.Shared.DeadSpace.TheCircle.Mor;
using Content.Shared.Mobs;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics.RSI;

namespace Content.Client.DeadSpace.TheCircle.Mor;

/// <summary>
/// The bag is drawn between two copies of the body. The upper copy covers it from every side but the back, where the
/// bag lies over the body.
/// </summary>
public sealed partial class MorVisualsSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var query = EntityQueryEnumerator<MorComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var sprite, out var xform))
        {
            if (!_sprite.LayerMapTryGet((uid, sprite), DamageStateVisualLayers.Base, out var bodyIndex, false) ||
                !_sprite.LayerMapTryGet((uid, sprite), MorVisualLayers.OverBag, out var overIndex, false) ||
                sprite[bodyIndex] is not SpriteComponent.Layer body ||
                sprite[overIndex] is not SpriteComponent.Layer over)
            {
                continue;
            }

            var angle = _transform.GetWorldRotation(xform) + _eye.CurrentEye.Rotation;
            var direction = SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
            _sprite.LayerSetVisible((uid, sprite), overIndex, body.Visible && direction != RsiDirection.North);

            if (over.State != body.State)
                _sprite.LayerSetRsiState((uid, sprite), overIndex, body.State);

            _sprite.LayerSetAnimationTime((uid, sprite), overIndex, body.AnimationTime);
        }
    }
}
