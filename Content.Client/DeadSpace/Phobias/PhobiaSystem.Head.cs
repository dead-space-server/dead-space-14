// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Inventory;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Utility;
using DirectionOffset = Robust.Client.GameObjects.SpriteComponent.DirectionOffset;

namespace Content.Client.DeadSpace.Phobias;

public sealed partial class PhobiaSystem
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private MarkingManager _markings = default!;

    private static readonly HashSet<HumanoidVisualLayers> HeadLayers =
        new(HumanoidVisualLayersExtension.Sublayers(HumanoidVisualLayers.Head));
    private static readonly string[] HeadSlots = { "eyes", "ears", "mask", "head" };
    private readonly List<ISpriteLayer> _turnedLayers = new();
    private DirectionOffset _turn;

    private bool HasVisibleHead(EntityUid uid)
    {
        return TryComp<SpriteComponent>(uid, out var sprite)
            && _sprites.TryGetLayer((uid, sprite), HumanoidVisualLayers.Head, out var head, false)
            && head.Visible && !head.Blank;
    }

    private void UpdateHeadTurn(PhobiaOverlay scene)
    {
        var uid = scene.Target;
        if (scene.Elapsed < 0.35f || !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        var angle = (_transform.GetWorldRotation(uid) + _eyes.CurrentEye.Rotation).Reduced().FlipPositive();
        var facing = sprite.EnableDirectionOverride
            ? sprite.DirectionOverride.Convert(RsiDirectionType.Dir4)
            : SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
        var direction = RsiDirection.South;
        if (scene.Elapsed < PhobiaOverlay.SecondCue && facing is RsiDirection.North or RsiDirection.South)
        {
            var relative = _transform.GetWorldPosition(scene.Viewer) - _transform.GetWorldPosition(uid);
            var side = (_eyes.CurrentEye.Rotation - sprite.Rotation).RotateVec(relative);
            direction = side.X < 0 ? RsiDirection.West : RsiDirection.East;
        }

        var turn = facing == direction ? DirectionOffset.None
            : facing.OffsetRsiDir(DirectionOffset.Clockwise) == direction ? DirectionOffset.Clockwise
            : facing.OffsetRsiDir(DirectionOffset.CounterClockwise) == direction ? DirectionOffset.CounterClockwise
            : DirectionOffset.Flip;
        if (turn == _turn)
            return;

        RestoreHead();
        if (turn == DirectionOffset.None)
            return;

        _turn = turn;
        foreach (var key in HeadLayers)
        {
            if (_sprites.TryGetLayer((uid, sprite), key, out var layer, false))
                TurnLayer(layer);
        }

        if (TryComp<HumanoidAppearanceComponent>(uid, out var appearance))
        {
            foreach (var group in appearance.MarkingSet.Markings.Values)
            foreach (var marking in group)
            {
                if (!_markings.TryGetMarking(marking, out var prototype) || !HeadLayers.Contains(prototype.BodyPart))
                    continue;

                foreach (var specifier in prototype.Sprites)
                {
                    if (specifier is SpriteSpecifier.Rsi rsi)
                        TurnByKey($"{prototype.ID}-{rsi.RsiState}");
                }
            }
        }

        if (TryComp<InventorySlotsComponent>(uid, out var slots))
        {
            foreach (var slot in HeadSlots)
            {
                if (!slots.VisualLayerKeys.TryGetValue(slot, out var keys))
                    continue;

                foreach (var key in keys)
                    TurnByKey(key);
            }
        }

        void TurnByKey(string key)
        {
            if (_sprites.TryGetLayer((uid, sprite), key, out var layer, false))
                TurnLayer(layer);
        }
    }

    private void TurnLayer(SpriteComponent.Layer layer)
    {
        if (!layer.Visible || layer.DirOffset != DirectionOffset.None || _sprites.LayerGetDirections(layer) != RsiDirectionType.Dir4)
            return;

        _sprites.LayerSetDirOffset(layer, _turn);
        _turnedLayers.Add(layer);
    }

    private void RestoreHead()
    {
        foreach (var layer in _turnedLayers)
        {
            if (layer.DirOffset == _turn)
                layer.DirOffset = DirectionOffset.None;
        }

        _turnedLayers.Clear();
        _turn = DirectionOffset.None;
    }
}
