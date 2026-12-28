// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Actions;
using Content.Client.UserInterface.Systems.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Vampire;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireBarrierOverlay : Overlay
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private readonly SpriteSystem _sprites;
    private readonly ActionsSystem _actions;
    private readonly SharedTransformSystem _transform;
    private readonly VampireBarrierSystem _barrier;

    private static readonly SpriteSpecifier.Rsi Wall = new(new ResPath("/Textures/Structures/Magic/forcewall.rsi"), "forcewall");

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public VampireBarrierOverlay(SpriteSystem sprites, ActionsSystem actions, SharedTransformSystem transform,
        VampireBarrierSystem barrier)
    {
        IoCManager.InjectDependencies(this);
        _sprites = sprites;
        _actions = actions;
        _transform = transform;
        _barrier = barrier;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } caster ||
            _ui.GetUIController<ActionUIController>().SelectingTargetFor is not { } action ||
            !_entities.TryGetComponent<WorldTargetActionComponent>(action, out var target) ||
            target.Event is not VampireWorldInvocationEvent { Spell: { Effect: VampireEffect.BloodBarrier } } barrier)
            return;

        var mouse = _eye.PixelToMap(_input.MouseScreenPosition);
        if (mouse.MapId != args.MapId)
            return;

        var clicked = _transform.ToCoordinates(mouse);
        if (!_barrier.TryFindTile(clicked, out var tile, out var center))
            return;

        var multiplier = _entities.TryGetComponent<VampireActionComponent>(action, out var tuning) ? tuning.RangeMultiplier : 1f;
        var valid = _actions.ValidateWorldTarget(caster, clicked, (action, target)) &&
            _barrier.CanPlace(caster, tile, center, barrier.Spell.Range * multiplier);
        var handle = args.WorldHandle;
        var box = Box2.UnitCentered.Translated(center.Position);
        handle.SetTransform(_transform.GetWorldMatrix(tile.GridUid));
        handle.DrawTextureRect(_sprites.Frame0(Wall), box, valid ? Color.FromHex("#d94466b0") : Color.FromHex("#79647065"));
        handle.DrawRect(box, valid ? Color.FromHex("#be667a") : Color.FromHex("#737078"), filled: false);
        if (!valid)
        {
            var diagonal = new Vector2(0.13f, 0.13f);
            var opposite = new Vector2(diagonal.X, -diagonal.Y);
            var cross = Color.FromHex("#e8a299");
            handle.DrawLine(center.Position - diagonal, center.Position + diagonal, cross);
            handle.DrawLine(center.Position - opposite, center.Position + opposite, cross);
        }
        handle.SetTransform(Matrix3x2.Identity);
    }
}
