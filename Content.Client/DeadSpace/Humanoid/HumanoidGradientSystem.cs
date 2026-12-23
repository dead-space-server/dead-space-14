// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Stylesheets.Colorspace;
using Content.Shared.DeadSpace.Humanoid;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Humanoid;

public sealed partial class HumanoidGradientSystem : EntitySystem
{
    public static readonly ProtoId<ShaderPrototype> ShaderId = "DSHumanGradient";

    private const float HeadTop = 0.95f;
    private const float HeadBottom = 0.45f;
    private const float HeadJitter = 0.12f;

    private static readonly HumanoidVisualLayers[] TorsoParts =
    {
        HumanoidVisualLayers.Chest,
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.RArm,
        HumanoidVisualLayers.LArm,
        HumanoidVisualLayers.RHand,
        HumanoidVisualLayers.LHand,
        HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LLeg,
        HumanoidVisualLayers.RFoot,
        HumanoidVisualLayers.LFoot,
    };

    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private MarkingManager _markings = default!;
    [Dependency] private SpriteSystem _sprites = default!;

    private enum GradientZone
    {
        Hair,
        FacialHair,
        Body,
    }

    public void ApplyBodyGradient(Entity<HumanoidAppearanceComponent, SpriteComponent> ent)
    {
        var humanoid = ent.Comp1;
        var zone = humanoid.BodyGradientEnabled
            ? new GradientParameters(GradientZone.Body, humanoid.BodyGradientColor, humanoid.BodyGradientStyle, humanoid.BodyGradientDensity, humanoid.BodyGradientTransition)
            : (GradientParameters?) null;

        foreach (var part in TorsoParts)
        {
            if (!_sprites.LayerMapTryGet((ent.Owner, ent.Comp2), part, out var index, false)
                || ent.Comp2[index] is not SpriteComponent.Layer layer)
            {
                continue;
            }

            if (zone is not { } value || !layer.Visible)
            {
                Remove((ent.Owner, ent.Comp2), index);
                continue;
            }

            Paint(ent, index, layer, value, false);
        }
    }

    public void ApplyMarkingGradient(Entity<HumanoidAppearanceComponent, SpriteComponent> ent, MarkingPrototype proto)
    {
        var humanoid = ent.Comp1;
        var zone = ZoneOf(humanoid, proto);

        foreach (var specifier in proto.Sprites)
        {
            if (specifier is not SpriteSpecifier.Rsi rsi
                || !_sprites.LayerMapTryGet((ent.Owner, ent.Comp2), $"{proto.ID}-{rsi.RsiState}", out var index, false)
                || ent.Comp2[index] is not SpriteComponent.Layer layer)
            {
                continue;
            }

            if (zone is not { } value || proto.ForcedColoring || !layer.Visible)
            {
                Remove((ent.Owner, ent.Comp2), index);
                continue;
            }

            Paint(ent, index, layer, value, zone.Value.Zone is GradientZone.Hair or GradientZone.FacialHair);
        }
    }

    private GradientParameters? ZoneOf(HumanoidAppearanceComponent humanoid, MarkingPrototype proto)
    {
        if (proto.ForcedColoring)
            return null;

        var isSlime = humanoid.Species == "SlimePerson";

        if (!isSlime && proto.MarkingCategory == MarkingCategories.Hair && humanoid.HairGradientEnabled)
        {
            return new GradientParameters(GradientZone.Hair, humanoid.HairGradientColor, humanoid.HairGradientStyle, humanoid.HairGradientDensity, humanoid.HairGradientTransition);
        }

        if (!isSlime && proto.MarkingCategory == MarkingCategories.FacialHair && humanoid.FacialHairGradientEnabled)
        {
            return new GradientParameters(GradientZone.FacialHair, humanoid.FacialHairGradientColor, humanoid.FacialHairGradientStyle, humanoid.FacialHairGradientDensity, humanoid.FacialHairGradientTransition);
        }

        if (humanoid.BodyGradientEnabled
            && _markings.MustMatchSkin(humanoid.Species, proto.BodyPart, out _, _prototypes))
        {
            return new GradientParameters(GradientZone.Body, humanoid.BodyGradientColor, humanoid.BodyGradientStyle, humanoid.BodyGradientDensity, humanoid.BodyGradientTransition);
        }

        return null;
    }

    public void Remove(Entity<SpriteComponent> sprite, int index)
    {
        if (sprite.Comp[index] is not SpriteComponent.Layer layer || layer.Shader is not { } shader)
            return;

        if (!IsGradientLayer(layer))
            return;

        sprite.Comp.LayerSetShader(index, (ShaderInstance?) null);
        shader.Dispose();
    }

    public static bool IsGradientLayer(SpriteComponent.Layer layer)
    {
        return layer.ShaderPrototype == ShaderId.Id;
    }

    private void Paint(Entity<HumanoidAppearanceComponent, SpriteComponent> ent,
        int index,
        SpriteComponent.Layer layer,
        GradientParameters gradient,
        bool headBand)
    {
        var colors = layer.Color;
        var shader = ShaderOf(layer);
        var baseLab = colors.LabFromSrgb();
        var tintLab = gradient.Color.LabFromSrgb();

        shader.SetParameter("baseLab", new Vector3(baseLab.X, baseLab.Y, baseLab.Z));
        shader.SetParameter("tintLab", new Vector3(tintLab.X, tintLab.Y, tintLab.Z));
        shader.SetParameter("dyeStyle", (int) gradient.Style);
        shader.SetParameter("dyeDensity", gradient.Density);
        shader.SetParameter("dyeTransition", gradient.Transition);
        shader.SetParameter("dyeJitter", headBand ? HeadJitter : 0f);
        shader.SetParameter("dyeBand", headBand ? new Vector2(HeadBottom, HeadTop) : Vector2.UnitY);
        FeedFrames(shader, layer.ActualState);

        _sprites.LayerSetColor((ent.Owner, ent.Comp2), index, Color.White.WithAlpha(colors.A));

        if (layer.Shader != shader)
            ent.Comp2.LayerSetShader(index, shader, ShaderId.Id);
    }

    private ShaderInstance ShaderOf(SpriteComponent.Layer layer)
    {
        if (layer.Shader is { } existing && IsGradientLayer(layer))
            return existing;

        return _prototypes.Index(ShaderId).InstanceUnique();
    }

    private static void FeedFrames(ShaderInstance shader, RSI.State? state)
    {
        if (state is not { } rsi)
        {
            shader.SetParameter("framePx", Vector2.One);
            shader.SetParameter("dirBack", Vector4.Zero);
            return;
        }

        shader.SetParameter("framePx", (Vector2) rsi.Size);

        var sided = rsi.RsiDirections != RsiDirectionType.Dir1 && !rsi.IsAnimated;
        shader.SetParameter("dirBack", sided ? Quad(rsi, RsiDirection.North) : Vector4.Zero);
    }

    private static Vector4 Quad(RSI.State state, RsiDirection direction)
    {
        if (state.GetFrame(direction, 0) is not AtlasTexture frame)
            return Vector4.Zero;

        var size = frame.SourceTexture.Size;
        var rect = frame.SubRegion;

        var quad = new Vector4(rect.Left, size.Y - rect.Bottom, rect.Right, size.Y - rect.Top);
        return quad / new Vector4(size.X, size.Y, size.X, size.Y);
    }

    private readonly record struct GradientParameters(
        GradientZone Zone,
        Color Color,
        GradientStyle Style,
        float Density,
        float Transition);
}
