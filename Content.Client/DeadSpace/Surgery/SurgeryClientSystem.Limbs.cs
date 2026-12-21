// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Body.Organ;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Movement.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryClientSystem
{
    private readonly Dictionary<EntityUid, float> _stride = new();
    private static readonly ProtoId<ShaderPrototype> HalfShader = "SurgeryHalf";
    private readonly Dictionary<float, ShaderInstance> _halves = new();
    private static readonly ProtoId<ShaderPrototype> HandShader = "SurgeryHand";
    private readonly Dictionary<RSI.State, Color> _handColors = new();

    private void HandAppearance(Entity<SurgeryHandAppearanceComponent> ent,
        ref Robust.Shared.Analyzers.AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var skin = HandColor(ent.Comp.Species, ent.Comp.Left) * ent.Comp.Skin;
        var lineage = SurgerySpeciesPrototype.LineageOf(_proto, ent.Comp.Species);
        var shader = _proto.Index(HandShader).InstanceUnique();
        shader.SetParameter("skin", skin);
        shader.SetParameter("marking", ent.Comp.Marking ?? skin);
        shader.SetParameter("fur", lineage is "Feline" or "Canine" or "Moth" ? 1f : 0f);
        sprite.LayerSetShader(0, shader, "SurgeryHand");
        _sprites.LayerSetScale((ent.Owner, sprite), 0, new Vector2(ent.Comp.Left ? -1 : 1, 1));
    }

    private Color HandColor(string species, bool left)
    {
        var hand = left ? HumanoidVisualLayers.LHand : HumanoidVisualLayers.RHand;
        if (!_proto.TryIndex<SpeciesPrototype>(species, out var kind)
            || !_proto.TryIndex<HumanoidSpeciesBaseSpritesPrototype>(kind.SpriteSet, out var sprites)
            || !sprites.Sprites.TryGetValue(hand, out var id)
            || !_proto.TryIndex<HumanoidSpeciesSpriteLayer>(id, out var layer)
            || layer.BaseSprite is not SpriteSpecifier.Rsi source
            || !_cache.GetResource<RSIResource>(TexturePath(source.RsiPath.ToString())).RSI
                .TryGetState(source.RsiState, out var state))
            return Color.White;

        if (_handColors.TryGetValue(state, out var color))
            return color;

        var total = Vector3.Zero;
        var count = 0;
        if (ReadArt(state) is { } art)
        {
            foreach (var pixel in art.Pixels)
            {
                if (pixel.A < 128)
                    continue;

                total += new Vector3(pixel.R, pixel.G, pixel.B);
                count++;
            }
        }

        var rgb = total / (255f * Math.Max(1, count));
        return _handColors[state] = count == 0 ? Color.White : new Color(rgb.X, rgb.Y, rgb.Z);
    }

    private void EyeLayer(Entity<SpriteComponent> ent, string key, SpriteComponent.Layer original,
        bool left, Color color, bool visible, int at)
    {
        if (original.ActualState is not { } state || state.StateId.Name is not { } name)
            return;

        if (!_sprites.LayerMapTryGet((ent.Owner, ent.Comp), key, out var index, false))
        {
            if (!visible)
                return;
            index = _sprites.AddLayer((ent.Owner, ent.Comp), new SpriteSpecifier.Rsi(state.RSI.Path, name), at);
            _sprites.LayerMapSet((ent.Owner, ent.Comp), key, index);
        }
        else if (visible && _sprites.TryGetLayer((ent.Owner, ent.Comp), index, out var current, false)
                 && current.ActualState != state)
            _sprites.LayerSetSprite((ent.Owner, ent.Comp), key, new SpriteSpecifier.Rsi(state.RSI.Path, name));

        _sprites.LayerSetVisible((ent.Owner, ent.Comp), index, visible);
        if (!visible)
            return;

        _sprites.LayerSetColor((ent.Owner, ent.Comp), index, color);
        _sprites.LayerSetOffset((ent.Owner, ent.Comp), index, original.Offset);
        _sprites.LayerSetScale((ent.Owner, ent.Comp), index, original.Scale);
        Dress(ent, key, !left, left);
    }

    private void Face(Entity<SpriteComponent> ent, LimbBodyComponent limbs, HumanoidAppearanceComponent look)
    {
        if (!_sprites.LayerMapTryGet((ent.Owner, ent.Comp), HumanoidVisualLayers.Eyes, out var index, false))
            return;

        var eyes = CompOrNull<SurgeryEyesComponent>(ent.Owner);
        var present = SurgeryEyesComponent.Remaining(limbs, eyes);
        var custom = eyes != null || present != SurgeryEye.Both;
        if (!custom && !_blind.Remove(ent.Owner))
            return;

        if (custom)
            _blind.Add(ent.Owner);

        _sprites.LayerSetColor((ent.Owner, ent.Comp), index, custom ? Color.Transparent : look.EyeColor);
        var visible = custom && ent.Comp[index].Visible && !Missing(limbs, LimbZone.Head);
        var native = new DonorEye(look.Species.Id, look.EyeColor, "");
        var left = eyes?.Left ?? native;
        var right = eyes?.Right ?? native;
        if (!_sprites.TryGetLayer((ent.Owner, ent.Comp), index, out var original, false))
            return;
        EyeLayer(ent, "ds-eye-left", original, true, left.Color,
            visible && (present & SurgeryEye.Left) != 0, index + 1);
        EyeLayer(ent, "ds-eye-right", original, false, right.Color,
            visible && (present & SurgeryEye.Right) != 0, index + 1);
    }

    private void EyeItemsChanged(Entity<SurgeryEyesComponent> ent, ref Robust.Shared.Analyzers.AfterAutoHandleStateEvent args)
    {
        MarkBodyChanged(ent, ref args);
        if (!HasComp<OrganComponent>(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var count = sprite.AllLayers.Count();
        for (var index = 0; index < count; index++)
        {
            if (!_sprites.TryGetLayer((ent.Owner, sprite), index, out var layer, false) || layer.ActualState is not { } state)
                continue;
            var side = state.StateId.Name switch
            {
                "eyeball-l" => SurgeryEye.Left,
                "eyeball-r" => SurgeryEye.Right,
                _ => SurgeryEye.None,
            };
            if (side == SurgeryEye.None)
                continue;

            var show = (ent.Comp.Present & side) != 0;
            _sprites.LayerSetVisible((ent.Owner, sprite), index, show);
            if (!show)
                continue;

            var offset = Vector2.Zero;
            if (ent.Comp.Present != SurgeryEye.Both && ReadBounds(state) is { } pixels)
                offset = new Vector2(-pixels.Center.X, pixels.Center.Y) / BodyTexels;
            _sprites.LayerSetOffset((ent.Owner, sprite), index, offset);
        }
    }

    private static bool Missing(LimbBodyComponent limbs, LimbZone zone)
    {
        var index = LimbWoundRules.Index(zone);
        return (uint) index < (uint) limbs.Zones.Count && limbs.Zones[index].Severed;
    }

    private void Dress(Entity<SpriteComponent> ent, string key, bool left, bool right)
    {
        if (!_sprites.TryGetLayer((ent.Owner, ent.Comp), key, out var layer, false) || layer.ActualState == null)
            return;

        if (!left && !right)
        {
            if (layer.ShaderPrototype?.Id == "SurgeryHalf")
                ent.Comp.LayerSetShader(key, null, null);
            return;
        }

        if (layer.Shader != null && layer.ShaderPrototype?.Id != "SurgeryHalf")
            return;

        var state = layer.ActualState;
        var dir = SpriteComponent.Layer.GetDirection(state.RsiDirections, _transform.GetWorldRotation(ent.Owner) + _eye.CurrentEye.Rotation);
        var frame = state.Icons[(int) dir][Math.Clamp(layer.AnimationFrame, 0, state.DelayCount - 1)];
        var edge = frame.SubRegion.Center.X / frame.SourceTexture.Width;
        var split = dir switch
        {
            _ when left && right => 1f,
            RsiDirection.East => right ? 1f : 0f,
            RsiDirection.West => left ? 1f : 0f,
            RsiDirection.North => left ? edge : -edge,
            _ => left ? -edge : edge,
        };
        if (!_halves.TryGetValue(split, out var shader))
        {
            shader = _proto.Index(HalfShader).InstanceUnique();
            shader.SetParameter("edge", split);
            _halves.Add(split, shader);
        }
        if (layer.Shader != shader)
            ent.Comp.LayerSetShader(key, shader, "SurgeryHalf");
    }

    private void Limbs(float frameTime)
    {
        foreach (var uid in _changedBodies)
        {
            if (!TryComp<LimbBodyComponent>(uid, out var limbs)
                || !TryComp<HumanoidAppearanceComponent>(uid, out var look)
                || !TryComp<SpriteComponent>(uid, out var sprite))
                continue;

            TintRot(uid, limbs, look, sprite);
            if (NeedsAnimation(uid, limbs))
                _animatedBodies.Add(uid);
            else if (_animatedBodies.Remove(uid))
                AnimateLimbs(uid, limbs, look, sprite, frameTime);
        }

        _changedBodies.Clear();
        foreach (var uid in _animatedBodies)
        {
            if (!IsPaused(uid) && TryComp<LimbBodyComponent>(uid, out var limbs)
                && TryComp<HumanoidAppearanceComponent>(uid, out var look)
                && TryComp<SpriteComponent>(uid, out var sprite))
                AnimateLimbs(uid, limbs, look, sprite, frameTime);
        }
    }

    private bool NeedsAnimation(EntityUid uid, LimbBodyComponent limbs)
    {
        if (HasComp<SurgeryEyesComponent>(uid) || SurgeryEyesComponent.Remaining(limbs, null) != SurgeryEye.Both
            || Missing(limbs, LimbZone.HandLeft) || Missing(limbs, LimbZone.HandRight)
            || Missing(limbs, LimbZone.FootLeft) || Missing(limbs, LimbZone.FootRight))
            return true;

        bool Injured(LimbZone zone)
        {
            var index = LimbWoundRules.Index(zone);
            return (uint) index < (uint) limbs.Zones.Count && LimbWoundRules.Limp(limbs.Zones[index], false);
        }

        return Injured(LimbZone.LegLeft) || Injured(LimbZone.LegRight)
               || Injured(LimbZone.FootLeft) || Injured(LimbZone.FootRight);
    }

    private void AnimateLimbs(EntityUid uid, LimbBodyComponent limbs, HumanoidAppearanceComponent look,
        SpriteComponent sprite, float frameTime)
    {
        Face((uid, sprite), limbs, look);
        Dress((uid, sprite), "gloves", Missing(limbs, LimbZone.HandLeft), Missing(limbs, LimbZone.HandRight));
        var l = Missing(limbs, LimbZone.FootLeft);
        var r = Missing(limbs, LimbZone.FootRight);
        Dress((uid, sprite), "shoes", l, r);
        Dress((uid, sprite), "socks", l, r);

        var moving = TryComp<InputMoverComponent>(uid, out var mover) && mover.HasDirectionalMovement
                     && !_standing.IsDown(uid) && !Transform(uid).Anchored;
        var limp = moving && (l != r || _limbs.HasLimp(uid, limbs));
        if (!limp && !_stride.Remove(uid))
            return;

        var step = 0f;
        var side = 1;
        if (limp)
        {
            var phase = (_stride.GetValueOrDefault(uid) + frameTime * (mover!.Sprinting ? 10f : 7f)) % MathF.Tau;
            _stride[uid] = phase;
            var left = l || LimbWoundRules.Limp(limbs.Zones[LimbWoundRules.Index(LimbZone.LegLeft)], false)
                         || LimbWoundRules.Limp(limbs.Zones[LimbWoundRules.Index(LimbZone.FootLeft)], false);
            side = left ? 1 : -1;
            step = MathF.Max(0, MathF.Sin(phase));
        }

        void Move(HumanoidVisualLayers layer, float drop, float angle)
        {
            if (!_sprites.LayerMapTryGet((uid, sprite), layer, out var i, false))
                return;
            _sprites.LayerSetOffset((uid, sprite), i, new Vector2(0, -drop / 32f));
            _sprites.LayerSetRotation((uid, sprite), i, Angle.FromDegrees(angle));
        }

        Move(HumanoidVisualLayers.Chest, step * 0.6f, side * step * 4f);
        Move(HumanoidVisualLayers.LLeg, side > 0 ? step : 0, side > 0 ? -step * 4 : 0);
        Move(HumanoidVisualLayers.RLeg, side < 0 ? step : 0, side < 0 ? step * 4 : 0);
        Move(HumanoidVisualLayers.LFoot, side > 0 ? step : 0, 0);
        Move(HumanoidVisualLayers.RFoot, side < 0 ? step : 0, 0);
    }
}
