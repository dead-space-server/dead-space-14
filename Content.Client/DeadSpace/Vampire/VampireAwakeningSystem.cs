// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Vampire;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireAwakeningSystem : EntitySystem
{
    private const float HeadrestOffset = 7f / 32f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SpriteTreeSystem _spriteTree = default!;

    private readonly Dictionary<EntityUid, Vector2> _originalOffsets = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<VampireAwakeningComponent, ComponentShutdown>(OnShutdown);
    }

    public override void FrameUpdate(float frameTime)
    {
        var query = EntityQueryEnumerator<VampireAwakeningComponent, SpriteComponent>();
        var eyeRotation = _eye.CurrentEye.Rotation;
        while (query.MoveNext(out var uid, out var awakening, out var sprite))
        {
            var seconds = (float) (_timing.CurTime - awakening.Start).TotalSeconds;
            if (seconds < VampireAwakeningComponent.RiseAt)
                continue;

            if (!_originalOffsets.TryGetValue(uid, out var original))
                _originalOffsets[uid] = original = sprite.Offset;

            var ascent = seconds - VampireAwakeningComponent.RiseAt;
            var rise = Ease(ascent / 0.9f);
            var settle = Ease((seconds - VampireAwakeningComponent.SettleAt) /
                (VampireAwakeningComponent.Duration - VampireAwakeningComponent.SettleAt));
            var elevation = Math.Max(0, rise - settle);
            var height = elevation * (1.12f + MathF.Sin(ascent * 6f) * 0.05f) -
                         VampireAwakeningComponent.OpeningDrop * (1f - rise);
            var drift = HeadrestOffset * (1f - rise) +
                        elevation * MathF.Sin(ascent * 1.7f) * 0.15f;
            var spriteRotation = sprite.NoRotation ? -eyeRotation : _transform.GetWorldRotation(uid);
            var offset = (-spriteRotation - eyeRotation).RotateVec(new Vector2(drift, height));
            _sprite.SetOffset((uid, sprite), original + offset);
            _spriteTree.QueueTreeUpdate((uid, sprite));
        }
    }

    private static float Ease(float value)
    {
        value = Math.Clamp(value, 0, 1);
        return value * value * (3 - 2 * value);
    }

    private void OnShutdown(Entity<VampireAwakeningComponent> vampire, ref ComponentShutdown args)
    {
        if (!_originalOffsets.Remove(vampire, out var original) || !TryComp<SpriteComponent>(vampire, out var sprite))
            return;

        _sprite.SetOffset((vampire.Owner, sprite), original);
        _spriteTree.QueueTreeUpdate((vampire.Owner, sprite));
    }
}
