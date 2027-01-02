// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Clothing;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticAnatomySystem : EntitySystem
{
    private static readonly SpriteSpecifier.Rsi Eye = new(new ResPath("/Textures/_DeadSpace/Genetics/ocular.rsi"), "eye");
    private static readonly ProtoId<ShaderPrototype> EyeSheen = "GeneticEyeSheen";
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MarkingManager _geneticMarkings = default!;
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IEyeManager _eye = default!;
    public event Action<EntityUid>? AnatomyChanged;

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticPhenotypeComponent, GeneticAnatomyChangedEvent>(OnAnatomyChanged);
        SubscribeLocalEvent<GeneticPhenotypeComponent, DidEquipEvent>(OnEquip);
        SubscribeLocalEvent<GeneticPhenotypeComponent, DidUnequipEvent>(OnUnequip);
    }

    private void OnEquip(Entity<GeneticPhenotypeComponent> ent, ref DidEquipEvent args)
    {
        if (TryComp<GeneticSpriteLayersComponent>(ent, out var layers))
            layers.Refresh = true;
    }

    private void OnUnequip(Entity<GeneticPhenotypeComponent> ent, ref DidUnequipEvent args)
    {
        if (TryComp<GeneticSpriteLayersComponent>(ent, out var layers))
            layers.Refresh = true;
    }

    private void OnAnatomyChanged(Entity<GeneticPhenotypeComponent> ent, ref GeneticAnatomyChangedEvent args)
    {
        UpdateLayers(ent);
        AnatomyChanged?.Invoke(ent.Owner);
    }

    public override void FrameUpdate(float frameTime)
    {
        var layers = EntityQueryEnumerator<GeneticSpriteLayersComponent, SpriteComponent, TransformComponent>();
        while (layers.MoveNext(out var uid, out var genetics, out var sprite, out var xform))
        {
            var facing = GetFacing(sprite, xform);
            if (genetics.Refresh || genetics.Facing != facing)
            {
                genetics.Refresh = false;
                UpdateLayers(uid);
            }
        }
    }

    private RsiDirection GetFacing(SpriteComponent sprite, TransformComponent xform)
    {
        if (sprite.EnableDirectionOverride)
            return sprite.DirectionOverride.Convert(RsiDirectionType.Dir4);

        var angle = (_transform.GetWorldRotation(xform) + _eye.CurrentEye.Rotation).Reduced().FlipPositive();
        return SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
    }

    public static int ExtraHandIndex(string handId)
    {
        const string prefix = "genetic-arm-";
        var start = handId.IndexOf(prefix, StringComparison.Ordinal);
        if (start < 0)
            return -1;

        var suffix = handId.AsSpan(start + prefix.Length);
        var end = suffix.IndexOf('-');
        return end > 0 && int.TryParse(suffix[..end], out var index) && index is >= 0 and < GenomeAnatomy.Limit
            ? index : -1;
    }

    public void UpdateLayers(EntityUid uid)
    {
        if (!TryComp<GeneticPhenotypeComponent>(uid, out var phenotype) || !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        var hasTint = phenotype.SkinTint.A > 0f;
        if (!TryComp<HumanoidAppearanceComponent>(uid, out var appearance))
        {
            if (_sprites.LayerMapTryGet((uid, sprite), "genetic-skin", out var body, false))
                sprite[body].Color = MouseSkin(phenotype.SkinTint);
            if (_sprites.LayerMapTryGet((uid, sprite), "genetic-eyes", out var eyes, false))
                SetEyeSheen(sprite, eyes, hasTint);

            return;
        }

        if (hasTint || TryComp<GeneticSpriteLayersComponent>(uid, out var previousLayers) && previousLayers.SkinTinted)
            UpdateSkinTint(uid, sprite, appearance, phenotype.SkinTint);

        var hasChanges = hasTint || phenotype.Appendages != default || phenotype.EyeCount != 2;
        if (!hasChanges && !HasComp<GeneticSpriteLayersComponent>(uid))
            return;

        if (TryComp<GeneticSpriteLayersComponent>(uid, out var old))
        {
            foreach (var key in old.Equipment)
            {
                if (_sprites.LayerMapTryGet((uid, sprite), key, out var index, false))
                    sprite[index].Visible = false;
            }
            old.Equipment.Clear();
        }

        var facing = GetFacing(sprite, Transform(uid));
        if (hasChanges)
        {
            var layers = EnsureComp<GeneticSpriteLayersComponent>(uid);
            layers.Facing = facing;
            layers.SkinTinted = hasTint;
        }
        else
            RemComp<GeneticSpriteLayersComponent>(uid);

        TryComp<GeneticSpriteLayersComponent>(uid, out var extras);
        var profile = facing is RsiDirection.East or RsiDirection.West;
        var eyesVisible = appearance.BaseLayers.TryGetValue(HumanoidVisualLayers.Eyes, out var eyeStyle) &&
            eyeStyle.BaseSprite != null && !appearance.HiddenLayers.ContainsKey(HumanoidVisualLayers.Eyes) &&
            !appearance.PermanentlyHidden.Contains(HumanoidVisualLayers.Eyes);
        if (_sprites.LayerMapTryGet((uid, sprite), HumanoidVisualLayers.Eyes, out var baseEyes, false))
        {
            sprite[baseEyes].Visible = eyesVisible && phenotype.EyeCount == 2;
            SetEyeExpression(sprite, baseEyes, appearance.EyeColor, phenotype.SkinTint);
        }
        UpdateEyes(uid, sprite, appearance, phenotype.EyeCount, facing, eyesVisible, phenotype.SkinTint);

        for (var index = 0; index < GenomeAnatomy.Limit; index++)
        {
            var bit = 1 << index;
            var right = index % 2 == 0;
            var side = right == (facing == RsiDirection.North) ? 1f : -1f;
            var row = index / 2;
            var armVisible = !profile || right == (facing == RsiDirection.East) || (phenotype.Appendages.Arms & (1 << (index ^ 1))) == 0;
            var armScale = (phenotype.Appendages.AtrophiedArms & bit) != 0 ? 0.72f : 1f;
            var legScale = (phenotype.Appendages.AtrophiedLegs & bit) != 0 ? 0.78f : 1f;
            var armTilt = Angle.FromDegrees(side * (profile ? 21 + row * 5 : 33 + row * 6));
            var legTilt = Angle.FromDegrees(side * (profile ? 16 + row * 5 : 28 + row * 7));
            var shoulder = JointOffset(new Vector2(side * (profile ? 2.5f : 5f), profile ? 3f : 4f),
                new Vector2(side * (profile ? 2.5f : 4.5f), 3f - row * 1.15f), armTilt, armScale);
            var pelvis = JointOffset(new Vector2(side * (profile ? 0.75f : 2.5f), -7.5f),
                new Vector2(side * (profile ? 2f : 2.75f), -6.5f + row * 0.6f), legTilt, legScale);
            SetLayer(uid, sprite, appearance, $"genetic-arm-{index}", right ? HumanoidVisualLayers.RArm : HumanoidVisualLayers.LArm,
                shoulder, armTilt, armVisible && (phenotype.Appendages.Arms & bit) != 0, armScale);
            SetLayer(uid, sprite, appearance, $"genetic-hand-{index}", right ? HumanoidVisualLayers.RHand : HumanoidVisualLayers.LHand,
                shoulder, armTilt, armVisible && (phenotype.Appendages.Hands & bit) != 0, armScale);
            if (extras != null && extras.Held.TryGetValue(index, out var items))
            {
                foreach (var key in items)
                {
                    if (!_sprites.LayerMapTryGet((uid, sprite), key, out var layer, false))
                        continue;
                    sprite[layer].Visible = armVisible && (phenotype.Appendages.Hands & bit) != 0;
                    _sprites.LayerSetOffset((uid, sprite), layer, shoulder);
                    _sprites.LayerSetRotation((uid, sprite), layer, armTilt);
                }
            }
            SetLayer(uid, sprite, appearance, $"genetic-leg-{index}", right ? HumanoidVisualLayers.RLeg : HumanoidVisualLayers.LLeg,
                pelvis, legTilt, (phenotype.Appendages.Legs & bit) != 0, legScale);
            SetLayer(uid, sprite, appearance, $"genetic-foot-{index}", right ? HumanoidVisualLayers.RFoot : HumanoidVisualLayers.LFoot,
                pelvis, legTilt, (phenotype.Appendages.Feet & bit) != 0, legScale);
            if (extras != null && armVisible && (phenotype.Appendages.Hands & bit) != 0)
                DrawEquipment(uid, sprite, extras, index, "gloves", shoulder, armTilt);
            if (extras != null && (phenotype.Appendages.Feet & bit) != 0)
                DrawEquipment(uid, sprite, extras, index, "shoes", pelvis, legTilt);

            if (index >= GenomeAnatomy.HeadLimit)
                continue;

            var headTilt = Angle.FromDegrees(-side * (profile ? 14 + row * 8 : 24 + row * 18));
            var neckX = facing == RsiDirection.East ? 1f : 0f;
            var head = JointOffset(new Vector2(neckX, profile ? 5.5f : 6f),
                new Vector2(neckX + side * (profile ? 4f + row * 2f : 4.5f + row), 5f - row * 3f), headTilt, 1f);
            var hasHead = (phenotype.Appendages.Heads & bit) != 0;
            SetLayer(uid, sprite, appearance, $"genetic-head-{index}", HumanoidVisualLayers.Head, head, headTilt, hasHead);
            if (hasHead && extras != null)
            {
                foreach (var slot in GeneticEquipmentSlot.HeadSlots)
                    DrawEquipment(uid, sprite, extras, index, slot, head, headTilt);
            }
        }
    }

    private void DrawEquipment(EntityUid uid, SpriteComponent sprite, GeneticSpriteLayersComponent layers,
        int index, string slot, Vector2 offset, Angle angle)
    {
        var single = slot is not ("gloves" or "shoes");
        var name = new GeneticEquipmentSlot(slot, single ? index : index / 2).Name;
        if (!_inventory.TryGetSlotEntity(uid, name, out var item))
        {
            if (slot is not ("head" or "gloves" or "shoes") || !_inventory.TryGetSlotEntity(uid, slot, out item))
                return;
        }

        var visuals = new GetEquipmentVisualsEvent(uid, slot);
        RaiseLocalEvent(item.Value, visuals);
        var number = 0;
        foreach (var (_, data) in visuals.Layers)
        {
            var key = $"genetic-cover-{slot}-{index}-{number++}";
            var layer = _sprites.LayerMapReserve((uid, sprite), key);
            layers.Equipment.Add(key);
            if (data.RsiPath == null && data.TexturePath == null && TryComp<SpriteComponent>(item, out var clothing))
                _sprites.LayerSetRsi((uid, sprite), layer, clothing.BaseRSI);
            _sprites.LayerSetData((uid, sprite), layer, data);
            _sprites.LayerSetOffset((uid, sprite), layer, offset);
            _sprites.LayerSetRotation((uid, sprite), layer, angle);
            sprite[layer].Visible = true;
        }
    }

    internal static Color MouseSkin(Color tint) => Color.InterpolateBetween(Color.White, tint, tint.A * 0.42f);

    private static void SetEyeExpression(SpriteComponent sprite, int index, Color iris, Color tint)
    {
        var highlight = Color.InterpolateBetween(tint, Color.White, 0.24f);
        var strength = Math.Min(0.8f, tint.A * 1.25f);
        sprite[index].Color = Color.InterpolateBetween(iris, highlight, strength).WithAlpha(iris.A);
        SetEyeSheen(sprite, index, strength > 0f);
    }

    private static void SetEyeSheen(SpriteComponent sprite, int index, bool enabled)
    {
        if (sprite[index] is not SpriteComponent.Layer layer)
            return;

        if (enabled && layer.ShaderPrototype == null && layer.Shader == null)
            sprite.LayerSetShader(index, EyeSheen.Id);
        else if (!enabled && layer.ShaderPrototype == EyeSheen)
            sprite.LayerSetShader(index, (ShaderInstance?) null);
    }

    private void UpdateSkinTint(EntityUid uid, SpriteComponent sprite, HumanoidAppearanceComponent appearance, Color tint)
    {
        foreach (var group in appearance.MarkingSet.Markings.Values)
        {
            foreach (var marking in group)
            {
                if (!_geneticMarkings.TryGetMarking(marking, out var tail) || tail.BodyPart != HumanoidVisualLayers.Tail)
                    continue;

                for (var i = 0; i < tail.SpriteLayers.Count && i < marking.MarkingColors.Count; i++)
                {
                    if (tail.SpriteLayers[i].Sprite is SpriteSpecifier.Rsi rsi &&
                        _sprites.LayerMapTryGet((uid, sprite), $"{tail.ID}-{rsi.RsiState}", out var tailIndex, false))
                        sprite[tailIndex].Color = Color.InterpolateBetween(marking.MarkingColors[i], tint, tint.A);
                }
            }
        }

        foreach (var (layer, prototype) in appearance.BaseLayers)
        {
            if (layer == HumanoidVisualLayers.Eyes || !prototype.MatchSkin ||
                !_sprites.LayerMapTryGet((uid, sprite), layer, out var index, false))
                continue;

            var pigment = appearance.CustomBaseLayers.TryGetValue(layer, out var custom) && custom.Color is { } color
                ? color
                : appearance.SkinColor;
            sprite[index].Color = Color.InterpolateBetween(pigment, tint, tint.A).WithAlpha(prototype.LayerAlpha);
        }
    }

    private static Vector2 JointOffset(Vector2 pivot, Vector2 socket, Angle rotation, float scale)
    {
        var offset = socket - rotation.RotateVec(pivot * scale);
        return new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y)) / EyeManager.PixelsPerMeter;
    }

    private void UpdateEyes(EntityUid uid, SpriteComponent sprite, HumanoidAppearanceComponent appearance, int count,
        RsiDirection facing, bool visible, Color tint)
    {
        for (var index = 0; index < GenomeAnatomy.EyeLimit; index++)
        {
            var key = $"genetic-ocular-0-{index}";
            var profile = facing is RsiDirection.East or RsiDirection.West;
            var shown = profile ? (count + 1) / 2 : count;
            if (!visible || count == 2 || facing == RsiDirection.North || index >= shown)
            {
                if (_sprites.LayerMapTryGet((uid, sprite), key, out var hidden, false))
                    sprite[hidden].Visible = false;
                continue;
            }

            var layer = _sprites.LayerMapReserve((uid, sprite), key);
            var columns = profile ? 2 : 4;
            var row = index / columns;
            var rowSize = Math.Min(columns, shown - row * columns);
            var x = profile
                ? (facing == RsiDirection.East ? -1 : 1) * (index % columns) * 2
                : index % columns * 2 - (rowSize - 1);
            var y = 5 + row * 2;
            _sprites.LayerSetSprite((uid, sprite), layer, Eye);
            _sprites.LayerSetOffset((uid, sprite), layer, new Vector2(x, y) / EyeManager.PixelsPerMeter);
            sprite[layer].Visible = true;
            SetEyeExpression(sprite, layer, appearance.EyeColor, tint);
        }
    }

    private int? SetLayer(EntityUid uid, SpriteComponent sprite, HumanoidAppearanceComponent appearance, string key,
        HumanoidVisualLayers source, Vector2 offset, Angle rotation, bool visible, float scale = 1f)
    {
        if (!visible || appearance.HiddenLayers.ContainsKey(source) ||
            !appearance.BaseLayers.TryGetValue(source, out var prototype) || prototype.BaseSprite == null)
        {
            if (_sprites.LayerMapTryGet((uid, sprite), key, out var hidden, false))
                sprite[hidden].Visible = false;
            return null;
        }

        var layer = _sprites.LayerMapReserve((uid, sprite), key);
        _sprites.LayerSetSprite((uid, sprite), layer, prototype.BaseSprite);
        _sprites.LayerSetOffset((uid, sprite), layer, offset);
        _sprites.LayerSetRotation((uid, sprite), layer, rotation);
        _sprites.LayerSetScale((uid, sprite), layer, new Vector2(scale));
        sprite[layer].Visible = true;
        sprite[layer].Color = _sprites.LayerMapTryGet((uid, sprite), source, out var original, false)
            ? sprite[original].Color
            : source == HumanoidVisualLayers.Eyes ? appearance.EyeColor : appearance.SkinColor;
        return layer;
    }
}

[RegisterComponent]
public sealed partial class GeneticSpriteLayersComponent : Component
{
    public RsiDirection Facing;
    public bool SkinTinted;
    public bool Refresh;
    public readonly HashSet<string> Equipment = new();
    public readonly Dictionary<int, HashSet<string>> Held = new();
}
